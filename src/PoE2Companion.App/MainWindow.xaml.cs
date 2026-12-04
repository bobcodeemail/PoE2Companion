using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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

        Closed += (_, _) =>
        {
            _priceOverlay?.Close();
            _wellOfSoulsOverlay?.Close();
            _ritualOverlay?.Close();
            _vm.Dispose();
        };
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
