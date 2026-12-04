using System.Windows;
using System.Windows.Media;

namespace PoE2Companion.App.Themes;

public sealed record AppThemeOption(string Name, string ResourceFile, string Description, bool HasSnowAnimation = false)
{
    public override string ToString() => Name;
}

public static class ThemeManager
{
    public static IReadOnlyList<AppThemeOption> AvailableThemes { get; } =
    [
        new("Velvet Sunset", "Themes/VelvetSunsetTheme.xaml", "Deep violet to plum & burgundy gradient with neon magenta and lavender accents"),
        new("Antigravity", "Themes/AntigravityTheme.xaml", "Matte carbon-black and neutral graphite dark theme (Antigravity IDE)"),
        new("Midnight Snow", "Themes/MidnightSnowTheme.xaml", "Deep matte midnight-black theme with gently drifting animated snow particles", HasSnowAnimation: true),
        new("Wraeclast Obsidian", "Themes/WraeclastObsidianTheme.xaml", "Classic dark charcoal with warm antique PoE gold accents"),
        new("Abyssal Emerald", "Themes/AbyssalEmeraldTheme.xaml", "Deep abyssal jade-slate with luminous emerald & teal highlights"),
        new("Monochrome Light", "Themes/MonochromeLightTheme.xaml", "Crisp white light mode with sharp black accents and high-contrast controls"),
        // 5 Brand-New Season 3 Themes
        new("Arctic Black Ice", "dynamic:black_ice", "Crystalline Siege Black Ice glacier cyan & deep permafrost navy with frost glow", HasSnowAnimation: true),
        new("Cyberpunk Neon", "dynamic:cyberpunk", "High-voltage midnight indigo with electric magenta & neon cyan synthwave accents"),
        new("Crimson Bloodmoon", "dynamic:bloodmoon", "Dark obsidian crimson & scarlet bloodmoon aura with ember gold highlights"),
        new("Royal Gold Vault", "dynamic:royal_gold", "Ultra-luxury matte jet-black with 24K liquid gold & champagne accents"),
        new("Solar Eclipse", "dynamic:solar_eclipse", "Deep volcanic charcoal with blazing solar orange & amber supernova highlights")
    ];

    public static AppThemeOption ResolveTheme(string? name) =>
        AvailableThemes.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? AvailableThemes[0];

    public static void ApplyTheme(string? themeName)
    {
        var app = Application.Current;
        if (app is null)
            return;

        var option = ResolveTheme(themeName);
        ResourceDictionary dict = option.ResourceFile.StartsWith("dynamic:", StringComparison.OrdinalIgnoreCase)
            ? BuildDynamicTheme(option.ResourceFile[8..])
            : new ResourceDictionary { Source = new Uri(option.ResourceFile, UriKind.Relative) };

        var merged = app.Resources.MergedDictionaries;
        if (merged.Count > 0)
            merged[0] = dict;
        else
            merged.Add(dict);
    }

    private static ResourceDictionary BuildDynamicTheme(string key) => key switch
    {
        "black_ice" => BuildPalette(
            bgDark: "#07131E", bgSurface: "#0B1D2E", bgElevated: "#122C42", border: "#245A7A",
            accent: "#38E8FF", accentHover: "#7AF3FF", secondary: "#93C5FD",
            grad1: "#071422", grad2: "#0B2438", grad3: "#091828",
            btn1: "#0284C7", btn2: "#06B6D4", selected: "#124262"),
        "cyberpunk" => BuildPalette(
            bgDark: "#0B081B", bgSurface: "#140F2D", bgElevated: "#1F1744", border: "#4F2D7F",
            accent: "#FF2A85", accentHover: "#FF5CA2", secondary: "#00F5FF",
            grad1: "#0D0824", grad2: "#1C0E3B", grad3: "#120A2A",
            btn1: "#FF1E56", btn2: "#7C3AED", selected: "#3B1868"),
        "bloodmoon" => BuildPalette(
            bgDark: "#14070A", bgSurface: "#1F0B10", bgElevated: "#2F1119", border: "#6E2331",
            accent: "#FF3B5C", accentHover: "#FF6B84", secondary: "#FBBF24",
            grad1: "#18060A", grad2: "#2C0B14", grad3: "#1B070B",
            btn1: "#DC2626", btn2: "#991B1B", selected: "#5C1422"),
        "royal_gold" => BuildPalette(
            bgDark: "#0B0A08", bgSurface: "#14120E", bgElevated: "#211D15", border: "#5E4D28",
            accent: "#FFD700", accentHover: "#FFE85C", secondary: "#FDE68A",
            grad1: "#0D0B07", grad2: "#1C170D", grad3: "#110E09",
            btn1: "#D97706", btn2: "#B45309", selected: "#473712"),
        _ => BuildPalette( // solar_eclipse
            bgDark: "#120B08", bgSurface: "#1D120D", bgElevated: "#2D1C14", border: "#6E3F24",
            accent: "#FF7A1A", accentHover: "#FF9E52", secondary: "#FACC15",
            grad1: "#160C07", grad2: "#29140A", grad3: "#190E08",
            btn1: "#EA580C", btn2: "#D97706", selected: "#572811")
    };

    private static SolidColorBrush B(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private static ResourceDictionary BuildPalette(
        string bgDark, string bgSurface, string bgElevated, string border,
        string accent, string accentHover, string secondary,
        string grad1, string grad2, string grad3,
        string btn1, string btn2, string selected)
    {
        var d = new ResourceDictionary();
        d["BgDark"] = B(bgDark);
        d["BgSurface"] = B(bgSurface);
        d["BgElevated"] = B(bgElevated);
        d["BorderSubtle"] = B(border);
        d["AccentGold"] = B(accent);
        d["AccentGoldHover"] = B(accentHover);
        d["AccentLavender"] = B(secondary);
        d["TextPrimary"] = B("#F8FAFC");
        d["TextMuted"] = B("#A8B5C8");
        d["SuccessGreen"] = B("#4ADE80");
        d["WarnRed"] = B("#FB7185");

        d[SystemColors.WindowBrushKey] = B(bgSurface);
        d[SystemColors.WindowTextBrushKey] = B("#F8FAFC");
        d[SystemColors.ControlBrushKey] = B(bgElevated);
        d[SystemColors.ControlTextBrushKey] = B("#F8FAFC");
        d[SystemColors.HighlightBrushKey] = B(selected);
        d[SystemColors.HighlightTextBrushKey] = B("#FFFFFF");
        d[SystemColors.InactiveSelectionHighlightBrushKey] = B(bgElevated);
        d[SystemColors.InactiveSelectionHighlightTextBrushKey] = B("#F8FAFC");

        var appGrad = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            [
                new GradientStop((Color)ColorConverter.ConvertFromString(grad1), 0.0),
                new GradientStop((Color)ColorConverter.ConvertFromString(grad2), 0.52),
                new GradientStop((Color)ColorConverter.ConvertFromString(grad3), 1.0)
            ]
        };
        appGrad.Freeze();
        d["AppGradientBg"] = appGrad;
        d["SidebarGradientBg"] = appGrad;
        d["OverlayGradientBg"] = appGrad;

        var btnGrad = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0),
            GradientStops =
            [
                new GradientStop((Color)ColorConverter.ConvertFromString(btn1), 0.0),
                new GradientStop((Color)ColorConverter.ConvertFromString(btn2), 1.0)
            ]
        };
        btnGrad.Freeze();
        d["PrimaryButtonGradient"] = btnGrad;

        d["CardGlassBg"] = B(bgSurface);
        d["InputGlassBg"] = B(bgDark);
        d["InputFocusBg"] = B(bgElevated);
        d["BgInput"] = B(bgDark);
        d["SidebarCardBg"] = B(bgSurface);
        d["SidebarCardBorder"] = B(border);

        d["GridBg"] = B(bgDark);
        d["GridHeaderBg"] = B(bgElevated);
        d["GridHeaderBorder"] = B(border);
        d["GridLineH"] = B(border);
        d["GridLineV"] = B(bgElevated);
        d["GridRowEven"] = B(bgDark);
        d["GridRowOdd"] = B(bgSurface);
        d["RowSelectedBg"] = B(selected);
        d["RowSelectedInactiveBg"] = B(bgElevated);
        d["RowHoverBg"] = B(bgElevated);

        d["TextSelectionBg"] = B(accent);
        d["CheckBoxBg"] = B(bgDark);
        d["CheckBoxCheckedBg"] = B(accent);
        d["CheckBoxCheckedBorder"] = B(accentHover);

        d["ComboBg"] = B(bgSurface);
        d["ComboOpenBg"] = B(bgElevated);
        d["ComboItemBg"] = B(bgSurface);
        d["PopupBg"] = B(bgDark);
        d["ToolTipBg"] = B(bgDark);

        d["ScrollTrackBg"] = B(bgDark);
        d["ScrollThumbBg"] = B(border);
        d["ScrollThumbHoverBg"] = B(accent);

        d["ButtonBg"] = B(bgElevated);
        d["ButtonHoverBg"] = B(selected);
        d["PrimaryButtonBorder"] = B(accentHover);
        d["TabInactiveBg"] = B(bgSurface);
        d["TabSelectedBg"] = B(selected);

        d["CraftCardBg"] = B(bgDark);
        d["CraftHeaderBg"] = B(bgSurface);
        d["CraftHeaderHoverBg"] = B(bgElevated);
        d["CraftHeaderDivider"] = B(border);
        d["CraftFooterBg"] = B(bgSurface);
        d["CraftRowDivider"] = B(border);
        d["CraftRowHoverBg"] = B(bgElevated);
        d["CraftRowExpandedBg"] = B(selected);
        d["CraftSubPanelBg"] = B(bgDark);
        d["CraftSubPanelBorder"] = B(border);
        d["CraftPillBg"] = B(bgElevated);
        d["CraftPillBorder"] = B(border);
        d["CraftPillHoverBg"] = B(selected);
        d["CraftActiveBadgeBg"] = B(selected);
        d["CraftTierPillBg"] = B("#164E3B");
        d["CraftTierPillFg"] = B("#A7F3D0");
        d["CraftLevelPillBg"] = B(bgElevated);
        d["CraftLevelPillFg"] = B("#E2E8F0");
        d["CraftChancePillBg"] = B(selected);
        d["CraftCountPillBg"] = B(selected);
        d["WosOverlayCardBg"] = B(bgSurface);
        d["WosTierBadgeBg"] = B(selected);

        return d;
    }
}
