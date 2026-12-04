using System.Windows;
using PoE2Companion.App.Overlays;
using PoE2Companion.App.ViewModels;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private HudOverlayWindow? _hudWindow;
    private PriceCheckOverlayWindow? _priceOverlay;
    private WellOfSoulsOverlayWindow? _wellOfSoulsOverlay;
    private RitualHighlightOverlayWindow? _ritualOverlay;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;

        _vm.ToggleHudRequested += (_, _) => ToggleHud();
        _vm.ShowPriceCheckOverlayRequested += (_, e) => ShowPriceCheckOverlay(e);
        _vm.ShowWellOfSoulsOverlayRequested += (_, report) => ShowWellOfSoulsOverlay(report);
        _vm.ShowRitualOverlayRequested += (_, args) => ShowRitualOverlay(args);
        _vm.ClearRitualOverlayRequested += (_, _) => CloseRitualOverlay();
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.IsGameFocused))
                SyncHudVisibility();
        };

        Closed += (_, _) =>
        {
            _hudWindow?.Close();
            _priceOverlay?.Close();
            _wellOfSoulsOverlay?.Close();
            _ritualOverlay?.Close();
            _vm.Dispose();
        };
    }

    private void ToggleHud_Click(object sender, RoutedEventArgs e) => ToggleHud();

    private void ToggleHud()
    {
        if (_hudWindow is null)
        {
            _hudWindow = new HudOverlayWindow(_vm);
            _hudWindow.Closed += (_, _) => _hudWindow = null;
            _hudWindow.Show();
        }
        else if (_hudWindow.IsVisible)
        {
            _hudWindow.Hide();
        }
        else
        {
            _hudWindow.Show();
        }
    }

    private void SyncHudVisibility()
    {
        if (_hudWindow is null || !_vm.AutoHideHudWhenUnfocused)
            return;

        if (_vm.IsGameFocused)
            _hudWindow.Show();
        else
            _hudWindow.Hide();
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
