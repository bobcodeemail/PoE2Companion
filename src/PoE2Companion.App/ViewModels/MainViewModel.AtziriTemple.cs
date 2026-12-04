using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;
using PoE2Companion.Core.Services;

namespace PoE2Companion.App.ViewModels;

public sealed record TemplePaletteItemVm(
    TempleRoomKind Kind,
    string Name,
    string ShortCode,
    string AccentHex,
    string Category,
    string? IconUri,
    bool HasIcon,
    bool IsSelected,
    string TooltipText);

public sealed record TempleGridCellVm(
    int X,
    int Y,
    TempleRoomKind Kind,
    string ShortCode,
    string RoomName,
    string TierLabel,
    string AccentHex,
    string BorderHex,
    string? IconUri,
    bool HasIcon,
    bool IsOccupied,
    bool IsPowered,
    bool IsLocked,
    bool IsFixedEntrance,
    bool IsAtziriGate,
    bool IsValidPlacement,
    bool CreatesLoop,
    bool IsDestabilizationTarget,
    string TooltipText);

public sealed record TempleCheatSheetRowVm(
    TempleCheatSheetEntry Entry,
    string? IconUri,
    bool HasIcon)
{
    public TempleRoomKind Kind => Entry.Kind;
    public string Name => Entry.Name;
    public string ShortCode => Entry.ShortCode;
    public string AccentHex => Entry.AccentHex;
    public string Category => Entry.Category;
    public IReadOnlyList<string> PlacementTargets => Entry.PlacementTargets;
    public IReadOnlyList<string> ConnectivityOnlyTargets => Entry.ConnectivityOnlyTargets;
    public bool HasConnectivityOnly => Entry.HasConnectivityOnly;
    public string UpgradeRule => Entry.UpgradeRule;
    public string EffectsSummary => Entry.EffectsSummary;
    public string SpecialRule => Entry.SpecialRule;
    public bool HasSpecialRule => Entry.HasSpecialRule;
}

public sealed partial class MainViewModel
{
    private readonly AtziriTempleService _templeService = new();
    private readonly TempleRoomKind[,] _templeGrid = new TempleRoomKind[AtziriTempleService.GridSize, AtziriTempleService.GridSize];
    private readonly int[,] _templeManualBoosts = new int[AtziriTempleService.GridSize, AtziriTempleService.GridSize];
    private readonly bool[,] _templeLocks = new bool[AtziriTempleService.GridSize, AtziriTempleService.GridSize];

    public ObservableCollection<TempleRouteTemplate> TempleTemplates { get; } = [];
    public ObservableCollection<TemplePaletteItemVm> TemplePaletteItems { get; } = [];
    public ObservableCollection<TempleGridCellVm> TempleGridCells { get; } = [];
    public ObservableCollection<TempleBonusLine> TempleActiveBonuses { get; } = [];
    public ObservableCollection<TempleCheatSheetRowVm> TempleCheatSheetRows { get; } = [];
    public IReadOnlyList<string> TempleMechanicsRules => AtziriTempleService.KeyMechanicsRules;
    public string AtziriChamberIconUri => "pack://application:,,,/Assets/TempleRooms/IconAtziri.png";

    [ObservableProperty] private bool _isTempleCheatSheetOpen;
    [ObservableProperty] private string _templeCheatSheetToggleLabel = "Open Room Connection Cheat Sheet ▾";

    [ObservableProperty] private TempleRouteTemplate? _selectedTempleTemplate;
    [ObservableProperty] private TempleRoomKind _selectedTempleTool = TempleRoomKind.Garrison;
    [ObservableProperty] private string _selectedTempleToolLabel = "Place: Garrison";
    [ObservableProperty] private string _templeToolMode = "Place";
    [ObservableProperty] private bool _templeAllowRussianTech;
    [ObservableProperty] private string _templeCheatSheetSearch = string.Empty;
    [ObservableProperty] private string _templeSummaryKpi = "Rooms: 0";
    [ObservableProperty] private string _templeDestabKpi = "Destab: ~0";
    [ObservableProperty] private string _templeBuffKpi = "Buffs: Golem +0% · Spy +0% · Thaum +0%";
    [ObservableProperty] private string _templeAtziriKpi = "Atziri Gate: Closed";
    [ObservableProperty] private string _templeRouteStrategyText = string.Empty;
    [ObservableProperty] private string _templeStatusText = "Select a template or click a room in the palette to place on the 9×9 grid.";
    [ObservableProperty] private string _templeWarningsText = string.Empty;

    private void InitializeAtziriTemple()
    {
        TempleTemplates.Clear();
        foreach (var tpl in AtziriTempleService.BuiltInTemplates)
            TempleTemplates.Add(tpl);

        RebuildTemplePalette();
        RebuildTempleCheatSheet();

        _selectedTempleTemplate = TempleTemplates.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedTempleTemplate));
        if (_selectedTempleTemplate is not null)
            ApplyTempleTemplate(_selectedTempleTemplate);
        else
            RecomputeAtziriTemple();
    }

    partial void OnSelectedTempleTemplateChanged(TempleRouteTemplate? value)
    {
        if (value is not null)
            ApplyTempleTemplate(value);
    }

    partial void OnTempleAllowRussianTechChanged(bool value)
    {
        RecomputeAtziriTemple();
    }

    partial void OnTempleCheatSheetSearchChanged(string value)
    {
        RebuildTempleCheatSheet();
    }

    private void ApplyTempleTemplate(TempleRouteTemplate template)
    {
        Array.Clear(_templeGrid);
        Array.Clear(_templeManualBoosts);
        Array.Clear(_templeLocks);

        _templeGrid[AtziriTempleService.EntranceX, AtziriTempleService.EntranceY] = TempleRoomKind.Path;

        foreach (var p in template.Placements)
        {
            if (p.X is >= 0 and < AtziriTempleService.GridSize && p.Y is >= 0 and < AtziriTempleService.GridSize)
            {
                _templeGrid[p.X, p.Y] = p.Kind;
                _templeManualBoosts[p.X, p.Y] = p.ManualTierBoost;
                _templeLocks[p.X, p.Y] = p.IsLocked;
            }
        }

        _templeAllowRussianTech = template.RequiresRussianTech;
        OnPropertyChanged(nameof(TempleAllowRussianTech));
        TempleRouteStrategyText = $"{template.Summary}  —  Route: {template.RouteStrategy}";
        TempleStatusText = $"Loaded template: {template.Name}. Click any green highlighted cell to customize or right-click to clear.";
        RecomputeAtziriTemple();
    }

    private static string? GetTempleRoomIconUri(TempleRoomKind kind) => kind switch
    {
        TempleRoomKind.Architect => "pack://application:,,,/Assets/TempleRooms/IconArchitect.png",
        TempleRoomKind.Garrison => "pack://application:,,,/Assets/TempleRooms/IconGarrison.png",
        TempleRoomKind.TranscendentBarrack => "pack://application:,,,/Assets/TempleRooms/IconTranscendentBarracks.png",
        TempleRoomKind.LegionBarrack => "pack://application:,,,/Assets/TempleRooms/IconViperLegionBarracks.png",
        TempleRoomKind.Commander => "pack://application:,,,/Assets/TempleRooms/IconCommander.png",
        TempleRoomKind.Armoury => "pack://application:,,,/Assets/TempleRooms/IconArmoury.png",
        TempleRoomKind.Spymaster => "pack://application:,,,/Assets/TempleRooms/IconViperSpymaster.png",
        TempleRoomKind.Smithy => "pack://application:,,,/Assets/TempleRooms/IconSmithy.png",
        TempleRoomKind.Generator => "pack://application:,,,/Assets/TempleRooms/IconGenerator.png",
        TempleRoomKind.GolemWorks => "pack://application:,,,/Assets/TempleRooms/IconGolemWorks.png",
        TempleRoomKind.SynthfleshLab => "pack://application:,,,/Assets/TempleRooms/IconSynthflesh.png",
        TempleRoomKind.FleshSurgeon => "pack://application:,,,/Assets/TempleRooms/IconFleshSurgeon.png",
        TempleRoomKind.AlchemyLab => "pack://application:,,,/Assets/TempleRooms/IconAlchemyLab.png",
        TempleRoomKind.Thaumaturge => "pack://application:,,,/Assets/TempleRooms/IconThaumaturge.png",
        TempleRoomKind.CorruptionChamber => "pack://application:,,,/Assets/TempleRooms/IconCorruption.png",
        TempleRoomKind.SacrificialChamber => "pack://application:,,,/Assets/TempleRooms/IconSacrificialChamber.png",
        TempleRoomKind.SealedVault => "pack://application:,,,/Assets/TempleRooms/IconVault.png",
        _ => null
    };

    private void RebuildTemplePalette()
    {
        TemplePaletteItems.Clear();
        foreach (var room in AtziriTempleService.AllRooms.Where(r => r.IsPlaceableInPalette))
        {
            var conns = room.PlacementConnections.Count == 0
                ? (room.Kind == TempleRoomKind.Path ? "Connects to any room" : "Path only")
                : string.Join(", ", room.PlacementConnections.Select(k => _templeService.GetDefinition(k).Name));

            string tip = $"{room.Name} ({room.Category})\nConnects to: {conns}\nUpgrades: {room.UpgradeRule}\nT1: {room.Tier1Effect}\nT3: {room.Tier3Effect}";
            var iconUri = GetTempleRoomIconUri(room.Kind);
            TemplePaletteItems.Add(new TemplePaletteItemVm(
                room.Kind,
                room.Name,
                room.ShortCode,
                room.AccentHex,
                room.Category,
                iconUri,
                !string.IsNullOrEmpty(iconUri),
                TempleToolMode == "Place" && SelectedTempleTool == room.Kind,
                tip));
        }
    }

    private void RebuildTempleCheatSheet()
    {
        TempleCheatSheetRows.Clear();
        foreach (var row in _templeService.GetCheatSheet(TempleCheatSheetSearch))
        {
            var iconUri = GetTempleRoomIconUri(row.Kind);
            TempleCheatSheetRows.Add(new TempleCheatSheetRowVm(row, iconUri, !string.IsNullOrEmpty(iconUri)));
        }
    }

    [RelayCommand]
    private void ToggleTempleCheatSheet()
    {
        IsTempleCheatSheetOpen = !IsTempleCheatSheetOpen;
        TempleCheatSheetToggleLabel = IsTempleCheatSheetOpen
            ? "Close Room Connection Cheat Sheet ▴"
            : "Open Room Connection Cheat Sheet ▾";
    }

    private void RecomputeAtziriTemple()
    {
        var activeTool = TempleToolMode == "Place" ? SelectedTempleTool : TempleRoomKind.Empty;
        var report = _templeService.EvaluateGrid(_templeGrid, _templeManualBoosts, _templeLocks, activeTool, TempleAllowRussianTech);

        TempleGridCells.Clear();
        foreach (var c in report.Cells)
        {
            var def = c.IsOccupied ? _templeService.GetDefinition(c.Kind) : null;
            bool isAtziriGate = c.X == AtziriTempleService.AtziriGateX && c.Y == AtziriTempleService.AtziriGateY;

            string shortCode = c.IsFixedEntrance
                ? "IN"
                : c.IsOccupied
                    ? def!.ShortCode
                    : isAtziriGate
                        ? "ATZ"
                        : string.Empty;

            string tierLabel = c.IsFixedEntrance
                ? "START"
                : c.Kind is TempleRoomKind.Path or TempleRoomKind.Architect or TempleRoomKind.Empty
                    ? (isAtziriGate && !c.IsOccupied ? "GATE" : string.Empty)
                    : $"T{c.ComputedTier}";

            string accentHex = c.IsFixedEntrance
                ? "#4DD0E1"
                : c.IsOccupied
                    ? def!.AccentHex
                    : c.IsValidPlacementForSelectedTool
                        ? "#2E7D32"
                        : "#262834";

            string borderHex = c.IsLocked
                ? "#FFD54F"
                : c.CreatesLoopWarning
                    ? "#FFB74D"
                    : c.IsValidPlacementForSelectedTool
                        ? "#66BB6A"
                        : isAtziriGate
                            ? "#E57373"
                            : c.IsDestabilizationTarget
                                ? "#EF5350"
                                : "#3A3D4D";

            string tip;
            if (c.IsFixedEntrance)
            {
                tip = "Fixed Entrance (4,8) — Starting Path tile.";
            }
            else if (c.IsOccupied)
            {
                string effect = c.ComputedTier switch
                {
                    >= 3 => def!.Tier3Effect,
                    2 => def!.Tier2Effect,
                    _ => def!.Tier1Effect
                };
                var flags = new List<string>();
                if (c.IsPowered) flags.Add("Powered (+1 Tier)");
                if (c.ManualTierBoost > 0) flags.Add($"Medallion +{c.ManualTierBoost}");
                if (c.IsLocked) flags.Add("Locked (Destab Protected)");
                if (c.IsDestabilizationTarget) flags.Add("Destab Candidate (Leaf/Loop)");
                if (isAtziriGate) flags.Add("Connected to Atziri's Chamber");

                string flagLine = flags.Count > 0 ? $"\n[{string.Join(" · ", flags)}]" : string.Empty;
                tip = $"{def!.Name} (T{c.ComputedTier}) [{c.X},{c.Y}]\n{effect}\nUpgrades: {def.UpgradeRule}{flagLine}\nRight-click to clear.";
            }
            else if (c.IsValidPlacementForSelectedTool)
            {
                string loopNote = c.CreatesLoopWarning ? "\n⚠ Placing here creates a loop (affects destabilization)." : string.Empty;
                tip = $"Valid slot [{c.X},{c.Y}] for {_templeService.GetDefinition(activeTool).Name}.{loopNote}";
            }
            else
            {
                tip = isAtziriGate
                    ? $"Atziri Gate [{c.X},{c.Y}] — Connect any room here to reach Atziri's Chamber."
                    : $"Empty slot [{c.X},{c.Y}]";
            }

            var cellIconUri = c.IsOccupied ? GetTempleRoomIconUri(c.Kind) : null;
            TempleGridCells.Add(new TempleGridCellVm(
                c.X, c.Y, c.Kind,
                shortCode,
                c.IsOccupied ? def!.Name : string.Empty,
                tierLabel,
                accentHex,
                borderHex,
                cellIconUri,
                !string.IsNullOrEmpty(cellIconUri),
                c.IsOccupied,
                c.IsPowered,
                c.IsLocked,
                c.IsFixedEntrance,
                isAtziriGate,
                c.IsValidPlacementForSelectedTool,
                c.CreatesLoopWarning,
                c.IsDestabilizationTarget,
                tip));
        }

        TempleActiveBonuses.Clear();
        foreach (var b in report.ActiveBonuses)
            TempleActiveBonuses.Add(b);

        TempleSummaryKpi = $"Rooms: {report.ConnectedRoomCount}/{report.TotalRoomCount}";
        TempleDestabKpi = $"Destab: ~{report.EstimatedDestabilizedCount}/run";
        TempleBuffKpi = $"Golem +{report.GolemBuffPercent:0.#}% · Spy +{report.SpymasterBuffPercent:0.#}% · Thaum +{report.ThaumaturgeBuffPercent:0.#}%";
        TempleAtziriKpi = report.ConnectsToAtziri ? "Atziri Gate: Connected" : "Atziri Gate: Open (4,0)";
        TempleWarningsText = report.Warnings.Count > 0 ? string.Join("  |  ", report.Warnings) : string.Empty;
    }

    [RelayCommand]
    private void SelectTemplePaletteItem(TemplePaletteItemVm? item)
    {
        if (item is null) return;
        SelectedTempleTool = item.Kind;
        TempleToolMode = "Place";
        SelectedTempleToolLabel = $"Place: {item.Name}";
        RebuildTemplePalette();
        RecomputeAtziriTemple();
    }

    [RelayCommand]
    private void SelectTempleMode(string? mode)
    {
        if (string.IsNullOrWhiteSpace(mode)) return;
        TempleToolMode = mode;
        SelectedTempleToolLabel = mode switch
        {
            "Medallion" => "Mode: Medallion (+1 Tier boost)",
            "Lock" => "Mode: Lock (Toggle Destab Protection)",
            "Erase" => "Mode: Erase (Click room to clear)",
            _ => $"Place: {_templeService.GetDefinition(SelectedTempleTool).Name}"
        };
        RebuildTemplePalette();
        RecomputeAtziriTemple();
    }

    [RelayCommand]
    private void ClickTempleCell(TempleGridCellVm? cell)
    {
        if (cell is null) return;
        if (cell.IsFixedEntrance)
        {
            TempleStatusText = "Entrance (4,8) is fixed and cannot be modified.";
            return;
        }

        switch (TempleToolMode)
        {
            case "Erase":
                _templeGrid[cell.X, cell.Y] = TempleRoomKind.Empty;
                _templeManualBoosts[cell.X, cell.Y] = 0;
                _templeLocks[cell.X, cell.Y] = false;
                TempleStatusText = $"Cleared cell ({cell.X},{cell.Y}).";
                break;

            case "Lock":
                if (_templeGrid[cell.X, cell.Y] == TempleRoomKind.Empty)
                {
                    TempleStatusText = "Place a room before locking it.";
                    return;
                }
                _templeLocks[cell.X, cell.Y] = !_templeLocks[cell.X, cell.Y];
                TempleStatusText = _templeLocks[cell.X, cell.Y]
                    ? $"Locked {cell.RoomName} at ({cell.X},{cell.Y}) against destabilization."
                    : $"Unlocked {cell.RoomName} at ({cell.X},{cell.Y}).";
                break;

            case "Medallion":
                if (_templeGrid[cell.X, cell.Y] == TempleRoomKind.Empty)
                {
                    TempleStatusText = "Place a room before applying a Medallion.";
                    return;
                }
                _templeManualBoosts[cell.X, cell.Y] = (_templeManualBoosts[cell.X, cell.Y] + 1) % 3;
                TempleStatusText = $"Set Medallion boost on {cell.RoomName} ({cell.X},{cell.Y}) to +{_templeManualBoosts[cell.X, cell.Y]}.";
                break;

            default:
                // Place mode
                if (_templeGrid[cell.X, cell.Y] != TempleRoomKind.Empty)
                {
                    // Clicking an occupied cell with the same room clears it; otherwise report occupied
                    if (_templeGrid[cell.X, cell.Y] == SelectedTempleTool)
                    {
                        _templeGrid[cell.X, cell.Y] = TempleRoomKind.Empty;
                        _templeManualBoosts[cell.X, cell.Y] = 0;
                        _templeLocks[cell.X, cell.Y] = false;
                        TempleStatusText = $"Removed {cell.RoomName} at ({cell.X},{cell.Y}).";
                    }
                    else
                    {
                        TempleStatusText = $"Cell ({cell.X},{cell.Y}) already has {cell.RoomName}. Switch to Erase mode or click it again with the same room to clear.";
                        return;
                    }
                }
                else
                {
                    if (!_templeService.CanPlaceRoomAt(_templeGrid, cell.X, cell.Y, SelectedTempleTool, TempleAllowRussianTech, out var reason))
                    {
                        TempleStatusText = $"Cannot place here: {reason}";
                        return;
                    }
                    _templeGrid[cell.X, cell.Y] = SelectedTempleTool;
                    _templeManualBoosts[cell.X, cell.Y] = 0;
                    TempleStatusText = $"Placed {_templeService.GetDefinition(SelectedTempleTool).Name} at ({cell.X},{cell.Y}).";
                }
                break;
        }

        RecomputeAtziriTemple();
    }

    [RelayCommand]
    private void FocusCheatSheetRoom(TempleCheatSheetRowVm? row)
    {
        if (row is null) return;
        var entry = row.Entry;
        var targetKind = entry.Kind is TempleRoomKind.LegionBarrack or TempleRoomKind.TranscendentBarrack
            ? TempleRoomKind.Garrison
            : entry.Kind;

        SelectedTempleTool = targetKind;
        TempleToolMode = "Place";
        SelectedTempleToolLabel = entry.Kind != targetKind
            ? $"Place: Garrison (transforms → {entry.Name})"
            : $"Place: {entry.Name}";
        TempleStatusText = $"Highlighting valid placements for {entry.Name} on the 9×9 grid.";
        RebuildTemplePalette();
        RecomputeAtziriTemple();
    }

    [RelayCommand]
    private void LoadSelectedTempleTemplate()
    {
        if (SelectedTempleTemplate is not null)
            ApplyTempleTemplate(SelectedTempleTemplate);
    }

    [RelayCommand]
    private void ClearTempleGrid()
    {
        var blank = TempleTemplates.FirstOrDefault(t => t.Id == "blank_canvas");
        if (blank is not null)
            SelectedTempleTemplate = blank;
        else
        {
            Array.Clear(_templeGrid);
            Array.Clear(_templeManualBoosts);
            Array.Clear(_templeLocks);
            _templeGrid[AtziriTempleService.EntranceX, AtziriTempleService.EntranceY] = TempleRoomKind.Path;
            RecomputeAtziriTemple();
        }
    }

    [RelayCommand]
    private void OpenSulozorPlanner()
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://sulozor.github.io/#/atziri-temple") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            TempleStatusText = $"Could not open browser: {ex.Message}";
        }
    }
}
