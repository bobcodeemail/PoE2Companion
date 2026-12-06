using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PoE2Companion.App.Controls;

/// <summary>Which effects a title gets. Derived from its price tier plus keywords in its name so every title looks different.</summary>
internal readonly record struct TitleFxSpec(
    int WingPairs, bool Halo, bool Aura, bool Rainbow, bool Glitch, bool Shake,
    bool Lightning, bool Fire, bool Sparkles, bool Rays, bool Orbit, bool Shimmer,
    Color Primary, Color Secondary, double Intensity)
{
    public bool HasAnimation => WingPairs > 0 || Halo || Aura || Rainbow || Glitch || Shake
                                || Lightning || Fire || Sparkles || Rays || Orbit || Shimmer;
}

internal static class TitleFx
{
    private static bool Has(string text, params string[] keys)
    {
        foreach (var k in keys)
            if (text.Contains(k, StringComparison.Ordinal)) return true;
        return false;
    }

    private static Color Parse(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); }
        catch { return Color.FromRgb(255, 215, 0); }
    }

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    /// <summary>0 = starter ... 10 = endgame/diamond.</summary>
    private static int LevelOf(string id, double priceUsd, int diamondPrice)
    {
        if (diamondPrice > 0) return 10;
        if (id.StartsWith("asc_", StringComparison.OrdinalIgnoreCase) && int.TryParse(id.AsSpan(4), out int asc))
            return Math.Clamp(1 + asc / 3, 1, 10);
        if (priceUsd <= 0) return 0;
        if (priceUsd < 1e5) return 1;
        if (priceUsd < 1e7) return 2;
        if (priceUsd < 1e9) return 3;
        if (priceUsd < 1e11) return 4;
        if (priceUsd < 1e13) return 5;
        if (priceUsd < 1e16) return 6;
        if (priceUsd < 1e20) return 7;
        if (priceUsd < 1e25) return 8;
        if (priceUsd < 1e29) return 9;
        return 10;
    }

    public static TitleFxSpec For(string id, string title, double priceUsd, int diamondPrice, string colorHex)
    {
        id ??= string.Empty;
        string up = (title ?? string.Empty).ToUpperInvariant();
        var primary = Parse(colorHex);
        var secondary = Mix(primary, Colors.White, 0.55);
        int level = LevelOf(id, priceUsd, diamondPrice);
        bool diamond = diamondPrice > 0;

        if (level == 0 && !diamond)
            return new TitleFxSpec(0, false, false, false, false, false, false, false, false, false, false, false, primary, secondary, 0.4);

        bool kFire = Has(up, "FIRE", "FLAME", "MAGMA", "HELL", "COMET", "SOLAR", "SUN", "INFERNO", "PHOENIX", "DRAGON", "WYRM", "EMBER", "BLAZ", "PYRE", "NOVA", "ALPHA & OMEGA");
        bool kBolt = Has(up, "STORM", "THUNDER", "LIGHTNING", "VOLT", "BOLT", "TEMPEST");
        bool kRainbow = Has(up, "PRISM", "RAINBOW", "CHROM", "HOLO", "SPECTRUM", "OMNIVERSAL");
        bool kGlitch = Has(up, "GLITCH", "CORRUPT", "ERROR", "QUANTUM", "DIMENSION", "RIFT", "PARADOX", "REALITY", "SHATTER");
        bool kDark = Has(up, "VOID", "ABYSS", "SHADOW", "ECLIPSE", "SINGULARITY", "HORIZON", "NIGHT", "DARK", "REAPER", "RAVEN", "NEBULA", "GALAX", "COSMIC", "COSMOS", "ASTRAL", "INFINITE", "ETERNIT", "BLOOD MOON");
        bool kHalo = Has(up, "SERAPH", "ANGEL", "VALKYRIE", "HALO", "DIVINE", "CELESTIAL", "ARCHON", "ONE ABOVE", "ABSOLUTE", "GOD", "SOVEREIGN", "DEITY", "EMPEROR", "IMMORTAL", "MESSIAH", "ALL-SEEING");
        bool kWing = Has(up, "WING", "FEATHER", "SERAPH", "ANGEL", "VALKYRIE", "PHOENIX", "WYRM", "DRAGON", "THUNDERBIRD", "RAVEN");
        bool kRays = Has(up, "SUN", "SOLAR", "ONE ABOVE", "BLADE", "SUPERNOVA", "THOUSAND", "LAST LIGHT", "RADIANT");

        int pairs = level >= 10 ? 3 : level >= 5 ? 2 : level >= 3 ? 1 : 0;
        if (level >= 7 && kWing) pairs = Math.Min(3, pairs + 1);
        if (id.StartsWith("wing", StringComparison.OrdinalIgnoreCase)) pairs = Math.Max(pairs, 3);

        bool halo = diamond || (level >= 6 && kHalo) || level >= 9;
        bool aura = level >= 4;
        bool sparkles = level >= 1;
        bool rays = diamond || (level >= 8 && (kHalo || kRays)) || kRays && level >= 6;
        bool orbit = (kDark && level >= 5) || level >= 10;
        bool fire = diamond || (kFire && level >= 4) || (level >= 10 && id.EndsWith("8", StringComparison.Ordinal));
        bool bolt = diamond || (kBolt && level >= 4) || (level >= 10 && id.EndsWith("5", StringComparison.Ordinal));
        bool rainbow = diamond || (kRainbow && level >= 3) || level >= 10 && id.EndsWith("0", StringComparison.Ordinal);
        bool glitch = diamond || (kGlitch && level >= 4);
        bool shake = diamond || (level >= 10 && kGlitch) || (kGlitch && level >= 8);
        bool shimmer = true;

        return new TitleFxSpec(pairs, halo, aura, rainbow, glitch, shake, bolt, fire, sparkles, rays, orbit, shimmer,
            primary, secondary, Math.Min(1.0, 0.45 + level * 0.06));
    }
}

/// <summary>
/// Draws a title's name with its animated flair (wings, halo, aura, fire, lightning, rainbow, glitch, shake...).
/// One shared ~30 fps clock redraws only the controls that are actually scrolled into view.
/// Performance Mode draws the plain coloured name instead.
/// </summary>
public sealed class TitleFlairControl : FrameworkElement
{
    public static readonly DependencyProperty TitleTextProperty = Reg(nameof(TitleText), typeof(string), string.Empty);
    public static readonly DependencyProperty TitleIdProperty = Reg(nameof(TitleId), typeof(string), string.Empty);
    public static readonly DependencyProperty ColorHexProperty = Reg(nameof(ColorHex), typeof(string), "#FFD700");
    public static readonly DependencyProperty PriceUsdProperty = Reg(nameof(PriceUsd), typeof(double), 0.0);
    public static readonly DependencyProperty DiamondPriceProperty = Reg(nameof(DiamondPrice), typeof(int), 0);
    public static readonly DependencyProperty PerformanceModeProperty = Reg(nameof(PerformanceMode), typeof(bool), false);
    public static readonly DependencyProperty CompactProperty = Reg(nameof(Compact), typeof(bool), false);

    private static DependencyProperty Reg(string name, Type type, object def) =>
        DependencyProperty.Register(name, type, typeof(TitleFlairControl),
            new FrameworkPropertyMetadata(def, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure, OnFxInputChanged));

    public string TitleText { get => (string)GetValue(TitleTextProperty); set => SetValue(TitleTextProperty, value); }
    public string TitleId { get => (string)GetValue(TitleIdProperty); set => SetValue(TitleIdProperty, value); }
    public string ColorHex { get => (string)GetValue(ColorHexProperty); set => SetValue(ColorHexProperty, value); }
    public double PriceUsd { get => (double)GetValue(PriceUsdProperty); set => SetValue(PriceUsdProperty, value); }
    public int DiamondPrice { get => (int)GetValue(DiamondPriceProperty); set => SetValue(DiamondPriceProperty, value); }
    public bool PerformanceMode { get => (bool)GetValue(PerformanceModeProperty); set => SetValue(PerformanceModeProperty, value); }
    /// <summary>Slim, content-sized version for the top bar / profile chips (small wings, no halo).</summary>
    public bool Compact { get => (bool)GetValue(CompactProperty); set => SetValue(CompactProperty, value); }

    private static void OnFxInputChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var c = (TitleFlairControl)d;
        c._spec = null;
        c._ft = null;
    }

    // ------------------------------------------------------------------ shared animation clock
    private static readonly List<WeakReference<TitleFlairControl>> Live = [];
    private static DispatcherTimer? _clock;

    private static void Register(TitleFlairControl c)
    {
        Live.RemoveAll(w => !w.TryGetTarget(out var t) || ReferenceEquals(t, c));
        Live.Add(new WeakReference<TitleFlairControl>(c));
        if (_clock is null)
        {
            _clock = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
            _clock.Tick += (_, _) => Tick();
        }
        if (!_clock.IsEnabled) _clock.Start();
    }

    private static void Unregister(TitleFlairControl c)
    {
        Live.RemoveAll(w => !w.TryGetTarget(out var t) || ReferenceEquals(t, c));
        if (Live.Count == 0) _clock?.Stop();
    }

    private static void Tick()
    {
        for (int i = Live.Count - 1; i >= 0; i--)
        {
            if (!Live[i].TryGetTarget(out var c)) { Live.RemoveAt(i); continue; }
            if (c.WantsAnimation && c.IsOnScreen()) c.InvalidateVisual();
        }
        if (Live.Count == 0) _clock?.Stop();
    }

    private ScrollViewer? _scroll;
    private bool _scrollSearched;
    private TitleFxSpec? _spec;
    private FormattedText? _ft;
    private double _ftSize;

    private bool WantsAnimation => !PerformanceMode && EnsureSpec().HasAnimation;

    private bool IsOnScreen()
    {
        if (!IsVisible || ActualWidth < 1 || ActualHeight < 1) return false;
        if (!_scrollSearched)
        {
            _scrollSearched = true;
            for (DependencyObject? d = this; d is not null; d = VisualTreeHelper.GetParent(d))
                if (d is ScrollViewer sv) { _scroll = sv; break; }
        }
        if (_scroll is null) return true;
        try
        {
            var bounds = TransformToAncestor(_scroll).TransformBounds(new Rect(0, 0, ActualWidth, ActualHeight));
            return bounds.Bottom > 0 && bounds.Top < _scroll.ActualHeight && bounds.Right > 0 && bounds.Left < _scroll.ActualWidth;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    public TitleFlairControl()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => Register(this);
        Unloaded += (_, _) => Unregister(this);
    }

    private TitleFxSpec EnsureSpec()
    {
        _spec ??= TitleFx.For(TitleId, TitleText, PriceUsd, DiamondPrice, ColorHex);
        return _spec.Value;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var s = EnsureSpec();
        if (Compact)
        {
            double span = s.WingPairs > 0 ? 26 : 6;
            var probe = new FormattedText(TitleText ?? string.Empty, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                TitleFace, 11.5, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            double cw = probe.WidthIncludingTrailingWhitespace + 2 * span + 6;
            return new Size(double.IsInfinity(availableSize.Width) ? cw : Math.Min(cw, availableSize.Width), 34);
        }
        double w = double.IsInfinity(availableSize.Width) ? 360 : availableSize.Width;
        double h = s.WingPairs > 0 || s.Halo ? 60 : (s.Fire || s.Lightning || s.Orbit || s.Aura ? 40 : 24);
        return new Size(w, h);
    }

    // ------------------------------------------------------------------ drawing
    private static readonly Geometry FeatherGeo = BuildFeather();
    private static readonly Dictionary<(Color, Color, int), Brush> WingBrushes = [];
    private static readonly (double X, double Y)[] GlowOffsets = [(-1.5, 0), (1.5, 0), (0, -1.5), (0, 1.5)];
    private static readonly Typeface TitleFace = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Black, FontStretches.Normal);

    private static Geometry BuildFeather()
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(0, 0), true, true);
            c.BezierTo(new Point(0.22, -0.55), new Point(0.78, -0.5), new Point(1, 0), true, true);
            c.BezierTo(new Point(0.78, 0.5), new Point(0.22, 0.55), new Point(0, 0), true, true);
        }
        g.Freeze();
        return g;
    }

    private static Brush WingBrush(Color primary, Color secondary, int layer)
    {
        var key = (primary, secondary, layer);
        if (WingBrushes.TryGetValue(key, out var cached)) return cached;
        byte a0 = (byte)(layer == 0 ? 230 : layer == 1 ? 190 : 150);
        var b = new LinearGradientBrush(
            Color.FromArgb(a0, primary.R, primary.G, primary.B),
            Color.FromArgb(40, secondary.R, secondary.G, secondary.B),
            new Point(0, 0.5), new Point(1, 0.5));
        b.Freeze();
        WingBrushes[key] = b;
        return b;
    }

    private void EnsureText(double fontSize, double dpi)
    {
        if (_ft is not null && Math.Abs(_ftSize - fontSize) < 0.05) return;
        _ft = new FormattedText(TitleText ?? string.Empty, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            TitleFace, fontSize, Brushes.White, dpi);
        _ftSize = fontSize;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 30 || h < 12 || string.IsNullOrEmpty(TitleText)) return;

        var s = EnsureSpec();
        bool animate = !PerformanceMode && s.HasAnimation;
        double t = animate ? VariantEffects.Now : 0;
        double k = s.Intensity;
        int seed = (TitleId ?? string.Empty).Length * 31 + (TitleId?.Length > 0 ? TitleId[^1] : 7);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        double wingSpan = Compact ? (s.WingPairs > 0 ? 26 : 6) : (s.WingPairs > 0 ? 24 + 14 * s.WingPairs : 6);
        double fs = Compact ? 11.5 : Math.Clamp((w - 2 * wingSpan - 8) / Math.Max(TitleText.Length * 0.64, 1), 9, 15.5);
        EnsureText(fs, dpi);
        var ft = _ft!;
        double tw = ft.WidthIncludingTrailingWhitespace, th = ft.Height;
        double cx = w / 2, cy = h / 2 + (s.Halo && !Compact ? 4 : 0);
        double tx = cx - tw / 2, ty = cy - th / 2;
        var textRect = new Rect(tx - 5, ty - 2, tw + 10, th + 4);

        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
        int pushed = 1;

        if (!animate)
        {
            // Performance Mode / plain titles: just the coloured name with a soft shadow.
            ft.SetForegroundBrush(VariantEffects.Br(Colors.Black, 0.6));
            dc.DrawText(ft, new Point(tx + 1, ty + 1));
            ft.SetForegroundBrush(VariantEffects.Br(s.Primary, 1.0));
            dc.DrawText(ft, new Point(tx, ty));
            dc.Pop();
            return;
        }

        if (s.Shake)
        {
            int slice = (int)(t * 30);
            dc.PushTransform(new TranslateTransform(
                (VariantEffects.H(slice * 2 + seed) - 0.5) * 3.6 * k,
                (VariantEffects.H(slice * 2 + seed + 1) - 0.5) * 2.6 * k));
            pushed++;
        }

        // ---- behind the text
        if (s.Aura)
        {
            double pulse = 0.55 + 0.45 * VariantEffects.Pulse(t, 0.9);
            var aura = new RadialGradientBrush(
                Color.FromArgb((byte)(130 * pulse * k), s.Primary.R, s.Primary.G, s.Primary.B), Colors.Transparent);
            aura.Freeze();
            dc.DrawEllipse(aura, null, new Point(cx, cy), tw * 0.62 + 34, h * 0.52);
        }
        if (s.Rays)
            VariantEffects.Rays(dc, new Rect(0, 0, w, h), t, s.Secondary, 12, 0.12, 0.35 * k);
        if (s.WingPairs > 0)
            DrawWings(dc, s, cx, cy, tw / 2, t, h);
        if (s.Orbit)
        {
            for (int i = 0; i < 7; i++)
            {
                double a = t * 1.4 + i * Math.PI * 2 / 7;
                double ox = cx + Math.Cos(a) * (tw * 0.55 + 14);
                double oy = cy + Math.Sin(a) * (h * 0.28);
                double depth = 0.5 + 0.5 * Math.Sin(a);
                dc.DrawEllipse(VariantEffects.Br(s.Secondary, 0.35 + 0.65 * depth), null, new Point(ox, oy), 1.2 + 1.2 * depth, 1.2 + 1.2 * depth);
            }
        }
        if (s.Fire)
        {
            var ember = VariantEffects.C(255, 140, 40);
            VariantEffects.Embers(dc, new Rect(tx - 6, 0, tw + 12, h), seed, t, ember, 11, 0.95, true, k);
            VariantEffects.Embers(dc, new Rect(tx - 6, 0, tw + 12, h), seed + 5, t, VariantEffects.C(255, 225, 120), 6, 1.3, true, k);
        }

        // ---- the text itself
        Brush glow = VariantEffects.Br(s.Primary, 0.30);
        foreach (var (gx, gy) in GlowOffsets)
        {
            ft.SetForegroundBrush(glow);
            dc.DrawText(ft, new Point(tx + gx, ty + gy));
        }

        if (s.Glitch && VariantEffects.H((int)(t * 12) + seed) > 0.5)
        {
            ft.SetForegroundBrush(VariantEffects.Br(VariantEffects.C(255, 30, 90), 0.75));
            dc.DrawText(ft, new Point(tx - 3, ty));
            ft.SetForegroundBrush(VariantEffects.Br(VariantEffects.C(0, 240, 255), 0.75));
            dc.DrawText(ft, new Point(tx + 3, ty + 0.5));
        }

        ft.SetForegroundBrush(MainTextBrush(s, tx, ty, tw, th, t));
        dc.DrawText(ft, new Point(tx, ty));

        // ---- in front of the text
        if (s.Halo && !Compact)
            DrawHalo(dc, cx, ty - 2 + Math.Sin(t * 2.0) * 1.5, tw, t, k);
        if (s.Shimmer)
            VariantEffects.Sweep(dc, textRect, t, Colors.White, 2.3, 0.22, 0.55 * k, 0);
        if (s.Lightning)
            DrawLightning(dc, textRect, h, seed, t, s);
        if (s.Sparkles)
            VariantEffects.Sparkles(dc, new Rect(tx - wingSpan * 0.5, 2, tw + wingSpan, h - 4), seed, t, s.Secondary, 8, 1.8, k);

        for (int i = 0; i < pushed; i++) dc.Pop();
    }

    private static Brush MainTextBrush(TitleFxSpec s, double tx, double ty, double tw, double th, double t)
    {
        if (s.Rainbow)
        {
            double off = (t * 90) % Math.Max(tw, 1);
            var rb = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                SpreadMethod = GradientSpreadMethod.Repeat,
                StartPoint = new Point(tx + off, ty),
                EndPoint = new Point(tx + off + Math.Max(tw * 0.8, 40), ty + th * 0.2)
            };
            for (int i = 0; i <= 6; i++)
                rb.GradientStops.Add(new GradientStop(VariantEffects.Hue(i / 6.0), i / 6.0));
            rb.Freeze();
            return rb;
        }

        var bright = Color.FromRgb(
            (byte)(s.Primary.R + (255 - s.Primary.R) * 0.7),
            (byte)(s.Primary.G + (255 - s.Primary.G) * 0.7),
            (byte)(s.Primary.B + (255 - s.Primary.B) * 0.7));
        double shift = (t * 70) % Math.Max(tw, 1);
        var gb = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            SpreadMethod = GradientSpreadMethod.Repeat,
            StartPoint = new Point(tx + shift, ty),
            EndPoint = new Point(tx + shift + Math.Max(tw * 0.9, 40), ty + th * 0.3)
        };
        gb.GradientStops.Add(new GradientStop(s.Primary, 0.0));
        gb.GradientStops.Add(new GradientStop(bright, 0.5));
        gb.GradientStops.Add(new GradientStop(s.Primary, 1.0));
        gb.Freeze();
        return gb;
    }

    private static void DrawWings(DrawingContext dc, TitleFxSpec s, double cx, double cy, double halfTextW, double t, double h)
    {
        for (int p = 0; p < s.WingPairs; p++)
        {
            double scale = 1.0 - p * 0.2;
            double baseLen = h * 0.62 * scale;
            double anchorOff = halfTextW + 2 + p * 3;
            const int feathers = 6;
            for (int side = -1; side <= 1; side += 2)
            {
                double ax = cx + side * anchorOff, ay = cy + 1;
                for (int i = 0; i < feathers; i++)
                {
                    double f = i / (double)(feathers - 1);
                    double flap = Math.Sin(t * 3.4 + p * 0.8 + f * 0.5) * (7 + 5 * p) * (1 - 0.4 * f);
                    double ang = -68 + f * 100 + p * 9 + flap;
                    double len = baseLen * (0.52 + 0.48 * Math.Sin(Math.PI * (0.12 + 0.88 * f)));
                    double deg = side > 0 ? ang : 180 - ang;

                    var m = new Matrix();
                    m.Scale(len, len * 0.34);
                    m.Rotate(deg);
                    m.Translate(ax, ay);

                    Brush fill = s.Rainbow
                        ? VariantEffects.Br(VariantEffects.Hue(t * 0.35 + f * 0.5 + p * 0.15), 0.6)
                        : WingBrush(s.Primary, s.Secondary, p);
                    dc.PushTransform(new MatrixTransform(m));
                    dc.DrawGeometry(fill, null, FeatherGeo);
                    dc.Pop();
                }
            }
        }
    }

    private static void DrawHalo(DrawingContext dc, double cx, double y, double tw, double t, double k)
    {
        double rx = Math.Clamp(tw * 0.22, 22, 70);
        var gold = VariantEffects.C(255, 226, 110);
        double pulse = 0.65 + 0.35 * VariantEffects.Pulse(t, 1.4);
        dc.DrawEllipse(null, VariantEffects.Pn(gold, 0.35 * pulse * k, 7), new Point(cx, y), rx, 5.5);
        dc.DrawEllipse(null, VariantEffects.Pn(gold, 0.95 * pulse, 2.6), new Point(cx, y), rx, 5.5);
        dc.DrawEllipse(null, VariantEffects.Pn(Colors.White, 0.9, 1.0), new Point(cx, y), rx, 5.5);
        for (int i = 0; i < 6; i++)
        {
            double a = t * 2.2 + i * Math.PI / 3;
            dc.DrawEllipse(VariantEffects.Br(Colors.White, 0.9), null, new Point(cx + Math.Cos(a) * rx, y + Math.Sin(a) * 5.5), 1.3, 1.3);
        }
    }

    private static void DrawLightning(DrawingContext dc, Rect r, double h, int seed, double t, TitleFxSpec s)
    {
        int slice = (int)(t * 9);
        for (int b = 0; b < 3; b++)
        {
            if (VariantEffects.H(slice * 3 + b + seed) < 0.45) continue;
            double x = r.X + VariantEffects.H(slice + b * 17 + seed) * r.Width;
            var prev = new Point(x, 0);
            var glowPen = VariantEffects.Pn(s.Secondary, 0.4, 4.0);
            var corePen = VariantEffects.Pn(Colors.White, 0.95, 1.3);
            for (int seg = 1; seg <= 6; seg++)
            {
                var next = new Point(
                    Math.Clamp(prev.X + (VariantEffects.H(slice * 7 + b * 5 + seg + seed) - 0.5) * 16, r.X - 6, r.Right + 6),
                    h * seg / 6.0);
                dc.DrawLine(glowPen, prev, next);
                dc.DrawLine(corePen, prev, next);
                prev = next;
            }
        }
    }
}
