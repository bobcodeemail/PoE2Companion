using System.Collections.Concurrent;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.Controls;

/// <summary>
/// Animated, variant-specific visual effects drawn straight into the reel's DrawingContext.
/// Every variant combines a few cheap primitives (sparkles, sweeps, rays, rings, embers, cracks, glitch bars, glows)
/// with its own palette so each one reads differently at a glance. Turned off by Performance Mode.
/// </summary>
internal static class VariantEffects
{
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static readonly ConcurrentDictionary<uint, Brush> BrushCache = new();
    private static readonly ConcurrentDictionary<(uint Argb, int Tenths), Pen> Pens = new();
    private static readonly ConcurrentDictionary<CaseItemVariant, Color> Accents = new();

    public static double Now => Clock.Elapsed.TotalSeconds;

    // ---------------------------------------------------------------- palette helpers
    internal static Color C(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    internal static Color AccentOf(CaseItemVariant v) => Accents.GetOrAdd(v, static variant =>
    {
        try { return (Color)ColorConverter.ConvertFromString(CaseItemVariantPresentation.Accent(variant)); }
        catch { return Color.FromRgb(255, 215, 0); }
    });

    /// <summary>Fully saturated colour for a hue in turns (1.0 == one full rotation).</summary>
    internal static Color Hue(double turns)
    {
        double h = (turns - Math.Floor(turns)) * 6.0;
        int i = (int)h;
        double f = h - i;
        byte up = (byte)(255 * f), down = (byte)(255 * (1 - f));
        return i switch
        {
            0 => Color.FromRgb(255, up, 0),
            1 => Color.FromRgb(down, 255, 0),
            2 => Color.FromRgb(0, 255, up),
            3 => Color.FromRgb(0, down, 255),
            4 => Color.FromRgb(up, 0, 255),
            _ => Color.FromRgb(255, 0, down)
        };
    }

    internal static Brush Br(Color c, double alpha)
    {
        byte a = (byte)(Math.Clamp(alpha, 0, 1) * 15 + 0.5);          // 16 alpha levels keeps the cache tiny
        uint key = ((uint)(a * 17) << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
        return BrushCache.GetOrAdd(key, static k =>
        {
            var b = new SolidColorBrush(Color.FromArgb((byte)(k >> 24), (byte)(k >> 16), (byte)(k >> 8), (byte)k));
            b.Freeze();
            return b;
        });
    }

    internal static Pen Pn(Color c, double alpha, double thickness)
    {
        byte a = (byte)(Math.Clamp(alpha, 0, 1) * 15 + 0.5);
        uint key = ((uint)(a * 17) << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
        int tenths = (int)Math.Round(thickness * 10);
        return Pens.GetOrAdd((key, tenths), static k =>
        {
            var brush = new SolidColorBrush(Color.FromArgb((byte)(k.Argb >> 24), (byte)(k.Argb >> 16), (byte)(k.Argb >> 8), (byte)k.Argb));
            brush.Freeze();
            var pen = new Pen(brush, k.Tenths / 10.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            pen.Freeze();
            return pen;
        });
    }

    internal static double H(int n)
    {
        double s = Math.Sin(n * 12.9898 + 78.233) * 43758.5453;
        return s - Math.Floor(s);
    }

    internal static double Pulse(double t, double speed, double phase = 0) =>
        0.5 + 0.5 * Math.Sin((t * speed + phase) * Math.PI * 2.0);

    // ---------------------------------------------------------------- public entry point
    /// <param name="intensity">0.7 while spinning, 1.0 for the card that landed.</param>
    public static void Draw(DrawingContext dc, Rect r, CaseReelCard card, int seed, double t, double intensity)
    {
        var primary = card.PrimaryVariant;
        if (primary == CaseItemVariant.Normal) return;

        dc.PushClip(new RectangleGeometry(r, 6, 6));
        try
        {
            Dispatch(dc, r, primary, seed, t, intensity);

            // Stacked variants: add a lighter flourish in each extra variant's own colour.
            int extras = 0;
            foreach (var v in card.AllVariants)
            {
                if (v == primary) continue;
                Sparkles(dc, r, seed + 31 * (extras + 1), t, AccentOf(v), 4, 1.3, intensity * 0.8);
                if (++extras >= 2) break;
            }
        }
        finally
        {
            dc.Pop();
        }
    }

    internal static void Dispatch(DrawingContext dc, Rect r, CaseItemVariant v, int seed, double t, double k)
    {
        switch (v)
        {
            case CaseItemVariant.Glitter:
                Wash(dc, r, C(255, 183, 197), 0.10 * k);
                Sparkles(dc, r, seed, t, C(255, 214, 224), 11, 1.9, k);
                Sparkles(dc, r, seed + 7, t, C(255, 255, 255), 5, 2.6, k);
                Glow(dc, r, t, C(255, 150, 175), 0.9, 0.55 * k);
                break;

            case CaseItemVariant.Shiny:
                Wash(dc, r, C(56, 232, 255), 0.07 * k);
                Sweep(dc, r, t, C(255, 255, 255), 1.5, 0.30, 0.85 * k, 0);
                Sparkles(dc, r, seed, t, C(150, 245, 255), 5, 2.2, k);
                Glow(dc, r, t, C(56, 232, 255), 1.6, 0.75 * k);
                break;

            case CaseItemVariant.Foil:
                Wash(dc, r, C(200, 210, 225), 0.12 * k);
                Sweep(dc, r, t, C(245, 248, 255), 1.9, 0.38, 0.8 * k, 0);
                Sweep(dc, r, t + 0.9, C(170, 185, 205), 1.9, 0.20, 0.55 * k, 0);
                Glow(dc, r, t, C(210, 220, 235), 1.0, 0.55 * k);
                break;

            case CaseItemVariant.Pearlescent:
                Wash(dc, r, Hue(t * 0.12), 0.16 * k);
                Sweep(dc, r, t, C(255, 245, 255), 2.2, 0.34, 0.6 * k, 0);
                Sparkles(dc, r, seed, t, Hue(t * 0.12 + 0.33), 6, 1.5, k);
                Glow(dc, r, t, Hue(t * 0.20 + 0.5), 0.8, 0.6 * k);
                break;

            case CaseItemVariant.Holographic:
                Rainbow(dc, r, t, 0.34 * k, 0.45);
                Sweep(dc, r, t, C(255, 255, 255), 1.3, 0.28, 0.75 * k, 0);
                Sparkles(dc, r, seed, t, C(255, 255, 255), 6, 2.4, k);
                Glow(dc, r, t, Hue(t * 0.6), 1.2, 0.9 * k);
                break;

            case CaseItemVariant.MetaBreak:
                Wash(dc, r, C(255, 30, 86), (0.10 + 0.14 * Pulse(t, 3.0)) * k);
                Rings(dc, r, t, C(255, 60, 100), 3, 0.9, true, k);
                Cracks(dc, r, seed, t, C(255, 235, 240), 4, k);
                GlitchBars(dc, r, seed, t, k);
                Glow(dc, r, t, C(255, 30, 86), 3.2, 1.0 * k);
                break;

            case CaseItemVariant.BlackIce:
                Wash(dc, r, C(20, 60, 110), 0.22 * k);
                Stars(dc, r, seed, t, C(200, 240, 255), 12, k);
                Cracks(dc, r, seed, t, C(200, 240, 255), 3, 0.6 * k);
                Sweep(dc, r, t, C(190, 235, 255), 2.4, 0.22, 0.5 * k, 0);
                Glow(dc, r, t, C(56, 232, 255), 1.1, 0.8 * k);
                break;

            case CaseItemVariant.Magma:
                Wash(dc, r, C(255, 70, 0), (0.10 + 0.12 * Pulse(t, 1.6)) * k);
                Embers(dc, r, seed, t, C(255, 150, 30), 12, 0.7, true, k);
                Glow(dc, r, t, C(255, 90, 20), 2.0, 0.9 * k);
                break;

            case CaseItemVariant.Frostburn:
            {
                double p = Pulse(t, 0.9);
                Wash(dc, r, C(70, 190, 255), 0.16 * p * k);
                Wash(dc, r, C(255, 110, 20), 0.16 * (1 - p) * k);
                Stars(dc, r, seed, t, C(190, 235, 255), 7, k);
                Embers(dc, r, seed + 3, t, C(255, 140, 40), 8, 0.8, true, k);
                Glow(dc, r, t, p > 0.5 ? C(90, 205, 255) : C(255, 120, 30), 1.8, 0.85 * k);
                break;
            }

            case CaseItemVariant.Fractured:
                Wash(dc, r, C(255, 190, 60), 0.07 * k);
                Cracks(dc, r, seed, t, C(255, 214, 120), 6, k);
                Sweep(dc, r, t, C(255, 220, 140), 1.7, 0.18, 0.6 * k, 0);
                Glow(dc, r, t, C(255, 170, 40), 1.4, 0.7 * k);
                break;

            case CaseItemVariant.Desecrated:
                Wash(dc, r, C(70, 200, 90), (0.08 + 0.10 * Pulse(t, 1.1)) * k);
                Embers(dc, r, seed, t, C(150, 80, 220), 10, 0.45, true, k);
                Rings(dc, r, t, C(120, 230, 120), 2, 0.5, true, 0.7 * k);
                Glow(dc, r, t, C(110, 220, 110), 1.0, 0.75 * k);
                break;

            case CaseItemVariant.Enlightened:
                Wash(dc, r, C(255, 225, 120), 0.10 * k);
                Rays(dc, r, t, C(255, 232, 140), 10, 0.10, 0.55 * k);
                Sparkles(dc, r, seed, t, C(255, 245, 190), 7, 1.8, k);
                Glow(dc, r, t, C(255, 215, 90), 1.2, 0.9 * k);
                break;

            case CaseItemVariant.Void:
                Wash(dc, r, C(5, 0, 15), 0.35 * k);
                Rings(dc, r, t, C(150, 70, 255), 4, 0.7, false, k);
                Stars(dc, r, seed, t, C(190, 140, 255), 5, 0.8 * k);
                Glow(dc, r, t, C(130, 50, 230), 1.0, 0.85 * k);
                break;

            case CaseItemVariant.Dark:
                Wash(dc, r, C(0, 0, 0), 0.38 * k);
                Embers(dc, r, seed, t, C(150, 90, 230), 6, 0.35, false, 0.8 * k);
                Glow(dc, r, t, C(110, 60, 200), 0.6, 0.8 * k);
                break;

            case CaseItemVariant.Glitch:
                GlitchBars(dc, r, seed, t, 1.15 * k);
                Sweep(dc, r, t, C(0, 255, 230), 0.9, 0.16, 0.65 * k, 0);
                Sweep(dc, r, t + 0.4, C(255, 0, 200), 0.9, 0.16, 0.65 * k, 0);
                Glow(dc, r, t, Pulse(t, 6.0) > 0.5 ? C(0, 255, 230) : C(255, 0, 200), 6.0, 0.9 * k);
                break;

            case CaseItemVariant.Omnipotent:
                Rainbow(dc, r, t, 0.22 * k, 0.8);
                Rays(dc, r, t, C(255, 255, 255), 12, 0.22, 0.6 * k);
                Sparkles(dc, r, seed, t, C(255, 255, 255), 9, 2.2, k);
                Glow(dc, r, t, Hue(t * 0.5), 1.4, 1.0 * k);
                break;

            case CaseItemVariant.Mythic:
                Wash(dc, r, C(255, 40, 200), (0.10 + 0.10 * Pulse(t, 1.8)) * k);
                Embers(dc, r, seed, t, C(255, 120, 230), 12, 0.9, true, k);
                Rays(dc, r, t, C(255, 190, 90), 8, 0.14, 0.45 * k);
                Sparkles(dc, r, seed, t, C(255, 225, 120), 6, 2.0, k);
                Glow(dc, r, t, Pulse(t, 1.0) > 0.5 ? C(255, 60, 220) : C(255, 205, 80), 2.0, 1.0 * k);
                break;

            case CaseItemVariant.Primordial:
                Wash(dc, r, C(0, 160, 120), 0.14 * k);
                Rings(dc, r, t, C(70, 255, 190), 3, 0.8, true, k);
                Embers(dc, r, seed, t, C(120, 255, 150), 10, 0.8, true, k);
                Sweep(dc, r, t, C(120, 255, 210), 1.6, 0.22, 0.55 * k, 0);
                Glow(dc, r, t, C(40, 230, 170), 1.5, 0.95 * k);
                break;

            case CaseItemVariant.OneAboveAll:
                Wash(dc, r, C(255, 255, 255), (0.10 + 0.22 * Pulse(t, 2.4)) * k);
                Rays(dc, r, t, C(255, 250, 220), 16, 0.35, 0.8 * k);
                Rings(dc, r, t, C(255, 240, 170), 3, 1.1, true, k);
                Sparkles(dc, r, seed, t, C(255, 255, 255), 12, 3.0, k);
                Glow(dc, r, t, C(255, 225, 110), 2.4, 1.0 * k);
                break;

            case CaseItemVariant.ImagineDying:
                Rainbow(dc, r, t, (0.20 + 0.25 * Pulse(t, 7.0)) * k, 1.6);
                GlitchBars(dc, r, seed, t, 1.2 * k);
                Cracks(dc, r, seed, t, Hue(t * 2.0), 5, k);
                Sparkles(dc, r, seed, t, C(255, 255, 255), 8, 3.4, k);
                Glow(dc, r, t, Hue(t * 1.4), 5.0, 1.0 * k);
                break;

            case CaseItemVariant.Galaxy:
                Wash(dc, r, C(25, 10, 70), 0.42 * k);
                Rays(dc, r, t, C(130, 110, 255), 6, 0.05, 0.35 * k);
                Stars(dc, r, seed, t, C(255, 255, 255), 16, k);
                Rings(dc, r, t, C(170, 90, 255), 2, 0.35, true, 0.7 * k);
                Glow(dc, r, t, Pulse(t, 0.5) > 0.5 ? C(110, 130, 255) : C(200, 90, 255), 1.0, 0.9 * k);
                break;

            default:
                // Any future variant still gets a tasteful accent glow + sparkles.
                var accent = AccentOf(v);
                Sparkles(dc, r, seed, t, accent, 6, 1.8, k);
                Glow(dc, r, t, accent, 1.2, 0.8 * k);
                break;
        }
    }

    // ---------------------------------------------------------------- primitives
    internal static void Wash(DrawingContext dc, Rect r, Color c, double alpha)
    {
        if (alpha <= 0.01) return;
        dc.DrawRectangle(Br(c, alpha), null, r);
    }

    /// <summary>Pulsing layered outline that reads as a soft glow.</summary>
    internal static void Glow(DrawingContext dc, Rect r, double t, Color c, double speed, double strength)
    {
        double p = 0.55 + 0.45 * Pulse(t, speed);
        double a = Math.Clamp(strength * p, 0, 1);
        var inner = new Rect(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
        dc.DrawRoundedRectangle(null, Pn(c, a * 0.28, 7), inner, 6, 6);
        dc.DrawRoundedRectangle(null, Pn(c, a * 0.55, 4), inner, 6, 6);
        dc.DrawRoundedRectangle(null, Pn(c, a, 1.8), inner, 6, 6);
    }

    internal static void Sparkles(DrawingContext dc, Rect r, int seed, double t, Color c, int count, double speed, double k)
    {
        for (int i = 0; i < count; i++)
        {
            double x = r.X + 5 + H(seed * 31 + i * 7 + 1) * (r.Width - 10);
            double y = r.Y + 5 + H(seed * 17 + i * 13 + 2) * (r.Height - 10);
            double tw = Pulse(t, speed * (0.6 + H(i + seed) * 0.8), H(i * 3 + seed));
            tw = tw * tw * tw;                                   // sharp twinkle
            double a = tw * k;
            if (a < 0.08) continue;
            double s = 1.5 + 3.5 * tw;
            var pen = Pn(c, a, 1.1);
            dc.DrawLine(pen, new Point(x - s, y), new Point(x + s, y));
            dc.DrawLine(pen, new Point(x, y - s), new Point(x, y + s));
            dc.DrawEllipse(Br(Color.FromRgb(255, 255, 255), a), null, new Point(x, y), 1.1, 1.1);
        }
    }

    internal static void Stars(DrawingContext dc, Rect r, int seed, double t, Color c, int count, double k)
    {
        for (int i = 0; i < count; i++)
        {
            double x = r.X + 3 + H(seed * 13 + i * 5 + 3) * (r.Width - 6);
            double y = r.Y + 3 + H(seed * 29 + i * 11 + 4) * (r.Height - 6);
            double tw = Pulse(t, 0.7 + H(i + seed * 3) * 1.4, H(i * 7 + seed));
            double rad = 0.7 + 1.5 * H(i + 9);
            dc.DrawEllipse(Br(c, (0.25 + 0.75 * tw) * k), null, new Point(x, y), rad, rad);
        }
    }

    internal static void Sweep(DrawingContext dc, Rect r, double t, Color c, double period, double width, double alpha, double skew)
    {
        if (alpha <= 0.02) return;
        double w = r.Width * width;
        double phase = (t / period) - Math.Floor(t / period);
        double cx = r.X - w + phase * (r.Width + w * 2);
        var brush = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(cx - w, r.Y),
            EndPoint = new Point(cx + w, r.Y + r.Height * 0.55)
        };
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 0.0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * Math.Clamp(alpha, 0, 1)), c.R, c.G, c.B), 0.5));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1.0));
        brush.Freeze();
        dc.DrawRectangle(brush, null, r);
    }

    internal static void Rainbow(DrawingContext dc, Rect r, double t, double alpha, double speed)
    {
        if (alpha <= 0.02) return;
        byte a = (byte)(255 * Math.Clamp(alpha, 0, 1));
        double off = (t * speed * r.Width) % (r.Width * 2);
        var brush = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            SpreadMethod = GradientSpreadMethod.Repeat,
            StartPoint = new Point(r.X + off, r.Y),
            EndPoint = new Point(r.X + off + r.Width, r.Bottom)
        };
        for (int i = 0; i <= 6; i++)
        {
            var hc = Hue(i / 6.0);
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(a, hc.R, hc.G, hc.B), i / 6.0));
        }
        brush.Freeze();
        dc.DrawRectangle(brush, null, r);
    }

    internal static void Rays(DrawingContext dc, Rect r, double t, Color c, int count, double rotSpeed, double alpha)
    {
        if (alpha <= 0.02) return;
        var center = new Point(r.X + r.Width / 2, r.Y + r.Height * 0.42);
        double len = r.Width + r.Height;
        double rot = t * rotSpeed * Math.PI * 2;
        for (int i = 0; i < count; i++)
        {
            double a = rot + i * (Math.PI * 2 / count);
            var pen = Pn(c, alpha * (0.5 + 0.5 * Pulse(t, 1.2, i / (double)count)), 2.2);
            dc.DrawLine(pen, center, new Point(center.X + Math.Cos(a) * len, center.Y + Math.Sin(a) * len));
        }
    }

    internal static void Rings(DrawingContext dc, Rect r, double t, Color c, int count, double speed, bool expanding, double k)
    {
        var center = new Point(r.X + r.Width / 2, r.Y + r.Height * 0.45);
        double maxR = Math.Max(r.Width, r.Height) * 0.75;
        for (int i = 0; i < count; i++)
        {
            double phase = (t * speed + i / (double)count) % 1.0;
            double p = expanding ? phase : 1.0 - phase;
            double a = (expanding ? 1.0 - phase : phase) * k;
            dc.DrawEllipse(null, Pn(c, a, 1.6), center, maxR * p, maxR * p);
        }
    }

    internal static void Embers(DrawingContext dc, Rect r, int seed, double t, Color c, int count, double speed, bool rising, double k)
    {
        for (int i = 0; i < count; i++)
        {
            double phase = (t * speed * (0.6 + H(i + seed) * 0.8) + H(i * 5 + seed)) % 1.0;
            double x = r.X + 4 + H(seed * 19 + i * 3 + 5) * (r.Width - 8) + Math.Sin(t * 2 + i) * 3;
            double y = rising ? r.Bottom - phase * r.Height : r.Y + phase * r.Height;
            double a = Math.Sin(phase * Math.PI) * k;
            double rad = 1.0 + 1.6 * H(i + 17);
            dc.DrawEllipse(Br(c, a), null, new Point(x, y), rad, rad);
        }
    }

    internal static void Cracks(DrawingContext dc, Rect r, int seed, double t, Color c, int count, double k)
    {
        for (int i = 0; i < count; i++)
        {
            double flicker = Pulse(t, 1.4 + H(i + seed) * 2.5, H(i * 11 + seed));
            if (flicker < 0.25) continue;
            var pen = Pn(c, flicker * k, 1.1);
            double x = r.X + H(seed * 7 + i * 3 + 6) * r.Width;
            double y = r.Y + H(seed * 5 + i * 9 + 7) * r.Height * 0.4;
            var p = new Point(x, y);
            for (int s = 0; s < 4; s++)
            {
                var q = new Point(
                    Math.Clamp(p.X + (H(seed + i * 13 + s * 3) - 0.5) * r.Width * 0.5, r.X, r.Right),
                    Math.Min(r.Bottom, p.Y + r.Height * (0.15 + 0.12 * H(i + s))));
                dc.DrawLine(pen, p, q);
                p = q;
            }
        }
    }

    internal static void GlitchBars(DrawingContext dc, Rect r, int seed, double t, double k)
    {
        int slice = (int)Math.Floor(t * 14);
        for (int i = 0; i < 4; i++)
        {
            double roll = H(slice * 7 + i * 3 + seed);
            if (roll < 0.35) continue;
            double y = r.Y + H(slice + i * 5 + seed) * (r.Height - 6);
            double h = 2 + H(slice * 3 + i) * 6;
            double shift = (H(slice * 5 + i + seed) - 0.5) * 14;
            var col = i % 2 == 0 ? C(255, 0, 90) : C(0, 255, 240);
            dc.DrawRectangle(Br(col, 0.5 * k), null, new Rect(r.X + shift, y, r.Width, h));
        }
    }
}
