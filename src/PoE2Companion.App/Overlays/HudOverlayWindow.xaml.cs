using System.Windows;
using System.Windows.Input;
using PoE2Companion.App.ViewModels;
using PoE2Companion.Windows;

namespace PoE2Companion.App.Overlays;

public partial class HudOverlayWindow : Window
{
    private bool _clickThrough;

    public HudOverlayWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        SourceInitialized += (_, _) => OverlayWindowHelper.ConfigureAsOverlay(this, clickThrough: false, noActivate: true);
    }

    private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_clickThrough && e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void ToggleClickThrough_Click(object sender, RoutedEventArgs e)
    {
        _clickThrough = !_clickThrough;
        OverlayWindowHelper.ConfigureAsOverlay(this, clickThrough: _clickThrough, noActivate: true);
        LockButton.Content = _clickThrough ? "Locked" : "Unlock";
    }
}
