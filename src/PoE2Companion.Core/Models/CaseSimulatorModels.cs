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
    BlackIce = 7,     // 0.52% — 5.0x value, crystalline glacier Black Ice frost
    Magma = 8,
    Frostburn = 9,
    Fractured = 10,
    Desecrated = 11,
    Enlightened = 12,
    Void = 13,
    Dark = 14,
    Glitch = 15,
    Omnipotent = 16,
    Mythic = 17,
    Primordial = 18,
    OneAboveAll = 19,
    ImagineDying = 20,
    Galaxy = 21
}

public static class CaseItemVariantPresentation
{
    public static int Tier(CaseItemVariant variant) => variant switch
    {
        CaseItemVariant.Galaxy => 21,
        CaseItemVariant.ImagineDying => 20,
        CaseItemVariant.OneAboveAll => 19,
        CaseItemVariant.Primordial => 18,
        CaseItemVariant.Mythic => 17,
        CaseItemVariant.Omnipotent => 16,
        CaseItemVariant.Glitch => 15,
        CaseItemVariant.Dark => 14,
        CaseItemVariant.Void or CaseItemVariant.MetaBreak => 13,
        CaseItemVariant.Enlightened => 12,
        CaseItemVariant.Desecrated => 11,
        CaseItemVariant.Fractured => 10,
        CaseItemVariant.Frostburn => 9,
        CaseItemVariant.Holographic => 8,
        CaseItemVariant.Magma => 7,
        CaseItemVariant.BlackIce => 6,
        CaseItemVariant.Pearlescent => 5,
        CaseItemVariant.Foil => 4,
        CaseItemVariant.Shiny => 3,
        CaseItemVariant.Glitter => 2,
        _ => 0
    };

    public static string Badge(CaseItemVariant variant) => variant switch
    {
        CaseItemVariant.Galaxy => "🌌 GALAXY",
        CaseItemVariant.ImagineDying => "💀 IMAGINEDYING",
        CaseItemVariant.OneAboveAll => "👑 ONE ABOVE ALL",
        CaseItemVariant.Primordial => "🔥 PRIMORDIAL",
        CaseItemVariant.Mythic => "🌟 MYTHIC",
        CaseItemVariant.Omnipotent => "👑 OMNIPOTENT",
        CaseItemVariant.Glitch => "▧ GLITCH",
        CaseItemVariant.Dark => "🌑 DARK",
        CaseItemVariant.Void => "🌀 VOID",
        CaseItemVariant.Enlightened => "✨ ENLIGHTENED",
        CaseItemVariant.Desecrated => "☠ DESECRATED",
        CaseItemVariant.Fractured => "✴ FRACTURED",
        CaseItemVariant.Frostburn => "❄ FROSTBURN",
        CaseItemVariant.Magma => "🔥 MAGMA",
        CaseItemVariant.MetaBreak => "⚡ METABREAK",
        CaseItemVariant.Holographic => "🌈 HOLO",
        CaseItemVariant.BlackIce => "🧊 BLACK ICE",
        CaseItemVariant.Pearlescent => "🦪 PEARL",
        CaseItemVariant.Foil => "🥈 FOIL",
        CaseItemVariant.Shiny => "✨ SHINY",
        CaseItemVariant.Glitter => "✦ GLITTER",
        _ => string.Empty
    };

    public static string ShortBadge(CaseItemVariant variant) => variant switch
    {
        CaseItemVariant.Galaxy => "GALAXY",
        CaseItemVariant.ImagineDying => "IMAGINEDYING",
        CaseItemVariant.OneAboveAll => "ONE ABOVE ALL",
        CaseItemVariant.Primordial => "PRIMORDIAL",
        CaseItemVariant.Mythic => "MYTHIC",
        CaseItemVariant.Omnipotent => "OMNI",
        CaseItemVariant.Glitch => "GLITCH",
        CaseItemVariant.Dark => "DARK",
        CaseItemVariant.Void => "VOID",
        CaseItemVariant.Enlightened => "LIGHT",
        CaseItemVariant.Desecrated => "DESECRATED",
        CaseItemVariant.Fractured => "FRACTURED",
        CaseItemVariant.Frostburn => "FROSTBURN",
        CaseItemVariant.Magma => "MAGMA",
        CaseItemVariant.MetaBreak => "METABREAK",
        CaseItemVariant.Holographic => "HOLO",
        CaseItemVariant.BlackIce => "BLACK ICE",
        CaseItemVariant.Pearlescent => "PEARL",
        CaseItemVariant.Foil => "FOIL",
        CaseItemVariant.Shiny => "SHINY",
        CaseItemVariant.Glitter => "GLITTER",
        _ => string.Empty
    };

    public static string Accent(CaseItemVariant variant) => variant switch
    {
        CaseItemVariant.Galaxy => "#B983FF",
        CaseItemVariant.ImagineDying => "#FF0055",
        CaseItemVariant.OneAboveAll => "#FFFBEB",
        CaseItemVariant.Primordial => "#FF5722",
        CaseItemVariant.Mythic => "#FF7AF5",
        CaseItemVariant.Omnipotent => "#FFF1A8",
        CaseItemVariant.Glitch => "#00F5D4",
        CaseItemVariant.Dark => "#64748B",
        CaseItemVariant.Void => "#A78BFA",
        CaseItemVariant.Enlightened => "#FDE68A",
        CaseItemVariant.Desecrated => "#A3E635",
        CaseItemVariant.Fractured => "#CBD5E1",
        CaseItemVariant.Frostburn => "#7DD3FC",
        CaseItemVariant.Magma => "#FB7045",
        CaseItemVariant.MetaBreak => "#FF1E56",
        CaseItemVariant.Holographic => "#F472B6",
        CaseItemVariant.BlackIce => "#38E8FF",
        CaseItemVariant.Pearlescent => "#C4B5FD",
        CaseItemVariant.Foil => "#E2E8F0",
        CaseItemVariant.Shiny => "#38BDF8",
        CaseItemVariant.Glitter => "#FDA4AF",
        _ => string.Empty
    };

    public static string Background(CaseItemVariant variant) => variant switch
    {
        CaseItemVariant.Galaxy => "#1B0736",
        CaseItemVariant.ImagineDying => "#2A0414",
        CaseItemVariant.OneAboveAll => "#3A2E08",
        CaseItemVariant.Primordial => "#381006",
        CaseItemVariant.Mythic => "#2D0C33",
        CaseItemVariant.Omnipotent => "#342609",
        CaseItemVariant.Glitch => "#210E30",
        CaseItemVariant.Dark => "#111318",
        CaseItemVariant.Void => "#1A1238",
        CaseItemVariant.Enlightened => "#33280F",
        CaseItemVariant.Desecrated => "#1B2611",
        CaseItemVariant.Fractured => "#222831",
        CaseItemVariant.Frostburn => "#102838",
        CaseItemVariant.Magma => "#351409",
        CaseItemVariant.MetaBreak => "#2D0818",
        CaseItemVariant.Holographic => "#24132C",
        CaseItemVariant.BlackIce => "#0B293D",
        CaseItemVariant.Pearlescent => "#1E1B33",
        CaseItemVariant.Foil => "#1E242E",
        CaseItemVariant.Shiny => "#102332",
        CaseItemVariant.Glitter => "#2A1722",
        _ => "#151822"
    };

    public static string Sigil(CaseItemVariant variant) => variant switch
    {
        CaseItemVariant.Galaxy => "✦",
        CaseItemVariant.ImagineDying => "☠",
        CaseItemVariant.OneAboveAll => "☀",
        CaseItemVariant.Primordial => "✺",
        CaseItemVariant.Mythic => "★",
        CaseItemVariant.Omnipotent => "♛",
        CaseItemVariant.Glitch => "▰ ▱ ▰",
        CaseItemVariant.Dark => "◐",
        CaseItemVariant.Void => "◉",
        CaseItemVariant.Enlightened => "✧",
        CaseItemVariant.Desecrated => "☠",
        CaseItemVariant.Fractured => "✴",
        CaseItemVariant.Frostburn => "❄",
        CaseItemVariant.Magma => "▲",
        CaseItemVariant.MetaBreak => "⚡",
        CaseItemVariant.Holographic => "✧",
        CaseItemVariant.BlackIce => "❄",
        CaseItemVariant.Pearlescent => "✦",
        CaseItemVariant.Foil => "◇",
        CaseItemVariant.Shiny => "✦",
        CaseItemVariant.Glitter => "✧",
        _ => string.Empty
    };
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
    double RareOddsScale = 1.0,
    double WalletPercentCost = 0.0,
    double MaxWinWalletMultiplier = 0.0,
    int DiamondOpenCost = 0)
{
    public bool IsWalletScaledCase => WalletPercentCost > 0;
    public bool IsDiamondCase => DiamondOpenCost > 0;
    public override string ToString() => DiamondOpenCost > 0
        ? $"{Name} (💎 {DiamondOpenCost:N0})"
        : WalletPercentCost > 0
            ? $"{Name} ({WalletPercentCost * 100:0}% Wallet)"
            : OpenCostUsd <= 0 ? $"{Name} (FREE)" : $"{Name} (${OpenCostUsd:0.00})";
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
    IReadOnlyList<CaseItemVariant>? ExtraVariants = null,
    int ModifierForgeAttempts = 0)
{
    public bool HasImage => !string.IsNullOrWhiteSpace(ImageUrl);

    public IReadOnlyList<CaseItemVariant> AllVariants
    {
        get
        {
            if (Variant == CaseItemVariant.Normal && (ExtraVariants is null || ExtraVariants.Count == 0))
                return [];
            var list = new List<CaseItemVariant>(Enum.GetValues<CaseItemVariant>().Length);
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

    private bool HasVariant(CaseItemVariant variant) => Variant == variant || (ExtraVariants?.Contains(variant) ?? false);
    public bool IsMultiVariant => Variant != CaseItemVariant.Normal && ExtraVariants?.Any(v => v != CaseItemVariant.Normal) == true
        || ExtraVariants?.Where(v => v != CaseItemVariant.Normal).Distinct().Skip(1).Any() == true;
    public bool IsGlitter => HasVariant(CaseItemVariant.Glitter);
    public bool IsShiny => HasVariant(CaseItemVariant.Shiny);
    public bool IsFoil => HasVariant(CaseItemVariant.Foil);
    public bool IsPearlescent => HasVariant(CaseItemVariant.Pearlescent);
    public bool IsBlackIce => HasVariant(CaseItemVariant.BlackIce);
    public bool IsHolographic => HasVariant(CaseItemVariant.Holographic);
    public bool IsMetaBreak => HasVariant(CaseItemVariant.MetaBreak);
    public bool IsMagma => HasVariant(CaseItemVariant.Magma);
    public bool IsFrostburn => HasVariant(CaseItemVariant.Frostburn);
    public bool IsFractured => HasVariant(CaseItemVariant.Fractured);
    public bool IsDesecrated => HasVariant(CaseItemVariant.Desecrated);
    public bool IsEnlightened => HasVariant(CaseItemVariant.Enlightened);
    public bool IsVoid => HasVariant(CaseItemVariant.Void);
    public bool IsDark => HasVariant(CaseItemVariant.Dark);
    public bool IsGlitch => HasVariant(CaseItemVariant.Glitch);
    public bool IsOmnipotent => HasVariant(CaseItemVariant.Omnipotent);
    public bool IsMythic => HasVariant(CaseItemVariant.Mythic);
    public bool IsPrimordial => HasVariant(CaseItemVariant.Primordial);
    public bool IsOneAboveAll => HasVariant(CaseItemVariant.OneAboveAll);
    public bool IsImagineDying => HasVariant(CaseItemVariant.ImagineDying);
    public bool IsGalaxy => HasVariant(CaseItemVariant.Galaxy);
    public bool HasSpecialVariant => Variant != CaseItemVariant.Normal || ExtraVariants?.Any(v => v != CaseItemVariant.Normal) == true;

    public string VariantBadge => AllVariants.Count == 0
        ? string.Empty
        : string.Join(" + ", AllVariants.Select(CaseItemVariantPresentation.Badge));

    public CaseItemVariant PrimaryVariant
    {
        get
        {
            var primary = Variant;
            if (ExtraVariants is null) return primary;
            foreach (var extra in ExtraVariants)
                if (CaseItemVariantPresentation.Tier(extra) > CaseItemVariantPresentation.Tier(primary)) primary = extra;
            return primary;
        }
    }
    public string VariantAccentHex => HasSpecialVariant ? CaseItemVariantPresentation.Accent(PrimaryVariant) : RarityColorHex;
    public string VariantSigil => HasSpecialVariant ? CaseItemVariantPresentation.Sigil(PrimaryVariant) : string.Empty;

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
                : $"[{string.Join(" + ", vars.Select(CaseItemVariantPresentation.ShortBadge))}] ";
            return $"{v}{st}{Item.FullName}";
        }
    }

    public int RarityRankScore
    {
        get
        {
            int score = (int)Item.Rarity * 15;
            if (Variant != CaseItemVariant.Normal) score += CaseItemVariantPresentation.Tier(Variant) * 100;
            if (ExtraVariants is not null)
                foreach (var extra in ExtraVariants)
                    if (extra != CaseItemVariant.Normal) score += CaseItemVariantPresentation.Tier(extra) * 100;
            if (IsMultiVariant) score += 180;
            return score;
        }
    }
    public string FloatDisplay => $"{WearShort} · {FloatValue:0.0000}";
    public string ValueDisplay => ProfileTitleDefinition.FormatCompactUsd(ValueUsd);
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
    public IReadOnlyList<CaseItemVariant> AllVariants => Variant == CaseItemVariant.Normal
        ? ExtraVariants?.Where(v => v != CaseItemVariant.Normal).Distinct().ToList() ?? []
        : new[] { Variant }.Concat(ExtraVariants ?? []).Where(v => v != CaseItemVariant.Normal).Distinct().ToList();
    private bool HasVariant(CaseItemVariant variant) => Variant == variant || (ExtraVariants?.Contains(variant) ?? false);
    public bool HasSpecialVariant => Variant != CaseItemVariant.Normal || ExtraVariants?.Any(v => v != CaseItemVariant.Normal) == true;
    public bool IsBlackIce => HasVariant(CaseItemVariant.BlackIce);
    public bool IsMetaBreak => HasVariant(CaseItemVariant.MetaBreak);
    public bool IsHolographic => HasVariant(CaseItemVariant.Holographic);
    public bool IsPearlescent => HasVariant(CaseItemVariant.Pearlescent);
    public bool IsMagma => HasVariant(CaseItemVariant.Magma);
    public bool IsFrostburn => HasVariant(CaseItemVariant.Frostburn);
    public bool IsFractured => HasVariant(CaseItemVariant.Fractured);
    public bool IsDesecrated => HasVariant(CaseItemVariant.Desecrated);
    public bool IsEnlightened => HasVariant(CaseItemVariant.Enlightened);
    public bool IsVoid => HasVariant(CaseItemVariant.Void);
    public bool IsDark => HasVariant(CaseItemVariant.Dark);
    public bool IsGlitch => HasVariant(CaseItemVariant.Glitch);
    public bool IsOmnipotent => HasVariant(CaseItemVariant.Omnipotent);
    public CaseItemVariant PrimaryVariant
    {
        get
        {
            var primary = Variant;
            if (ExtraVariants is null) return primary;
            foreach (var extra in ExtraVariants)
                if (CaseItemVariantPresentation.Tier(extra) > CaseItemVariantPresentation.Tier(primary)) primary = extra;
            return primary;
        }
    }
    public string VariantSigil => HasSpecialVariant ? CaseItemVariantPresentation.Sigil(PrimaryVariant) : string.Empty;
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

    public string VariantBadge
    {
        get
        {
            return string.Join("+", AllVariants.Select(CaseItemVariantPresentation.ShortBadge));
        }
    }

    public string CardBorderHex => HasSpecialVariant ? CaseItemVariantPresentation.Accent(PrimaryVariant) : RarityColorHex;
    public string CardBackgroundHex => CaseItemVariantPresentation.Background(PrimaryVariant);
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
    string Description,
    int DiamondPrice = 0,
    string? BannerImageUri = null)
{
    public bool IsDiamondOnly => DiamondPrice > 0;
    public bool HasBannerImage => !string.IsNullOrWhiteSpace(BannerImageUri);
    public string PriceDisplay => DiamondPrice > 0
        ? $"💎 {DiamondPrice:N0}"
        : PriceUsd <= 0 ? "FREE" : FormatCompactUsd(PriceUsd);

    public static string FormatCompactUsd(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return "$∞";
        double abs = Math.Abs(value);
        string sign = value < 0 ? "-" : "";
        if (abs < 1_000_000.0) return $"{sign}${abs:N2}";
        string[] suffixes = ["M", "B", "T", "Q", "Qi", "Sx", "Sp", "Oc", "No", "Dc", "Ud", "Dd", "Td", "Qad", "Qid", "Sxd"];
        double scaled = abs / 1_000_000.0;
        int idx = 0;
        while (scaled >= 1000.0 && idx < suffixes.Length - 1)
        {
            scaled /= 1000.0;
            idx++;
        }
        return $"{sign}${scaled:0.##}{suffixes[idx]}";
    }
}

public sealed record ProfileEmblemDefinition(
    string Id,
    string Name,
    string ImageUri,
    double PriceUsd,
    string ColorHex,
    string Description,
    int DiamondPrice = 0)
{
    public bool IsDiamondOnly => DiamondPrice > 0;
    public string PriceDisplay => DiamondPrice > 0
        ? $"💎 {DiamondPrice:N0}"
        : PriceUsd <= 0 ? "FREE" : ProfileTitleDefinition.FormatCompactUsd(PriceUsd);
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
    DateTimeOffset UpdatedAtUtc,
    double TotalMoneyEarnedUsd = 0.0,
    int ResetsCount = 0,
    int AscensionLevel = 0,
    string? EquippedEmblemId = null);

public sealed record OwnedPropertyEntry(
    string PropertyId,
    int Quantity,
    double TotalCostBasisUsd,
    double CurrentMarketValueUsd,
    DateTimeOffset LastAppreciatedUtc);

public sealed record SocialInboxMessage(
    string MessageId,
    string Type, // "TradeOffer", "TradeReturn", "BattleChallenge", "BattleResult", "BattleDecline"
    string FromCode,
    string FromName,
    string ToCode,
    DateTimeOffset SentAtUtc,
    CaseRolledItem? PrimaryItem = null,
    CaseRolledItem? SecondaryItem = null,
    string? WinnerCode = null,
    string? WinnerName = null,
    string? Note = null);

public sealed record OwnedVentureEntry(
    string VentureId,
    int Level);

public sealed record RpgUpgradeState(
    int LuckLevel = 0,
    int HagglerLevel = 0,
    int DiscountLevel = 0,
    int VariantMagnetLevel = 0,
    int HighRollerLevel = 0,
    int AscensionLevel = 0,
    int CrashHiLoLevel = 0,
    int CryptoScratchLevel = 0,
    int DicePoolLevel = 0,
    int ModifierForgeLevel = 0,
    int CollectionBookLevel = 0,
    int EventPowerLevel = 0,
    int SingularityLevel = 0,
    int BlackjackPokerLevel = 0,
    int EstateMogulLevel = 0,
    int VaultArchitectLevel = 0,
    int VentureTycoonLevel = 0)
{
    public const int MaxUpgradeLevel = 5;
    public const int MaxAscensionLevel = 30;
    public bool CanAscend => AscensionLevel < MaxAscensionLevel
        && LuckLevel >= MaxUpgradeLevel
        && HagglerLevel >= MaxUpgradeLevel
        && DiscountLevel >= MaxUpgradeLevel
        && VariantMagnetLevel >= MaxUpgradeLevel
        && HighRollerLevel >= MaxUpgradeLevel
        && CrashHiLoLevel >= MaxUpgradeLevel
        && CryptoScratchLevel >= MaxUpgradeLevel
        && DicePoolLevel >= MaxUpgradeLevel
        && ModifierForgeLevel >= MaxUpgradeLevel
        && CollectionBookLevel >= MaxUpgradeLevel
        && EventPowerLevel >= MaxUpgradeLevel
        && SingularityLevel >= MaxUpgradeLevel
        && BlackjackPokerLevel >= MaxUpgradeLevel
        && EstateMogulLevel >= MaxUpgradeLevel
        && VaultArchitectLevel >= MaxUpgradeLevel
        && VentureTycoonLevel >= MaxUpgradeLevel;

    public double PermanentLuckBonus => (LuckLevel * 0.12) + (AscensionLevel * 0.50);
    public double SellValueMultiplier => 1.0 + (HagglerLevel * 0.08);
    public double CaseCostMultiplier => 1.0 - (DiscountLevel * 0.05);
    public double VariantLuckMultiplier => 1.0 + (VariantMagnetLevel * 0.15) + (AscensionLevel * 0.25);
    public double MinigamePayoutMultiplier => 1.0 + (HighRollerLevel * 0.10);
    public double CrashHiLoMultiplier => 1.0 + (CrashHiLoLevel * 0.12);
    public double CryptoScratchMultiplier => 1.0 + (CryptoScratchLevel * 0.12);
    public double DiceSingularityMultiplier => 1.0 + (DicePoolLevel * 0.15) + (SingularityLevel * 0.10);
    public double BlackjackPokerMultiplier => 1.0 + (BlackjackPokerLevel * 0.04);
    public double EstateAppreciationMultiplier => 1.0 + (EstateMogulLevel * 0.10);
    public double VaultCapMultiplier => 1.0 + (VaultArchitectLevel * 0.15);
    public double VaultRateBonus => VaultArchitectLevel * 0.5;
    public double VentureDividendMultiplier => 1.0 + (VentureTycoonLevel * 0.12);
    public double ModifierForgeProtection => ModifierForgeLevel * 0.02;
    public double EventPowerMultiplier => 1.0 + EventPowerLevel * 0.05;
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
    List<CaseRolledItem>? AllTimeBestPulls = null,
    List<CollectionBookEntry>? CollectionBookEntries = null,
    List<CaseRolledItem>? Last30CasePulls = null,
    int HiLoMaxStreakBonus = 0,
    int MonumentFortuneLevel = 0,
    int MonumentAnomalyLevel = 0,
    int MonumentMidasLevel = 0,
    int MonumentEternityLevel = 0,
    int Diamonds = 0,
    int RetroactiveAscensionDiamondsAwarded = 0,
    int FreshStartCount = 0,
    int MonumentRebirthCount = 0,
    List<CaseRolledItem>? AllTimeBestCrafts = null,
    int RefineryDiamondsSynthesized = 0,
    int RefineryOverclockLevel = 0,
    List<OwnedPropertyEntry>? OwnedProperties = null,
    DateTimeOffset? LastWheelSpinUtc = null,
    List<OwnedVentureEntry>? OwnedVentures = null,
    double TotalDonatedUsd = 0.0,
    int PhilanthropyDiamondsAwarded = 0,
    string? EquippedEmblemId = null,
    List<string>? OwnedEmblemIds = null,
    List<string>? OwnedMuseumExhibitIds = null,
    List<string>? ProcessedSocialMessageIds = null,
    bool? StopAutoSpinOnHypeZoom = null,
    List<string>? SinkHallLevels = null,
    int? PopupMinVariantTier = null)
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

public sealed record CollectionBookEntry(
    string ItemKey,
    double BestValueUsd,
    int TimesFound = 1,
    DateTimeOffset? FirstFoundUtc = null,
    DateTimeOffset? LastFoundUtc = null);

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
