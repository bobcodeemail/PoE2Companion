namespace PoE2Companion.Core.Models;

public sealed record OcrTextBox(
    string Text,
    double X,
    double Y,
    double Width,
    double Height);

public enum DesecrationBoneSlot
{
    Jawbone,    // Weapons & Quivers
    Rib,        // Armour (Body, Helmet, Gloves, Boots, Shield, Focus)
    Collarbone, // Jewellery (Amulets, Rings) & Belts
    Cranium,    // Jewels (Preserved only)
    Vertebrae   // Waystones (Preserved only)
}

public enum DesecrationBoneTier
{
    Gnawed,     // Max Item Level 64
    Preserved,  // No Item Level cap
    Ancient     // No Item Level cap; minimum mod level floor (40+)
}

public enum DesecrationOmenMode
{
    None,
    SinistralNecromancy, // Prefixes only
    DextralNecromancy,   // Suffixes only
    Sovereign,           // Guarantees Ulaman pool (Weapons/Jewellery)
    Liege,               // Guarantees Amanamu pool (Weapons/Jewellery)
    Blackblooded         // Guarantees Kurgal pool (Weapons/Jewellery)
}

public sealed record DesecrationItemOption(
    string Id,
    string DisplayName,
    DesecrationBoneSlot Slot,
    DesecrationBoneTier Tier,
    string SupportedEquipment,
    int? MaxItemLevel,
    int MinModLevelFloor)
{
    public override string ToString() => DisplayName;
}

public sealed record WellOfSoulsQueryContext(
    DesecrationItemOption DesecrationItem,
    int ItemLevel,
    DesecrationOmenMode Omen = DesecrationOmenMode.None,
    bool UseAbyssalEchoesReroll = false);

public sealed record WellOfSoulsModEntry(
    string Id,
    string DisplayText,
    string NormalizedPattern,
    string AffixKind,
    int Tier,
    int MinItemLevel,
    int Weight,
    DesecrationBoneSlot Slot,
    string PoolSource, // "Standard", "Desecrated", "Ulaman", "Amanamu", "Kurgal"
    string RollRange,
    IReadOnlyList<string> Tags,
    string Notes);

public sealed record WellOfSoulsRollableMod(
    WellOfSoulsModEntry Mod,
    double SinglePickProbability,
    double ChanceInThreeChoices,
    double ChanceWithEchoesReroll)
{
    public string TierBadge => $"T{Mod.Tier}";
    public string WeightDisplay => Mod.Weight.ToString("N0");
    public string SinglePickPercent => $"{SinglePickProbability * 100:0.00}%";
    public string InThreePercent => $"{ChanceInThreeChoices * 100:0.0}%";
    public string WithEchoesPercent => $"{ChanceWithEchoesReroll * 100:0.0}%";
    public string TagsText => string.Join(", ", Mod.Tags);
}

public sealed record WellOfSoulsPoolEvaluation(
    WellOfSoulsQueryContext Context,
    bool IsValidCombination,
    string? ValidationWarning,
    int TotalPoolWeight,
    int PrefixPoolWeight,
    int SuffixPoolWeight,
    IReadOnlyList<WellOfSoulsRollableMod> RollableMods);

public sealed record WellOfSoulsChoiceMatch(
    int ChoiceIndex,
    string RawOcrText,
    WellOfSoulsModEntry? MatchedMod,
    double Confidence,
    double AnchorX,
    double AnchorY,
    double Width,
    double Height,
    int? PoolWeight = null,
    double? SinglePickProbability = null,
    double? ChanceInThreeChoices = null)
{
    public string TierLabel => MatchedMod is null ? "?" : $"T{MatchedMod.Tier}";
    public string WeightAndOddsText => MatchedMod is null
        ? "Unmatched"
        : SinglePickProbability is { } p && ChanceInThreeChoices is { } p3
            ? $"W:{MatchedMod.Weight} · {p * 100:0.00}% (3-pick: {p3 * 100:0.0}%) · iLvl {MatchedMod.MinItemLevel}+ · {MatchedMod.PoolSource}"
            : $"W:{MatchedMod.Weight} · iLvl {MatchedMod.MinItemLevel}+ · {MatchedMod.PoolSource}";

    public string SummaryLine => MatchedMod is null
        ? $"Unmatched ({Confidence:P0}): {RawOcrText}"
        : $"[{TierLabel} {MatchedMod.AffixKind}] {MatchedMod.DisplayText} ({MatchedMod.RollRange})";
}

public sealed record WellOfSoulsScanReport(
    DateTimeOffset ScannedAtUtc,
    int RawOcrLineCount,
    int ScreenOffsetX,
    int ScreenOffsetY,
    WellOfSoulsQueryContext Context,
    int ActivePoolTotalWeight,
    IReadOnlyList<WellOfSoulsChoiceMatch> Choices);

public sealed record RitualTemplateMatch(
    string ItemName,
    double Confidence,
    int X,
    int Y,
    int Width,
    int Height);

public sealed record RitualRewardValuation(
    string ItemName,
    double MatchConfidence,
    double ExaltedValue,
    double DivineValue,
    string TierLabel,
    int ScreenX,
    int ScreenY,
    int Width,
    int Height)
{
    public string PriceBadge => DivineValue >= 0.8
        ? $"{DivineValue:0.##} div"
        : ExaltedValue > 0 ? $"{ExaltedValue:0.#} ex" : "Unknown";
}

public sealed record RitualScanReport(
    DateTimeOffset ScannedAtUtc,
    int TemplatesLoaded,
    int ScreenOffsetX,
    int ScreenOffsetY,
    IReadOnlyList<RitualRewardValuation> Rewards);
