using System.Windows;
using System.Windows.Input;
using PoE2Companion.Core.Models;
using PoE2Companion.Windows;

namespace PoE2Companion.App.Overlays;

public partial class WellOfSoulsOverlayWindow : Window
{
    public WellOfSoulsOverlayWindow(WellOfSoulsScanReport report)
    {
        InitializeComponent();

        var ctx = report.Context;
        var echoesTag = ctx.UseAbyssalEchoesReroll ? " · Abyssal Echoes ON" : string.Empty;
        ContextText.Text = $"{ctx.DesecrationItem.DisplayName} · iLvl {ctx.ItemLevel} · Omen: {ctx.Omen}{echoesTag} · Pool Weight: {report.ActivePoolTotalWeight:N0}";

        MetaText.Text = report.Choices.Count == 0
            ? $"Scanned {report.RawOcrLineCount} OCR lines — no reveal cards matched."
            : $"Matched {report.Choices.Count} choice(s) from {report.RawOcrLineCount} OCR lines:";
        ChoicesList.ItemsSource = report.Choices;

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
