using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using PoE2Companion.App.Overlays;
using PoE2Companion.App.ViewModels;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private PriceCheckOverlayWindow? _priceOverlay;
    private WellOfSoulsOverlayWindow? _wellOfSoulsOverlay;
    private RitualHighlightOverlayWindow? _ritualOverlay;

    // Animated Snow Particle Overlay state
    private readonly DispatcherTimer _snowTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly List<SnowFlake> _snowFlakes = [];
    private readonly Random _snowRng = new();
    private double _snowTick;

    private sealed class SnowFlake
    {
        public required Ellipse Visual { get; init; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Size { get; init; }
        public double SpeedY { get; init; }
        public double DriftAmp { get; init; }
        public double DriftFreq { get; init; }
        public double Phase { get; init; }
    }

    private const int WmSysCommand = 0x0112;
    private const int ScSizeLeft = 0xF001;
    private const int ScSizeRight = 0xF002;
    private const int ScSizeTop = 0xF003;
    private const int ScSizeTopLeft = 0xF004;
    private const int ScSizeTopRight = 0xF005;
    private const int ScSizeBottom = 0xF006;
    private const int ScSizeBottomLeft = 0xF007;
    private const int ScSizeBottomRight = 0xF008;

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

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

        _snowTimer.Tick += OnSnowTick;
        Loaded += (_, _) => UpdateSnowAnimation(_vm.IsSnowAnimationEnabled);
        SizeChanged += (_, _) => ReflowSnowFlakesIfNeeded();

        Closed += (_, _) =>
        {
            _snowTimer.Stop();
            _priceOverlay?.Close();
            _wellOfSoulsOverlay?.Close();
            _ritualOverlay?.Close();
            _vm.Dispose();
        };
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
            _snowTimer.Stop();
            SnowCanvas.Visibility = Visibility.Collapsed;
            return;
        }

        SnowCanvas.Visibility = Visibility.Visible;
        InitializeSnowFlakes();

        if (!_snowTimer.IsEnabled)
            _snowTimer.Start();
    }

    private void InitializeSnowFlakes()
    {
        SnowCanvas.Children.Clear();
        _snowFlakes.Clear();

        double w = Math.Max(ActualWidth, 1220);
        double h = Math.Max(ActualHeight, 780);
        bool isLightTheme = string.Equals(_vm.SelectedTheme?.Name, "Monochrome Light", StringComparison.OrdinalIgnoreCase);

        for (int i = 0; i < 78; i++)
        {
            double size = 1.5 + _snowRng.NextDouble() * 2.1; // small crisp snow particles (1.5px - 3.6px)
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

            var dot = new Ellipse
            {
                Width = size,
                Height = size,
                Fill = brush,
                Opacity = opacity,
                IsHitTestVisible = false
            };

            var flake = new SnowFlake
            {
                Visual = dot,
                X = _snowRng.NextDouble() * w,
                Y = _snowRng.NextDouble() * h,
                Size = size,
                SpeedY = 0.45 + _snowRng.NextDouble() * 1.15,
                DriftAmp = 0.15 + _snowRng.NextDouble() * 0.45,
                DriftFreq = 0.015 + _snowRng.NextDouble() * 0.025,
                Phase = _snowRng.NextDouble() * Math.PI * 2
            };

            Canvas.SetLeft(dot, flake.X);
            Canvas.SetTop(dot, flake.Y);
            SnowCanvas.Children.Add(dot);
            _snowFlakes.Add(flake);
        }
    }

    private void ReflowSnowFlakesIfNeeded()
    {
        if (!_snowTimer.IsEnabled || _snowFlakes.Count == 0)
            return;

        double w = Math.Max(ActualWidth, 400);
        double h = Math.Max(ActualHeight, 300);
        foreach (var f in _snowFlakes)
        {
            if (f.X > w) f.X = _snowRng.NextDouble() * w;
            if (f.Y > h) f.Y = _snowRng.NextDouble() * h;
        }
    }

    private void OnSnowTick(object? sender, EventArgs e)
    {
        if (!IsVisible || SnowCanvas.Visibility != Visibility.Visible)
            return;

        double w = Math.Max(ActualWidth, 400);
        double h = Math.Max(ActualHeight, 300);
        _snowTick += 1.0;

        foreach (var f in _snowFlakes)
        {
            f.Y += f.SpeedY;
            f.X += Math.Sin(_snowTick * f.DriftFreq + f.Phase) * f.DriftAmp;

            if (f.Y > h + 4)
            {
                f.Y = -f.Size - 2;
                f.X = _snowRng.NextDouble() * w;
            }
            else if (f.X < -4)
            {
                f.X = w + 2;
            }
            else if (f.X > w + 4)
            {
                f.X = -2;
            }

            Canvas.SetLeft(f.Visual, f.X);
            Canvas.SetTop(f.Visual, f.Y);
        }
    }

    private void OverlayHeader_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }

        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Press Esc (when not editing text) to hide overlay straight back to PoE 2
        if (e.Key == Key.Escape && Keyboard.FocusedElement is not TextBox)
        {
            e.Handled = true;
            HideOverlayToGame();
        }
    }

    private void HideToGame_Click(object sender, RoutedEventArgs e) => HideOverlayToGame();

    private void ToggleMaximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CaseReelViewport_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width > 100)
            _vm.CaseReelViewportHalfWidth = e.NewSize.Width / 2.0;
    }

    private void CloseApp_Click(object sender, RoutedEventArgs e) => Close();

    private void ToggleMainOverlay()
    {
        if (IsVisible)
            HideOverlayToGame();
        else
            ShowMainOverlayOverGame();
    }

    private void HideOverlayToGame()
    {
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
