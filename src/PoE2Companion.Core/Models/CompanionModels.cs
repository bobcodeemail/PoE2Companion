namespace PoE2Companion.Core.Models;

public enum ItemRarity
{
    Unknown,
    Normal,
    Magic,
    Rare,
    Unique,
    Currency,
    Gem,
    DivinationCard,
    Quest
}

public enum ModKind
{
    Explicit,
    Implicit,
    Crafted,
    Fractured,
    Enchant,
    Rune,
    Desecrated,
    Pseudo
}

public sealed record ParsedMod(
    string RawText,
    string NormalizedTemplate,
    ModKind Kind,
    IReadOnlyList<double> Values,
    bool SelectedByDefault = true);

public sealed record WeaponDpsInfo(
    double PhysicalDps,
    double ElementalDps,
    double ChaosDps,
    double TotalDps,
    double AttacksPerSecond,
    double? CriticalHitChance);

public sealed record DefenceInfo(
    int? Armour,
    int? Evasion,
    int? EnergyShield,
    int? BlockChance,
    int? Spirit);

public sealed record ParsedItem(
    string RawText,
    string ItemClass,
    ItemRarity Rarity,
    string Name,
    string BaseType,
    int? ItemLevel,
    int? Quality,
    int? StackSize,
    int? MaxStackSize,
    int? WaystoneTier,
    int? GemLevel,
    int SocketCount,
    bool IsCorrupted,
    bool IsUnidentified,
    bool IsMirrored,
    WeaponDpsInfo? WeaponDps,
    DefenceInfo? Defences,
    IReadOnlyList<ParsedMod> Mods)
{
    public string DisplayTitle =>
        string.IsNullOrWhiteSpace(Name) || Name.Equals(BaseType, StringComparison.OrdinalIgnoreCase)
            ? BaseType
            : $"{Name} — {BaseType}";
}

public sealed record RegexPreset(
    string Id,
    string Name,
    string Category,
    string Pattern,
    DateTimeOffset UpdatedAtUtc);

public sealed record ChatMacro(
    string Id,
    string Label,
    string CommandText,
    string HotkeyGesture,
    bool Enabled);

public sealed record HotkeyBinding(
    string ActionId,
    string DisplayName,
    string Gesture,
    bool OnlyWhenGameFocused = true);

public sealed record EconomyRate(
    string Name,
    string Category,
    double ExaltedValue,
    double DivineValue,
    double ChaosValue,
    double? Change24hPercent,
    DateTimeOffset FetchedAtUtc,
    string? IconUrl = null,
    IReadOnlyList<double>? SparklinePercentPoints = null)
{
    public override string ToString() => Name;
}

public sealed record CurrencyCrossRate(
    string TargetName,
    string? TargetIconUrl,
    double PerOneSelected,
    double ForSelectedAmount,
    double OneTargetInSelected)
{
    public string PerOneDisplay => FormatRate(PerOneSelected);
    public string ForAmountDisplay => FormatRate(ForSelectedAmount);
    public string InverseDisplay => FormatRate(OneTargetInSelected);

    private static string FormatRate(double v) => v switch
    {
        <= 0 => "—",
        >= 1000 => $"{v:N0}",
        >= 10 => $"{v:0.##}",
        >= 1 => $"{v:0.###}",
        _ => $"{v:0.####}"
    };
}

public sealed record TradeListing(
    string ListingId,
    string ItemName,
    double PriceAmount,
    string PriceCurrency,
    string AccountName,
    DateTimeOffset IndexedAtUtc,
    int? ItemLevel,
    bool IsCorrupted);

public sealed record PriceCheckResult(
    string QueryId,
    string TradeUrl,
    int TotalMatches,
    IReadOnlyList<TradeListing> Listings,
    string? SuggestedRangeText,
    string? ErrorMessage);

public sealed record TradeStatEntry(
    string Id,
    string Text,
    string Type,
    string NormalizedPattern);

public sealed record TradeStatFilterSpec(
    string StatId,
    double? Min,
    double? Max);

public sealed record PriceCheckSearchOptions(
    bool MatchExactBaseType,
    bool UseItemLevelFilter,
    int? MinItemLevel,
    bool UseWeaponDpsFilter,
    double? MinWeaponDps,
    bool? CorruptedFilter, // null = Any, true = Corrupted Only, false = Uncorrupted Only
    IReadOnlyList<TradeStatFilterSpec> StatFilters);

public sealed record PriceCheckHistoryItem(
    long Id,
    string ItemTitle,
    string BaseType,
    string Rarity,
    string SuggestedPrice,
    string TradeUrl,
    DateTimeOffset CheckedAtUtc);

public sealed record ZoneChangeEvent(
    DateTimeOffset Timestamp,
    string AreaName,
    int? AreaLevel,
    string RawLine);

public sealed record SpeedrunSplit(
    string ZoneName,
    TimeSpan SplitTime,
    TimeSpan? PersonalBestTime)
{
    public TimeSpan? Delta => PersonalBestTime is { } pb ? SplitTime - pb : null;
}

public sealed record AppSettings(
    string League,
    string? ClientLogPath,
    bool EnableGlobalHotkeys,
    bool EnableHudOverlay,
    bool AutoHideHudWhenUnfocused,
    string PriceCheckHotkey,
    string RegexOverlayHotkey,
    string HudToggleHotkey,
    string OcrScanHotkey,
    string WellOfSoulsHotkey = "Alt+U",
    string RitualScanHotkey = "Alt+R",
    string Theme = "Velvet Sunset",
    string OverlayToggleHotkey = "Shift+Space",
    double OverlayOpacity = 1.0,
    bool AlwaysOnTopOverlay = true,
    string GitHubRepo = "bobcodeemail/PoE2Companion",
    string? GitHubToken = null,
    bool AutoCheckUpdates = true,
    bool AutoInstallUpdates = false,
    bool EnableSnowOverlay = false,
    double AudioVolume = 0.85,
    bool EnableCelebrationAnimations = true,
    bool PerformanceMode = false)
{
    public static AppSettings Default => new(
        League: "Standard",
        ClientLogPath: null,
        EnableGlobalHotkeys: true,
        EnableHudOverlay: true,
        AutoHideHudWhenUnfocused: true,
        PriceCheckHotkey: "Ctrl+D",
        RegexOverlayHotkey: "Ctrl+Shift+R",
        HudToggleHotkey: "Ctrl+Shift+H",
        OcrScanHotkey: "Alt+W",
        WellOfSoulsHotkey: "Alt+U",
        RitualScanHotkey: "Alt+R",
        Theme: "Velvet Sunset",
        OverlayToggleHotkey: "Shift+Space",
        OverlayOpacity: 1.0,
        AlwaysOnTopOverlay: true,
        GitHubRepo: "bobcodeemail/PoE2Companion",
        GitHubToken: null,
        AutoCheckUpdates: true,
        AutoInstallUpdates: false,
        EnableSnowOverlay: false,
        AudioVolume: 0.85,
        EnableCelebrationAnimations: true,
        PerformanceMode: false);
}

public sealed record GitHubReleaseInfo(
    string TagName,
    string ReleaseName,
    string HtmlUrl,
    string? AssetName,
    string? AssetApiUrl,
    string? AssetBrowserDownloadUrl,
    long AssetSizeBytes,
    string ReleaseNotes,
    DateTimeOffset PublishedAtUtc);

public sealed record UpdateCheckResult(
    string CurrentVersion,
    bool IsUpdateAvailable,
    GitHubReleaseInfo? LatestRelease,
    string StatusMessage,
    string? ErrorMessage = null);
