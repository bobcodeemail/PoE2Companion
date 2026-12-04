namespace PoE2Companion.Core.Models;

public enum CaseItemRarity
{
    MilSpec = 0,         // Blue (#4B69FF)  79.92%
    Restricted = 1,      // Purple (#8847FF) 15.98%
    Classified = 2,      // Pink (#D32CE6)   3.20%
    Covert = 3,          // Red (#EB4B4B)    0.64%
    ExceedinglyRare = 4  // Gold (#FFD700)   0.26%
}

public enum CaseItemVariant
{
    Normal = 0,
    Shiny = 1,        // 2.5% chance — 2.25x value, electric cyan shimmer
    Holographic = 2   // 0.8% chance — 4.5x value, prismatic rainbow glow
}

public sealed record CaseItemDefinition(
    string Weapon,
    string SkinName,
    CaseItemRarity Rarity,
    double BaseFieldTestedValueUsd,
    double MinFloat = 0.00,
    double MaxFloat = 0.85,
    bool CanBeStatTrak = true)
{
    public string FullName => $"{Weapon} | {SkinName}";
}

public sealed record CaseDefinition(
    string Id,
    string Name,
    string Subtitle,
    double OpenCostUsd,
    bool HasStatTrak,
    IReadOnlyList<CaseItemDefinition> Items,
    double? MaxItemValueUsd = null)
{
    public override string ToString() => OpenCostUsd <= 0 ? $"{Name} (FREE)" : $"{Name} (${OpenCostUsd:0.00})";
}

public sealed record CaseRolledItem(
    CaseItemDefinition Item,
    string CaseName,
    bool IsStatTrak,
    double FloatValue,
    string WearName,
    string WearShort,
    double ValueUsd,
    DateTimeOffset RolledAtUtc,
    string? ImageUrl = null,
    CaseItemVariant Variant = CaseItemVariant.Normal)
{
    public bool HasImage => !string.IsNullOrWhiteSpace(ImageUrl);
    public bool IsShiny => Variant == CaseItemVariant.Shiny;
    public bool IsHolographic => Variant == CaseItemVariant.Holographic;
    public bool HasSpecialVariant => Variant != CaseItemVariant.Normal;

    public string VariantBadge => Variant switch
    {
        CaseItemVariant.Holographic => "🌈 HOLO",
        CaseItemVariant.Shiny => "✨ SHINY",
        _ => string.Empty
    };

    public string VariantAccentHex => Variant switch
    {
        CaseItemVariant.Holographic => "#F472B6",
        CaseItemVariant.Shiny => "#38BDF8",
        _ => RarityColorHex
    };

    public string RarityColorHex => Item.Rarity switch
    {
        CaseItemRarity.ExceedinglyRare => "#FFD700",
        CaseItemRarity.Covert => "#EB4B4B",
        CaseItemRarity.Classified => "#D32CE6",
        CaseItemRarity.Restricted => "#8847FF",
        _ => "#4B69FF"
    };

    public string RarityLabel => Item.Rarity switch
    {
        CaseItemRarity.ExceedinglyRare => "★ Rare Special",
        CaseItemRarity.Covert => "Covert",
        CaseItemRarity.Classified => "Classified",
        CaseItemRarity.Restricted => "Restricted",
        _ => "Mil-Spec"
    };

    public string DisplayTitle
    {
        get
        {
            var st = IsStatTrak ? "StatTrak™ " : string.Empty;
            var v = Variant switch
            {
                CaseItemVariant.Holographic => "[HOLO] ",
                CaseItemVariant.Shiny => "[SHINY] ",
                _ => string.Empty
            };
            return $"{v}{st}{Item.FullName}";
        }
    }

    public string FloatDisplay => $"{WearShort} · {FloatValue:0.0000}";
    public string ValueDisplay => $"${ValueUsd:N2}";
}

public sealed record CaseReelCard(
    string Weapon,
    string SkinName,
    CaseItemRarity Rarity,
    string RarityColorHex,
    bool IsGoldMysteryTile,
    bool IsStatTrak,
    bool IsWinner,
    string? ImageUrl = null,
    CaseItemVariant Variant = CaseItemVariant.Normal)
{
    public bool HasImage => !string.IsNullOrWhiteSpace(ImageUrl);
    public bool IsShiny => Variant == CaseItemVariant.Shiny;
    public bool IsHolographic => Variant == CaseItemVariant.Holographic;
    public bool HasSpecialVariant => Variant != CaseItemVariant.Normal;

    public string VariantBadge => Variant switch
    {
        CaseItemVariant.Holographic => "HOLO",
        CaseItemVariant.Shiny => "SHINY",
        _ => string.Empty
    };

    public string CardBorderHex => Variant switch
    {
        CaseItemVariant.Holographic => "#F472B6",
        CaseItemVariant.Shiny => "#38BDF8",
        _ => RarityColorHex
    };

    public string CardBackgroundHex => Variant switch
    {
        CaseItemVariant.Holographic => "#24132C",
        CaseItemVariant.Shiny => "#102332",
        _ => "#151822"
    };
}

public sealed record CaseSpinResult(
    CaseRolledItem Winner,
    IReadOnlyList<CaseReelCard> ReelCards,
    int WinnerIndex,
    double SubCardOffsetFraction);

public sealed record CaseSimPersistentState(
    int CasesOpenedCount,
    int GoldsHitCount,
    double TotalSpentUsd,
    double SoldProceedsUsd,
    string? LastSelectedCaseId,
    List<CaseRolledItem> Inventory,
    double? WalletBalanceUsd = null);
