using System.Diagnostics;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using PoE2Companion.App.Overlays;
using PoE2Companion.App.ViewModels;
using PoE2Companion.Core.Models;
using PoE2Companion.Core.Services;

namespace PoE2Companion.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private PriceCheckOverlayWindow? _priceOverlay;
    private WellOfSoulsOverlayWindow? _wellOfSoulsOverlay;
    private RitualHighlightOverlayWindow? _ritualOverlay;
    private System.Windows.Forms.NotifyIcon? _trayIcon;

    // Animated Snow Particle Overlay state (VSync CompositionTarget.Rendering)
    private readonly List<SnowFlake> _snowFlakes = [];
    private readonly Random _snowRng = new();
    private readonly Stopwatch _snowStopwatch = new();
    private double _lastSnowElapsed;
    private bool _isSnowRenderHooked;
    private double _snowTick;
    private const double SnowFrameIntervalSeconds = 1.0 / 30.0;

    // Gold/Variant Drop Celebration Particle Burst state (VSync CompositionTarget.Rendering)
    private readonly List<GoldSpark> _goldSparks = [];
    private GoldParticleSurface? _goldParticleSurface;
    private readonly Stopwatch _goldBurstStopwatch = new();
    private double _lastGoldBurstElapsed;
    private bool _isGoldBurstRenderHooked;
    private DateTime _goldCelebrationShownUtc;

    private sealed class GoldSpark
    {
        public required Brush Brush { get; init; }
        public bool IsSquare { get; init; }
        public double Size { get; init; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Vx { get; set; }
        public double Vy { get; set; }
        public double Life { get; set; }
        public double Opacity { get; set; }
        public double MaxLife { get; init; }
    }

    private sealed class GoldParticleSurface : FrameworkElement
    {
        private readonly DrawingVisual _visual = new();
        private readonly VisualCollection _children;

        public GoldParticleSurface()
        {
            _children = new VisualCollection(this) { _visual };
            IsHitTestVisible = false;
            SnapsToDevicePixels = false;
        }

        protected override int VisualChildrenCount => _children.Count;
        protected override Visual GetVisualChild(int index) => _children[index];

        public void Draw(IReadOnlyList<GoldSpark> sparks)
        {
            using var context = _visual.RenderOpen();
            foreach (var spark in sparks)
            {
                if (spark.Opacity <= 0.01) continue;
                context.PushOpacity(spark.Opacity);
                if (spark.IsSquare)
                    context.DrawRectangle(spark.Brush, null, new Rect(spark.X, spark.Y, spark.Size, spark.Size));
                else
                    context.DrawEllipse(spark.Brush, null, new Point(spark.X + spark.Size / 2, spark.Y + spark.Size / 2), spark.Size / 2, spark.Size / 2);
                context.Pop();
            }
        }
    }
    private sealed class SnowFlake
    {
        public required Shape Visual { get; init; }
        public required TranslateTransform Transform { get; init; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Size { get; init; }
        public double SpeedY { get; init; }
        public double DriftAmp { get; init; }
        public double DriftFreq { get; init; }
        public double Phase { get; init; }
    }

    private const int WmSysCommand = 0x0112;
    private const int WmGetMinMaxInfo = 0x0024;
    private const int MonitorDefaultToNearest = 0x00000002;
    private const int ScSizeLeft = 0xF001;
    private const int ScSizeRight = 0xF002;
    private const int ScSizeTop = 0xF003;
    private const int ScSizeTopLeft = 0xF004;
    private const int ScSizeTopRight = 0xF005;
    private const int ScSizeBottom = 0xF006;
    private const int ScSizeBottomLeft = 0xF007;
    private const int ScSizeBottomRight = 0xF008;

    private bool _restoreDragPending;
    private Point _restoreDragStartPoint;

    [StructLayout(LayoutKind.Sequential)]
    private struct Win32Point { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Win32Rect { public int Left; public int Top; public int Right; public int Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public Win32Point ptReserved;
        public Win32Point ptMaxSize;
        public Win32Point ptMaxPosition;
        public Win32Point ptMinTrackSize;
        public Win32Point ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfo
    {
        public int cbSize;
        public Win32Rect rcMonitor;
        public Win32Rect rcWork;
        public int dwFlags;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;

        _vm.ToggleMainOverlayRequested += (_, _) => ToggleMainOverlay();
        _vm.ShowPriceCheckOverlayRequested += (_, e) => ShowPriceCheckOverlay(e);
        _vm.ShowWellOfSoulsOverlayRequested += (_, report) => ShowWellOfSoulsOverlay(report);
        _vm.ShowRitualOverlayRequested += (_, args) => ShowRitualOverlay(args);
        _vm.ClearRitualOverlayRequested += (_, _) => CloseRitualOverlay();
        _vm.SnowAnimationStateChanged += (_, active) => UpdateSnowAnimation(active);
        _vm.GoldItemUnboxedRequested += (_, args) => PlayGoldCelebration(args);
        _vm.BigWinCelebrationRequested += (_, args) => PlayBigWinCelebration(args);

        InitializeTrayIcon();

        SourceInitialized += (_, _) =>
        {
            if (PresentationSource.FromVisual(this) is HwndSource source)
                source.AddHook(WndProc);
        };
        Loaded += (_, _) =>
        {
            if (!_isSnowRenderHooked)
                UpdateSnowAnimation(_vm.IsSnowAnimationEnabled);
            _vm.UpdateCaseWindowMetrics(ActualHeight);
        };
        SizeChanged += (_, _) =>
        {
            ReflowSnowFlakesIfNeeded();
            _vm.UpdateCaseWindowMetrics(ActualHeight);
        };
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible)
                StopSnowRenderLoop();
            else if (IsLoaded && _vm.IsSnowAnimationEnabled && !_isSnowRenderHooked)
                UpdateSnowAnimation(true);
        };

        StateChanged += (_, _) =>
        {
            if (WindowState == System.Windows.WindowState.Minimized)
                StopSnowRenderLoop();
            else if (IsVisible && _vm.IsSnowAnimationEnabled && !_isSnowRenderHooked)
                UpdateSnowAnimation(true);
        };

        Closed += (_, _) =>
        {
            StopSnowRenderLoop();
            StopGoldBurstRenderLoop();
            if (_trayIcon is not null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            _priceOverlay?.Close();
            _wellOfSoulsOverlay?.Close();
            _ritualOverlay?.Close();
            _vm.Dispose();
        };
    }

    private void InitializeTrayIcon()
    {
        try
        {
            System.Drawing.Icon? icon = null;
            var res = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            if (res is not null)
                icon = new System.Drawing.Icon(res.Stream);

            var menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add("Open PoE2 Companion", null, (_, _) => Dispatcher.Invoke(RestoreFromTray));
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add("Exit Completely", null, (_, _) => Dispatcher.Invoke(ExitCompletely));

            _trayIcon = new System.Windows.Forms.NotifyIcon
            {
                Icon = icon ?? System.Drawing.SystemIcons.Application,
                Text = "PoE2 Companion",
                Visible = true,
                ContextMenuStrip = menu
            };
            _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(RestoreFromTray);
        }
        catch
        {
            // Non-fatal if tray icon cannot be created
        }
    }

    private void RestoreFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Topmost = _vm.AlwaysOnTopOverlay;
        Activate();
    }

    private void ExitCompletely()
    {
        Close();
    }

    private void ResizeGrip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (WindowState == WindowState.Maximized || e.ButtonState != MouseButtonState.Pressed)
            return;

        if (sender is not FrameworkElement { Tag: string edge })
            return;

        int sc = edge switch
        {
            "Left" => ScSizeLeft,
            "Right" => ScSizeRight,
            "Top" => ScSizeTop,
            "TopLeft" => ScSizeTopLeft,
            "TopRight" => ScSizeTopRight,
            "Bottom" => ScSizeBottom,
            "BottomLeft" => ScSizeBottomLeft,
            "BottomRight" => ScSizeBottomRight,
            _ => 0
        };

        if (sc != 0)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
                SendMessage(hwnd, WmSysCommand, (IntPtr)sc, IntPtr.Zero);
        }
    }

    private void UpdateSnowAnimation(bool active)
    {
        if (SnowCanvas is null)
            return;

        if (!active)
        {
            StopSnowRenderLoop();
            SnowCanvas.Visibility = Visibility.Collapsed;
            return;
        }

        SnowCanvas.Visibility = Visibility.Visible;
        InitializeSnowFlakes();

        if (!_isSnowRenderHooked)
        {
            _snowStopwatch.Restart();
            _lastSnowElapsed = 0;
            CompositionTarget.Rendering += OnSnowRenderFrame;
            _isSnowRenderHooked = true;
        }
    }

    private void StopSnowRenderLoop()
    {
        if (_isSnowRenderHooked)
        {
            CompositionTarget.Rendering -= OnSnowRenderFrame;
            _isSnowRenderHooked = false;
        }
        _snowStopwatch.Stop();
    }

    private void InitializeSnowFlakes()
    {
        SnowCanvas.Children.Clear();
        _snowFlakes.Clear();

        double w = Math.Max(ActualWidth, 1220);
        double h = Math.Max(ActualHeight, 780);
        bool isLightTheme = string.Equals(_vm.SelectedTheme?.Name, "Monochrome Light", StringComparison.OrdinalIgnoreCase);
        string weather = _vm.SelectedWeatherEffect ?? "Snow ❄";

        bool isRain = weather.Contains("Rain", StringComparison.OrdinalIgnoreCase);
        bool isChristmas = weather.Contains("Christmas", StringComparison.OrdinalIgnoreCase);
        bool isSakura = weather.Contains("Sakura", StringComparison.OrdinalIgnoreCase);
        bool isEmbers = weather.Contains("Embers", StringComparison.OrdinalIgnoreCase);

        // Keep ambient weather decorative without building a large per-particle WPF visual tree.
        int count = isRain ? 80 : (isChristmas ? 66 : 54);
        Color[] xmasColors = [Color.FromRgb(239, 68, 68), Color.FromRgb(34, 197, 94), Color.FromRgb(250, 204, 21), Color.FromRgb(255, 255, 255)];
        Color[] sakuraColors = [Color.FromRgb(251, 182, 206), Color.FromRgb(244, 114, 182), Color.FromRgb(254, 205, 211), Color.FromRgb(255, 228, 236)];
        Color[] emberColors = [Color.FromRgb(255, 215, 0), Color.FromRgb(255, 140, 0), Color.FromRgb(255, 80, 20), Color.FromRgb(254, 240, 138)];

        for (int i = 0; i < count; i++)
        {
            double initX = _snowRng.NextDouble() * w;
            double initY = _snowRng.NextDouble() * h;
            var xform = new TranslateTransform(initX, initY);
            Shape visual;
            double size;
            double speedY;
            double driftAmp;
            double driftFreq;

            if (isRain)
            {
                size = 12 + _snowRng.NextDouble() * 10;
                var brush = new SolidColorBrush(Color.FromRgb(125, 211, 252));
                brush.Freeze();
                visual = new Rectangle
                {
                    Width = 1.4,
                    Height = size,
                    Fill = brush,
                    Opacity = 0.25 + _snowRng.NextDouble() * 0.40,
                    IsHitTestVisible = false,
                    RenderTransform = xform
                };
                speedY = 11.5 + _snowRng.NextDouble() * 6.5;
                driftAmp = 0.0;
                driftFreq = 0.0;
            }
            else if (isChristmas)
            {
                bool isOrnamentLight = (i % 3) == 0;
                size = isOrnamentLight ? (3.4 + _snowRng.NextDouble() * 2.8) : (1.8 + _snowRng.NextDouble() * 2.2);
                var c = isOrnamentLight ? xmasColors[i % 3] : Color.FromRgb(240, 248, 255);
                var brush = new SolidColorBrush(c);
                brush.Freeze();
                visual = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = brush,
                    Opacity = isOrnamentLight ? (0.55 + _snowRng.NextDouble() * 0.40) : (0.35 + _snowRng.NextDouble() * 0.55),
                    IsHitTestVisible = false,
                    RenderTransform = xform
                };
                speedY = isOrnamentLight ? (0.35 + _snowRng.NextDouble() * 0.65) : (0.55 + _snowRng.NextDouble() * 1.15);
                driftAmp = 0.22 + _snowRng.NextDouble() * 0.48;
                driftFreq = 0.018 + _snowRng.NextDouble() * 0.025;
            }
            else if (isSakura)
            {
                size = 4.5 + _snowRng.NextDouble() * 4.0;
                var brush = new SolidColorBrush(sakuraColors[i % sakuraColors.Length]);
                brush.Freeze();
                visual = new Ellipse
                {
                    Width = size,
                    Height = size * 0.62,
                    Fill = brush,
                    Opacity = 0.35 + _snowRng.NextDouble() * 0.50,
                    IsHitTestVisible = false,
                    RenderTransform = xform
                };
                speedY = 0.60 + _snowRng.NextDouble() * 0.95;
                driftAmp = 0.55 + _snowRng.NextDouble() * 0.85;
                driftFreq = 0.02 + _snowRng.NextDouble() * 0.03;
            }
            else if (isEmbers)
            {
                size = 2.0 + _snowRng.NextDouble() * 3.0;
                var brush = new SolidColorBrush(emberColors[i % emberColors.Length]);
                brush.Freeze();
                visual = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = brush,
                    Opacity = 0.38 + _snowRng.NextDouble() * 0.55,
                    IsHitTestVisible = false,
                    RenderTransform = xform
                };
                speedY = -(0.65 + _snowRng.NextDouble() * 1.35); // rises upward!
                driftAmp = 0.28 + _snowRng.NextDouble() * 0.55;
                driftFreq = 0.022 + _snowRng.NextDouble() * 0.03;
            }
            else
            {
                size = 1.5 + _snowRng.NextDouble() * 2.1;
                double opacity = isLightTheme
                    ? 0.28 + _snowRng.NextDouble() * 0.45
                    : 0.25 + _snowRng.NextDouble() * 0.68;
                Color c;
                if (isLightTheme)
                {
                    byte slate = (byte)(95 + _snowRng.Next(55));
                    c = Color.FromRgb(slate, (byte)(slate + 12), (byte)(slate + 28));
                }
                else
                {
                    byte tint = (byte)(225 + _snowRng.Next(31));
                    c = Color.FromRgb(tint, (byte)Math.Min(255, tint + 5), 255);
                }
                var brush = new SolidColorBrush(c);
                brush.Freeze();
                visual = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = brush,
                    Opacity = opacity,
                    IsHitTestVisible = false,
                    RenderTransform = xform
                };
                speedY = 0.45 + _snowRng.NextDouble() * 1.15;
                driftAmp = 0.15 + _snowRng.NextDouble() * 0.45;
                driftFreq = 0.015 + _snowRng.NextDouble() * 0.025;
            }

            var flake = new SnowFlake
            {
                Visual = visual,
                Transform = xform,
                X = initX,
                Y = initY,
                Size = size,
                SpeedY = speedY,
                DriftAmp = driftAmp,
                DriftFreq = driftFreq,
                Phase = _snowRng.NextDouble() * Math.PI * 2
            };

            SnowCanvas.Children.Add(visual);
            _snowFlakes.Add(flake);
        }
    }

    private void ReflowSnowFlakesIfNeeded()
    {
        if (!_isSnowRenderHooked || _snowFlakes.Count == 0)
            return;

        double w = Math.Max(ActualWidth, 400);
        double h = Math.Max(ActualHeight, 300);
        foreach (var f in _snowFlakes)
        {
            if (f.X > w) f.X = _snowRng.NextDouble() * w;
            if (f.Y > h) f.Y = _snowRng.NextDouble() * h;
        }
    }

    private void OnSnowRenderFrame(object? sender, EventArgs e)
    {
        if (!IsVisible || SnowCanvas.Visibility != Visibility.Visible || _vm.IsCaseSpinning)
            return;

        double now = _snowStopwatch.Elapsed.TotalSeconds;
        if (now - _lastSnowElapsed < SnowFrameIntervalSeconds)
            return;
        double dt = Math.Clamp(now - _lastSnowElapsed, 0.001, 0.05);
        _lastSnowElapsed = now;
        double frameScale = dt * 30.0; // Preserve particle speed at the capped 30 updates per second.

        double w = Math.Max(ActualWidth, 400);
        double h = Math.Max(ActualHeight, 300);
        _snowTick += frameScale;

        bool isRain = (_vm.SelectedWeatherEffect ?? "").Contains("Rain", StringComparison.OrdinalIgnoreCase);
        foreach (var f in _snowFlakes)
        {
            f.Y += f.SpeedY * frameScale;
            if (isRain)
                f.X -= 1.8 * frameScale;
            else
                f.X += Math.Sin(_snowTick * f.DriftFreq + f.Phase) * f.DriftAmp * frameScale;

            if (f.SpeedY > 0 && f.Y > h + 16)
            {
                f.Y = -f.Size - 4;
                f.X = _snowRng.NextDouble() * w;
            }
            else if (f.SpeedY < 0 && f.Y < -16)
            {
                f.Y = h + f.Size + 4;
                f.X = _snowRng.NextDouble() * w;
            }
            else if (f.X < -10)
            {
                f.X = w + 6;
            }
            else if (f.X > w + 10)
            {
                f.X = -6;
            }

            f.Transform.X = f.X;
            f.Transform.Y = f.Y;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmGetMinMaxInfo)
        {
            var mmi = Marshal.PtrToStructure<MinMaxInfo>(lParam);
            var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
            if (monitor != IntPtr.Zero)
            {
                var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
                if (GetMonitorInfo(monitor, ref info))
                {
                    var work = info.rcWork;
                    var mon = info.rcMonitor;
                    mmi.ptMaxPosition.X = Math.Abs(work.Left - mon.Left);
                    mmi.ptMaxPosition.Y = Math.Abs(work.Top - mon.Top);
                    mmi.ptMaxSize.X = Math.Abs(work.Right - work.Left);
                    mmi.ptMaxSize.Y = Math.Abs(work.Bottom - work.Top);
                    Marshal.StructureToPtr(mmi, lParam, true);
                    handled = true;
                }
            }
        }
        return IntPtr.Zero;
    }

    private void OverlayHeader_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            _restoreDragPending = false;
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }

        if (e.ButtonState == MouseButtonState.Pressed)
        {
            if (WindowState == WindowState.Maximized)
            {
                _restoreDragPending = true;
                _restoreDragStartPoint = e.GetPosition(this);
            }
            else
            {
                _restoreDragPending = false;
                DragMove();
            }
        }
    }

    private void OverlayHeader_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_restoreDragPending || e.LeftButton != MouseButtonState.Pressed)
        {
            _restoreDragPending = false;
            return;
        }

        var current = e.GetPosition(this);
        if (Math.Abs(current.X - _restoreDragStartPoint.X) < 5 && Math.Abs(current.Y - _restoreDragStartPoint.Y) < 5)
            return;

        _restoreDragPending = false;
        if (WindowState == WindowState.Maximized)
        {
            double xRatio = ActualWidth > 0 ? current.X / ActualWidth : 0.5;
            var screenPos = PointToScreen(current);
            var dpi = VisualTreeHelper.GetDpi(this);
            double dipX = screenPos.X / dpi.DpiScaleX;
            double dipY = screenPos.Y / dpi.DpiScaleY;

            WindowState = WindowState.Normal;
            Left = dipX - (RestoreBounds.Width > 0 ? RestoreBounds.Width : Width) * xRatio;
            Top = dipY - Math.Min(current.Y, 22);
        }

        try { DragMove(); } catch { }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Press Esc (when not editing text) to hide overlay straight back to PoE 2
        if (e.Key == Key.Escape && Keyboard.FocusedElement is not TextBox && Keyboard.FocusedElement is not PasswordBox)
        {
            e.Handled = true;
            HideOverlayToGame();
        }
    }

    private void HideToGame_Click(object sender, RoutedEventArgs e) => HideOverlayToGame();

    private void MinimizeApp_Click(object sender, RoutedEventArgs e)
    {
        _vm.StopAutoSpin();
        WindowState = WindowState.Minimized;
    }

    private void ToggleMaximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void DevModePasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox pb)
            _vm.DevModePasswordInput = pb.Password;
    }

    private void ToggleDevModeButton_Click(object sender, RoutedEventArgs e)
    {
        _vm.ToggleDevModeCommand.Execute(null);
        if (_vm.IsDevInfiniteMoneyActive)
            DevModePasswordBox.Clear();
    }

    private void CaseReelViewport_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width > 100)
            _vm.CaseReelViewportHalfWidth = e.NewSize.Width / 2.0;
    }

    private enum ParticleMotionMode { RadialBurst, VolcanicPlume, VortexImplosion, GlitchSquares, DivineAscent, GalaxySpiral }
    private double _shakeMagnitude;
    private ParticleMotionMode _particleMotionMode = ParticleMotionMode.RadialBurst;
    private double _burstCenterX = 500;
    private double _burstCenterY = 325;
    private readonly List<(double TriggerSeconds, double ShakeBoost)> _aftershocks = [];

    private async void PlayGoldCelebration(CaseRevealEventArgs args)
    {
        if (GoldCelebrationOverlay is null)
        {
            _vm.NotifyRevealPopupClosed();
            return;
        }

        var item = args.Item;
        var primaryVar = item.PrimaryVariant;
        int varTier = CaseItemVariantPresentation.Tier(primaryVar);
        bool isPostMetaBreak = varTier > CaseItemVariantPresentation.Tier(CaseItemVariant.MetaBreak);

        _goldCelebrationShownUtc = DateTime.UtcNow;
        GoldCelebrateTitle.Text = item.DisplayTitle;
        GoldCelebrateMeta.Text = $"{item.RarityLabel}  ·  {item.WearName} (Float {item.FloatValue:0.0000})  ·  {item.CaseName}";
        GoldCelebrateValue.Text = item.ValueDisplay;

        if (GoldCelebrateSpinTotalBadge is not null && GoldCelebrateSpinTotalText is not null)
        {
            if (args.SpinCount > 1)
            {
                GoldCelebrateSpinTotalText.Text = $"💰  Total Spin Value ({args.SpinCount}× Cases):  ${args.TotalSpinValueUsd:N2}";
                GoldCelebrateSpinTotalBadge.Visibility = Visibility.Visible;
            }
            else
            {
                GoldCelebrateSpinTotalBadge.Visibility = Visibility.Collapsed;
            }
        }

        Color accentColor;
        Color innerRingColor = Colors.White;
        Color[] sparkPalette;
        int sparkCount = 110;
        _particleMotionMode = ParticleMotionMode.RadialBurst;
        _aftershocks.Clear();
        bool useShardLayer = item.IsMetaBreak || varTier >= CaseItemVariantPresentation.Tier(CaseItemVariant.Fractured);
        bool useHeavyImpactFrames = item.Item.Rarity == CaseItemRarity.ExceedinglyRare || item.IsMetaBreak || item.IsHolographic || item.IsBlackIce || item.IsMultiVariant || isPostMetaBreak;

        int cutsceneMs = item.IsMetaBreak ? 2800 : (useHeavyImpactFrames ? 1650 : 800);
        double targetSpin = item.IsMetaBreak ? 2160.0 : (useHeavyImpactFrames ? 810.0 : 360.0);
        double peakScale = item.IsMetaBreak ? 3.8 : (useHeavyImpactFrames ? 2.45 : 1.7);
        int pulses = item.IsMetaBreak ? 6 : (useHeavyImpactFrames ? 3 : 2);
        double haloSeconds = item.IsMetaBreak ? 1.7 : 7.5;

        if (MetaBreakShardLayer is not null)
            MetaBreakShardLayer.Visibility = useShardLayer ? Visibility.Visible : Visibility.Collapsed;
        if (useShardLayer && MetaBreakShardLayer is not null)
        {
            double shardAmp = varTier >= 17 ? 14 : 7;
            int shardMs = varTier >= 17 ? 260 : 420;
            MetaBreakShardRotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-shardAmp, shardAmp, TimeSpan.FromMilliseconds(shardMs)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
            MetaBreakShardLayer.BeginAnimation(OpacityProperty, new DoubleAnimation(0.62, 1.0, TimeSpan.FromMilliseconds(Math.Max(220, shardMs - 40))) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
        }

        if (item.IsGalaxy)
        {
            GoldCelebrateBannerText.Text = $"🌌✨  G A L A X Y   S U P E R N O V A  (1,500×)  ·  {item.VariantBadge}  ✨🌌";
            accentColor = Color.FromRgb(185, 131, 255);
            innerRingColor = Color.FromRgb(56, 232, 255);
            sparkPalette = [Color.FromRgb(185, 131, 255), Color.FromRgb(56, 232, 255), Color.FromRgb(255, 255, 255), Color.FromRgb(255, 122, 245), Color.FromRgb(250, 204, 21), Color.FromRgb(129, 140, 248)];
            sparkCount = 820;
            _shakeMagnitude = 72.0;
            _particleMotionMode = ParticleMotionMode.GalaxySpiral;
            cutsceneMs = 3600; targetSpin = 3600.0; peakScale = 4.6; pulses = 10; haloSeconds = 1.1;
            _aftershocks.Add((0.48, 52.0)); _aftershocks.Add((1.05, 42.0)); _aftershocks.Add((1.65, 34.0));
        }
        else if (item.IsImagineDying)
        {
            GoldCelebrateBannerText.Text = $"💀⚡  I M A G I N E D Y I N G  (1,000×)  ·  {item.VariantBadge}  ⚡💀";
            accentColor = Color.FromRgb(255, 0, 85);
            innerRingColor = Color.FromRgb(0, 245, 255);
            sparkPalette = [Color.FromRgb(255, 0, 85), Color.FromRgb(255, 255, 255), Color.FromRgb(0, 245, 255), Color.FromRgb(255, 215, 0), Color.FromRgb(168, 85, 247)];
            sparkCount = 760;
            _shakeMagnitude = 68.0;
            _particleMotionMode = ParticleMotionMode.GlitchSquares;
            cutsceneMs = 3450; targetSpin = 3240.0; peakScale = 4.4; pulses = 9; haloSeconds = 1.2;
            _aftershocks.Add((0.40, 50.0)); _aftershocks.Add((0.88, 40.0)); _aftershocks.Add((1.42, 30.0));
        }
        else if (item.IsOneAboveAll)
        {
            GoldCelebrateBannerText.Text = $"👑☀️  O N E   A B O V E   A L L  (500×)  ·  {item.VariantBadge}  ☀️👑";
            accentColor = Color.FromRgb(255, 251, 235);
            innerRingColor = Color.FromRgb(255, 215, 0);
            sparkPalette = [Color.FromRgb(255, 251, 235), Color.FromRgb(255, 215, 0), Color.FromRgb(255, 255, 255), Color.FromRgb(56, 232, 255)];
            sparkCount = 700;
            _shakeMagnitude = 62.0;
            _particleMotionMode = ParticleMotionMode.DivineAscent;
            cutsceneMs = 3300; targetSpin = 2880.0; peakScale = 4.3; pulses = 8; haloSeconds = 1.3;
            _aftershocks.Add((0.50, 44.0)); _aftershocks.Add((1.10, 34.0));
        }
        else if (item.IsPrimordial)
        {
            GoldCelebrateBannerText.Text = $"🔥🌋  P R I M O R D I A L   F I R S T   F L A M E  (250×)  ·  {item.VariantBadge}  🌋🔥";
            accentColor = Color.FromRgb(255, 87, 34);
            innerRingColor = Color.FromRgb(255, 215, 0);
            sparkPalette = [Color.FromRgb(255, 87, 34), Color.FromRgb(255, 193, 7), Color.FromRgb(255, 255, 255), Color.FromRgb(239, 68, 68), Color.FromRgb(251, 146, 60)];
            sparkCount = 650;
            _shakeMagnitude = 58.0;
            _particleMotionMode = ParticleMotionMode.VolcanicPlume;
            cutsceneMs = 3150; targetSpin = 2700.0; peakScale = 4.2; pulses = 8; haloSeconds = 1.4;
            _aftershocks.Add((0.44, 42.0)); _aftershocks.Add((0.98, 32.0));
        }
        else if (item.IsMythic)
        {
            GoldCelebrateBannerText.Text = $"🌟✨  M Y T H I C   A N O M A L Y  (150×)  ·  {item.VariantBadge}  ✨🌟";
            accentColor = Color.FromRgb(255, 122, 245);
            innerRingColor = Color.FromRgb(168, 85, 247);
            sparkPalette = [Color.FromRgb(255, 122, 245), Color.FromRgb(168, 85, 247), Color.FromRgb(255, 255, 255), Color.FromRgb(56, 232, 255)];
            sparkCount = 600;
            _shakeMagnitude = 54.0;
            _particleMotionMode = ParticleMotionMode.GalaxySpiral;
            cutsceneMs = 3050; targetSpin = 2520.0; peakScale = 4.1; pulses = 7; haloSeconds = 1.5;
            _aftershocks.Add((0.42, 38.0)); _aftershocks.Add((0.92, 28.0));
        }
        else if (item.IsOmnipotent)
        {
            GoldCelebrateBannerText.Text = $"👑  O M N I P O T E N T  (100×)  ·  {item.VariantBadge}  👑";
            accentColor = Color.FromRgb(255, 241, 168);
            innerRingColor = Color.FromRgb(168, 139, 250);
            sparkPalette = [Color.FromRgb(255, 241, 168), Color.FromRgb(255, 255, 255), Color.FromRgb(168, 139, 250), Color.FromRgb(0, 245, 212)];
            sparkCount = 560;
            _shakeMagnitude = 50.0;
            _particleMotionMode = ParticleMotionMode.DivineAscent;
            cutsceneMs = 2950; targetSpin = 2400.0; peakScale = 4.0; pulses = 7; haloSeconds = 1.6;
            _aftershocks.Add((0.46, 36.0)); _aftershocks.Add((0.96, 26.0));
        }
        else if (item.IsGlitch)
        {
            GoldCelebrateBannerText.Text = $"👾⚡  G L I T C H   O V E R L O A D  (70×)  ·  {item.VariantBadge}  ⚡👾";
            accentColor = Color.FromRgb(0, 245, 212);
            innerRingColor = Color.FromRgb(255, 0, 128);
            sparkPalette = [Color.FromRgb(0, 245, 212), Color.FromRgb(255, 0, 128), Color.FromRgb(163, 230, 53), Color.FromRgb(255, 255, 255), Color.FromRgb(0, 0, 0)];
            sparkCount = 480;
            _shakeMagnitude = 46.0;
            _particleMotionMode = ParticleMotionMode.GlitchSquares;
            cutsceneMs = 2850; targetSpin = 2340.0; peakScale = 3.9; pulses = 7; haloSeconds = 1.5;
            _aftershocks.Add((0.36, 34.0)); _aftershocks.Add((0.76, 26.0));
        }
        else if (item.IsDark)
        {
            GoldCelebrateBannerText.Text = $"🌑🩸  D A R K   E C L I P S E  (55×)  ·  {item.VariantBadge}  🩸🌑";
            accentColor = Color.FromRgb(220, 38, 38);
            innerRingColor = Color.FromRgb(20, 20, 28);
            sparkPalette = [Color.FromRgb(220, 38, 38), Color.FromRgb(153, 27, 27), Color.FromRgb(255, 255, 255), Color.FromRgb(30, 30, 40)];
            sparkCount = 440;
            _shakeMagnitude = 44.0;
            _particleMotionMode = ParticleMotionMode.VortexImplosion;
            cutsceneMs = 2700; targetSpin = 2160.0; peakScale = 3.8; pulses = 6; haloSeconds = 1.8;
            _aftershocks.Add((0.40, 32.0));
        }
        else if (item.IsVoid)
        {
            GoldCelebrateBannerText.Text = $"🕳️🌌  V O I D   S I N G U L A R I T Y  (45×)  ·  {item.VariantBadge}  🌌🕳️";
            accentColor = Color.FromRgb(168, 85, 247);
            innerRingColor = Color.FromRgb(232, 121, 249);
            sparkPalette = [Color.FromRgb(168, 85, 247), Color.FromRgb(88, 28, 135), Color.FromRgb(232, 121, 249), Color.FromRgb(255, 255, 255)];
            sparkCount = 440;
            _shakeMagnitude = 42.0;
            _particleMotionMode = ParticleMotionMode.VortexImplosion;
            cutsceneMs = 2750; targetSpin = 2160.0; peakScale = 3.9; pulses = 6; haloSeconds = 1.7;
            _aftershocks.Add((0.52, 34.0));
        }
        else if (item.IsEnlightened)
        {
            GoldCelebrateBannerText.Text = $"☀️✨  E N L I G H T E N E D   A S C E N T  (36×)  ·  {item.VariantBadge}  ✨☀️";
            accentColor = Color.FromRgb(253, 224, 71);
            innerRingColor = Color.FromRgb(255, 255, 255);
            sparkPalette = [Color.FromRgb(253, 224, 71), Color.FromRgb(254, 249, 195), Color.FromRgb(255, 255, 255), Color.FromRgb(245, 158, 11)];
            sparkCount = 420;
            _shakeMagnitude = 38.0;
            _particleMotionMode = ParticleMotionMode.DivineAscent;
            cutsceneMs = 2600; targetSpin = 1980.0; peakScale = 3.6; pulses = 6; haloSeconds = 2.0;
            _aftershocks.Add((0.45, 26.0));
        }
        else if (item.IsDesecrated)
        {
            GoldCelebrateBannerText.Text = $"☠️💚  D E S E C R A T E D   C U R S E  (30×)  ·  {item.VariantBadge}  💚☠️";
            accentColor = Color.FromRgb(74, 222, 128);
            innerRingColor = Color.FromRgb(16, 185, 129);
            sparkPalette = [Color.FromRgb(74, 222, 128), Color.FromRgb(22, 163, 74), Color.FromRgb(163, 230, 53), Color.FromRgb(20, 30, 24)];
            sparkCount = 400;
            _shakeMagnitude = 36.0;
            _particleMotionMode = ParticleMotionMode.VolcanicPlume;
            cutsceneMs = 2500; targetSpin = 1800.0; peakScale = 3.5; pulses = 5; haloSeconds = 2.1;
            _aftershocks.Add((0.60, 26.0));
        }
        else if (item.IsFractured)
        {
            GoldCelebrateBannerText.Text = $"💎💥  F R A C T U R E D   R E A L I T Y  (26×)  ·  {item.VariantBadge}  💥💎";
            accentColor = Color.FromRgb(245, 158, 11);
            innerRingColor = Color.FromRgb(192, 132, 252);
            sparkPalette = [Color.FromRgb(245, 158, 11), Color.FromRgb(251, 191, 36), Color.FromRgb(192, 132, 252), Color.FromRgb(255, 255, 255)];
            sparkCount = 390;
            _shakeMagnitude = 34.0;
            _particleMotionMode = ParticleMotionMode.RadialBurst;
            cutsceneMs = 2450; targetSpin = 1800.0; peakScale = 3.5; pulses = 5; haloSeconds = 2.0;
            _aftershocks.Add((0.38, 24.0));
        }
        else if (item.IsFrostburn)
        {
            GoldCelebrateBannerText.Text = $"❄️🔥  F R O S T B U R N   C A T A C L Y S M  (22×)  ·  {item.VariantBadge}  🔥❄️";
            accentColor = Color.FromRgb(56, 232, 255);
            innerRingColor = Color.FromRgb(255, 107, 43);
            sparkPalette = [Color.FromRgb(56, 232, 255), Color.FromRgb(186, 245, 255), Color.FromRgb(255, 107, 43), Color.FromRgb(255, 215, 0), Color.FromRgb(255, 255, 255)];
            sparkCount = 380;
            _shakeMagnitude = 32.0;
            _particleMotionMode = ParticleMotionMode.VolcanicPlume;
            cutsceneMs = 2350; targetSpin = 1620.0; peakScale = 3.4; pulses = 5; haloSeconds = 2.2;
            _aftershocks.Add((0.42, 22.0));
        }
        else if (item.IsMagma)
        {
            GoldCelebrateBannerText.Text = $"🌋🔥  M A G M A   E R U P T I O N  (20×)  ·  {item.VariantBadge}  🔥🌋";
            accentColor = Color.FromRgb(255, 94, 26);
            innerRingColor = Color.FromRgb(255, 193, 7);
            sparkPalette = [Color.FromRgb(255, 94, 26), Color.FromRgb(239, 68, 68), Color.FromRgb(250, 204, 21), Color.FromRgb(255, 255, 255)];
            sparkCount = 370;
            _shakeMagnitude = 30.0;
            _particleMotionMode = ParticleMotionMode.VolcanicPlume;
            cutsceneMs = 2300; targetSpin = 1620.0; peakScale = 3.3; pulses = 5; haloSeconds = 2.3;
            _aftershocks.Add((0.55, 22.0));
        }
        else if (item.IsMultiVariant && !item.IsMetaBreak)
        {
            GoldCelebrateBannerText.Text = $"⚡  MULTI-VARIANT UNBOXED:  {item.VariantBadge}  ⚡";
            accentColor = (Color)ColorConverter.ConvertFromString(item.VariantAccentHex)!;
            sparkPalette = [accentColor, Color.FromRgb(255, 215, 0), Color.FromRgb(255, 255, 255), Color.FromRgb(168, 85, 247)];
            sparkCount = 165;
            _shakeMagnitude = 18.0;
        }
        else if (item.IsMetaBreak)
        {
            GoldCelebrateBannerText.Text = "⚡🔥  M E T A B R E A K  —  R E A L I T Y   S H A T T E R E D  (18×)  🔥⚡";
            accentColor = Color.FromRgb(255, 30, 86);
            innerRingColor = Color.FromRgb(0, 245, 255);
            sparkPalette = [Color.FromRgb(255, 20, 94), Color.FromRgb(0, 245, 255), Color.FromRgb(255, 255, 255), Color.FromRgb(176, 38, 255), Color.FromRgb(255, 215, 0), Color.FromRgb(68, 255, 210)];
            sparkCount = 360;
            _shakeMagnitude = 36.0;
        }
        else if (item.IsHolographic)
        {
            GoldCelebrateBannerText.Text = "🌈  HOLOGRAPHIC VARIANT UNBOXED  (6.0×)  🌈";
            accentColor = Color.FromRgb(244, 114, 182);
            sparkPalette = [Color.FromRgb(244, 114, 182), Color.FromRgb(168, 85, 247), Color.FromRgb(34, 211, 238), Color.FromRgb(250, 204, 21), Color.FromRgb(74, 222, 128)];
            sparkCount = 145;
            _shakeMagnitude = 12.0;
        }
        else if (item.IsBlackIce)
        {
            GoldCelebrateBannerText.Text = "🧊  BLACK ICE VARIANT UNBOXED  (5.0×)  🧊";
            accentColor = Color.FromRgb(56, 232, 255);
            sparkPalette = [Color.FromRgb(56, 232, 255), Color.FromRgb(186, 245, 255), Color.FromRgb(14, 165, 233), Color.FromRgb(255, 255, 255), Color.FromRgb(7, 89, 133)];
            sparkCount = 155;
            _shakeMagnitude = 13.0;
        }
        else if (item.IsPearlescent)
        {
            GoldCelebrateBannerText.Text = "🦪  PEARLESCENT VARIANT UNBOXED  (4.2×)  🦪";
            accentColor = Color.FromRgb(196, 181, 253);
            sparkPalette = [Color.FromRgb(196, 181, 253), Color.FromRgb(167, 243, 208), Color.FromRgb(254, 205, 211), Color.FromRgb(255, 255, 255)];
            sparkCount = 120;
            _shakeMagnitude = 7.0;
        }
        else if (item.IsFoil)
        {
            GoldCelebrateBannerText.Text = "🥈  LIQUID FOIL VARIANT UNBOXED  (3.2×)  🥈";
            accentColor = Color.FromRgb(226, 232, 240);
            sparkPalette = [Color.FromRgb(248, 250, 252), Color.FromRgb(203, 213, 225), Color.FromRgb(148, 163, 184), Color.FromRgb(255, 255, 255)];
            sparkCount = 115;
            _shakeMagnitude = 7.0;
        }
        else if (item.IsShiny)
        {
            GoldCelebrateBannerText.Text = "✨  SHINY VARIANT UNBOXED  (2.4×)  ✨";
            accentColor = Color.FromRgb(56, 189, 248);
            sparkPalette = [Color.FromRgb(56, 189, 248), Color.FromRgb(186, 230, 253), Color.FromRgb(255, 255, 255), Color.FromRgb(125, 211, 252)];
            sparkCount = 115;
            _shakeMagnitude = 6.0;
        }
        else if (item.IsGlitter)
        {
            GoldCelebrateBannerText.Text = "✦  GLITTER VARIANT UNBOXED  (1.8×)  ✦";
            accentColor = Color.FromRgb(253, 164, 175);
            sparkPalette = [Color.FromRgb(253, 164, 175), Color.FromRgb(251, 207, 232), Color.FromRgb(255, 236, 179), Color.FromRgb(255, 255, 255)];
            sparkCount = 105;
            _shakeMagnitude = 5.0;
        }
        else if (item.HasSpecialVariant)
        {
            var name = CaseItemVariantPresentation.Badge(item.Variant);
            var multiplier = CaseSimulatorService.GetVariantMultiplier(item.Variant);
            GoldCelebrateBannerText.Text = $"{name} VARIANT UNBOXED  ({multiplier:0.##}×)";
            accentColor = (Color)ColorConverter.ConvertFromString(item.VariantAccentHex)!;
            sparkPalette = [accentColor, Color.FromRgb(255, 255, 255), Color.FromRgb(56, 232, 255), Color.FromRgb(244, 114, 182)];
            sparkCount = 150;
            _shakeMagnitude = 11.0;
        }
        else if (item.Item.Rarity == CaseItemRarity.ExceedinglyRare)
        {
            GoldCelebrateBannerText.Text = "★  EXCEEDINGLY RARE GOLD DROP  ★";
            accentColor = Color.FromRgb(255, 215, 0);
            sparkPalette = [Color.FromRgb(255, 215, 0), Color.FromRgb(255, 236, 130), Color.FromRgb(255, 180, 40), Color.FromRgb(255, 250, 210)];
            sparkCount = 250;
            _shakeMagnitude = 17.0;
        }
        else
        {
            GoldCelebrateBannerText.Text = args.SpinCount > 1
                ? $"🏆  MOST VALUABLE PULL  ({args.SpinCount}× SPIN)  🏆"
                : "🏆  HIGH-VALUE PULL  🏆";
            try
            {
                accentColor = (Color)ColorConverter.ConvertFromString(item.RarityColorHex);
            }
            catch
            {
                accentColor = Color.FromRgb(235, 75, 75);
            }
            sparkPalette = [accentColor, Color.FromRgb(255, 255, 255), Color.FromRgb(255, 215, 0)];
            sparkCount = 115;
            _shakeMagnitude = 7.0;
        }

        var accentBrush = new SolidColorBrush(accentColor);
        accentBrush.Freeze();
        GoldShowcaseCard.BorderBrush = accentBrush;
        GoldCelebrateBannerText.Foreground = accentBrush;
        GoldCelebrateValue.Foreground = accentBrush;
        GoldCollectButton.Background = accentBrush;
        GoldShockwaveRing.Stroke = accentBrush;

        if (!string.IsNullOrWhiteSpace(item.ImageUrl))
        {
            Services.CaseImageCache.SetAsyncSource(GoldCelebrateImage, item.ImageUrl);
            GoldCelebrateImage.Visibility = Visibility.Visible;
        }
        else
        {
            GoldCelebrateImage.Visibility = Visibility.Collapsed;
        }

        // MetaBreak and above use the new mega-pull cinematic INSTEAD of the old star cutscene + impact frames.
        // (Tiers below MetaBreak keep the old animations. Performance Mode skips the long cinematic and pops the item straight up.)
        bool megaTier = item.IsMetaBreak || varTier >= CaseItemVariantPresentation.Tier(CaseItemVariant.MetaBreak);
        if (megaTier && !_vm.PerformanceMode)
        {
            var scriptVariant = varTier >= CaseItemVariantPresentation.Tier(CaseItemVariant.MetaBreak) ? primaryVar : CaseItemVariant.MetaBreak;
            await PlayMegaPullIntroAsync(
                accentColor,
                MegaTitleFor(scriptVariant, item.RarityLabel),
                MegaScriptFor(scriptVariant),
                ultra: item.IsMetaBreak || varTier >= 17);
        }

        // Phase 0: Sol's RNG-Inspired Void & Accelerating 8-Point Celestial Star Cutscene!
        if (!megaTier && SolCutsceneOverlay is not null && SolCenterStar is not null && SolOuterRing is not null && SolInnerRing is not null)
        {
            SolCutsceneOverlay.Visibility = Visibility.Visible;
            SolCenterStar.Fill = accentBrush;
            SolCenterStarGlow.Stroke = accentBrush;
            SolOuterRing.Stroke = accentBrush;
            var innerBrush = new SolidColorBrush(innerRingColor); innerBrush.Freeze();
            SolInnerRing.Stroke = innerBrush;
            SolPulseRing.Stroke = accentBrush;
            SolOrbitRing.Stroke = new SolidColorBrush(Color.FromArgb(190, accentColor.R, accentColor.G, accentColor.B));
            SolGlowHot.Color = Color.FromArgb(190, accentColor.R, accentColor.G, accentColor.B);
            SolGlowMid.Color = Color.FromArgb(75, accentColor.R, accentColor.G, accentColor.B);
            SolCoreGlow.Opacity = 0.72;
            SolOrbitRing.Opacity = 0.78;

            var accelEase = new PowerEase { Power = isPostMetaBreak ? 3.6 : 3.2, EasingMode = EasingMode.EaseIn };

            var starSpin = new DoubleAnimation(0, targetSpin, TimeSpan.FromMilliseconds(cutsceneMs)) { EasingFunction = accelEase };
            var starGrow = new DoubleAnimation(0.22, peakScale, TimeSpan.FromMilliseconds(cutsceneMs)) { EasingFunction = accelEase };
            var outerSpin = new DoubleAnimation(0, -targetSpin * 0.65, TimeSpan.FromMilliseconds(cutsceneMs)) { EasingFunction = accelEase };
            var innerSpin = new DoubleAnimation(0, targetSpin * 0.85, TimeSpan.FromMilliseconds(cutsceneMs)) { EasingFunction = accelEase };

            SolStarRotate.BeginAnimation(RotateTransform.AngleProperty, starSpin);
            SolStarScale.BeginAnimation(ScaleTransform.ScaleXProperty, starGrow);
            SolStarScale.BeginAnimation(ScaleTransform.ScaleYProperty, starGrow);
            SolOuterRingRotate.BeginAnimation(RotateTransform.AngleProperty, outerSpin);
            SolInnerRingRotate.BeginAnimation(RotateTransform.AngleProperty, innerSpin);
            SolOrbitRotate.BeginAnimation(RotateTransform.AngleProperty,
                new DoubleAnimation(-24, isPostMetaBreak ? 720 : 336, TimeSpan.FromMilliseconds(cutsceneMs)) { EasingFunction = accelEase });
            SolCoreGlowScale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(0.22, isPostMetaBreak ? 2.1 : (item.IsMetaBreak ? 1.7 : 1.4), TimeSpan.FromMilliseconds(cutsceneMs)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            SolCoreGlowScale.BeginAnimation(ScaleTransform.ScaleYProperty,
                new DoubleAnimation(0.22, isPostMetaBreak ? 2.1 : (item.IsMetaBreak ? 1.7 : 1.4), TimeSpan.FromMilliseconds(cutsceneMs)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            SolCoreGlow.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0.05, 0.94, TimeSpan.FromMilliseconds(cutsceneMs)) { AutoReverse = true, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });

            // Rhythmic Sol's RNG expanding pulse rings during the buildup
            int stepMs = Math.Max(180, cutsceneMs / pulses);
            for (int p = 0; p < pulses; p++)
            {
                var pScale = new DoubleAnimation(0.15, isPostMetaBreak ? 7.4 : (item.IsMetaBreak ? 6.2 : 4.2), TimeSpan.FromMilliseconds(Math.Max(260, stepMs))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                var pFade = new DoubleAnimation(0.95, 0.0, TimeSpan.FromMilliseconds(Math.Max(260, stepMs)));
                SolPulseScale.BeginAnimation(ScaleTransform.ScaleXProperty, pScale);
                SolPulseScale.BeginAnimation(ScaleTransform.ScaleYProperty, pScale);
                SolPulseRing.BeginAnimation(OpacityProperty, pFade);
                await Task.Delay(stepMs);
            }

            SolCoreGlow.BeginAnimation(OpacityProperty, null);
            SolCoreGlow.Opacity = 0;
            SolCutsceneOverlay.Visibility = Visibility.Collapsed;
        }

        // Phase 1: Ultra-Hard Anime Impact Frames — Unique Choreography Per Post-MetaBreak Variant!
        if (!megaTier && ImpactFlashOverlay is not null)
        {
            ImpactFlashOverlay.Visibility = Visibility.Visible;
            (Color Bg, double Op, int Ms)[] frames = primaryVar switch
            {
                CaseItemVariant.Galaxy => [
                    (Colors.White, 1.0, 55), (Color.FromRgb(6, 4, 16), 0.99, 65),
                    (Color.FromRgb(185, 131, 255), 0.95, 48), (Color.FromRgb(56, 232, 255), 0.94, 44),
                    (Colors.Black, 0.99, 55), (Color.FromRgb(255, 122, 245), 0.95, 48),
                    (Color.FromRgb(250, 204, 21), 0.92, 42), (Colors.White, 1.0, 65)],
                CaseItemVariant.ImagineDying => [
                    (Color.FromRgb(255, 0, 85), 0.98, 42), (Colors.Black, 0.99, 46),
                    (Color.FromRgb(0, 245, 255), 0.96, 36), (Colors.Black, 0.99, 42),
                    (Colors.White, 1.0, 48), (Color.FromRgb(255, 0, 85), 0.98, 52),
                    (Colors.Black, 0.99, 50), (Colors.White, 1.0, 58)],
                CaseItemVariant.OneAboveAll => [
                    (Colors.White, 1.0, 75), (Color.FromRgb(5, 5, 8), 0.99, 70),
                    (Color.FromRgb(255, 215, 0), 0.96, 55), (Colors.White, 1.0, 60),
                    (Color.FromRgb(56, 232, 255), 0.92, 45), (Colors.White, 1.0, 70)],
                CaseItemVariant.Primordial => [
                    (Color.FromRgb(255, 87, 34), 0.96, 50), (Colors.Black, 0.99, 58),
                    (Color.FromRgb(255, 193, 7), 0.96, 48), (Color.FromRgb(239, 68, 68), 0.95, 52),
                    (Colors.White, 1.0, 64)],
                CaseItemVariant.Mythic => [
                    (Color.FromRgb(255, 122, 245), 0.95, 48), (Colors.Black, 0.98, 55),
                    (Color.FromRgb(168, 85, 247), 0.95, 46), (Color.FromRgb(56, 232, 255), 0.94, 44),
                    (Colors.White, 1.0, 58)],
                CaseItemVariant.Omnipotent => [
                    (Colors.White, 0.99, 62), (Colors.Black, 0.99, 64),
                    (Color.FromRgb(255, 241, 168), 0.95, 52), (Color.FromRgb(168, 139, 250), 0.94, 48),
                    (Colors.White, 0.99, 56)],
                CaseItemVariant.Glitch => [
                    (Color.FromRgb(0, 245, 212), 0.96, 32), (Colors.Black, 0.99, 34),
                    (Color.FromRgb(255, 0, 128), 0.96, 32), (Color.FromRgb(163, 230, 53), 0.94, 30),
                    (Colors.Black, 0.99, 36), (Colors.White, 0.99, 48)],
                CaseItemVariant.Dark => [
                    (Colors.Black, 1.0, 95), (Color.FromRgb(220, 38, 38), 0.96, 48),
                    (Colors.Black, 1.0, 75), (Colors.White, 0.96, 42), (Color.FromRgb(153, 27, 27), 0.94, 55)],
                CaseItemVariant.Void => [
                    (Colors.Black, 1.0, 110), (Color.FromRgb(88, 28, 135), 0.96, 55),
                    (Colors.Black, 0.99, 55), (Color.FromRgb(232, 121, 249), 0.94, 48), (Colors.White, 0.98, 52)],
                CaseItemVariant.Enlightened => [
                    (Colors.White, 1.0, 70), (Color.FromRgb(253, 224, 71), 0.95, 55),
                    (Colors.White, 1.0, 62), (Color.FromRgb(245, 158, 11), 0.90, 48)],
                CaseItemVariant.Desecrated => [
                    (Colors.Black, 0.99, 85), (Color.FromRgb(74, 222, 128), 0.94, 52),
                    (Colors.Black, 0.99, 65), (Color.FromRgb(163, 230, 53), 0.92, 48)],
                CaseItemVariant.Fractured => [
                    (Colors.White, 0.99, 48), (Color.FromRgb(245, 158, 11), 0.94, 42),
                    (Colors.Black, 0.98, 50), (Color.FromRgb(192, 132, 252), 0.94, 46), (Colors.White, 0.98, 48)],
                CaseItemVariant.Frostburn => [
                    (Color.FromRgb(56, 232, 255), 0.96, 50), (Colors.Black, 0.98, 52),
                    (Color.FromRgb(255, 107, 43), 0.96, 52), (Colors.White, 0.98, 48)],
                CaseItemVariant.Magma => [
                    (Color.FromRgb(255, 94, 26), 0.96, 55), (Colors.Black, 0.99, 60),
                    (Color.FromRgb(250, 204, 21), 0.94, 48), (Colors.White, 0.96, 46)],
                CaseItemVariant.MetaBreak => [
                    (Colors.White, 0.98, 65), (Color.FromRgb(4, 4, 8), 0.98, 75),
                    (Color.FromRgb(0, 245, 255), 0.94, 38), (Colors.Black, 0.98, 44),
                    (Color.FromRgb(255, 30, 86), 0.94, 70), (Colors.White, 0.98, 48)],
                _ when useHeavyImpactFrames => [
                    (Colors.White, 0.98, 65), (Color.FromRgb(4, 4, 8), 0.98, 75),
                    (accentColor, 0.90, 42), (Colors.White, 0.95, 34), (Color.FromRgb(6, 6, 10), 0.92, 36)],
                _ => [
                    (Colors.White, 0.95, 40), (Color.FromRgb(4, 4, 8), 0.95, 44), (accentColor, 0.80, 36)]
            };

            for (int f = 0; f < frames.Length; f++)
            {
                var fb = new SolidColorBrush(frames[f].Bg); fb.Freeze();
                ImpactFlashOverlay.Background = fb;
                ImpactFlashOverlay.Opacity = frames[f].Op;
                if (ImpactSpeedLines is not null) ImpactSpeedLines.Opacity = f % 2 == 0 ? 0.95 : 0.65;
                await Task.Delay(frames[f].Ms);
            }

            ImpactFlashOverlay.Visibility = Visibility.Collapsed;
        }

        GoldCelebrationOverlay.Visibility = Visibility.Visible;

        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120));
        GoldCelebrationOverlay.BeginAnimation(OpacityProperty, fadeIn);

        // Explosive heavy slam-in scale animation on the showcase card
        var popEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = isPostMetaBreak ? 1.15 : (item.IsMetaBreak ? 0.95 : 0.72) };
        var scaleAnim = new DoubleAnimation(0.06, 1.0, TimeSpan.FromMilliseconds(isPostMetaBreak ? 700 : (item.IsMetaBreak ? 640 : 470))) { EasingFunction = popEase };
        GoldCardScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
        GoldCardScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);

        // Dual staggered expanding shockwave rings
        var ringEase = new CubicEase { EasingMode = EasingMode.EaseOut };
        double maxRing = isPostMetaBreak ? 6.4 : (item.IsMetaBreak ? 5.2 : 3.6);
        int ringMs = isPostMetaBreak ? 1050 : (item.IsMetaBreak ? 920 : 680);
        var ringScale = new DoubleAnimation(0.12, maxRing, TimeSpan.FromMilliseconds(ringMs)) { EasingFunction = ringEase };
        var ringFade = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(ringMs));
        GoldShockwaveScale.BeginAnimation(ScaleTransform.ScaleXProperty, ringScale);
        GoldShockwaveScale.BeginAnimation(ScaleTransform.ScaleYProperty, ringScale);
        GoldShockwaveRing.BeginAnimation(OpacityProperty, ringFade);

        if (GoldShockwaveRing2 is not null && GoldShockwaveScale2 is not null)
        {
            GoldShockwaveRing2.Stroke = new SolidColorBrush(innerRingColor);
            var ringScale2 = new DoubleAnimation(0.15, isPostMetaBreak ? 5.5 : 4.4, TimeSpan.FromMilliseconds(isPostMetaBreak ? 1000 : 880)) { BeginTime = TimeSpan.FromMilliseconds(110), EasingFunction = ringEase };
            var ringFade2 = new DoubleAnimation(0.90, 0.0, TimeSpan.FromMilliseconds(isPostMetaBreak ? 1000 : 880)) { BeginTime = TimeSpan.FromMilliseconds(110) };
            GoldShockwaveScale2.BeginAnimation(ScaleTransform.ScaleXProperty, ringScale2);
            GoldShockwaveScale2.BeginAnimation(ScaleTransform.ScaleYProperty, ringScale2);
            GoldShockwaveRing2.BeginAnimation(OpacityProperty, ringFade2);
        }

        // Continuous radiant halo rotation
        var spinAnim = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(haloSeconds)) { RepeatBehavior = RepeatBehavior.Forever };
        GoldHaloRotate.BeginAnimation(RotateTransform.AngleProperty, spinAnim);

        SpawnGoldSparkBurst(sparkPalette, sparkCount, item.IsMetaBreak || isPostMetaBreak);
        if (!_isGoldBurstRenderHooked)
        {
            _goldBurstStopwatch.Restart();
            _lastGoldBurstElapsed = 0;
            CompositionTarget.Rendering += OnGoldBurstRenderFrame;
            _isGoldBurstRenderHooked = true;
        }
    }

    private async void PlayBigWinCelebration(BigWinEventArgs args)
    {
        if (GoldCelebrationOverlay is null)
            return;

        _goldCelebrationShownUtc = DateTime.UtcNow;
        GoldCelebrateTitle.Text = $"{args.GameName.ToUpperInvariant()}  ·  {args.Multiplier:0.##}× MULTIPLIER!";
        GoldCelebrateMeta.Text = args.Detail;
        GoldCelebrateValue.Text = ProfileTitleDefinition.FormatCompactUsd(args.PayoutUsd);
        if (GoldCelebrateSpinTotalBadge is not null) GoldCelebrateSpinTotalBadge.Visibility = Visibility.Collapsed;
        GoldCelebrateImage.Visibility = Visibility.Collapsed;

        bool isUltra = args.Multiplier >= 25.0;
        bool isHuge = args.Multiplier >= 10.0;
        GoldCelebrateBannerText.Text = args.Multiplier >= 100.0
            ? $"🌌⚡  C O S M I C   {args.Multiplier:0.##}×   M E G A   W I N  ⚡🌌"
            : isUltra ? $"👑🔥  U L T R A   {args.Multiplier:0.##}×   J A C K P O T  🔥👑"
            : isHuge ? $"⚡🔥  M E G A   {args.Multiplier:0.##}×   H I T  🔥⚡"
            : $"🔥🏆  C I N E M A T I C   {args.Multiplier:0.##}×   B I G   W I N  🏆🔥";

        Color accentColor;
        try { accentColor = (Color)ColorConverter.ConvertFromString(args.AccentHex); }
        catch { accentColor = Color.FromRgb(250, 204, 21); }

        var accentBrush = new SolidColorBrush(accentColor);
        accentBrush.Freeze();
        GoldShowcaseCard.BorderBrush = accentBrush;
        GoldCelebrateBannerText.Foreground = accentBrush;
        GoldCelebrateValue.Foreground = accentBrush;
        GoldCollectButton.Background = accentBrush;
        GoldShockwaveRing.Stroke = accentBrush;

        _aftershocks.Clear();
        _particleMotionMode = args.Multiplier >= 50.0 ? ParticleMotionMode.GalaxySpiral
            : isUltra ? ParticleMotionMode.DivineAscent
            : isHuge ? ParticleMotionMode.VolcanicPlume
            : ParticleMotionMode.RadialBurst;
        _shakeMagnitude = isUltra ? 52.0 : (isHuge ? 34.0 : 20.0);
        if (isHuge) _aftershocks.Add((0.45, isUltra ? 36.0 : 22.0));
        if (isUltra) _aftershocks.Add((0.95, 28.0));

        if (MetaBreakShardLayer is not null)
            MetaBreakShardLayer.Visibility = isHuge ? Visibility.Visible : Visibility.Collapsed;

        // Cinematic Sol's RNG star buildup for 10x+ wins
        if (isHuge && SolCutsceneOverlay is not null && SolCenterStar is not null && SolOuterRing is not null && SolInnerRing is not null)
        {
            SolCutsceneOverlay.Visibility = Visibility.Visible;
            SolCenterStar.Fill = accentBrush;
            SolCenterStarGlow.Stroke = accentBrush;
            SolOuterRing.Stroke = accentBrush;
            SolInnerRing.Stroke = Brushes.White;
            SolPulseRing.Stroke = accentBrush;
            SolOrbitRing.Stroke = new SolidColorBrush(Color.FromArgb(190, accentColor.R, accentColor.G, accentColor.B));
            SolGlowHot.Color = Color.FromArgb(190, accentColor.R, accentColor.G, accentColor.B);
            SolGlowMid.Color = Color.FromArgb(75, accentColor.R, accentColor.G, accentColor.B);
            SolCoreGlow.Opacity = 0.72;
            SolOrbitRing.Opacity = 0.78;

            int cutMs = isUltra ? 1800 : 1150;
            var ease = new PowerEase { Power = 3.2, EasingMode = EasingMode.EaseIn };
            SolStarRotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, isUltra ? 1800 : 900, TimeSpan.FromMilliseconds(cutMs)) { EasingFunction = ease });
            SolStarScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.22, isUltra ? 3.6 : 2.5, TimeSpan.FromMilliseconds(cutMs)) { EasingFunction = ease });
            SolStarScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.22, isUltra ? 3.6 : 2.5, TimeSpan.FromMilliseconds(cutMs)) { EasingFunction = ease });
            SolOuterRingRotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, -1080, TimeSpan.FromMilliseconds(cutMs)) { EasingFunction = ease });
            SolInnerRingRotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 1440, TimeSpan.FromMilliseconds(cutMs)) { EasingFunction = ease });

            int pulses = isUltra ? 4 : 3;
            int stepMs = cutMs / pulses;
            for (int p = 0; p < pulses; p++)
            {
                var ps = new DoubleAnimation(0.15, 5.4, TimeSpan.FromMilliseconds(Math.Max(260, stepMs))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                var pf = new DoubleAnimation(0.95, 0.0, TimeSpan.FromMilliseconds(Math.Max(260, stepMs)));
                SolPulseScale.BeginAnimation(ScaleTransform.ScaleXProperty, ps);
                SolPulseScale.BeginAnimation(ScaleTransform.ScaleYProperty, ps);
                SolPulseRing.BeginAnimation(OpacityProperty, pf);
                await Task.Delay(stepMs);
            }
            SolCutsceneOverlay.Visibility = Visibility.Collapsed;
        }

        // Anime Impact Frames
        if (ImpactFlashOverlay is not null)
        {
            ImpactFlashOverlay.Visibility = Visibility.Visible;
            (Color Bg, double Op, int Ms)[] frames = isUltra
                ? [(Colors.White, 1.0, 55), (Colors.Black, 0.99, 60), (accentColor, 0.95, 48), (Colors.White, 0.98, 52)]
                : [(Colors.White, 0.96, 44), (Color.FromRgb(4, 4, 8), 0.96, 48), (accentColor, 0.88, 42)];
            for (int f = 0; f < frames.Length; f++)
            {
                var fb = new SolidColorBrush(frames[f].Bg); fb.Freeze();
                ImpactFlashOverlay.Background = fb;
                ImpactFlashOverlay.Opacity = frames[f].Op;
                if (ImpactSpeedLines is not null) ImpactSpeedLines.Opacity = f % 2 == 0 ? 0.92 : 0.65;
                await Task.Delay(frames[f].Ms);
            }
            ImpactFlashOverlay.Visibility = Visibility.Collapsed;
        }

        GoldCelebrationOverlay.Visibility = Visibility.Visible;
        GoldCelebrationOverlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(110)));

        var popEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = isUltra ? 1.05 : 0.78 };
        var scaleAnim = new DoubleAnimation(0.08, 1.0, TimeSpan.FromMilliseconds(isUltra ? 620 : 480)) { EasingFunction = popEase };
        GoldCardScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
        GoldCardScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);

        var ringEase = new CubicEase { EasingMode = EasingMode.EaseOut };
        var ringScale = new DoubleAnimation(0.12, isUltra ? 5.6 : 4.0, TimeSpan.FromMilliseconds(850)) { EasingFunction = ringEase };
        var ringFade = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(850));
        GoldShockwaveScale.BeginAnimation(ScaleTransform.ScaleXProperty, ringScale);
        GoldShockwaveScale.BeginAnimation(ScaleTransform.ScaleYProperty, ringScale);
        GoldShockwaveRing.BeginAnimation(OpacityProperty, ringFade);

        if (GoldShockwaveRing2 is not null && GoldShockwaveScale2 is not null)
        {
            GoldShockwaveRing2.Stroke = Brushes.White;
            var ringScale2 = new DoubleAnimation(0.15, 4.8, TimeSpan.FromMilliseconds(880)) { BeginTime = TimeSpan.FromMilliseconds(110), EasingFunction = ringEase };
            var ringFade2 = new DoubleAnimation(0.85, 0.0, TimeSpan.FromMilliseconds(880)) { BeginTime = TimeSpan.FromMilliseconds(110) };
            GoldShockwaveScale2.BeginAnimation(ScaleTransform.ScaleXProperty, ringScale2);
            GoldShockwaveScale2.BeginAnimation(ScaleTransform.ScaleYProperty, ringScale2);
            GoldShockwaveRing2.BeginAnimation(OpacityProperty, ringFade2);
        }

        GoldHaloRotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(isUltra ? 1.6 : 5.5)) { RepeatBehavior = RepeatBehavior.Forever });

        Color[] palette = [accentColor, Colors.White, Color.FromRgb(255, 215, 0), Color.FromRgb(56, 232, 255), Color.FromRgb(244, 114, 182)];
        SpawnGoldSparkBurst(palette, isUltra ? 520 : (isHuge ? 320 : 210), isHuge);
        if (!_isGoldBurstRenderHooked)
        {
            _goldBurstStopwatch.Restart();
            _lastGoldBurstElapsed = 0;
            CompositionTarget.Rendering += OnGoldBurstRenderFrame;
            _isGoldBurstRenderHooked = true;
        }
    }

    private void StopGoldBurstRenderLoop()
    {
        if (_isGoldBurstRenderHooked)
        {
            CompositionTarget.Rendering -= OnGoldBurstRenderFrame;
            _isGoldBurstRenderHooked = false;
        }
        _goldBurstStopwatch.Stop();
    }

    private void SpawnGoldSparkBurst(Color[] palette, int count, bool isMetaBreak = false)
    {
        GoldSparkCanvas.Children.Clear();
        _goldSparks.Clear();
        _goldParticleSurface = new GoldParticleSurface
        {
            Width = Math.Max(1, GoldSparkCanvas.ActualWidth),
            Height = Math.Max(1, GoldSparkCanvas.ActualHeight)
        };
        GoldSparkCanvas.Children.Add(_goldParticleSurface);

        double cx = Math.Max(GoldSparkCanvas.ActualWidth, 1000) / 2.0;
        double cy = Math.Max(GoldSparkCanvas.ActualHeight, 650) / 2.0;
        _burstCenterX = cx;
        _burstCenterY = cy;
        var frozenBrushes = palette.Select(c => { var b = new SolidColorBrush(c); b.Freeze(); return b; }).ToArray();
        for (int i = 0; i < count; i++)
        {
            double angle = _snowRng.NextDouble() * Math.PI * 2.0;
            double speed = isMetaBreak ? 6.0 + _snowRng.NextDouble() * 23.0 : 3.2 + _snowRng.NextDouble() * 14.5;
            double size = isMetaBreak ? 3.5 + _snowRng.NextDouble() * 9.5 : 3.0 + _snowRng.NextDouble() * 6.5;
            var brush = frozenBrushes[_snowRng.Next(frozenBrushes.Length)];
            double sx = cx + (_snowRng.NextDouble() - 0.5) * 40;
            double sy = cy + (_snowRng.NextDouble() - 0.5) * 30;
            double vx = Math.Cos(angle) * speed;
            double vy = Math.Sin(angle) * speed - 2.8;
            bool isSquare = i % 3 == 0;

            switch (_particleMotionMode)
            {
                case ParticleMotionMode.VolcanicPlume:
                    sx = cx + (_snowRng.NextDouble() - 0.5) * 260;
                    sy = cy + 140 + (_snowRng.NextDouble() - 0.5) * 90;
                    vx = (_snowRng.NextDouble() - 0.5) * 16.0;
                    vy = -(8.0 + _snowRng.NextDouble() * 20.0);
                    break;
                case ParticleMotionMode.DivineAscent:
                    sx = cx + (_snowRng.NextDouble() - 0.5) * 680;
                    sy = cy + 200 + _snowRng.NextDouble() * 140;
                    vx = (_snowRng.NextDouble() - 0.5) * 3.5;
                    vy = -(5.5 + _snowRng.NextDouble() * 15.0);
                    break;
                case ParticleMotionMode.VortexImplosion:
                    double r = 180 + _snowRng.NextDouble() * 340;
                    sx = cx + Math.Cos(angle) * r;
                    sy = cy + Math.Sin(angle) * r;
                    vx = -Math.Cos(angle) * (6.0 + _snowRng.NextDouble() * 12.0) - Math.Sin(angle) * 6.5;
                    vy = -Math.Sin(angle) * (6.0 + _snowRng.NextDouble() * 12.0) + Math.Cos(angle) * 6.5;
                    break;
                case ParticleMotionMode.GlitchSquares:
                    isSquare = true;
                    size = 4.5 + _snowRng.NextDouble() * 12.0;
                    vx = (i % 2 == 0 ? 1 : -1) * (10.0 + _snowRng.NextDouble() * 26.0);
                    vy = (_snowRng.NextDouble() - 0.5) * 10.0;
                    break;
                case ParticleMotionMode.GalaxySpiral:
                    double arm = (i % 4) * (Math.PI / 2.0);
                    double rad = 18 + _snowRng.NextDouble() * 240;
                    double spiralA = arm + rad * 0.018 + (_snowRng.NextDouble() - 0.5) * 0.4;
                    sx = cx + Math.Cos(spiralA) * rad * 0.45;
                    sy = cy + Math.Sin(spiralA) * rad * 0.45;
                    vx = Math.Cos(spiralA) * (4.0 + _snowRng.NextDouble() * 13.0) - Math.Sin(spiralA) * 8.5;
                    vy = Math.Sin(spiralA) * (4.0 + _snowRng.NextDouble() * 13.0) + Math.Cos(spiralA) * 8.5;
                    break;
            }

            _goldSparks.Add(new GoldSpark
            {
                Brush = brush,
                IsSquare = isSquare,
                Size = size,
                X = sx,
                Y = sy,
                Vx = vx,
                Vy = vy,
                Life = 0,
                Opacity = 1,
                MaxLife = (isMetaBreak ? 115 : 70) + _snowRng.Next(isMetaBreak ? 115 : 85)
            });
        }
        _goldParticleSurface.Draw(_goldSparks);
    }
    private void OnGoldBurstRenderFrame(object? sender, EventArgs e)
    {
        if (GoldCelebrationOverlay.Visibility != Visibility.Visible)
        {
            StopGoldBurstRenderLoop();
            return;
        }

        double now = _goldBurstStopwatch.Elapsed.TotalSeconds;
        double dt = Math.Clamp(now - _lastGoldBurstElapsed, 0.001, 0.05);
        _lastGoldBurstElapsed = now;
        double frameScale = dt * 60.0;

        // Groundshaking multi-wave seismic aftershocks for ultra variants!
        for (int a = _aftershocks.Count - 1; a >= 0; a--)
        {
            if (now >= _aftershocks[a].TriggerSeconds)
            {
                _shakeMagnitude = Math.Max(_shakeMagnitude, _aftershocks[a].ShakeBoost);
                _aftershocks.RemoveAt(a);
                var reEase = new CubicEase { EasingMode = EasingMode.EaseOut };
                var reScale = new DoubleAnimation(0.2, 5.8, TimeSpan.FromMilliseconds(650)) { EasingFunction = reEase };
                var reFade = new DoubleAnimation(0.88, 0.0, TimeSpan.FromMilliseconds(650));
                GoldShockwaveScale.BeginAnimation(ScaleTransform.ScaleXProperty, reScale);
                GoldShockwaveScale.BeginAnimation(ScaleTransform.ScaleYProperty, reScale);
                GoldShockwaveRing.BeginAnimation(OpacityProperty, reFade);
            }
        }

        if (_shakeMagnitude > 0.35)
        {
            GoldCardShake.X = (_snowRng.NextDouble() * 2.0 - 1.0) * _shakeMagnitude;
            GoldCardShake.Y = (_snowRng.NextDouble() * 2.0 - 1.0) * _shakeMagnitude;
            _shakeMagnitude *= Math.Pow(0.85, frameScale);
        }
        else if (GoldCardShake.X != 0 || GoldCardShake.Y != 0)
        {
            GoldCardShake.X = 0;
            GoldCardShake.Y = 0;
            _shakeMagnitude = 0;
        }

        int alive = 0;
        double drag = Math.Pow(0.972, frameScale);
        foreach (var s in _goldSparks)
        {
            s.Life += frameScale;
            if (s.Life >= s.MaxLife)
            {
                s.Opacity = 0;
                continue;
            }

            alive++;
            s.X += s.Vx * frameScale;
            s.Y += s.Vy * frameScale;
            s.Vx *= drag;

            switch (_particleMotionMode)
            {
                case ParticleMotionMode.DivineAscent:
                    s.Vy = s.Vy * drag - 0.08 * frameScale;
                    break;
                case ParticleMotionMode.GalaxySpiral:
                {
                    double dx = s.X - _burstCenterX;
                    double dy = s.Y - _burstCenterY;
                    double dist = Math.Max(30.0, Math.Sqrt(dx * dx + dy * dy));
                    // Gentle orbital swirl around the galaxy core
                    s.Vx += (-dy / dist) * 0.28 * frameScale;
                    s.Vy = s.Vy * drag + (dx / dist) * 0.28 * frameScale;
                    break;
                }
                case ParticleMotionMode.VortexImplosion:
                {
                    double dx = _burstCenterX - s.X;
                    double dy = _burstCenterY - s.Y;
                    double dist = Math.Max(35.0, Math.Sqrt(dx * dx + dy * dy));
                    double sign = s.Life < 26 ? 0.55 : -0.35; // Implode inward, then explode outward!
                    s.Vx += (dx / dist) * sign * frameScale;
                    s.Vy = s.Vy * drag + (dy / dist) * sign * frameScale;
                    break;
                }
                case ParticleMotionMode.GlitchSquares:
                    s.Vy *= drag;
                    if (_snowRng.NextDouble() < 0.04) s.X += (_snowRng.NextDouble() - 0.5) * 28.0;
                    break;
                default:
                    s.Vy = s.Vy * drag + 0.15 * frameScale;
                    break;
            }

            double progress = s.Life / s.MaxLife;
            s.Opacity = Math.Max(0, 1.0 - progress * progress);
        }

        _goldParticleSurface?.Draw(_goldSparks);

        if (alive == 0 && _shakeMagnitude <= 0.35 && _aftershocks.Count == 0)
            StopGoldBurstRenderLoop();
    }

    private void DismissGoldCelebration_Click(object sender, RoutedEventArgs e)
    {
        CloseGoldCelebrationOverlay();
    }

    private void SellAllInSpinFromPopup_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.SellLastSpinItemsCommand.CanExecute(null))
            _vm.SellLastSpinItemsCommand.Execute(null);
        CloseGoldCelebrationOverlay();
    }

    private void GoldCelebrationBackdrop_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if ((DateTime.UtcNow - _goldCelebrationShownUtc).TotalMilliseconds > 550)
            CloseGoldCelebrationOverlay();
    }

    private void CloseGoldCelebrationOverlay()
    {
        StopGoldBurstRenderLoop();
        GoldHaloRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        GoldSparkCanvas.Children.Clear();
        _goldParticleSurface = null;
        _goldSparks.Clear();
        if (SolCutsceneOverlay is not null)
            SolCutsceneOverlay.Visibility = Visibility.Collapsed;
        SolCoreGlow.BeginAnimation(OpacityProperty, null);
        SolCoreGlowScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        SolCoreGlowScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        SolStarRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        SolStarScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        SolStarScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        SolOuterRingRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        SolInnerRingRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        SolOrbitRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        SolPulseScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        SolPulseScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        SolPulseRing.BeginAnimation(OpacityProperty, null);
        if (MetaBreakShardLayer is not null)
        {
            MetaBreakShardRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            MetaBreakShardLayer.BeginAnimation(OpacityProperty, null);
            MetaBreakShardLayer.Opacity = 1;
            MetaBreakShardLayer.Visibility = Visibility.Collapsed;
        }
        GoldCelebrationOverlay.Visibility = Visibility.Collapsed;

        // Auto-spin waits for Continue / Sell on the pop-up; resume it now that the player has answered.
        _vm.NotifyRevealPopupClosed();
    }

    private void CloseApp_Click(object sender, RoutedEventArgs e)
    {
        ExitCompletely();
    }

    private void ToggleMainOverlay()
    {
        if (IsVisible)
            HideOverlayToGame();
        else
            ShowMainOverlayOverGame();
    }

    private void HideOverlayToGame()
    {
        _vm.StopAutoSpin();
        Hide();
        _vm.ReturnFocusToPoE2();
    }

    private void ShowMainOverlayOverGame()
    {
        if (_vm.GetLastKnownPoE2Bounds() is { Width: > 400, Height: > 400 } game)
        {
            double targetW = Math.Min(Width, game.Width * 0.92);
            double targetH = Math.Min(Height, game.Height * 0.88);
            Left = game.Left + (game.Width - targetW) / 2.0;
            Top = game.Top + (game.Height - targetH) / 2.0;
        }

        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Topmost = _vm.AlwaysOnTopOverlay;
        Activate();
    }

    private void ShowPriceCheckOverlay(PriceCheckPopupEventArgs args)
    {
        _priceOverlay?.Close();
        _priceOverlay = new PriceCheckOverlayWindow(_vm)
        {
            Left = Math.Max(20, args.CursorX + 16),
            Top = Math.Max(20, args.CursorY - 20)
        };
        _priceOverlay.Closed += (_, _) => _priceOverlay = null;
        _priceOverlay.Show();
    }

    private void ShowWellOfSoulsOverlay(WellOfSoulsScanReport report)
    {
        _wellOfSoulsOverlay?.Close();
        _wellOfSoulsOverlay = new WellOfSoulsOverlayWindow(report)
        {
            Left = Math.Max(24, report.ScreenOffsetX + 24),
            Top = Math.Max(24, report.ScreenOffsetY + 24)
        };
        _wellOfSoulsOverlay.Closed += (_, _) => _wellOfSoulsOverlay = null;
        _wellOfSoulsOverlay.Show();
    }

    private void ShowRitualOverlay(RitualOverlayEventArgs args)
    {
        CloseRitualOverlay();
        _ritualOverlay = new RitualHighlightOverlayWindow(
            args.Report,
            args.RegionX,
            args.RegionY,
            args.RegionWidth,
            args.RegionHeight);
        _ritualOverlay.Closed += (_, _) => _ritualOverlay = null;
        _ritualOverlay.Show();
    }

    private void CloseRitualOverlay()
    {
        _ritualOverlay?.Close();
        _ritualOverlay = null;
    }
}
