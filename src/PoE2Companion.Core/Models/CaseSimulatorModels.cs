namespace PoE2Companion.Core.Models;

public enum CaseItemRarity
{
    MilSpec = 0,         // Blue (#4B69FF)  79.92%
    Restricted = 1,      // Purple (#8847FF) 15.98%
    Classified = 2,      // Pink (#D32CE6)   3.20%
    Covert = 3,          // Red (#EB4B4B)    0.64%
    ExceedinglyRare = 4  // Gold (#FFD700)   0.26%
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
    IReadOnlyList<CaseItemDefinition> Items)
{
    public override string ToString() => $"{Name} (${OpenCostUsd:0.00})";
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
    string? ImageUrl = null)
{
    public bool HasImage => !string.IsNullOrWhiteSpace(ImageUrl);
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

    public string DisplayTitle => IsStatTrak ? $"StatTrak™ {Item.FullName}" : Item.FullName;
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
    string? ImageUrl = null)
{
    public bool HasImage => !string.IsNullOrWhiteSpace(ImageUrl);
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
