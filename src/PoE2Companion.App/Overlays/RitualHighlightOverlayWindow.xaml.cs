using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PoE2Companion.Core.Models;
using PoE2Companion.Windows;

namespace PoE2Companion.App.Overlays;

/// <summary>
/// Click-through transparent overlay that draws value-tiered bounding boxes and price badges
/// directly over detected Path of Exile 2 Ritual rewards.
/// </summary>
public partial class RitualHighlightOverlayWindow : Window
{
    public RitualHighlightOverlayWindow(RitualScanReport report, int regionX, int regionY, int regionW, int regionH)
    {
        InitializeComponent();
        Left = regionX;
        Top = regionY;
        Width = Math.Max(100, regionW);
        Height = Math.Max(100, regionH);

        SourceInitialized += (_, _) => OverlayWindowHelper.ConfigureAsOverlay(this, clickThrough: true, noActivate: true);
        RenderHighlights(report, regionX, regionY);
    }

    private void RenderHighlights(RitualScanReport report, int originX, int originY)
    {
        OverlayCanvas.Children.Clear();

        foreach (var reward in report.Rewards)
        {
            var (stroke, badgeBg) = reward.TierLabel switch
            {
                "Jackpot" => (Brushes.Gold, new SolidColorBrush(Color.FromArgb(230, 120, 84, 12))),
                "High" => (new SolidColorBrush(Color.FromRgb(90, 196, 138)), new SolidColorBrush(Color.FromArgb(225, 22, 82, 54))),
                "Medium" => (new SolidColorBrush(Color.FromRgb(110, 168, 254)), new SolidColorBrush(Color.FromArgb(220, 26, 56, 102))),
                _ => (new SolidColorBrush(Color.FromRgb(140, 148, 165)), new SolidColorBrush(Color.FromArgb(200, 30, 34, 46)))
            };

            double relX = reward.ScreenX - originX;
            double relY = reward.ScreenY - originY;

            var box = new Border
            {
                Width = reward.Width,
                Height = reward.Height,
                BorderBrush = stroke,
                BorderThickness = new Thickness(reward.TierLabel == "Jackpot" ? 3 : 2),
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Color.FromArgb(32, 255, 215, 100))
            };
            Canvas.SetLeft(box, relX);
            Canvas.SetTop(box, relY);
            OverlayCanvas.Children.Add(box);

            var badge = new Border
            {
                Background = badgeBg,
                BorderBrush = stroke,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1, 5, 1),
                Child = new TextBlock
                {
                    Text = $"{reward.ItemName} · {reward.PriceBadge}",
                    Foreground = Brushes.White,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold
                }
            };
            Canvas.SetLeft(badge, relX);
            Canvas.SetTop(badge, Math.Max(0, relY - 22));
            OverlayCanvas.Children.Add(badge);
        }
    }
}
