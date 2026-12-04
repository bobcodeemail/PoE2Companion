using System.Windows;
using System.Windows.Input;
using PoE2Companion.App.ViewModels;
using PoE2Companion.Windows;

namespace PoE2Companion.App.Overlays;

public partial class PriceCheckOverlayWindow : Window
{
    public PriceCheckOverlayWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        SourceInitialized += (_, _) => OverlayWindowHelper.ConfigureAsOverlay(this, clickThrough: false, noActivate: false);
    }

    private void Header_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
