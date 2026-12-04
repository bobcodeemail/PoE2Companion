namespace PoE2Companion.Core.Models;

public enum TempleRoomKind
{
    Empty = 0,
    Path,
    Architect,
    Garrison,
    TranscendentBarrack,
    LegionBarrack,
    Commander,
    Armoury,
    Spymaster,
    Smithy,
    Generator,
    GolemWorks,
    SynthfleshLab,
    FleshSurgeon,
    AlchemyLab,
    Thaumaturge,
    CorruptionChamber,
    SacrificialChamber,
    SealedVault
}

public sealed record TempleRoomDefinition(
    TempleRoomKind Kind,
    string Name,
    string ShortCode,
    string Category,
    string AccentHex,
    string Tier1Effect,
    string Tier2Effect,
    string Tier3Effect,
    string UpgradeRule,
    string SpecialRule,
    IReadOnlyList<TempleRoomKind> PlacementConnections,
    IReadOnlyList<TempleRoomKind> ConnectivityOnlyConnections,
    bool IsPowerConsumer,
    bool IsBuffingRoom,
    bool IsPlaceableInPalette);

public sealed record TempleCellState(
    int X,
    int Y,
    TempleRoomKind Kind,
    int ComputedTier,
    int ManualTierBoost,
    bool IsPowered,
    bool IsLocked,
    bool IsFixedEntrance,
    bool IsConnectedToEntrance,
    bool IsValidPlacementForSelectedTool,
    bool CreatesLoopWarning,
    bool IsDestabilizationTarget)
{
    public bool IsOccupied => Kind != TempleRoomKind.Empty;
}

public sealed record TempleTemplatePlacement(
    int X,
    int Y,
    TempleRoomKind Kind,
    int ManualTierBoost = 0,
    bool IsLocked = false);

public sealed record TempleRouteTemplate(
    string Id,
    string Name,
    string Difficulty,
    string Summary,
    string RouteStrategy,
    bool RequiresRussianTech,
    IReadOnlyList<TempleTemplatePlacement> Placements)
{
    public override string ToString() => $"{Name} ({Difficulty})";
}

public sealed record TempleBonusLine(
    string Label,
    string ValueDisplay,
    string SourceDetail);

public sealed record TempleEvaluationReport(
    IReadOnlyList<TempleCellState> Cells,
    int TotalRoomCount,
    int ConnectedRoomCount,
    int EstimatedDestabilizedCount,
    double GolemBuffPercent,
    double SpymasterBuffPercent,
    double ThaumaturgeBuffPercent,
    bool ConnectsToAtziri,
    IReadOnlyList<TempleBonusLine> ActiveBonuses,
    IReadOnlyList<string> Warnings);

public sealed record TempleCheatSheetEntry(
    TempleRoomKind Kind,
    string Name,
    string ShortCode,
    string AccentHex,
    string Category,
    IReadOnlyList<string> PlacementTargets,
    IReadOnlyList<string> ConnectivityOnlyTargets,
    string UpgradeRule,
    string EffectsSummary,
    string SpecialRule)
{
    public bool HasConnectivityOnly => ConnectivityOnlyTargets.Count > 0;
    public bool HasSpecialRule => !string.IsNullOrWhiteSpace(SpecialRule);
}
