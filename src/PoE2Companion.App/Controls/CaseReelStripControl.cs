using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using PoE2Companion.App.Services;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.Controls;

/// <summary>
/// Ultra-high-FPS, zero-allocation DrawingContext reel renderer for 1x–20x Case Opens.
/// Draws ONLY the ~7–10 cards visible inside the viewport directly to the WPF GPU composition tree,
/// eliminating 400–600 heavy WPF DataTemplate visual trees and spin-start freezes even on low-end hardware.
/// </summary>
public sealed class CaseReelStripControl : FrameworkElement
{
    private static readonly ConcurrentDictionary<string, Brush> BrushCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<(string Hex, double Thickness), Pen> PenCache = new();
    private static readonly Typeface BoldTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Typeface SemiBoldTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface BlackTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Black, FontStretches.Normal);

    private static readonly Brush FallbackBgBrush = CreateFrozenBrush(Color.FromRgb(17, 24, 39));
    private static readonly Brush FallbackBorderBrush = CreateFrozenBrush(Color.FromRgb(100, 116, 139));
    private static readonly Brush WeaponTextBrush = CreateFrozenBrush(Color.FromRgb(203, 213, 225));
    private static readonly Brush DarkPillTextBrush = CreateFrozenBrush(Color.FromRgb(11, 13, 19));
    private static readonly Brush StatTrakBrush = CreateFrozenBrush(Color.FromRgb(255, 152, 0));
    private static readonly Brush GoldStarBrush = CreateFrozenBrush(Color.FromRgb(255, 215, 0));
    private static readonly Brush NonWinnerDimBrush = CreateFrozenBrush(Color.FromArgb(165, 6, 8, 14));
    private static readonly Brush WinnerBannerBgBrush = CreateFrozenBrush(Color.FromArgb(228, 9, 12, 20));
    private static readonly Brush WhiteTextBrush = Brushes.White;
    private static readonly Brush SubtleRimBrush = CreateFrozenBrush(Color.FromArgb(145, 255, 255, 255));
    private static readonly Pen SubtleRimPen = CreateFrozenPen(SubtleRimBrush, 0.8);
    private static readonly Brush BlackIceTintBrush = CreateFrozenBrush(Color.FromArgb(72, 56, 232, 255));

    public static readonly DependencyProperty CardsProperty = DependencyProperty.Register(
        nameof(Cards), typeof(IReadOnlyList<CaseReelCard>), typeof(CaseReelStripControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty OffsetXProperty = DependencyProperty.Register(
        nameof(OffsetX), typeof(double), typeof(CaseReelStripControl),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CardWidthProperty = DependencyProperty.Register(
        nameof(CardWidth), typeof(double), typeof(CaseReelStripControl),
        new FrameworkPropertyMetadata(112.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CardHeightProperty = DependencyProperty.Register(
        nameof(CardHeight), typeof(double), typeof(CaseReelStripControl),
        new FrameworkPropertyMetadata(96.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CardGapProperty = DependencyProperty.Register(
        nameof(CardGap), typeof(double), typeof(CaseReelStripControl),
        new FrameworkPropertyMetadata(6.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsSpinCompletedProperty = DependencyProperty.Register(
        nameof(IsSpinCompleted), typeof(bool), typeof(CaseReelStripControl),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty WinnerSummaryProperty = DependencyProperty.Register(
        nameof(WinnerSummary), typeof(string), typeof(CaseReelStripControl),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty WinnerValueTextProperty = DependencyProperty.Register(
        nameof(WinnerValueText), typeof(string), typeof(CaseReelStripControl),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty WinnerAccentHexProperty = DependencyProperty.Register(
        nameof(WinnerAccentHex), typeof(string), typeof(CaseReelStripControl),
        new FrameworkPropertyMetadata("#FFD700", FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>When true the animated variant effects are skipped and the plain cards are drawn (cheaper on weak GPUs).</summary>
    public static readonly DependencyProperty PerformanceModeProperty = DependencyProperty.Register(
        nameof(PerformanceMode), typeof(bool), typeof(CaseReelStripControl),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public bool PerformanceMode
    {
        get => (bool)GetValue(PerformanceModeProperty);
        set => SetValue(PerformanceModeProperty, value);
    }

    public IReadOnlyList<CaseReelCard>? Cards
    {
        get => (IReadOnlyList<CaseReelCard>?)GetValue(CardsProperty);
        set => SetValue(CardsProperty, value);
    }

    public double OffsetX
    {
        get => (double)GetValue(OffsetXProperty);
        set => SetValue(OffsetXProperty, value);
    }

    public double CardWidth
    {
        get => (double)GetValue(CardWidthProperty);
        set => SetValue(CardWidthProperty, value);
    }

    public double CardHeight
    {
        get => (double)GetValue(CardHeightProperty);
        set => SetValue(CardHeightProperty, value);
    }

    public double CardGap
    {
        get => (double)GetValue(CardGapProperty);
        set => SetValue(CardGapProperty, value);
    }

    public bool IsSpinCompleted
    {
        get => (bool)GetValue(IsSpinCompletedProperty);
        set => SetValue(IsSpinCompletedProperty, value);
    }

    public string WinnerSummary
    {
        get => (string)GetValue(WinnerSummaryProperty);
        set => SetValue(WinnerSummaryProperty, value);
    }

    public string WinnerValueText
    {
        get => (string)GetValue(WinnerValueTextProperty);
        set => SetValue(WinnerValueTextProperty, value);
    }

    public string WinnerAccentHex
    {
        get => (string)GetValue(WinnerAccentHexProperty);
        set => SetValue(WinnerAccentHexProperty, value);
    }

    private bool _pendingAsyncRedraw;

    // ~30 fps redraw clock that only runs while an animated variant card is actually on screen.
    private System.Windows.Threading.DispatcherTimer? _animTimer;
    private bool _drewAnimatedCard;

    public CaseReelStripControl()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = false;
        Unloaded += (_, _) => StopAnimTimer();
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is false) StopAnimTimer();
            else InvalidateVisual();
        };
    }

    private void StartAnimTimer()
    {
        if (_animTimer is null)
        {
            _animTimer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(33)
            };
            _animTimer.Tick += (_, _) => InvalidateVisual();
        }
        if (!_animTimer.IsEnabled) _animTimer.Start();
    }

    private void StopAnimTimer()
    {
        _animTimer?.Stop();
    }

    private void RequestDeferredRedraw()
    {
        if (_pendingAsyncRedraw) return;
        _pendingAsyncRedraw = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render, () =>
        {
            _pendingAsyncRedraw = false;
            InvalidateVisual();
        });
    }

    protected override void OnRender(DrawingContext dc)
    {
        var cards = Cards;
        if (cards is null || cards.Count == 0) return;

        double viewW = ActualWidth;
        double viewH = ActualHeight;
        if (viewW <= 2 || viewH <= 2) return;

        double cardW = Math.Max(40, CardWidth);
        // Guard: a Rect with a negative size throws, which used to be possible while the control was still being laid out.
        if (viewH < 40 || viewW < 60) return;
        double cardH = Math.Min(Math.Max(36, CardHeight), viewH - 4);
        double gap = Math.Max(2, CardGap);
        double stride = cardW + gap;
        double topY = Math.Max(2, (viewH - cardH) * 0.5);
        double offsetX = OffsetX;
        bool completed = IsSpinCompleted;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        int firstIdx = Math.Max(0, (int)Math.Floor(-offsetX / stride) - 1);
        int lastIdx = Math.Min(cards.Count - 1, (int)Math.Ceiling((viewW - offsetX) / stride) + 1);

        CaseReelCard? landedWinnerCard = null;
        Rect landedWinnerRect = Rect.Empty;
        bool animate = !PerformanceMode;
        double animT = animate ? VariantEffects.Now : 0;
        _drewAnimatedCard = false;

        for (int i = firstIdx; i <= lastIdx; i++)
        {
            var card = cards[i];
            double x = offsetX + i * stride;
            if (x + cardW < -8 || x > viewW + 8) continue;

            var rect = new Rect(x, topY, cardW, cardH);
            if (completed && card.IsWinner)
            {
                landedWinnerCard = card;
                landedWinnerRect = rect;
            }

            DrawCard(dc, card, rect, dpi, completed && !card.IsWinner, i, animate, animT, completed && card.IsWinner);
        }

        if (_drewAnimatedCard) StartAnimTimer();
        else StopAnimTimer();

        // When the reel finishes, highlight the winning card with a crisp luminous frame + readable result pill!
        if (completed && landedWinnerCard is not null && !landedWinnerRect.IsEmpty)
        {
            var accentHex = string.IsNullOrWhiteSpace(WinnerAccentHex) ? landedWinnerCard.CardBorderHex : WinnerAccentHex;
            // Landed special variants breathe: the frame pulses in time with the card's own effects.
            byte outerAlpha = 95;
            if (animate && landedWinnerCard.HasSpecialVariant)
                outerAlpha = (byte)(72 + (int)(120 * (0.5 + 0.5 * Math.Sin(animT * 6.0))) / 8 * 8);
            var glowPen = GetPen(accentHex, animate && landedWinnerCard.HasSpecialVariant ? 3.6 : 3.0);
            var outerGlowPen = GetPen(accentHex, 5.5, outerAlpha);
            var expanded = new Rect(landedWinnerRect.X - 1.5, landedWinnerRect.Y - 1.5, landedWinnerRect.Width + 3.0, landedWinnerRect.Height + 3.0);
            dc.DrawRoundedRectangle(null, outerGlowPen, expanded, 7, 7);
            dc.DrawRoundedRectangle(null, glowPen, landedWinnerRect, 6, 6);

            // Crisp floating landed-result pill right beside/over the center line so 10x drops are instantly legible!
            string summary = WinnerSummary;
            string valText = WinnerValueText;
            if (!string.IsNullOrWhiteSpace(summary))
            {
                double pillW = Math.Max(40, Math.Min(viewW - 18, Math.Max(185, viewW * 0.58)));
                double pillH = Math.Min(30, viewH * 0.34);
                double pillX = (viewW - pillW) * 0.5;
                double pillY = viewH - pillH - 4;
                var pillRect = new Rect(pillX, pillY, pillW, pillH);
                dc.DrawRoundedRectangle(WinnerBannerBgBrush, GetPen(accentHex, 1.5), pillRect, 6, 6);

                var accentBrush = GetBrush(accentHex, FallbackBorderBrush);
                double valSpace = string.IsNullOrWhiteSpace(valText) ? 0 : 78;
                var titleFt = new FormattedText(summary, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    BoldTypeface, Math.Clamp(pillH * 0.42, 9.5, 11.5), WhiteTextBrush, dpi)
                {
                    MaxTextWidth = Math.Max(40, pillW - valSpace - 16),
                    MaxLineCount = 1,
                    Trimming = TextTrimming.CharacterEllipsis
                };
                dc.DrawText(titleFt, new Point(pillX + 8, pillY + (pillH - titleFt.Height) * 0.5));

                if (!string.IsNullOrWhiteSpace(valText))
                {
                    var valFt = new FormattedText(valText, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        BlackTypeface, Math.Clamp(pillH * 0.44, 10.0, 12.0), accentBrush, dpi)
                    {
                        MaxTextWidth = 74,
                        MaxLineCount = 1,
                        Trimming = TextTrimming.CharacterEllipsis
                    };
                    dc.DrawText(valFt, new Point(pillX + pillW - valFt.Width - 8, pillY + (pillH - valFt.Height) * 0.5));
                }
            }
        }
    }

    private void DrawCard(DrawingContext dc, CaseReelCard card, Rect rect, double dpi, bool dimNonWinner,
        int index, bool animate, double animT, bool isLandedWinner)
    {
        var bg = GetBrush(card.CardBackgroundHex, FallbackBgBrush);
        var borderPen = GetPen(card.CardBorderHex, card.HasSpecialVariant ? 2.6 : 1.6);
        var rarityBrush = GetBrush(card.RarityColorHex, FallbackBorderBrush);

        dc.DrawRoundedRectangle(bg, borderPen, rect, 6, 6);

        // Special variant subtle luminous tint + rim
        if (card.HasSpecialVariant)
        {
            if (card.IsBlackIce)
                dc.DrawRoundedRectangle(BlackIceTintBrush, null, rect, 6, 6);
            dc.DrawRoundedRectangle(null, SubtleRimPen, new Rect(rect.X + 1.5, rect.Y + 1.5, rect.Width - 3, rect.Height - 3), 5, 5);
        }

        // Bottom rarity color strip
        const double stripH = 5.0;
        dc.DrawRectangle(rarityBrush, null, new Rect(rect.X + 1, rect.Bottom - stripH - 0.5, rect.Width - 2, stripH));

        // Image / Gold mystery star / Fallback emblem
        double textAreaH = Math.Min(28, rect.Height * 0.34);
        double imgAreaTop = rect.Y + (card.HasSpecialVariant ? 14 : 4);
        double imgAreaH = Math.Max(18, rect.Height - textAreaH - stripH - (card.HasSpecialVariant ? 16 : 6));
        double imgAreaW = rect.Width - 10;

        if (card.IsGoldMysteryTile)
        {
            var starFt = new FormattedText("★", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                BoldTypeface, Math.Clamp(imgAreaH * 0.62, 18, 30), GoldStarBrush, dpi);
            dc.DrawText(starFt, new Point(rect.X + (rect.Width - starFt.Width) * 0.5, imgAreaTop + (imgAreaH - starFt.Height) * 0.5));
        }
        else if (card.HasImage)
        {
            var img = CaseImageCache.TryGetOrRequest(card.ImageUrl, RequestDeferredRedraw);
            if (img is not null && img.Width > 0 && img.Height > 0)
            {
                double scale = Math.Min(imgAreaW / img.Width, imgAreaH / img.Height);
                double dw = img.Width * scale;
                double dh = img.Height * scale;
                dc.DrawImage(img, new Rect(rect.X + (rect.Width - dw) * 0.5, imgAreaTop + (imgAreaH - dh) * 0.5, dw, dh));
            }
        }
        else if (card.NeedsFallbackEmblem && !string.IsNullOrWhiteSpace(card.FallbackEmblem))
        {
            var embFt = new FormattedText(card.FallbackEmblem, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                BoldTypeface, Math.Clamp(imgAreaH * 0.55, 16, 26), WhiteTextBrush, dpi);
            dc.DrawText(embFt, new Point(rect.X + (rect.Width - embFt.Width) * 0.5, imgAreaTop + (imgAreaH - embFt.Height) * 0.5));
        }

        // Animated variant effects (skipped in Performance Mode and for dimmed, already-resolved cards)
        if (animate && card.HasSpecialVariant && !dimNonWinner)
        {
            VariantEffects.Draw(dc, rect, card, index, animT, isLandedWinner ? 1.0 : 0.75);
            _drewAnimatedCard = true;
        }

        // Top-left variant badge
        if (card.HasSpecialVariant && !string.IsNullOrWhiteSpace(card.VariantBadge))
        {
            var badgeBrush = GetBrush(card.CardBorderHex, FallbackBorderBrush);
            var badgeFt = new FormattedText(card.VariantBadge, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                BoldTypeface, 7.5, DarkPillTextBrush, dpi)
            {
                MaxTextWidth = Math.Max(20, rect.Width - 18),
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis
            };
            var bRect = new Rect(rect.X + 4, rect.Y + 3, Math.Min(rect.Width - 8, badgeFt.Width + 7), badgeFt.Height + 2);
            dc.DrawRoundedRectangle(badgeBrush, null, bRect, 3, 3);
            dc.DrawText(badgeFt, new Point(bRect.X + 3.5, bRect.Y + 1));
        }

        // Top-right StatTrak™ tag
        if (card.IsStatTrak)
        {
            var stFt = new FormattedText("ST™", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                BoldTypeface, 8.0, StatTrakBrush, dpi);
            dc.DrawText(stFt, new Point(rect.Right - stFt.Width - 4, rect.Y + 3));
        }

        // Bottom weapon + skin labels
        double textX = rect.X + 5;
        double maxTextW = Math.Max(20, rect.Width - 10);
        double bottomTextY = rect.Bottom - stripH - 2;

        var skinFt = new FormattedText(card.SkinName ?? string.Empty, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            SemiBoldTypeface, 9.5, rarityBrush, dpi)
        {
            MaxTextWidth = maxTextW,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis
        };
        dc.DrawText(skinFt, new Point(textX, bottomTextY - skinFt.Height));

        var weaponFt = new FormattedText(card.Weapon ?? string.Empty, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            BoldTypeface, 8.5, WeaponTextBrush, dpi)
        {
            MaxTextWidth = maxTextW,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis
        };
        dc.DrawText(weaponFt, new Point(textX, bottomTextY - skinFt.Height - weaponFt.Height + 1));

        // Dim non-winning cards after the reel stops so the winning drop pops out!
        if (dimNonWinner)
            dc.DrawRoundedRectangle(NonWinnerDimBrush, null, rect, 6, 6);
    }

    private static Brush CreateFrozenBrush(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static Pen CreateFrozenPen(Brush b, double thickness)
    {
        var p = new Pen(b, thickness);
        p.Freeze();
        return p;
    }

    private static Brush GetBrush(string? hex, Brush fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        return BrushCache.GetOrAdd(hex, static h =>
        {
            try
            {
                var c = (Color)ColorConverter.ConvertFromString(h);
                return CreateFrozenBrush(c);
            }
            catch
            {
                return FallbackBorderBrush;
            }
        });
    }

    private static Pen GetPen(string? hex, double thickness, byte alpha = 255)
    {
        string keyHex = string.IsNullOrWhiteSpace(hex) ? "#64748B" : (alpha == 255 ? hex : $"{alpha:X2}_{hex}");
        return PenCache.GetOrAdd((keyHex, thickness), _ =>
        {
            Brush b;
            if (alpha == 255)
            {
                b = GetBrush(hex, FallbackBorderBrush);
            }
            else
            {
                try
                {
                    var c = (Color)ColorConverter.ConvertFromString(hex ?? "#FFD700");
                    b = CreateFrozenBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
                }
                catch
                {
                    b = CreateFrozenBrush(Color.FromArgb(alpha, 255, 215, 0));
                }
            }
            return CreateFrozenPen(b, thickness);
        });
    }
}
