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
    Glitter = 1,      // 2.90% — 1.8x value, sparkling rose-gold glitter
    Shiny = 2,        // 1.85% — 2.4x value, electric diamond cyan
    Foil = 3,         // 1.15% — 3.2x value, liquid silver-chrome foil
    Pearlescent = 4,  // 0.70% — 4.2x value, pastel opal iridescence
    Holographic = 5,  // 0.38% — 6.0x value, vivid prismatic neon rainbow
    MetaBreak = 6,    // 0.04% — 18.0x value, ULTRA-RARE reality-shatter overload
    BlackIce = 7      // 0.52% — 5.0x value, crystalline glacier Black Ice frost
}

public sealed record CaseItemDefinition(
    string Weapon,
    string SkinName,
    CaseItemRarity Rarity,
    double BaseFieldTestedValueUsd,
    double MinFloat = 0.00,
    double MaxFloat = 0.85,
    bool CanBeStatTrak = true,
    double? IndependentDropChance = null)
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
    double? MaxItemValueUsd = null,
    double RareOddsScale = 1.0)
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
    CaseItemVariant Variant = CaseItemVariant.Normal,
    IReadOnlyList<CaseItemVariant>? ExtraVariants = null)
{
    public bool HasImage => !string.IsNullOrWhiteSpace(ImageUrl);

    public IReadOnlyList<CaseItemVariant> AllVariants
    {
        get
        {
            if (Variant == CaseItemVariant.Normal && (ExtraVariants is null || ExtraVariants.Count == 0))
                return [];
            var list = new List<CaseItemVariant>(4);
            if (Variant != CaseItemVariant.Normal) list.Add(Variant);
            if (ExtraVariants is not null)
            {
                foreach (var ev in ExtraVariants)
                {
                    if (ev != CaseItemVariant.Normal && !list.Contains(ev))
                        list.Add(ev);
                }
            }
            return list;
        }
    }

    public bool IsMultiVariant => AllVariants.Count >= 2;
    public bool IsGlitter => AllVariants.Contains(CaseItemVariant.Glitter);
    public bool IsShiny => AllVariants.Contains(CaseItemVariant.Shiny);
    public bool IsFoil => AllVariants.Contains(CaseItemVariant.Foil);
    public bool IsPearlescent => AllVariants.Contains(CaseItemVariant.Pearlescent);
    public bool IsBlackIce => AllVariants.Contains(CaseItemVariant.BlackIce);
    public bool IsHolographic => AllVariants.Contains(CaseItemVariant.Holographic);
    public bool IsMetaBreak => AllVariants.Contains(CaseItemVariant.MetaBreak);
    public bool HasSpecialVariant => AllVariants.Count > 0;

    private static string GetSingleVariantBadge(CaseItemVariant v) => v switch
    {
        CaseItemVariant.MetaBreak => "⚡ METABREAK",
        CaseItemVariant.Holographic => "🌈 HOLO",
        CaseItemVariant.BlackIce => "🧊 BLACK ICE",
        CaseItemVariant.Pearlescent => "🦪 PEARL",
        CaseItemVariant.Foil => "🥈 FOIL",
        CaseItemVariant.Shiny => "✨ SHINY",
        CaseItemVariant.Glitter => "✦ GLITTER",
        _ => string.Empty
    };

    private static string GetShortVariantTag(CaseItemVariant v) => v switch
    {
        CaseItemVariant.MetaBreak => "⚡ METABREAK",
        CaseItemVariant.Holographic => "HOLO",
        CaseItemVariant.BlackIce => "BLACK ICE",
        CaseItemVariant.Pearlescent => "PEARL",
        CaseItemVariant.Foil => "FOIL",
        CaseItemVariant.Shiny => "SHINY",
        CaseItemVariant.Glitter => "GLITTER",
        _ => string.Empty
    };

    public string VariantBadge => AllVariants.Count == 0
        ? string.Empty
        : string.Join(" + ", AllVariants.Select(GetSingleVariantBadge));

    public string VariantAccentHex => Variant switch
    {
        CaseItemVariant.MetaBreak => "#FF1E56",
        CaseItemVariant.Holographic => "#F472B6",
        CaseItemVariant.BlackIce => "#38E8FF",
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
            var vars = AllVariants;
            var v = vars.Count == 0
                ? string.Empty
                : $"[{string.Join(" + ", vars.Select(GetShortVariantTag))}] ";
            return $"{v}{st}{Item.FullName}";
        }
    }

    public int RarityRankScore => AllVariants.Sum(v => (int)v * 100) + (IsMultiVariant ? 180 : 0) + ((int)Item.Rarity * 15);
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
    CaseItemVariant Variant = CaseItemVariant.Normal,
    IReadOnlyList<CaseItemVariant>? ExtraVariants = null)
{
    public bool HasImage => !string.IsNullOrWhiteSpace(ImageUrl);
    public bool NeedsFallbackEmblem => !HasImage && !IsGoldMysteryTile;
    public bool HasSpecialVariant => Variant != CaseItemVariant.Normal || (ExtraVariants is { Count: > 0 });
    public bool IsBlackIce => Variant == CaseItemVariant.BlackIce || (ExtraVariants?.Contains(CaseItemVariant.BlackIce) ?? false);
    public bool IsMetaBreak => Variant == CaseItemVariant.MetaBreak || (ExtraVariants?.Contains(CaseItemVariant.MetaBreak) ?? false);
    public bool IsHolographic => Variant == CaseItemVariant.Holographic || (ExtraVariants?.Contains(CaseItemVariant.Holographic) ?? false);
    public bool IsPearlescent => Variant == CaseItemVariant.Pearlescent || (ExtraVariants?.Contains(CaseItemVariant.Pearlescent) ?? false);
    public bool IsFoilOrShiny => Variant is CaseItemVariant.Foil or CaseItemVariant.Shiny or CaseItemVariant.Holographic or CaseItemVariant.Glitter or CaseItemVariant.Pearlescent;

    public string FallbackEmblem => Weapon switch
    {
        var w when w.Contains("GPU", StringComparison.OrdinalIgnoreCase) => "🖥",
        var w when w.Contains("CPU", StringComparison.OrdinalIgnoreCase) => "⚡",
        var w when w.Contains("RAM", StringComparison.OrdinalIgnoreCase) => "💾",
        var w when w.Contains("Black Ice", StringComparison.OrdinalIgnoreCase) => "🧊",
        var w when w.Contains("Siege", StringComparison.OrdinalIgnoreCase) || w.Contains("Alpha", StringComparison.OrdinalIgnoreCase) => "🎯",
        var w when w.Contains("Consumable", StringComparison.OrdinalIgnoreCase) || w.Contains("Shield", StringComparison.OrdinalIgnoreCase) => "🧪",
        var w when w.Contains("Watch", StringComparison.OrdinalIgnoreCase) || w.Contains("Timepiece", StringComparison.OrdinalIgnoreCase) => "⌚",
        var w when w.Contains("Card", StringComparison.OrdinalIgnoreCase) || w.Contains("Holo", StringComparison.OrdinalIgnoreCase) => "🃏",
        var w when w.Contains("Remembrance", StringComparison.OrdinalIgnoreCase) || w.Contains("Katana", StringComparison.OrdinalIgnoreCase) || w.Contains("Sword", StringComparison.OrdinalIgnoreCase) => "⚔",
        var w when w.Contains("3rd Age", StringComparison.OrdinalIgnoreCase) || w.Contains("Clue", StringComparison.OrdinalIgnoreCase) => "👑",
        var w when w.Contains("Wish", StringComparison.OrdinalIgnoreCase) || w.Contains("5★", StringComparison.OrdinalIgnoreCase) => "✦",
        var w when w.Contains("Terraria", StringComparison.OrdinalIgnoreCase) || w.Contains("Moon", StringComparison.OrdinalIgnoreCase) => "🌙",
        _ => "🔫"
    };

    private static string ShortBadge(CaseItemVariant v) => v switch
    {
        CaseItemVariant.MetaBreak => "METABREAK",
        CaseItemVariant.Holographic => "HOLO",
        CaseItemVariant.BlackIce => "BLACK ICE",
        CaseItemVariant.Pearlescent => "PEARL",
        CaseItemVariant.Foil => "FOIL",
        CaseItemVariant.Shiny => "SHINY",
        CaseItemVariant.Glitter => "GLITTER",
        _ => string.Empty
    };

    public string VariantBadge
    {
        get
        {
            if (Variant == CaseItemVariant.Normal) return string.Empty;
            if (ExtraVariants is null || ExtraVariants.Count == 0)
                return ShortBadge(Variant);
            return $"{ShortBadge(Variant)}+{string.Join("+", ExtraVariants.Select(ShortBadge))}";
        }
    }

    public string CardBorderHex => Variant switch
    {
        CaseItemVariant.MetaBreak => "#FF1E56",
        CaseItemVariant.Holographic => "#F472B6",
        CaseItemVariant.BlackIce => "#38E8FF",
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
        CaseItemVariant.BlackIce => "#0B293D",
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

public sealed record FriendProfileEntry(
    string FriendCode,
    string DisplayName,
    string EquippedTitle,
    string EquippedTitleColorHex,
    string AvatarBadge,
    string AvatarAccentHex,
    double WalletBalanceUsd,
    double InventoryValueUsd,
    double NetWorthUsd,
    int CasesOpenedCount,
    int GoldsHitCount,
    DateTimeOffset UpdatedAtUtc);

public sealed record RpgUpgradeState(
    int LuckLevel = 0,
    int HagglerLevel = 0,
    int DiscountLevel = 0,
    int VariantMagnetLevel = 0,
    int HighRollerLevel = 0,
    int AscensionLevel = 0,
    int CrashHiLoLevel = 0,
    int CryptoScratchLevel = 0,
    int DicePoolLevel = 0)
{
    public const int MaxUpgradeLevel = 5;
    public const int MaxAscensionLevel = 20;
    public bool CanAscend => AscensionLevel < MaxAscensionLevel
        && LuckLevel >= MaxUpgradeLevel
        && HagglerLevel >= MaxUpgradeLevel
        && DiscountLevel >= MaxUpgradeLevel
        && VariantMagnetLevel >= MaxUpgradeLevel
        && HighRollerLevel >= MaxUpgradeLevel
        && CrashHiLoLevel >= MaxUpgradeLevel
        && CryptoScratchLevel >= MaxUpgradeLevel
        && DicePoolLevel >= MaxUpgradeLevel;

    public double PermanentLuckBonus => (LuckLevel * 0.12) + (AscensionLevel * 0.50);
    public double SellValueMultiplier => 1.0 + (HagglerLevel * 0.08);
    public double CaseCostMultiplier => 1.0 - (DiscountLevel * 0.05);
    public double VariantLuckMultiplier => 1.0 + (VariantMagnetLevel * 0.15) + (AscensionLevel * 0.25);
    public double MinigamePayoutMultiplier => 1.0 + (HighRollerLevel * 0.10);
    public double CrashHiLoMultiplier => 1.0 + (CrashHiLoLevel * 0.12);
    public double CryptoScratchMultiplier => 1.0 + (CryptoScratchLevel * 0.12);
    public double DiceSingularityMultiplier => 1.0 + (DicePoolLevel * 0.15);
    public double LootPoolWeightMultiplier => 1.0 + (DicePoolLevel * 0.04);
    public double MaxBankDepositUsd => (AscensionLevel + 1) * 100_000.0;
    public double BankInterestRatePercent => 1.0 + (AscensionLevel * 2.0);
}

public sealed record UserProfileState(
    string DisplayName,
    string Tagline,
    string AvatarBadge,
    string AvatarAccentHex,
    string EquippedTitleId,
    List<string> OwnedTitleIds,
    string? CustomAvatarPath = null,
    string? FriendCode = null,
    List<FriendProfileEntry>? Friends = null,
    RpgUpgradeState? RpgUpgrades = null,
    string? FriendsSyncFolderPath = null,
    double BankBalanceUsd = 0.0,
    double? BankPrincipalUsd = null,
    List<CaseRolledItem>? AllTimeBestPulls = null)
{
    public static UserProfileState Default() => new(
        "Exile",
        "Chasing Mirrors & MetaBreaks in Wraeclast",
        "⚔",
        "#F59E0B",
        "exile",
        ["exile"],
        null,
        null,
        [],
        new RpgUpgradeState(),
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
    UserProfileState? Profile = null,
    int EconomyResetVersion = 0);
