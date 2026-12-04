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
    Glitter = 1,      // 3.50% — 1.8x value, sparkling rose-gold glitter
    Shiny = 2,        // 2.20% — 2.4x value, electric diamond cyan
    Foil = 3,         // 1.40% — 3.2x value, liquid silver-chrome foil
    Pearlescent = 4,  // 0.90% — 4.2x value, pastel opal iridescence
    Holographic = 5,  // 0.50% — 6.0x value, vivid prismatic neon rainbow
    MetaBreak = 6     // 0.12% — 15.0x value, HIGHEST RARITY reality-shatter overload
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
    public bool IsGlitter => Variant == CaseItemVariant.Glitter;
    public bool IsShiny => Variant == CaseItemVariant.Shiny;
    public bool IsFoil => Variant == CaseItemVariant.Foil;
    public bool IsPearlescent => Variant == CaseItemVariant.Pearlescent;
    public bool IsHolographic => Variant == CaseItemVariant.Holographic;
    public bool IsMetaBreak => Variant == CaseItemVariant.MetaBreak;
    public bool HasSpecialVariant => Variant != CaseItemVariant.Normal;

    public string VariantBadge => Variant switch
    {
        CaseItemVariant.MetaBreak => "⚡ METABREAK",
        CaseItemVariant.Holographic => "🌈 HOLO",
        CaseItemVariant.Pearlescent => "🦪 PEARL",
        CaseItemVariant.Foil => "🥈 FOIL",
        CaseItemVariant.Shiny => "✨ SHINY",
        CaseItemVariant.Glitter => "✦ GLITTER",
        _ => string.Empty
    };

    public string VariantAccentHex => Variant switch
    {
        CaseItemVariant.MetaBreak => "#FF1E56",
        CaseItemVariant.Holographic => "#F472B6",
        CaseItemVariant.Pearlescent => "#C4B5FD",
        CaseItemVariant.Foil => "#E2E8F0",
        CaseItemVariant.Shiny => "#38BDF8",
        CaseItemVariant.Glitter => "#FDA4AF",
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
                CaseItemVariant.MetaBreak => "[⚡ METABREAK] ",
                CaseItemVariant.Holographic => "[HOLO] ",
                CaseItemVariant.Pearlescent => "[PEARL] ",
                CaseItemVariant.Foil => "[FOIL] ",
                CaseItemVariant.Shiny => "[SHINY] ",
                CaseItemVariant.Glitter => "[GLITTER] ",
                _ => string.Empty
            };
            return $"{v}{st}{Item.FullName}";
        }
    }

    public int RarityRankScore => ((int)Variant * 100) + ((int)Item.Rarity * 15);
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
    public bool HasSpecialVariant => Variant != CaseItemVariant.Normal;

    public string VariantBadge => Variant switch
    {
        CaseItemVariant.MetaBreak => "METABREAK",
        CaseItemVariant.Holographic => "HOLO",
        CaseItemVariant.Pearlescent => "PEARL",
        CaseItemVariant.Foil => "FOIL",
        CaseItemVariant.Shiny => "SHINY",
        CaseItemVariant.Glitter => "GLITTER",
        _ => string.Empty
    };

    public string CardBorderHex => Variant switch
    {
        CaseItemVariant.MetaBreak => "#FF1E56",
        CaseItemVariant.Holographic => "#F472B6",
        CaseItemVariant.Pearlescent => "#C4B5FD",
        CaseItemVariant.Foil => "#E2E8F0",
        CaseItemVariant.Shiny => "#38BDF8",
        CaseItemVariant.Glitter => "#FDA4AF",
        _ => RarityColorHex
    };

    public string CardBackgroundHex => Variant switch
    {
        CaseItemVariant.MetaBreak => "#2D0818",
        CaseItemVariant.Holographic => "#24132C",
        CaseItemVariant.Pearlescent => "#1E1B33",
        CaseItemVariant.Foil => "#1E242E",
        CaseItemVariant.Shiny => "#102332",
        CaseItemVariant.Glitter => "#2A1722",
        _ => "#151822"
    };
}

public sealed record CaseSpinResult(
    CaseRolledItem Winner,
    IReadOnlyList<CaseReelCard> ReelCards,
    int WinnerIndex,
    double SubCardOffsetFraction);

public sealed record ProfileTitleDefinition(
    string Id,
    string Title,
    double PriceUsd,
    string ColorHex,
    string Description)
{
    public string PriceDisplay => PriceUsd <= 0 ? "FREE" : $"${PriceUsd:N0}";
}

public sealed record UserProfileState(
    string DisplayName,
    string Tagline,
    string AvatarBadge,
    string AvatarAccentHex,
    string EquippedTitleId,
    List<string> OwnedTitleIds,
    string? CustomAvatarPath = null)
{
    public static UserProfileState Default() => new(
        "Exile",
        "Chasing Mirrors & MetaBreaks in Wraeclast",
        "⚔",
        "#F59E0B",
        "exile",
        ["exile"],
        null);
}

public sealed record CaseSimPersistentState(
    int CasesOpenedCount,
    int GoldsHitCount,
    double TotalSpentUsd,
    double SoldProceedsUsd,
    string? LastSelectedCaseId,
    List<CaseRolledItem> Inventory,
    double? WalletBalanceUsd = null,
    UserProfileState? Profile = null);
