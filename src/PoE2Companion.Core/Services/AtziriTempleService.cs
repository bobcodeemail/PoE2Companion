using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// Clean-room Path of Exile 2 Atziri's Temple (Vaal Temple) layout evaluator,
/// room-connection rules engine, optimal route templates, and cheat-sheet provider.
/// Rules modeled after community mechanics documented on sulozor.github.io/#/atziri-temple.
/// </summary>
public sealed class AtziriTempleService
{
    public const int GridSize = 9;
    public const int EntranceX = 4;
    public const int EntranceY = 8;
    public const int AtziriGateX = 4;
    public const int AtziriGateY = 0;

    private static readonly (int Dx, int Dy)[] CardinalOffsets = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    public static IReadOnlyList<TempleRoomDefinition> AllRooms { get; } = BuildRoomDefinitions();

    public static IReadOnlyDictionary<TempleRoomKind, TempleRoomDefinition> RoomLookup { get; } =
        AllRooms.ToDictionary(r => r.Kind);

    public static IReadOnlyList<TempleRouteTemplate> BuiltInTemplates { get; } = BuildTemplates();

    public static IReadOnlyList<string> KeyMechanicsRules { get; } =
    [
        "Entrance is fixed at bottom-center (4,8). Any room placed at top-center (4,0) automatically connects to Atziri's Chamber.",
        "Garrison auto-transforms: place adjacent to Spymaster → Legion Barrack (Rare Monsters), or adjacent to Synthflesh Lab → Transcendent Barrack (Magic Monsters).",
        "Generator Power (BFS): powers Golem Works, Smithy, Synthflesh Lab, and Transcendent Barrack (+1 Tier) within 3 / 4 / 5 tiles (T1/T2/T3). Power stops at power-consuming rooms.",
        "Chaining Limits: Armoury allows max 1 adjacent Smithy · Alchemy Lab allows max 2 connected Thaumaturge's · Golem → Smithy → Golem linear chain is blocked.",
        "Diminishing Returns: First 3 copies of a non-buff room give 100%; copy 4+ scales by 0.9ⁿ (90%, 81%, 73%...). Buffing rooms (Spymaster, Golem Works, Thaumaturge's) are immune to DR.",
        "Destabilization: Closing a temple removes max(1, floor(rooms × 10%)) leaf/loop rooms (+1 if Architect killed, +1 if Atziri killed). Lock Medallions absorb removal; keep a single clean snake chain with fodder ends."
    ];

    public TempleRoomDefinition GetDefinition(TempleRoomKind kind) =>
        RoomLookup.TryGetValue(kind, out var def) ? def : RoomLookup[TempleRoomKind.Path];

    public IReadOnlyList<TempleCheatSheetEntry> GetCheatSheet(string? searchFilter = null)
    {
        var query = (searchFilter ?? string.Empty).Trim();
        var entries = new List<TempleCheatSheetEntry>();

        foreach (var room in AllRooms)
        {
            if (room.Kind is TempleRoomKind.Empty or TempleRoomKind.Path or TempleRoomKind.Architect)
                continue;

            var placementNames = room.PlacementConnections
                .Select(k => GetDefinition(k).Name)
                .ToList();
            if (placementNames.Count == 0)
                placementNames.Add("Path only");

            var connOnlyNames = room.ConnectivityOnlyConnections
                .Select(k => GetDefinition(k).Name)
                .ToList();

            var effects = $"T1: {room.Tier1Effect}  |  T2: {room.Tier2Effect}  |  T3: {room.Tier3Effect}";

            var entry = new TempleCheatSheetEntry(
                room.Kind,
                room.Name,
                room.ShortCode,
                room.AccentHex,
                room.Category,
                placementNames,
                connOnlyNames,
                room.UpgradeRule,
                effects,
                room.SpecialRule);

            if (!string.IsNullOrWhiteSpace(query))
            {
                bool hit = entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || entry.ShortCode.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || entry.Category.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || entry.UpgradeRule.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || entry.EffectsSummary.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || entry.SpecialRule.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || entry.PlacementTargets.Any(t => t.Contains(query, StringComparison.OrdinalIgnoreCase))
                    || entry.ConnectivityOnlyTargets.Any(t => t.Contains(query, StringComparison.OrdinalIgnoreCase));
                if (!hit) continue;
            }

            entries.Add(entry);
        }

        return entries;
    }

    /// <summary>
    /// Returns true if two adjacent room kinds are allowed to connect.
    /// When <paramref name="forPlacement"/> is true, enforces strict placement rules;
    /// when false, also permits post-transform connectivity-only links.
    /// </summary>
    public bool CanRoomsConnect(TempleRoomKind a, TempleRoomKind b, bool forPlacement, bool allowRussianTech = false)
    {
        if (a == TempleRoomKind.Empty || b == TempleRoomKind.Empty)
            return false;

        if (a == TempleRoomKind.Path || b == TempleRoomKind.Path)
            return true;

        if (a == TempleRoomKind.Architect || b == TempleRoomKind.Architect)
            return true;

        if (a == TempleRoomKind.SealedVault || b == TempleRoomKind.SealedVault)
            return false;

        var defA = GetDefinition(a);
        var defB = GetDefinition(b);

        bool directA = defA.PlacementConnections.Contains(b);
        bool directB = defB.PlacementConnections.Contains(a);

        if (forPlacement)
        {
            // Directional placement check: room 'a' being placed must explicitly allow connecting to neighbor 'b'
            if (directA)
                return true;

            // Russian Tech permits Commander <-> Legion Barrack post-transform chaining
            if (allowRussianTech && a == TempleRoomKind.Commander && b == TempleRoomKind.LegionBarrack)
                return true;

            return false;
        }

        return directA || directB
            || defA.ConnectivityOnlyConnections.Contains(b)
            || defB.ConnectivityOnlyConnections.Contains(a);
    }

    public bool CanPlaceRoomAt(
        TempleRoomKind[,] grid,
        int x,
        int y,
        TempleRoomKind toolKind,
        bool allowRussianTech,
        out string reason)
    {
        reason = string.Empty;

        if (x < 0 || x >= GridSize || y < 0 || y >= GridSize)
        {
            reason = "Out of bounds.";
            return false;
        }

        if (x == EntranceX && y == EntranceY)
        {
            reason = "Fixed Entrance (4,8) cannot be overwritten.";
            return false;
        }

        if (toolKind == TempleRoomKind.Empty)
            return true;

        if (grid[x, y] != TempleRoomKind.Empty)
        {
            reason = "Cell is already occupied (right-click to clear).";
            return false;
        }

        var neighbors = GetOccupiedNeighbors(grid, x, y);
        if (neighbors.Count == 0)
        {
            reason = "Must be placed adjacent to an existing connected room or Path.";
            return false;
        }

        if (toolKind == TempleRoomKind.Path || toolKind == TempleRoomKind.Architect)
            return true;

        bool hasCompatibleNeighbor = neighbors.Any(n => CanRoomsConnect(toolKind, n.Kind, forPlacement: true, allowRussianTech));
        if (!hasCompatibleNeighbor)
        {
            var allowed = GetDefinition(toolKind).PlacementConnections.Select(k => GetDefinition(k).Name);
            reason = $"{GetDefinition(toolKind).Name} requires an adjacent Path or: {string.Join(", ", allowed)}.";
            return false;
        }

        // Chaining cap: Armoury can have at most 1 adjacent Smithy
        if (toolKind == TempleRoomKind.Smithy)
        {
            foreach (var n in neighbors.Where(n => n.Kind == TempleRoomKind.Armoury))
            {
                int existingSmithies = GetOccupiedNeighbors(grid, n.X, n.Y).Count(nn => nn.Kind == TempleRoomKind.Smithy);
                if (existingSmithies >= 1)
                {
                    reason = "Armoury can have at most 1 adjacent Smithy.";
                    return false;
                }
            }

            // Golem -> Smithy -> Golem linear block
            int adjacentGolems = neighbors.Count(n => n.Kind == TempleRoomKind.GolemWorks);
            if (adjacentGolems >= 2)
            {
                reason = "Golem Works → Smithy → Golem Works chain is prevented.";
                return false;
            }
        }

        if (toolKind == TempleRoomKind.GolemWorks)
        {
            foreach (var n in neighbors.Where(n => n.Kind == TempleRoomKind.Smithy))
            {
                int existingGolems = GetOccupiedNeighbors(grid, n.X, n.Y).Count(nn => nn.Kind == TempleRoomKind.GolemWorks);
                if (existingGolems >= 1)
                {
                    reason = "Golem Works → Smithy → Golem Works chain is prevented.";
                    return false;
                }
            }
        }

        // Alchemy Lab can have at most 2 connected Thaumaturge's
        if (toolKind == TempleRoomKind.Thaumaturge)
        {
            foreach (var n in neighbors.Where(n => n.Kind == TempleRoomKind.AlchemyLab))
            {
                int existingThaum = GetOccupiedNeighbors(grid, n.X, n.Y).Count(nn => nn.Kind == TempleRoomKind.Thaumaturge);
                if (existingThaum >= 2)
                {
                    reason = "Alchemy Lab can have at most 2 connected Thaumaturge's.";
                    return false;
                }
            }
        }

        if (toolKind == TempleRoomKind.AlchemyLab)
        {
            int adjacentThaum = neighbors.Count(n => n.Kind == TempleRoomKind.Thaumaturge);
            if (adjacentThaum > 2)
            {
                reason = "Alchemy Lab can have at most 2 connected Thaumaturge's.";
                return false;
            }
        }

        return true;
    }

    public TempleEvaluationReport EvaluateGrid(
        TempleRoomKind[,] rawGrid,
        int[,] manualBoosts,
        bool[,] locks,
        TempleRoomKind selectedTool,
        bool allowRussianTech)
    {
        // 1. Copy and apply automatic Garrison transformations
        var resolved = new TempleRoomKind[GridSize, GridSize];
        for (int y = 0; y < GridSize; y++)
        {
            for (int x = 0; x < GridSize; x++)
                resolved[x, y] = rawGrid[x, y];
        }

        resolved[EntranceX, EntranceY] = TempleRoomKind.Path;

        for (int y = 0; y < GridSize; y++)
        {
            for (int x = 0; x < GridSize; x++)
            {
                if (resolved[x, y] != TempleRoomKind.Garrison) continue;
                var neigh = GetOccupiedNeighbors(resolved, x, y);
                if (neigh.Any(n => n.Kind == TempleRoomKind.Spymaster))
                    resolved[x, y] = TempleRoomKind.LegionBarrack;
                else if (neigh.Any(n => n.Kind == TempleRoomKind.SynthfleshLab))
                    resolved[x, y] = TempleRoomKind.TranscendentBarrack;
            }
        }

        // 2. BFS from Entrance (4,8) using connectivity rules
        var connected = new bool[GridSize, GridSize];
        var queue = new Queue<(int X, int Y)>();
        connected[EntranceX, EntranceY] = true;
        queue.Enqueue((EntranceX, EntranceY));

        while (queue.Count > 0)
        {
            var (cx, cy) = queue.Dequeue();
            var curKind = resolved[cx, cy];
            foreach (var (dx, dy) in CardinalOffsets)
            {
                int nx = cx + dx;
                int ny = cy + dy;
                if (nx < 0 || nx >= GridSize || ny < 0 || ny >= GridSize) continue;
                if (connected[nx, ny] || resolved[nx, ny] == TempleRoomKind.Empty) continue;
                if (CanRoomsConnect(curKind, resolved[nx, ny], forPlacement: false, allowRussianTech))
                {
                    connected[nx, ny] = true;
                    queue.Enqueue((nx, ny));
                }
            }
        }

        // 3. First-pass base tier computation (without generator power)
        var tiers = new int[GridSize, GridSize];
        for (int y = 0; y < GridSize; y++)
        {
            for (int x = 0; x < GridSize; x++)
            {
                var k = resolved[x, y];
                if (k == TempleRoomKind.Empty) continue;
                tiers[x, y] = ComputeBaseTier(resolved, x, y, k, manualBoosts[x, y]);
            }
        }

        // 4. Generator Power BFS (3/4/5 tiles depending on Generator tier; stops at power consumers)
        var powerCount = new int[GridSize, GridSize];
        for (int y = 0; y < GridSize; y++)
        {
            for (int x = 0; x < GridSize; x++)
            {
                if (resolved[x, y] != TempleRoomKind.Generator || !connected[x, y]) continue;
                int range = tiers[x, y] switch { >= 3 => 5, 2 => 4, _ => 3 };
                var visited = new bool[GridSize, GridSize];
                var bfs = new Queue<(int X, int Y, int Dist)>();
                visited[x, y] = true;
                bfs.Enqueue((x, y, 0));

                while (bfs.Count > 0)
                {
                    var (cx, cy, dist) = bfs.Dequeue();
                    if (dist >= range) continue;
                    foreach (var (dx, dy) in CardinalOffsets)
                    {
                        int nx = cx + dx;
                        int ny = cy + dy;
                        if (nx < 0 || nx >= GridSize || ny < 0 || ny >= GridSize) continue;
                        if (visited[nx, ny] || resolved[nx, ny] == TempleRoomKind.Empty) continue;
                        if (!CanRoomsConnect(resolved[cx, cy], resolved[nx, ny], forPlacement: false, allowRussianTech)) continue;

                        visited[nx, ny] = true;
                        var targetKind = resolved[nx, ny];
                        if (GetDefinition(targetKind).IsPowerConsumer)
                        {
                            powerCount[nx, ny]++;
                            // Power stops at power-consuming rooms (does not relay further)
                            continue;
                        }
                        bfs.Enqueue((nx, ny, dist + 1));
                    }
                }
            }
        }

        // Apply power tier bonus (+1 for powered consumers; Golem Works stacks up to 2 Generators)
        var powered = new bool[GridSize, GridSize];
        for (int y = 0; y < GridSize; y++)
        {
            for (int x = 0; x < GridSize; x++)
            {
                if (powerCount[x, y] <= 0) continue;
                powered[x, y] = true;
                int bonus = resolved[x, y] == TempleRoomKind.GolemWorks
                    ? Math.Min(2, powerCount[x, y])
                    : 1;
                tiers[x, y] = Math.Clamp(tiers[x, y] + bonus, 1, 3);
            }
        }

        // 5. Identify destabilization candidates (connected non-Path, non-Architect rooms that can be removed without disconnecting others)
        var destabTarget = new bool[GridSize, GridSize];
        int connectedRoomsTotal = 0;
        for (int y = 0; y < GridSize; y++)
        {
            for (int x = 0; x < GridSize; x++)
            {
                if (connected[x, y] && resolved[x, y] != TempleRoomKind.Empty)
                    connectedRoomsTotal++;
            }
        }

        for (int y = 0; y < GridSize; y++)
        {
            for (int x = 0; x < GridSize; x++)
            {
                if (!connected[x, y]) continue;
                var k = resolved[x, y];
                if (k is TempleRoomKind.Empty or TempleRoomKind.Path or TempleRoomKind.Architect) continue;

                // Leaf check or articulation check
                int deg = CountConnectedNeighbors(resolved, connected, x, y, allowRussianTech);
                if (deg <= 1 || !IsArticulationPoint(resolved, connected, x, y, connectedRoomsTotal, allowRussianTech))
                    destabTarget[x, y] = true;
            }
        }

        // 6. Build cell states + valid placement highlights
        var cells = new List<TempleCellState>(GridSize * GridSize);
        int totalRooms = 0;
        int connectedNonPathRooms = 0;
        var warnings = new List<string>();

        for (int y = 0; y < GridSize; y++)
        {
            for (int x = 0; x < GridSize; x++)
            {
                var k = resolved[x, y];
                bool isFixed = x == EntranceX && y == EntranceY;
                if (k is not TempleRoomKind.Empty and not TempleRoomKind.Path and not TempleRoomKind.Architect)
                {
                    totalRooms++;
                    if (connected[x, y]) connectedNonPathRooms++;
                }

                bool validForTool = false;
                bool createsLoop = false;
                if (selectedTool != TempleRoomKind.Empty && k == TempleRoomKind.Empty)
                {
                    validForTool = CanPlaceRoomAt(resolved, x, y, selectedTool, allowRussianTech, out _);
                    if (validForTool)
                    {
                        int connNeigh = GetOccupiedNeighbors(resolved, x, y)
                            .Count(n => connected[n.X, n.Y] && CanRoomsConnect(selectedTool, n.Kind, forPlacement: false, allowRussianTech));
                        createsLoop = connNeigh >= 2;
                    }
                }

                cells.Add(new TempleCellState(
                    x, y, k,
                    k == TempleRoomKind.Empty ? 0 : tiers[x, y],
                    manualBoosts[x, y],
                    powered[x, y],
                    locks[x, y],
                    isFixed,
                    connected[x, y],
                    validForTool,
                    createsLoop,
                    destabTarget[x, y]));
            }
        }

        bool connectsToAtziri = connected[AtziriGateX, AtziriGateY] && resolved[AtziriGateX, AtziriGateY] != TempleRoomKind.Empty;
        int estDestab = totalRooms == 0 ? 0 : Math.Max(1, (int)Math.Floor(totalRooms * 0.10));

        if (totalRooms > 0 && !connectsToAtziri)
            warnings.Add("Top-center tile (4,0) is empty — connect any room to (4,0) to open Atziri's Chamber.");
        if (connectedNonPathRooms < totalRooms)
            warnings.Add($"{totalRooms - connectedNonPathRooms} room(s) are disconnected from the Entrance (4,8).");

        // 7. Compute Buffing Multipliers & Active Modifiers with Diminishing Returns (0.9^n beyond 3 copies)
        var connectedCells = cells.Where(c => c.IsOccupied && c.IsConnectedToEntrance).ToList();
        double golemBuff = SumBuffRoomPercent(connectedCells, TempleRoomKind.GolemWorks);
        double spymasterBuff = SumBuffRoomPercent(connectedCells, TempleRoomKind.Spymaster);
        double thaumBuff = SumBuffRoomPercent(connectedCells, TempleRoomKind.Thaumaturge);

        var bonuses = ComputeActiveBonuses(connectedCells, golemBuff, spymasterBuff, thaumBuff);

        return new TempleEvaluationReport(
            cells,
            totalRooms,
            connectedNonPathRooms,
            estDestab,
            golemBuff,
            spymasterBuff,
            thaumBuff,
            connectsToAtziri,
            bonuses,
            warnings);
    }

    private int ComputeBaseTier(TempleRoomKind[,] grid, int x, int y, TempleRoomKind kind, int manualBoost)
    {
        var neigh = GetOccupiedNeighbors(grid, x, y);
        int baseTier = 1;

        switch (kind)
        {
            case TempleRoomKind.Garrison:
            {
                bool hasCmd = neigh.Any(n => n.Kind == TempleRoomKind.Commander);
                bool hasArm = neigh.Any(n => n.Kind == TempleRoomKind.Armoury);
                baseTier = (hasCmd && hasArm) ? 3 : (hasCmd || hasArm) ? 2 : 1;
                break;
            }
            case TempleRoomKind.TranscendentBarrack:
            {
                bool hasSynth = neigh.Any(n => n.Kind == TempleRoomKind.SynthfleshLab);
                baseTier = hasSynth ? 2 : 1;
                break;
            }
            case TempleRoomKind.LegionBarrack:
            {
                bool hasSpy = neigh.Any(n => n.Kind == TempleRoomKind.Spymaster);
                bool hasArm = neigh.Any(n => n.Kind == TempleRoomKind.Armoury);
                baseTier = (hasSpy && hasArm) ? 3 : hasSpy ? 2 : 1;
                break;
            }
            case TempleRoomKind.Commander:
            {
                int cnt = neigh.Count(n => n.Kind is TempleRoomKind.Garrison or TempleRoomKind.TranscendentBarrack or TempleRoomKind.LegionBarrack);
                baseTier = cnt >= 3 ? 3 : cnt >= 2 ? 2 : 1;
                break;
            }
            case TempleRoomKind.Armoury:
            {
                bool hasSmithy = neigh.Any(n => n.Kind == TempleRoomKind.Smithy);
                bool hasAlch = neigh.Any(n => n.Kind == TempleRoomKind.AlchemyLab);
                baseTier = (hasSmithy && hasAlch) ? 3 : (hasSmithy || hasAlch) ? 2 : 1;
                break;
            }
            case TempleRoomKind.Smithy:
            {
                int golems = neigh.Count(n => n.Kind == TempleRoomKind.GolemWorks);
                baseTier = golems >= 2 ? 3 : golems >= 1 ? 2 : 1;
                break;
            }
            case TempleRoomKind.Generator:
            {
                bool hasThaum = neigh.Any(n => n.Kind == TempleRoomKind.Thaumaturge);
                bool hasSac = neigh.Any(n => n.Kind == TempleRoomKind.SacrificialChamber);
                baseTier = (hasThaum && hasSac) ? 3 : (hasThaum || hasSac) ? 2 : 1;
                break;
            }
            case TempleRoomKind.SynthfleshLab:
            {
                int surgeons = neigh.Count(n => n.Kind == TempleRoomKind.FleshSurgeon);
                baseTier = surgeons >= 2 ? 3 : surgeons >= 1 ? 2 : 1;
                break;
            }
            case TempleRoomKind.FleshSurgeon:
            {
                bool hasSynth = neigh.Any(n => n.Kind == TempleRoomKind.SynthfleshLab);
                baseTier = hasSynth ? 2 : 1;
                break;
            }
            case TempleRoomKind.AlchemyLab:
            {
                int thaum = neigh.Count(n => n.Kind == TempleRoomKind.Thaumaturge);
                baseTier = thaum >= 2 ? 3 : thaum >= 1 ? 2 : 1;
                break;
            }
            case TempleRoomKind.Thaumaturge:
            {
                int sac = neigh.Count(n => n.Kind == TempleRoomKind.SacrificialChamber);
                baseTier = sac >= 2 ? 3 : sac >= 1 ? 2 : 1;
                break;
            }
            case TempleRoomKind.CorruptionChamber:
            {
                int cnt = neigh.Count(n => n.Kind is TempleRoomKind.SacrificialChamber or TempleRoomKind.Thaumaturge);
                baseTier = cnt >= 2 ? 3 : cnt >= 1 ? 2 : 1;
                break;
            }
            default:
                baseTier = 1;
                break;
        }

        return Math.Clamp(baseTier + manualBoost, 1, 3);
    }

    private static double SumBuffRoomPercent(List<TempleCellState> cells, TempleRoomKind kind)
    {
        double total = 0;
        foreach (var c in cells.Where(c => c.Kind == kind))
        {
            total += c.ComputedTier switch
            {
                >= 3 => 30.0,
                2 => 15.0,
                _ => 7.5
            };
        }
        return total;
    }

    private static IReadOnlyList<TempleBonusLine> ComputeActiveBonuses(
        List<TempleCellState> cells,
        double golemBuff,
        double spymasterBuff,
        double thaumBuff)
    {
        var lines = new List<TempleBonusLine>();

        void AddScaled(TempleRoomKind kind, string label, double t1, double t2, double t3, double buffPercent)
        {
            var matching = cells.Where(c => c.Kind == kind).OrderByDescending(c => c.ComputedTier).ToList();
            if (matching.Count == 0) return;

            double sum = 0;
            double mult = 1.0 + buffPercent / 100.0;
            for (int i = 0; i < matching.Count; i++)
            {
                double baseVal = matching[i].ComputedTier switch { >= 3 => t3, 2 => t2, _ => t1 };
                double dr = i < 3 ? 1.0 : Math.Pow(0.9, i - 2);
                sum += Math.Floor(baseVal * mult * dr);
            }

            if (sum > 0)
            {
                string buffNote = buffPercent > 0 ? $" (×{mult:0.##})" : string.Empty;
                lines.Add(new TempleBonusLine(label, $"+{sum:0}%", $"{matching.Count}× {RoomLookup[kind].Name}{buffNote}"));
            }
        }

        AddScaled(TempleRoomKind.LegionBarrack, "Rare Monsters", 20, 40, 60, golemBuff);
        AddScaled(TempleRoomKind.TranscendentBarrack, "Magic Monsters", 20, 40, 60, golemBuff + spymasterBuff);
        AddScaled(TempleRoomKind.Garrison, "Monster Packs", 10, 15, 20, golemBuff);
        AddScaled(TempleRoomKind.Commander, "Rare Effectiveness", 15, 30, 60, golemBuff);
        AddScaled(TempleRoomKind.Armoury, "Humanoid Effectiveness", 15, 30, 60, golemBuff);
        AddScaled(TempleRoomKind.Smithy, "Chest Item Rarity", 15, 30, 60, golemBuff);
        AddScaled(TempleRoomKind.AlchemyLab, "Monster Item Rarity", 15, 30, 60, spymasterBuff);
        AddScaled(TempleRoomKind.CorruptionChamber, "Rare +1 Modifier Chance", 15, 30, 60, thaumBuff);
        AddScaled(TempleRoomKind.SacrificialChamber, "Rare Chests", 15, 30, 60, thaumBuff);
        AddScaled(TempleRoomKind.SynthfleshLab, "Experience Gain", 10, 20, 40, spymasterBuff);
        AddScaled(TempleRoomKind.FleshSurgeon, "Unique Effectiveness", 10, 20, 40, spymasterBuff);
        AddScaled(TempleRoomKind.Generator, "Construct Effectiveness", 15, 30, 60, spymasterBuff);
        AddScaled(TempleRoomKind.SealedVault, "Item Rarity (Vault)", 25, 25, 25, thaumBuff);

        return lines;
    }

    private List<(int X, int Y, TempleRoomKind Kind)> GetOccupiedNeighbors(TempleRoomKind[,] grid, int x, int y)
    {
        var list = new List<(int, int, TempleRoomKind)>(4);
        foreach (var (dx, dy) in CardinalOffsets)
        {
            int nx = x + dx;
            int ny = y + dy;
            if (nx < 0 || nx >= GridSize || ny < 0 || ny >= GridSize) continue;
            if (grid[nx, ny] != TempleRoomKind.Empty)
                list.Add((nx, ny, grid[nx, ny]));
        }
        return list;
    }

    private int CountConnectedNeighbors(TempleRoomKind[,] grid, bool[,] connected, int x, int y, bool allowRussianTech)
    {
        int count = 0;
        var cur = grid[x, y];
        foreach (var (dx, dy) in CardinalOffsets)
        {
            int nx = x + dx;
            int ny = y + dy;
            if (nx < 0 || nx >= GridSize || ny < 0 || ny >= GridSize) continue;
            if (!connected[nx, ny] || grid[nx, ny] == TempleRoomKind.Empty) continue;
            if (CanRoomsConnect(cur, grid[nx, ny], forPlacement: false, allowRussianTech))
                count++;
        }
        return count;
    }

    private bool IsArticulationPoint(TempleRoomKind[,] grid, bool[,] connected, int removeX, int removeY, int totalConnected, bool allowRussianTech)
    {
        if (removeX == EntranceX && removeY == EntranceY) return true;
        var visited = new bool[GridSize, GridSize];
        var q = new Queue<(int X, int Y)>();
        visited[EntranceX, EntranceY] = true;
        q.Enqueue((EntranceX, EntranceY));
        int reached = 1;

        while (q.Count > 0)
        {
            var (cx, cy) = q.Dequeue();
            var cur = grid[cx, cy];
            foreach (var (dx, dy) in CardinalOffsets)
            {
                int nx = cx + dx;
                int ny = cy + dy;
                if (nx < 0 || nx >= GridSize || ny < 0 || ny >= GridSize) continue;
                if ((nx == removeX && ny == removeY) || visited[nx, ny] || !connected[nx, ny]) continue;
                if (CanRoomsConnect(cur, grid[nx, ny], forPlacement: false, allowRussianTech))
                {
                    visited[nx, ny] = true;
                    reached++;
                    q.Enqueue((nx, ny));
                }
            }
        }

        return reached < totalConnected - 1;
    }

    private static IReadOnlyList<TempleRoomDefinition> BuildRoomDefinitions() =>
    [
        new(TempleRoomKind.Path, "Path", "PTH", "Core", "#8B93A7",
            "Connects any adjacent room.", "Connects any adjacent room.", "Connects any adjacent room.",
            "Does not upgrade.", "Universal connector; fixed Entrance at (4,8).",
            [], [], false, false, true),

        new(TempleRoomKind.Architect, "Architect", "ARC", "Boss", "#E57373",
            "Boss encounter (+1 destabilized room if defeated).", "Boss encounter.", "Boss encounter.",
            "Boss tile.", "Connects to adjacent rooms / Paths.",
            [], [], false, false, true),

        new(TempleRoomKind.Garrison, "Garrison", "GAR", "Military", "#E0A96D",
            "+10% Monster Packs", "+15% Monster Packs", "+20% Monster Packs",
            "T2: 1+ of Commander or Armoury · T3: Both Commander & Armoury",
            "Auto-transforms near Spymaster → Legion Barrack, or near Synthflesh Lab → Transcendent Barrack.",
            [TempleRoomKind.Commander, TempleRoomKind.Armoury, TempleRoomKind.Spymaster, TempleRoomKind.SynthfleshLab],
            [], false, false, true),

        new(TempleRoomKind.LegionBarrack, "Legion Barrack", "LEG", "Military", "#D97757",
            "+20% Rare Monsters", "+40% Rare Monsters", "+60% Rare Monsters",
            "Transformed from Garrison near Spymaster (starts T2) · T3: Adjacent Spymaster + Armoury",
            "Buffed by Golem Works. Primary rare-monster density engine.",
            [TempleRoomKind.Commander, TempleRoomKind.Armoury, TempleRoomKind.Spymaster],
            [], false, false, false),

        new(TempleRoomKind.TranscendentBarrack, "Transcendent Barrack", "TRN", "Military", "#7CC6FE",
            "+20% Magic Monsters", "+40% Magic Monsters", "+60% Magic Monsters",
            "Transformed from Garrison near Synthflesh Lab (starts T2) · +1 Tier when powered by Generator",
            "Buffed by both Golem Works & Spymaster. Upgrades Commander.",
            [TempleRoomKind.Commander, TempleRoomKind.Armoury, TempleRoomKind.SynthfleshLab],
            [], true, false, false),

        new(TempleRoomKind.Commander, "Commander", "CMD", "Military", "#F2C14E",
            "+15% Rare Monster Effectiveness", "+30% Rare Monster Effectiveness", "+60% Rare Monster Effectiveness",
            "T2: 2+ adjacent Garrison / Transcendent Barrack · T3: 3+ adjacent",
            "Cannot place directly next to Legion Barrack (connectivity-only after Garrison transforms).",
            [TempleRoomKind.Garrison, TempleRoomKind.TranscendentBarrack],
            [TempleRoomKind.LegionBarrack], false, false, true),

        new(TempleRoomKind.Armoury, "Armoury", "ARM", "Military", "#C89B6E",
            "+15% Humanoid Monster Effectiveness", "+30% Humanoid Monster Effectiveness", "+60% Humanoid Monster Effectiveness",
            "T2: 1+ of Smithy or Alchemy Lab · T3: Both Smithy & Alchemy Lab",
            "Max 1 adjacent Smithy per Armoury.",
            [TempleRoomKind.Garrison, TempleRoomKind.LegionBarrack, TempleRoomKind.TranscendentBarrack, TempleRoomKind.Smithy, TempleRoomKind.AlchemyLab],
            [], false, false, true),

        new(TempleRoomKind.Spymaster, "Spymaster", "SPY", "Buff / Intel", "#B388FF",
            "+7.5% Mod Effect (Gen / Synthflesh / Surgeon / Transcendent / Alchemy)",
            "+15% Mod Effect (Gen / Synthflesh / Surgeon / Transcendent / Alchemy)",
            "+30% Mod Effect (Gen / Synthflesh / Surgeon / Transcendent / Alchemy)",
            "Upgrades via Medallion / assassinating rival Spymasters.",
            "Immune to Diminishing Returns. Transforms adjacent Garrison → Legion Barrack.",
            [TempleRoomKind.Garrison, TempleRoomKind.LegionBarrack],
            [], false, true, true),

        new(TempleRoomKind.Smithy, "Smithy", "SMT", "Forge", "#FF8A65",
            "+15% Chest Item Rarity", "+30% Chest Item Rarity", "+60% Chest Item Rarity · Vaal Infuser",
            "Upgraded by adjacent Golem Works (1→T2, 2→T3) and +1 Tier from Generator power.",
            "Max 1 Smithy per Armoury. Golem → Smithy → Golem linear chain blocked.",
            [TempleRoomKind.Armoury, TempleRoomKind.GolemWorks],
            [], true, false, true),

        new(TempleRoomKind.GolemWorks, "Golem Works", "GLM", "Buff / Forge", "#FFB74D",
            "+7.5% Mod Effect (Garrison / Commander / Armoury / Smithy / Legion)",
            "+15% Mod Effect (Garrison / Commander / Armoury / Smithy / Legion)",
            "+30% Mod Effect · Adds High Priest",
            "No adjacency upgrades. Gains +1 Tier per Generator in range (stacks up to 2 Generators).",
            "Immune to Diminishing Returns. Powers up the entire Military/Forge wing.",
            [TempleRoomKind.Smithy],
            [], true, true, true),

        new(TempleRoomKind.Generator, "Generator", "GEN", "Power", "#4DD0E1",
            "+15% Construct Eff. · Powers 3 tiles", "+30% Construct Eff. · Powers 4 tiles", "+60% Construct Eff. · Powers 5 tiles · Corrupted Abomination",
            "T2: 1+ of Thaumaturge's or Sacrificial Chamber · T3: Both",
            "Must connect to Path/road. Powers Golem Works, Smithy, Synthflesh Lab, Transcendent Barrack.",
            [TempleRoomKind.Path],
            [TempleRoomKind.Thaumaturge, TempleRoomKind.SacrificialChamber], false, false, true),

        new(TempleRoomKind.SynthfleshLab, "Synthflesh Lab", "SYN", "Flesh", "#4DB6AC",
            "+10% Experience Gain", "+20% Experience Gain", "+40% Experience Gain",
            "T2: 1+ Flesh Surgeon · T3: 2+ Flesh Surgeon · Also +1 Tier from Generator power.",
            "Transforms adjacent Garrison → Transcendent Barrack.",
            [TempleRoomKind.Garrison, TempleRoomKind.TranscendentBarrack, TempleRoomKind.FleshSurgeon],
            [], true, false, true),

        new(TempleRoomKind.FleshSurgeon, "Flesh Surgeon", "SRG", "Flesh", "#80CBC4",
            "+10% Unique Monster Effectiveness", "+20% Unique Monster Effectiveness", "+40% Unique Monster Effectiveness · Limb Modification",
            "T2: 1+ Synthflesh Lab · T3: 1+ Synthflesh Lab (min T2).",
            "Buffed by Spymaster.",
            [TempleRoomKind.SynthfleshLab],
            [], false, false, true),

        new(TempleRoomKind.AlchemyLab, "Alchemy Lab", "ALC", "Arcane", "#81C784",
            "+15% Monster Item Rarity", "+30% Item Rarity · +25% Gold", "+60% Item Rarity · +50% Gold · Core Destabiliser",
            "T2: 1+ Thaumaturge's · T3: 2+ Thaumaturge's.",
            "Max 2 connected Thaumaturge's per Alchemy Lab. Buffed by Spymaster.",
            [TempleRoomKind.Armoury, TempleRoomKind.Thaumaturge],
            [], false, false, true),

        new(TempleRoomKind.Thaumaturge, "Thaumaturge's", "THM", "Buff / Arcane", "#CE93D8",
            "+7.5% Mod Effect (Corruption / Vault / Sacrifice)",
            "+15% Mod Effect (Corruption / Vault / Sacrifice)",
            "+30% Mod Effect · Quadrilla Sergeant · Crystallised Corruption",
            "T2: 1+ Sacrificial Chamber · T3: 2+ Sacrificial Chamber.",
            "Immune to Diminishing Returns. Bridges Alchemy Lab to Corruption/Sacrifice/Generator.",
            [TempleRoomKind.AlchemyLab, TempleRoomKind.SacrificialChamber, TempleRoomKind.CorruptionChamber, TempleRoomKind.Generator],
            [], false, true, true),

        new(TempleRoomKind.CorruptionChamber, "Corruption Chamber", "COR", "Vaal", "#EF5350",
            "+15% Rare +1 Mod Chance", "+30% Rare +1 Mod Chance", "+60% Rare +1 Mod Chance · Royal Sentinel · Architect's Orb",
            "T2: 1+ of Sacrificial Chamber or Thaumaturge's · T3: 2+ adjacent.",
            "Buffed by Thaumaturge's. Key source of Architect's Orbs.",
            [TempleRoomKind.Thaumaturge, TempleRoomKind.SacrificialChamber],
            [], false, false, true),

        new(TempleRoomKind.SacrificialChamber, "Sacrificial Chamber", "SAC", "Vaal", "#F06292",
            "Altar of Sacrifice: +15% Rare Chests · Unique Item",
            "Hall of Offerings: +30% Rare Chests · Unique Item",
            "Apex of Oblation: +60% Rare Chests · Vaal Cultivation Orb · Boss",
            "Upgrades by sacrificing a dead-end room or Path (use Medallion/Sacrifice boost).",
            "Buffed by Thaumaturge's. Upgrades adjacent Generator, Thaumaturge's, and Corruption Chamber.",
            [TempleRoomKind.Thaumaturge, TempleRoomKind.CorruptionChamber, TempleRoomKind.Generator],
            [], false, false, true),

        new(TempleRoomKind.SealedVault, "Sealed Vault", "VLT", "Loot", "#FFD54F",
            "+25% Item Rarity", "+25% Item Rarity", "+25% Item Rarity",
            "Fixed Tier 1.",
            "Connects to Path only. Buffed by Thaumaturge's.",
            [], [], false, false, true)
    ];

    private static IReadOnlyList<TempleRouteTemplate> BuildTemplates() =>
    [
        new(
            "meta_balanced_snake",
            "Most Efficient Route — Balanced Meta Snake",
            "Recommended",
            "Single protected snake chain from Entrance (4,8) to Atziri (4,0) inspired by musti_a / LLYD layouts. Combines Legion Barracks, Spymaster buffs, Smithy+Golem power core, and Alchemy/Thaumaturge/Corruption scaling with zero accidental loops.",
            "Build upward from (4,8) along the Legion+Spymaster+Armoury spine, branch the Generator+Thaumaturge+Sacrifice power core on the right, and feed Armoury→Smithy→Golem Works within Generator power range before terminating at Atziri (4,0).",
            false,
            [
                // Entrance spine: Legion Barrack + Spymaster + Armoury chain
                new(4, 7, TempleRoomKind.Garrison),
                new(3, 7, TempleRoomKind.Spymaster, ManualTierBoost: 1),
                new(5, 7, TempleRoomKind.Armoury),
                new(5, 6, TempleRoomKind.Garrison),
                new(6, 6, TempleRoomKind.Spymaster, ManualTierBoost: 1),
                new(4, 6, TempleRoomKind.Commander),

                // Forge + Golem Power Wing
                new(6, 7, TempleRoomKind.Smithy),
                new(7, 7, TempleRoomKind.GolemWorks),

                // Arcane + Power Core
                new(5, 5, TempleRoomKind.Armoury),
                new(6, 5, TempleRoomKind.AlchemyLab),
                new(6, 4, TempleRoomKind.Thaumaturge),
                new(7, 4, TempleRoomKind.SacrificialChamber, ManualTierBoost: 1),
                new(7, 5, TempleRoomKind.CorruptionChamber),
                new(5, 4, TempleRoomKind.Path),
                new(5, 3, TempleRoomKind.Generator), // Powered by adjacent Thaumaturge + connected to Path

                // Upper Rare-Farm Snake to Atziri (4,0)
                new(4, 5, TempleRoomKind.Garrison),
                new(3, 5, TempleRoomKind.Spymaster, ManualTierBoost: 1),
                new(4, 4, TempleRoomKind.Armoury),
                new(3, 4, TempleRoomKind.Smithy),
                new(2, 4, TempleRoomKind.GolemWorks),
                new(4, 3, TempleRoomKind.Garrison),
                new(3, 3, TempleRoomKind.Spymaster, ManualTierBoost: 1),
                new(4, 2, TempleRoomKind.Armoury),
                new(5, 2, TempleRoomKind.AlchemyLab),
                new(5, 1, TempleRoomKind.Thaumaturge),
                new(6, 1, TempleRoomKind.CorruptionChamber),
                new(6, 2, TempleRoomKind.SacrificialChamber, ManualTierBoost: 1),
                new(4, 1, TempleRoomKind.Garrison),
                new(3, 1, TempleRoomKind.Spymaster, ManualTierBoost: 1),
                new(4, 0, TempleRoomKind.Armoury, IsLocked: true) // Connects to Atziri's Chamber
            ]),

        new(
            "easy_rare_snake",
            "Easy Rare-Farm Snake (Milkybk / LLYD Style)",
            "Beginner",
            "Clean, beginner-friendly rare monster & item rarity snake. Easy to build with zero Russian Tech — focuses on T3 Legion Barracks, Spymasters, Armouries, and an Alchemy/Thaumaturge/Corruption wing.",
            "Alternate Garrison → Armoury → Garrison up the center, tuck Spymasters on alternating sides to transform Garrisons into T3 Legion Barracks, and branch Alchemy → Thaumaturge → Corruption for +1 Mod Rares.",
            false,
            [
                new(4, 7, TempleRoomKind.Garrison),
                new(3, 7, TempleRoomKind.Spymaster),
                new(4, 6, TempleRoomKind.Armoury),
                new(5, 6, TempleRoomKind.AlchemyLab),
                new(6, 6, TempleRoomKind.Thaumaturge),
                new(6, 5, TempleRoomKind.SacrificialChamber),
                new(7, 6, TempleRoomKind.CorruptionChamber),
                new(4, 5, TempleRoomKind.Garrison),
                new(3, 5, TempleRoomKind.Spymaster),
                new(4, 4, TempleRoomKind.Armoury),
                new(5, 4, TempleRoomKind.Smithy),
                new(6, 4, TempleRoomKind.GolemWorks),
                new(4, 3, TempleRoomKind.Garrison),
                new(3, 3, TempleRoomKind.Spymaster),
                new(4, 2, TempleRoomKind.Armoury),
                new(5, 2, TempleRoomKind.AlchemyLab),
                new(6, 2, TempleRoomKind.Thaumaturge),
                new(6, 1, TempleRoomKind.CorruptionChamber),
                new(4, 1, TempleRoomKind.Garrison),
                new(3, 1, TempleRoomKind.Spymaster),
                new(4, 0, TempleRoomKind.Armoury, IsLocked: true)
            ]),

        new(
            "synthflesh_magic_xp",
            "Synthflesh Magic Monsters & XP Route",
            "Intermediate",
            "Transforms Garrisons into Transcendent Barracks (+Magic Monsters) backed by Synthflesh Labs (+XP), Flesh Surgeons, Commanders, and a central Generator power core.",
            "Pair every Garrison with a Synthflesh Lab (→ Transcendent Barrack), attach Flesh Surgeons to push Synthflesh to T3, and place a central Generator to give +1 Tier to nearby Synthflesh & Transcendent rooms.",
            false,
            [
                new(4, 7, TempleRoomKind.Garrison),
                new(3, 7, TempleRoomKind.SynthfleshLab),
                new(2, 7, TempleRoomKind.FleshSurgeon),
                new(3, 6, TempleRoomKind.FleshSurgeon),
                new(4, 6, TempleRoomKind.Commander),
                new(5, 6, TempleRoomKind.Garrison),
                new(6, 6, TempleRoomKind.SynthfleshLab),
                new(7, 6, TempleRoomKind.FleshSurgeon),
                new(5, 5, TempleRoomKind.Armoury),
                new(4, 5, TempleRoomKind.Path),
                new(4, 4, TempleRoomKind.Generator),
                new(5, 4, TempleRoomKind.Thaumaturge),
                new(6, 4, TempleRoomKind.SacrificialChamber),
                new(5, 3, TempleRoomKind.AlchemyLab),
                new(4, 3, TempleRoomKind.Path),
                new(4, 2, TempleRoomKind.Garrison),
                new(3, 2, TempleRoomKind.SynthfleshLab),
                new(2, 2, TempleRoomKind.FleshSurgeon),
                new(4, 1, TempleRoomKind.Armoury),
                new(4, 0, TempleRoomKind.Garrison, IsLocked: true)
            ]),

        new(
            "blank_canvas",
            "Blank Grid (Entrance Only)",
            "Custom",
            "Start from a fresh 9×9 temple grid with only the fixed Entrance Path at (4,8). Select any room from the palette to see valid green placement highlights.",
            "Click any room in the palette, then click a highlighted cell on the 9×9 grid. Right-click any cell to clear, or use the Medallion/Lock tools.",
            false,
            [])
    ];
}
