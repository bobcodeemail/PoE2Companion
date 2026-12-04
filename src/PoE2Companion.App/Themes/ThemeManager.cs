using System.Windows;

namespace PoE2Companion.App.Themes;

public sealed record AppThemeOption(string Name, string ResourceFile, string Description)
{
    public override string ToString() => Name;
}

public static class ThemeManager
{
    public static IReadOnlyList<AppThemeOption> AvailableThemes { get; } =
    [
        new("Velvet Sunset", "Themes/VelvetSunsetTheme.xaml", "Deep violet to plum & burgundy gradient with neon magenta and lavender accents"),
        new("Antigravity", "Themes/AntigravityTheme.xaml", "Matte carbon-black and neutral graphite dark theme (Antigravity IDE)"),
        new("Wraeclast Obsidian", "Themes/WraeclastObsidianTheme.xaml", "Classic dark charcoal with warm antique PoE gold accents"),
        new("Abyssal Emerald", "Themes/AbyssalEmeraldTheme.xaml", "Deep abyssal jade-slate with luminous emerald & teal highlights"),
        new("Monochrome Light", "Themes/MonochromeLightTheme.xaml", "Crisp white light mode with sharp black accents and high-contrast controls")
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
        var dict = new ResourceDictionary
        {
            Source = new Uri(option.ResourceFile, UriKind.Relative)
        };

        var merged = app.Resources.MergedDictionaries;
        if (merged.Count > 0)
            merged[0] = dict;
        else
            merged.Add(dict);
    }
}
