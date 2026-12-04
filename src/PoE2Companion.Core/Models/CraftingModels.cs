namespace PoE2Companion.Core.Models;

public sealed record Poe2DbItemCategory(
    string Slug,
    string DisplayName,
    string Group)
{
    public string Url => $"https://poe2db.tw/us/{Slug}#ModifiersCalc";
    public override string ToString() => $"{Group} — {DisplayName}";
}

public sealed record Poe2DbCategoryGroup(
    string GroupName,
    IReadOnlyList<Poe2DbItemCategory> Items);

public enum Poe2DbModPool
{
    Base,
    Desecrated,
    Essence,
    PerfectEssence,
    Corrupted,
    SpecialCurrency
}

public sealed record Poe2DbModifier(
    string Id,
    string Name,
    string AffixKind, // "Prefix", "Suffix", "Corrupted", "Mod"
    Poe2DbModPool Pool,
    string PoolLabel, // "Base", "Desecrated", "Ulaman", "Amanamu", "Kurgal", "Essence", "Perfect Essence", "Corrupted", "Thrud's Might", etc.
    int Tier,
    int RequiredLevel,
    int Weight,
    string ModFamily,
    string DisplayText,
    string NormalizedPattern,
    IReadOnlyList<string> Tags,
    string? SourceCurrency = null,
    bool RemovesRandomMod = false,
    string SectionKey = "normal",
    string SectionTitle = "Base");

public sealed record Poe2DbBaseItemType(
    string Name,
    string Slug,
    string? IconUrl,
    int RequiredLevel,
    string PropertiesSummary,
    string RequirementsText,
    string ImplicitMod)
{
    public string Url => string.IsNullOrWhiteSpace(Slug)
        ? "https://poe2db.tw/us/Modifiers"
        : $"https://poe2db.tw/us/{Slug}";

    public string DisplayLabel => RequiredLevel > 0
        ? $"{Name} (Lvl {RequiredLevel})"
        : Name;

    public bool HasImplicit => !string.IsNullOrWhiteSpace(ImplicitMod);
    public bool HasProperties => !string.IsNullOrWhiteSpace(PropertiesSummary);

    public override string ToString() => DisplayLabel;
}

public sealed record Poe2DbItemClassDataset(
    string Slug,
    string DisplayName,
    string SourceUrl,
    DateTimeOffset FetchedAtUtc,
    IReadOnlyList<Poe2DbModifier> Modifiers,
    IReadOnlyList<Poe2DbBaseItemType>? BaseItems = null);

public enum CraftingMethod
{
    ExaltedOrAugment,
    GreaterExalted,
    PerfectExalted,
    ChaosOrb,
    AlchemyOrTransmute,
    DesecrateGnawed,
    DesecratePreserved,
    DesecrateAncient,
    DesecratedExclusivesOnly,
    EssenceGuaranteed,
    VaalCorruption
}

public sealed record CraftingMethodOption(
    CraftingMethod Method,
    string DisplayName,
    string Description,
    int? MaxItemLevel,
    int MinModLevelFloor,
    bool IsThreeChoiceReveal,
    bool IsDeterministic)
{
    public override string ToString() => DisplayName;
}

public enum CraftingOmenFilter
{
    None,
    SinistralPrefixesOnly,
    DextralSuffixesOnly,
    HomogenisingMatchExistingTags,
    SovereignUlaman,
    LiegeAmanamu,
    BlackbloodedKurgal
}

public sealed record CraftingOmenOption(
    CraftingOmenFilter Filter,
    string DisplayName)
{
    public override string ToString() => DisplayName;
}

public sealed record CraftingPreviewRequest(
    int ItemLevel,
    CraftingMethodOption Method,
    CraftingOmenOption Omen,
    bool UseAbyssalEchoesReroll,
    bool ExcludeExistingModFamilies,
    IReadOnlySet<string> ExistingModFamilies,
    IReadOnlySet<string> ExistingModTags,
    string SearchFilter = "");

public sealed record CraftingOutcomeRow(
    Poe2DbModifier Mod,
    bool IsBlockedByExisting,
    double SingleRollProbability,
    double ThreeChoiceProbability,
    double EchoesProbability)
{
    public string TierBadge => Mod.Tier > 0 ? $"T{Mod.Tier}" : "—";
    public string WeightDisplay => Mod.Pool is Poe2DbModPool.Essence or Poe2DbModPool.PerfectEssence
        ? (Mod.RemovesRandomMod ? "Guaranteed (-1)" : "Guaranteed")
        : Mod.Weight.ToString("N0");

    public string SingleRollPercent => IsBlockedByExisting
        ? "Blocked"
        : Mod.Pool is Poe2DbModPool.Essence or Poe2DbModPool.PerfectEssence
            ? "100%"
            : $"{SingleRollProbability * 100:0.00}%";

    public string ThreeChoicePercent => IsBlockedByExisting
        ? "Blocked"
        : Mod.Pool is Poe2DbModPool.Essence or Poe2DbModPool.PerfectEssence
            ? "—"
            : $"{ThreeChoiceProbability * 100:0.0}%";

    public string EchoesPercent => IsBlockedByExisting
        ? "Blocked"
        : Mod.Pool is Poe2DbModPool.Essence or Poe2DbModPool.PerfectEssence
            ? "—"
            : $"{EchoesProbability * 100:0.0}%";

    public string TagsDisplay => string.Join(", ", Mod.Tags);
    public string SourceDisplay => !string.IsNullOrWhiteSpace(Mod.SourceCurrency) ? Mod.SourceCurrency : Mod.PoolLabel;
}

public sealed record CraftingTagBadge(
    string Label,
    string BackgroundHex,
    string ForegroundHex);

/// <summary>
/// One expandable modifier family row inside a currency Prefix or Suffix card (like poe2db's grouped mod rows).
/// </summary>
public sealed record CraftingFamilyGroup(
    string ModFamily,
    string TopDisplayText,
    string? SourceCurrencyLabel,
    bool IsBlockedByExisting,
    bool IsDeterministic,
    int TierCount,
    int MaxRequiredLevel,
    int CombinedWeight,
    double CombinedSingleRollProbability,
    double CombinedThreeChoiceProbability,
    IReadOnlyList<CraftingTagBadge> TagBadges,
    IReadOnlyList<CraftingOutcomeRow> Tiers)
{
    public string TierCountBadge => TierCount.ToString();
    public string LevelBadge => MaxRequiredLevel.ToString();
    public string PrimaryChanceBadge => IsBlockedByExisting
        ? "BLK"
        : IsDeterministic
            ? "100%"
            : CombinedSingleRollProbability >= 0.1
                ? $"{CombinedSingleRollProbability * 100:0.0}%"
                : $"{CombinedSingleRollProbability * 100:0.00}%";

    public string WeightSummary => IsDeterministic
        ? (Tiers.Any(t => t.Mod.RemovesRandomMod) ? "Guaranteed (-1 mod)" : "Guaranteed")
        : $"W:{CombinedWeight:N0} · 1-roll {CombinedSingleRollProbability * 100:0.00}% · 3-pick {CombinedThreeChoiceProbability * 100:0.0}%";
}

/// <summary>
/// One half (Prefix or Suffix) of a currency section card.
/// </summary>
public sealed record CraftingAffixColumn(
    string SectionKey,
    string SectionTitle,
    string AffixKind,
    string HeaderTitle,
    bool IsDeterministic,
    int TotalWeight,
    int MaxRequiredLevel,
    int TotalModCount,
    int EligibleModCount,
    int BlockedFamilyCount,
    double AffixPoolShareProbability,
    IReadOnlyList<CraftingFamilyGroup> Families)
{
    public bool HasItems => Families.Count > 0;
    public string FooterWeightText => IsDeterministic
        ? $"{EligibleModCount} crafts"
        : $"W: {TotalWeight:N0} ({AffixPoolShareProbability * 100:0.#}%)";
    public string FooterLevelBadge => MaxRequiredLevel > 0 ? MaxRequiredLevel.ToString() : "—";
    public string FooterCountBadge => EligibleModCount.ToString();
}

/// <summary>
/// A complete currency block (e.g. Base, Thrud's Might, Desecrated Modifiers, Essence, Perfect Essence, Vaal Corrupted)
/// rendered with Prefix on the left and Suffix on the right.
/// </summary>
public sealed record CraftingCurrencySection(
    string SectionKey,
    string SectionTitle,
    string Subtitle,
    bool IsTwoColumnAffix,
    CraftingAffixColumn LeftColumn,
    CraftingAffixColumn RightColumn)
{
    public bool HasRightColumn => IsTwoColumnAffix && RightColumn.HasItems;
    public bool HasLeftColumn => LeftColumn.HasItems;
}

public sealed record CraftingPreviewReport(
    Poe2DbItemClassDataset Dataset,
    CraftingPreviewRequest Request,
    bool IsValidCombination,
    string? ValidationWarning,
    int TotalPoolWeight,
    int PrefixWeight,
    int SuffixWeight,
    int EligibleCount,
    int BlockedCount,
    int MatchingFilterCount,
    int MatchingFilterWeight,
    double MatchingFilterSingleRollChance,
    double MatchingFilterThreeChoiceChance,
    IReadOnlyList<CraftingOutcomeRow> Rows);

public sealed record CraftingBoardReport(
    Poe2DbItemClassDataset Dataset,
    CraftingPreviewRequest Request,
    bool IsValidCombination,
    string? ValidationWarning,
    int TotalVisibleSections,
    int TotalEligibleMods,
    int BlockedFamiliesCount,
    int BaseTotalWeight,
    int BasePrefixWeight,
    int BaseSuffixWeight,
    double FilterMatchBaseSingleRollChance,
    IReadOnlyList<CraftingCurrencySection> Sections);

public sealed record SimulatedCraftResult(
    string Headline,
    IReadOnlyList<CraftingOutcomeRow> RolledOutcomes);

/// <summary>
/// A prefix or suffix currently present on the virtual item in the Crafting Simulator.
/// </summary>
public sealed record SimulatedItemMod(
    string InstanceId,
    Poe2DbModifier Modifier,
    string AddedVia,
    IReadOnlyList<CraftingTagBadge> TagBadges)
{
    public string TierBadge => Modifier.Tier > 0 ? $"T{Modifier.Tier}" : "—";
    public string AffixKind => Modifier.AffixKind;
    public string DisplayText => Modifier.DisplayText;
    public string SourceSummary => $"{TierBadge} · i{Modifier.RequiredLevel} · {AddedVia}";
}

public sealed record CraftingSimulatorRequest(
    int ItemLevel,
    CraftingMethodOption OrbFloor,
    CraftingOmenOption Omen,
    IReadOnlyList<SimulatedItemMod> SelectedMods,
    string SearchFilter = "",
    int MaxPrefixes = 3,
    int MaxSuffixes = 3);

public sealed record CraftingSimulatorReport(
    Poe2DbItemClassDataset Dataset,
    CraftingSimulatorRequest Request,
    int PrefixCount,
    int SuffixCount,
    int MaxPrefixes,
    int MaxSuffixes,
    bool PrefixesFull,
    bool SuffixesFull,
    bool IsItemFull,
    IReadOnlySet<string> ActiveItemTags,
    string SlotStatusSummary,
    string? ValidationWarning,
    int RemainingBaseWeight,
    int RemainingBasePrefixWeight,
    int RemainingBaseSuffixWeight,
    double FilterMatchRemainingBaseChance,
    IReadOnlyList<CraftingCurrencySection> RemainingSections);

