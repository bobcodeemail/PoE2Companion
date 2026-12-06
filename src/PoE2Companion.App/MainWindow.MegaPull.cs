using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App;

/// <summary>
/// "Mega pull" cinematic that plays BEFORE the existing star cutscene + reveal for high-rarity pulls:
/// the screen blacks out, letterbox bars slide in, a vignette heartbeat speeds up while ominous lines appear,
/// then the pull's name is SLAMMED onto the screen with shake, light rays and a white flash.
/// Click anywhere to skip. Disabled by Performance Mode.
/// </summary>
public partial class MainWindow
{
    private Grid? _megaOverlay;
    private Border? _megaBackdrop;
    private Border? _megaVignette;
    private Border? _megaTopBar;
    private Border? _megaBottomBar;
    private Border? _megaFlash;
    private Canvas? _megaRays;
    private TextBlock? _megaTitle;
    private TextBlock? _megaSub;
    private ScaleTransform? _megaTitleScale;
    private TranslateTransform? _megaShake;
    private readonly Random _megaRng = new();
    private bool _megaSkip;
    private bool _megaPlaying;
    private int _megaToken;

    /// <summary>Every variant from MetaBreak upward gets its own build-up lines and slam tagline.</summary>
    private sealed record MegaScript(string[] Lines, string Tagline);

    private static MegaScript MegaScriptFor(CaseItemVariant v) => v switch
    {
        CaseItemVariant.MetaBreak => new(
            ["THE FABRIC OF REALITY TEARS", "SOMETHING IS BREAKING THROUGH", "THE GAME CAN'T CONTAIN IT", "ERROR  ERROR  ERROR", "THE ODDS HAVE SHATTERED", "REALITY GIVES WAY"],
            "REALITY HAS BEEN BROKEN"),
        CaseItemVariant.Void => new(
            ["THE LIGHT GOES OUT", "SOMETHING HUNGERS", "THE EMPTINESS LOOKS BACK", "SILENCE FALLS", "THE ABYSS OPENS WIDE", "IT HAS ARRIVED"],
            "THE ABYSS ANSWERED"),
        CaseItemVariant.Dark => new(
            ["SHADOWS CRAWL ACROSS THE SCREEN", "THE TORCHES GUTTER", "A COLD HAND ON YOUR SHOULDER", "DARKNESS WHISPERS YOUR NAME", "NO LIGHT CAN SAVE YOU", "NIGHT FALLS"],
            "CLAIMED BY THE NIGHT"),
        CaseItemVariant.Glitch => new(
            ["SYSTEM ERROR", "UNEXPECTED VALUE DETECTED", "REROUTING PROBABILITY", "INTEGER OVERFLOW", "THE CODE IS BREAKING", "REBOOTING REALITY"],
            "THE SYSTEM COULD NOT CONTAIN IT"),
        CaseItemVariant.Omnipotent => new(
            ["POWER BEYOND MEASURE GATHERS", "NOTHING CAN STAND AGAINST THIS", "THE HEAVENS HOLD THEIR BREATH", "ALL THINGS BOW", "ABSOLUTE AUTHORITY", "OMNIPOTENCE AWAKENS"],
            "ALL POWER. ALL AT ONCE."),
        CaseItemVariant.Mythic => new(
            ["AN ANCIENT LEGEND STIRS", "BARDS WILL SING OF THIS", "FIRE ROARS ACROSS THE AGES", "MYTH BECOMES REAL", "THE GODS STOP TO WATCH", "THE LEGEND IS TRUE"],
            "A LEGEND MADE REAL"),
        CaseItemVariant.Primordial => new(
            ["BEFORE TIME, THERE WAS THIS", "THE FIRST EMBERS IGNITE", "CREATION ITSELF TREMBLES", "THE EARTH REMEMBERS", "THE BEGINNING RETURNS", "THE ORIGIN AWAKENS"],
            "OLDER THAN TIME ITSELF"),
        CaseItemVariant.OneAboveAll => new(
            ["A SINGLE POINT OF LIGHT", "EVERYTHING ELSE FADES AWAY", "EVERY OTHER PULL IS DUST", "THE ONE THAT RULES THEM ALL", "KNEEL", "THERE CAN BE ONLY ONE"],
            "NOTHING STANDS ABOVE THIS"),
        CaseItemVariant.ImagineDying => new(
            ["THIS ISN'T SUPPOSED TO HAPPEN", "THE COLORS ARE BREAKING", "YOUR HEART IS RACING", "DON'T BLINK", "IMAGINE GETTING THIS", "NO WAY"],
            "YOU WILL NEVER SEE THIS AGAIN"),
        CaseItemVariant.Galaxy => new(
            ["THE STARS ALIGN", "A NEBULA BLOOMS", "WORLDS COLLIDE", "THE COSMOS HOLDS ITS BREATH", "A NEW GALAXY IS BORN", "ENDLESS AND ETERNAL"],
            "THE UNIVERSE ITSELF PULLED"),
        _ => new(
            ["SOMETHING STIRS...", "THE AIR TREMBLES", "IT'S COMING", "BRACE YOURSELF", "HERE IT COMES", "NOW"],
            "A RARE PULL")
    };

    private static string MegaTitleFor(CaseItemVariant variant, string rarityLabel) =>
        variant == CaseItemVariant.Normal
            ? rarityLabel.ToUpperInvariant()
            : Regex.Replace(variant.ToString(), "(?<=[a-z])(?=[A-Z])", " ").ToUpperInvariant();

    private static string MegaSpaced(string text) =>
        string.Join("   ", text.ToUpperInvariant().Split(' ').Select(word => string.Join(" ", word.ToCharArray())));

    /// <summary>Largest font size (up to <paramref name="desired"/>) at which the text still fits ~90% of the window width.</summary>
    private static double MegaFit(string text, double width, double desired) =>
        Math.Clamp(Math.Min(desired, width * 0.9 / (Math.Max(text.Length, 1) * 0.66)), 13, 64);

    private static Color MegaBlend(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    private static Duration MegaMs(double ms) => new(TimeSpan.FromMilliseconds(ms));

    private bool EnsureMegaOverlay()
    {
        if (_megaOverlay is not null) return true;
        if (SolCutsceneOverlay?.Parent is not Panel host) return false;

        _megaOverlay = new Grid { Visibility = Visibility.Collapsed, ClipToBounds = true, Cursor = Cursors.Hand };
        Panel.SetZIndex(_megaOverlay, 48);
        Grid.SetRowSpan(_megaOverlay, 2);
        _megaOverlay.MouseLeftButtonDown += (_, _) => _megaSkip = true;

        _megaBackdrop = new Border { Background = Brushes.Black, Opacity = 0 };
        _megaVignette = new Border { Opacity = 0, IsHitTestVisible = false };

        _megaShake = new TranslateTransform();
        var content = new Grid { RenderTransform = _megaShake, IsHitTestVisible = false };
        _megaRays = new Canvas { IsHitTestVisible = false };
        _megaTitleScale = new ScaleTransform(1, 1);
        _megaTitle = new TextBlock
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            FontWeight = FontWeights.Black,
            FontSize = 110,
            Opacity = 0,
            TextWrapping = TextWrapping.NoWrap,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = _megaTitleScale
        };
        _megaSub = new TextBlock
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            FontWeight = FontWeights.Bold,
            FontSize = 32,
            Foreground = Brushes.White,
            Opacity = 0
        };
        content.Children.Add(_megaRays);
        content.Children.Add(_megaTitle);
        content.Children.Add(_megaSub);

        _megaTopBar = new Border { Background = Brushes.Black, Height = 0, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        _megaBottomBar = new Border { Background = Brushes.Black, Height = 0, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
        _megaFlash = new Border { Background = Brushes.White, Opacity = 0, IsHitTestVisible = false };

        _megaOverlay.Children.Add(_megaBackdrop);
        _megaOverlay.Children.Add(_megaVignette);
        _megaOverlay.Children.Add(content);
        _megaOverlay.Children.Add(_megaTopBar);
        _megaOverlay.Children.Add(_megaBottomBar);
        _megaOverlay.Children.Add(_megaFlash);
        host.Children.Add(_megaOverlay);
        return true;
    }

    /// <summary>Delay that shakes the content a little every ~30 ms and ends early when the player clicks to skip.</summary>
    private async Task MegaDelay(int ms, double shake)
    {
        int elapsed = 0;
        while (elapsed < ms && !_megaSkip)
        {
            int slice = Math.Min(32, ms - elapsed);
            _megaShake!.X = (_megaRng.NextDouble() * 2 - 1) * shake;
            _megaShake.Y = (_megaRng.NextDouble() * 2 - 1) * shake;
            await Task.Delay(slice);
            elapsed += slice;
        }
        if (_megaShake is not null)
        {
            _megaShake.X = 0;
            _megaShake.Y = 0;
        }
    }

    private void MegaSpawnRays(double w, double h, Color accent, int count)
    {
        double cx = w / 2, cy = h / 2, len = Math.Sqrt(w * w + h * h);
        var accentBrush = new SolidColorBrush(accent);
        accentBrush.Freeze();
        for (int i = 0; i < count; i++)
        {
            double angle = i / (double)count * Math.PI * 2 + (_megaRng.NextDouble() - 0.5) * 0.12;
            var line = new Line
            {
                X1 = cx, Y1 = cy, X2 = cx, Y2 = cy,
                Stroke = i % 3 == 0 ? Brushes.White : accentBrush,
                StrokeThickness = 2 + _megaRng.NextDouble() * 5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Opacity = 0.95,
                IsHitTestVisible = false
            };
            _megaRays!.Children.Add(line);
            double dur = 380 + _megaRng.NextDouble() * 360;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            line.BeginAnimation(Line.X2Property, new DoubleAnimation(cx, cx + Math.Cos(angle) * len, MegaMs(dur)) { EasingFunction = ease });
            line.BeginAnimation(Line.Y2Property, new DoubleAnimation(cy, cy + Math.Sin(angle) * len, MegaMs(dur)) { EasingFunction = ease });
            line.BeginAnimation(OpacityProperty, new DoubleAnimation(0.95, 0, MegaMs(dur + 320)));
        }
    }

    private async Task PlayMegaPullIntroAsync(Color accent, string title, MegaScript script, bool ultra)
    {
        if (_megaPlaying || !EnsureMegaOverlay()) return;
        _megaPlaying = true;
        _megaSkip = false;
        int token = ++_megaToken;

        try
        {
            var overlay = _megaOverlay!;
            double w = (overlay.Parent as FrameworkElement)?.ActualWidth is > 100 ? ((FrameworkElement)overlay.Parent).ActualWidth : Math.Max(ActualWidth, 900);
            double h = (overlay.Parent as FrameworkElement)?.ActualHeight is > 100 ? ((FrameworkElement)overlay.Parent).ActualHeight : Math.Max(ActualHeight, 560);
            Color hot = MegaBlend(accent, Colors.White, 0.35);

            // Reset everything from any previous run.
            _megaRays!.Children.Clear();
            foreach (var el in new UIElement[] { _megaBackdrop!, _megaVignette!, _megaTitle!, _megaSub!, _megaFlash! })
            {
                el.BeginAnimation(OpacityProperty, null);
                el.Opacity = 0;
            }
            _megaTopBar!.BeginAnimation(HeightProperty, null);
            _megaBottomBar!.BeginAnimation(HeightProperty, null);
            _megaTopBar.Height = 0;
            _megaBottomBar.Height = 0;
            _megaTitleScale!.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _megaTitleScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            _megaTitleScale.ScaleX = 1;
            _megaTitleScale.ScaleY = 1;

            _megaVignette!.Background = new RadialGradientBrush
            {
                RadiusX = 0.85,
                RadiusY = 0.85,
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(Colors.Transparent, 0.42),
                    new GradientStop(Color.FromArgb(235, accent.R, accent.G, accent.B), 1.0)
                }
            };
            _megaTitle!.Foreground = new SolidColorBrush(hot);
            _megaTitle.Effect = new DropShadowEffect { Color = accent, BlurRadius = 46, ShadowDepth = 0, Opacity = 1 };
            _megaTitle.FontSize = Math.Clamp(w * 0.92 / (Math.Max(title.Length, 6) * 0.68), 54, 132);
            _megaSub!.Margin = new Thickness(0);
            _megaSub.Effect = new DropShadowEffect { Color = accent, BlurRadius = 18, ShadowDepth = 0, Opacity = 0.9 };

            overlay.Visibility = Visibility.Visible;

            // 1. Blackout + cinematic letterbox bars
            var bars = new DoubleAnimation(0, h * 0.13, MegaMs(380)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            _megaBackdrop!.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 0.97, MegaMs(260)));
            _megaTopBar.BeginAnimation(HeightProperty, bars);
            _megaBottomBar.BeginAnimation(HeightProperty, bars);
            await MegaDelay(320, 0);

            // 2. Heartbeat build-up: the pulses get faster, the shake and text get bigger
            var lines = script.Lines;
            int beats = ultra ? 10 : 7;
            double baseGap = ultra ? 540 : 470;
            for (int i = 0; i < beats && !_megaSkip; i++)
            {
                double p = beats == 1 ? 1 : i / (double)(beats - 1);

                _megaSub.Text = MegaSpaced(lines[Math.Min(lines.Length - 1, i * lines.Length / beats)]);
                _megaSub.FontSize = MegaFit(_megaSub.Text, w, 26 + 26 * p);
                _megaSub.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1.0, MegaMs(120)));

                _megaVignette.BeginAnimation(OpacityProperty,
                    new DoubleAnimation(0.10, 0.35 + 0.60 * p, MegaMs(140)) { AutoReverse = true });

                if (i >= beats - 2) MegaSpawnRays(w, h, accent, ultra ? 14 : 10);

                await MegaDelay((int)(baseGap * (1.0 - 0.64 * p)), 2 + 16 * p);
            }

            if (!_megaSkip)
            {
                // 3. The slam: pre-flash, name smashes in from huge, violent shake, ray burst
                _megaSub.BeginAnimation(OpacityProperty, new DoubleAnimation(0, MegaMs(80)));
                _megaFlash!.BeginAnimation(OpacityProperty, new DoubleAnimation(0.95, 0, MegaMs(220)));
                _megaTitle.Text = title;
                _megaTitle.Opacity = 1;
                var slam = new DoubleAnimation(ultra ? 5.5 : 4.2, 1.0, MegaMs(ultra ? 440 : 340))
                {
                    EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.7 }
                };
                _megaTitleScale.BeginAnimation(ScaleTransform.ScaleXProperty, slam);
                _megaTitleScale.BeginAnimation(ScaleTransform.ScaleYProperty, slam);
                _megaVignette.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, 0.55, MegaMs(900)));
                MegaSpawnRays(w, h, accent, ultra ? 48 : 32);
                await MegaDelay(ultra ? 440 : 340, ultra ? 48 : 30);

                // 4. Hold: rarity label fades in under the name while the shake dies down
                _megaSub.Text = MegaSpaced(script.Tagline);
                _megaSub.FontSize = MegaFit(_megaSub.Text, w, 32);
                _megaSub.Margin = new Thickness(0, _megaTitle.FontSize * 1.9, 0, 0);
                _megaSub.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, MegaMs(220)));
                if (ultra) MegaSpawnRays(w, h, accent, 24);
                await MegaDelay(ultra ? 1150 : 800, ultra ? 10 : 6);
            }

            // 5. Finale: the name punches through the screen on a white flash and the item pop-up bursts in right behind it.
            // The overlay stays up while the flash fades, so the pop-up visibly erupts out of the animation.
            if (_megaTitle.Opacity > 0)
            {
                var punch = new DoubleAnimation(_megaTitleScale.ScaleX, 2.6, MegaMs(240)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
                _megaTitleScale.BeginAnimation(ScaleTransform.ScaleXProperty, punch);
                _megaTitleScale.BeginAnimation(ScaleTransform.ScaleYProperty, punch);
                _megaTitle.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, MegaMs(240)));
            }
            _megaSub.BeginAnimation(OpacityProperty, new DoubleAnimation(_megaSub.Opacity, 0, MegaMs(120)));
            _megaFlash!.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, MegaMs(130)));
            await Task.Delay(135);
            // Animations hold their end value, so fade these out explicitly (a plain assignment would be ignored)
            // otherwise the black backdrop would stay on top of the pop-up.
            _megaBackdrop!.BeginAnimation(OpacityProperty, new DoubleAnimation(_megaBackdrop.Opacity, 0, MegaMs(240)));
            _megaVignette!.BeginAnimation(OpacityProperty, new DoubleAnimation(_megaVignette.Opacity, 0, MegaMs(240)));
            _megaTopBar.BeginAnimation(HeightProperty, null);
            _megaBottomBar.BeginAnimation(HeightProperty, null);
            _megaTopBar.Height = 0;
            _megaBottomBar.Height = 0;
            MegaSpawnRays(w, h, accent, 36);                                  // last ray burst keeps firing as the pop-up appears
            _megaFlash.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, MegaMs(520)));

            // Collapse the overlay once the flash has faded (unless a newer intro started in the meantime).
            _ = Dispatcher.InvokeAsync(async () =>
            {
                await Task.Delay(900);
                if (token == _megaToken && !_megaPlaying)
                {
                    _megaRays!.Children.Clear();
                    overlay.Visibility = Visibility.Collapsed;
                }
            });
        }
        catch (Exception ex)
        {
            PoE2Companion.App.Services.CrashLog.Write("PlayMegaPullIntroAsync", ex);
            if (_megaOverlay is not null) _megaOverlay.Visibility = Visibility.Collapsed;
        }
        finally
        {
            _megaPlaying = false;
        }
    }
}
