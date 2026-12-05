using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.ViewModels;

public sealed partial class MinesTileVm : ObservableObject
{
    public int Index { get; }
    [ObservableProperty] private string _glyph = "?";
    [ObservableProperty] private string _backgroundHex = "#1A2033";
    [ObservableProperty] private string _borderHex = "#334155";
    [ObservableProperty] private string _foregroundHex = "#64748B";
    [ObservableProperty] private bool _isRevealed;
    public bool IsMine { get; set; }

    public MinesTileVm(int index) => Index = index;
}

public sealed partial class TowerCellVm : ObservableObject
{
    public int Floor { get; } // 0 = bottom floor, 7 = top floor
    public int Column { get; } // 0, 1, 2
    [ObservableProperty] private string _glyph = "🚪";
    [ObservableProperty] private string _backgroundHex = "#171C2C";
    [ObservableProperty] private string _borderHex = "#334155";
    [ObservableProperty] private bool _isRevealed;
    [ObservableProperty] private bool _isActiveFloor;
    public bool IsTrap { get; set; }

    public TowerCellVm(int floor, int column)
    {
        Floor = floor;
        Column = column;
    }
}

public sealed record VentureDefinition(
    string Id,
    string Name,
    string Emoji,
    string Description,
    double BaseCostUsd,
    double DividendPerMinUsd,
    double DiamondChancePerLevelPct,
    string AccentHex);

public sealed partial class VentureItemVm : ObservableObject
{
    public VentureDefinition Def { get; }
    [ObservableProperty] private int _level;
    [ObservableProperty] private double _nextCostUsd;
    [ObservableProperty] private string _levelText = "Lv. 0";
    [ObservableProperty] private string _yieldText = "$0 / min · 0% 💎";
    [ObservableProperty] private string _buyButtonLabel = string.Empty;

    public VentureItemVm(VentureDefinition def)
    {
        Def = def;
        NextCostUsd = def.BaseCostUsd;
        BuyButtonLabel = $"Fund ({ProfileTitleDefinition.FormatCompactUsd(def.BaseCostUsd)})";
    }
}

public sealed partial class MainViewModel
{
    // =========================================================================
    // 1. MINES MINIGAME (5×5 Grid — Uncover 💎 Gems, Dodge 💣 Mines!)
    // =========================================================================
    [ObservableProperty] private bool _isMinesViewActive;
    [ObservableProperty] private string _minesWagerText = "25";
    [ObservableProperty] private int _selectedMinesCount = 5;
    [ObservableProperty] private bool _isMinesRoundActive;
    [ObservableProperty] private bool _minesCanCashOut;
    [ObservableProperty] private string _minesMultiplierDisplay = "1.00×";
    [ObservableProperty] private string _minesCashOutLabel = "💰 CASH OUT";
    [ObservableProperty] private string _minesStatusHeadline = "Choose your mine count (3, 5, 10, or 15), stake your wager, and click tiles to uncover 💎 Gems! Cash out before hitting a 💣 Mine!";
    [ObservableProperty] private string _minesStatusColorHex = "#38BDF8";

    public IReadOnlyList<int> MinesCountOptions { get; } = [3, 5, 10, 15];
    public ObservableCollection<MinesTileVm> MinesTiles { get; } = [];

    private double _minesActiveWager;
    private double _minesCurrentMultiplier = 1.0;
    private int _minesGemsFound;

    private void EnsureMinesBoardInitialized()
    {
        if (MinesTiles.Count == 25) return;
        MinesTiles.Clear();
        for (int i = 0; i < 25; i++)
            MinesTiles.Add(new MinesTileVm(i));
    }

    [RelayCommand]
    private void SetMinesWagerPreset(string? preset)
    {
        if (!string.IsNullOrWhiteSpace(preset))
            MinesWagerText = ComputePercentWager(preset);
    }

    [RelayCommand]
    private void StartMinesRound()
    {
        if (IsMinesRoundActive) return;
        EnsureMinesBoardInitialized();

        if (!double.TryParse(MinesWagerText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double wager) || wager < 1.0)
        {
            MinesStatusHeadline = "Enter a valid wager ($1.00 minimum).";
            MinesStatusColorHex = "#F87171";
            return;
        }

        wager = Math.Round(wager, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            MinesStatusHeadline = $"Insufficient Wallet Balance (Need {ProfileTitleDefinition.FormatCompactUsd(wager)}).";
            MinesStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            RefreshCaseKpis();
        }

        int mines = Math.Clamp(SelectedMinesCount, 3, 20);
        var mineIndices = Enumerable.Range(0, 25).OrderBy(_ => _caseRng.Next()).Take(mines).ToHashSet();
        foreach (var tile in MinesTiles)
        {
            tile.IsMine = mineIndices.Contains(tile.Index);
            tile.IsRevealed = false;
            tile.Glyph = "?";
            tile.BackgroundHex = "#1A2033";
            tile.BorderHex = "#38BDF8";
            tile.ForegroundHex = "#94A3B8";
        }

        _minesActiveWager = wager;
        _minesCurrentMultiplier = 1.0;
        _minesGemsFound = 0;
        MinesMultiplierDisplay = "1.00×";
        MinesCashOutLabel = $"💰 CASH OUT ({ProfileTitleDefinition.FormatCompactUsd(wager)})";
        IsMinesRoundActive = true;
        MinesCanCashOut = false;
        MinesStatusHeadline = $"Board armed with {mines} 💣 Mines! Pick a tile to uncover a 💎 Gem.";
        MinesStatusColorHex = "#38BDF8";
        _caseAudio.PlayUnlock();
    }

    [RelayCommand]
    private void ClickMinesTile(MinesTileVm? tile)
    {
        if (!IsMinesRoundActive || tile is null || tile.IsRevealed) return;

        tile.IsRevealed = true;
        if (tile.IsMine)
        {
            // Reveal all mines!
            foreach (var t in MinesTiles)
            {
                if (t.IsMine)
                {
                    t.IsRevealed = true;
                    t.Glyph = "💣";
                    t.BackgroundHex = "#3A0D16";
                    t.BorderHex = "#EF4444";
                    t.ForegroundHex = "#FCA5A5";
                }
            }
            tile.Glyph = "💥";
            IsMinesRoundActive = false;
            MinesCanCashOut = false;
            MinesStatusHeadline = $"💥 BOOM! Hit a Mine after {_minesGemsFound} Gems — lost {ProfileTitleDefinition.FormatCompactUsd(_minesActiveWager)}!";
            MinesStatusColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
            SaveCaseSimState();
            return;
        }

        int totalMines = Math.Clamp(SelectedMinesCount, 3, 20);
        int remainingTiles = 25 - _minesGemsFound;
        int remainingSafe = (25 - totalMines) - _minesGemsFound;
        double step = Math.Max(1.03, ((double)remainingTiles / Math.Max(1, remainingSafe)) * 0.86);
        _minesGemsFound++;
        _minesCurrentMultiplier = Math.Round(_minesCurrentMultiplier * step, 2);

        tile.Glyph = "💎";
        tile.BackgroundHex = "#0D2B22";
        tile.BorderHex = "#4ADE80";
        tile.ForegroundHex = "#38E8FF";

        double pot = Math.Round(_minesActiveWager * _minesCurrentMultiplier * GetMinigamePayoutMultiplier(), 2);
        MinesMultiplierDisplay = $"{_minesCurrentMultiplier:0.00}×";
        MinesCashOutLabel = $"💰 CASH OUT ({ProfileTitleDefinition.FormatCompactUsd(pot)})";
        MinesCanCashOut = true;
        MinesStatusHeadline = $"💎 GEM #{_minesGemsFound}! Multiplier: {_minesCurrentMultiplier:0.00}× ({ProfileTitleDefinition.FormatCompactUsd(pot)}) — Keep digging or Cash Out!";
        MinesStatusColorHex = "#4ADE80";
        _caseAudio.PlaySlotWin();

        if (_minesGemsFound >= (25 - totalMines))
            CashOutMines();
    }

    [RelayCommand]
    private void CashOutMines()
    {
        if (!IsMinesRoundActive || !MinesCanCashOut) return;

        double payout = Math.Round(_minesActiveWager * _minesCurrentMultiplier * GetMinigamePayoutMultiplier(), 2);
        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);

        foreach (var t in MinesTiles)
        {
            if (t.IsMine && !t.IsRevealed)
            {
                t.Glyph = "💣";
                t.BackgroundHex = "#24131B";
                t.BorderHex = "#7F1D1D";
            }
        }

        IsMinesRoundActive = false;
        MinesCanCashOut = false;
        MinesStatusHeadline = $"💰 CASHED OUT at {_minesCurrentMultiplier:0.00}× ({_minesGemsFound} Gems)! Won {ProfileTitleDefinition.FormatCompactUsd(payout)}!";
        MinesStatusColorHex = "#4ADE80";
        _caseAudio.PlaySlotWin();
        if (_minesCurrentMultiplier >= 5.0)
            TriggerBigWinCelebration("Mines", _minesCurrentMultiplier, payout, "#38BDF8", $"Cashed out at {_minesCurrentMultiplier:0.00}×!");
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // =========================================================================
    // 2. DRAGON TOWER MINIGAME (8 Floors × 3 Doors — Climb & Multiply!)
    // =========================================================================
    [ObservableProperty] private bool _isTowerViewActive;
    [ObservableProperty] private string _towerWagerText = "25";
    [ObservableProperty] private string _selectedTowerDifficulty = "Normal (2 Safe / 1 Trap · 1.44×/Floor)";
    [ObservableProperty] private bool _isTowerRoundActive;
    [ObservableProperty] private bool _towerCanCashOut;
    [ObservableProperty] private string _towerMultiplierDisplay = "1.00×";
    [ObservableProperty] private string _towerFloorBadge = "Floor 0 / 8";
    [ObservableProperty] private string _towerCashOutLabel = "💰 CASH OUT";
    [ObservableProperty] private string _towerStatusHeadline = "Climb 8 floors of the Dragon Tower! Pick a safe door on the highlighted floor to multiply your pot — hit a skull trap and lose it all!";
    [ObservableProperty] private string _towerStatusColorHex = "#F59E0B";

    public IReadOnlyList<string> TowerDifficultyOptions { get; } =
    [
        "Normal (2 Safe / 1 Trap · 1.44×/Floor)",
        "Hard (1 Safe / 2 Traps · 2.85×/Floor)"
    ];

    // Stored top-to-bottom (Floor 7 down to Floor 0) for clean 8×3 UniformGrid display
    public ObservableCollection<TowerCellVm> TowerCells { get; } = [];

    private double _towerActiveWager;
    private double _towerCurrentMultiplier = 1.0;
    private int _towerCurrentFloor; // 0..7

    private void EnsureTowerBoardInitialized()
    {
        if (TowerCells.Count == 24) return;
        TowerCells.Clear();
        for (int floor = 7; floor >= 0; floor--)
            for (int col = 0; col < 3; col++)
                TowerCells.Add(new TowerCellVm(floor, col));
    }

    [RelayCommand]
    private void SetTowerWagerPreset(string? preset)
    {
        if (!string.IsNullOrWhiteSpace(preset))
            TowerWagerText = ComputePercentWager(preset);
    }

    [RelayCommand]
    private void StartTowerRound()
    {
        if (IsTowerRoundActive) return;
        EnsureTowerBoardInitialized();

        if (!double.TryParse(TowerWagerText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double wager) || wager < 1.0)
        {
            TowerStatusHeadline = "Enter a valid wager ($1.00 minimum).";
            TowerStatusColorHex = "#F87171";
            return;
        }

        wager = Math.Round(wager, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            TowerStatusHeadline = $"Insufficient Wallet Balance (Need {ProfileTitleDefinition.FormatCompactUsd(wager)}).";
            TowerStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            RefreshCaseKpis();
        }

        bool isHard = SelectedTowerDifficulty.StartsWith("Hard", StringComparison.OrdinalIgnoreCase);
        for (int f = 0; f < 8; f++)
        {
            int trapCount = isHard ? 2 : 1;
            var traps = Enumerable.Range(0, 3).OrderBy(_ => _caseRng.Next()).Take(trapCount).ToHashSet();
            foreach (var cell in TowerCells.Where(c => c.Floor == f))
            {
                cell.IsTrap = traps.Contains(cell.Column);
                cell.IsRevealed = false;
                cell.IsActiveFloor = (f == 0);
                cell.Glyph = f == 0 ? "🚪" : "🔒";
                cell.BackgroundHex = f == 0 ? "#241D0F" : "#151926";
                cell.BorderHex = f == 0 ? "#FACC15" : "#334155";
            }
        }

        _towerActiveWager = wager;
        _towerCurrentMultiplier = 1.0;
        _towerCurrentFloor = 0;
        TowerMultiplierDisplay = "1.00×";
        TowerFloorBadge = "Floor 1 / 8";
        TowerCashOutLabel = $"💰 CASH OUT ({ProfileTitleDefinition.FormatCompactUsd(wager)})";
        IsTowerRoundActive = true;
        TowerCanCashOut = false;
        TowerStatusHeadline = "Tower unlocked! Choose one of the 3 glowing doors on the bottom floor.";
        TowerStatusColorHex = "#FACC15";
        _caseAudio.PlayUnlock();
    }

    [RelayCommand]
    private void ClickTowerDoor(TowerCellVm? cell)
    {
        if (!IsTowerRoundActive || cell is null || cell.Floor != _towerCurrentFloor || cell.IsRevealed) return;

        // Reveal the entire current floor
        foreach (var c in TowerCells.Where(x => x.Floor == _towerCurrentFloor))
        {
            c.IsRevealed = true;
            c.IsActiveFloor = false;
            if (c.IsTrap)
            {
                c.Glyph = "💀";
                c.BackgroundHex = "#3A0D16";
                c.BorderHex = "#EF4444";
            }
            else
            {
                c.Glyph = "🐉";
                c.BackgroundHex = "#102B1F";
                c.BorderHex = "#4ADE80";
            }
        }

        if (cell.IsTrap)
        {
            cell.Glyph = "💥";
            IsTowerRoundActive = false;
            TowerCanCashOut = false;
            TowerStatusHeadline = $"💀 TRAP TRIGGERED on Floor {_towerCurrentFloor + 1}! Lost {ProfileTitleDefinition.FormatCompactUsd(_towerActiveWager)}.";
            TowerStatusColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
            SaveCaseSimState();
            return;
        }

        bool isHard = SelectedTowerDifficulty.StartsWith("Hard", StringComparison.OrdinalIgnoreCase);
        _towerCurrentFloor++;
        // Rebalanced 8-floor Dragon Tower curve:
        // Floor 1 & 2 stay 1.00× (multiplier starts building AFTER 2nd correct guess), hits 2.00× on Floor 5, max 4.00× at summit!
        double[] normalCurve = [1.00, 1.00, 1.30, 1.65, 2.00, 2.55, 3.25, 4.00];
        double[] hardCurve = [1.00, 1.00, 1.35, 1.70, 2.00, 2.65, 3.35, 4.00];
        int floorIdx = Math.Clamp(_towerCurrentFloor - 1, 0, 7);
        _towerCurrentMultiplier = isHard ? hardCurve[floorIdx] : normalCurve[floorIdx];

        double pot = Math.Round(_towerActiveWager * _towerCurrentMultiplier * GetMinigamePayoutMultiplier(), 2);
        TowerMultiplierDisplay = $"{_towerCurrentMultiplier:0.00}×";
        TowerCashOutLabel = $"💰 CASH OUT ({ProfileTitleDefinition.FormatCompactUsd(pot)})";
        TowerCanCashOut = true;
        _caseAudio.PlaySlotWin();

        if (_towerCurrentFloor >= 8)
        {
            TowerFloorBadge = "SUMMIT CLEARED! 👑";
            CashOutTower();
            return;
        }

        TowerFloorBadge = $"Floor {_towerCurrentFloor + 1} / 8";
        foreach (var next in TowerCells.Where(x => x.Floor == _towerCurrentFloor))
        {
            next.IsActiveFloor = true;
            next.Glyph = "🚪";
            next.BackgroundHex = "#241D0F";
            next.BorderHex = "#FACC15";
        }

        TowerStatusHeadline = _towerCurrentFloor <= 2
            ? $"🐉 SAFE! Cleared Floor {_towerCurrentFloor}/8 (1.00× — Multiplier starts climbing on Floor 3!)"
            : $"🐉 SAFE! Reached Floor {_towerCurrentFloor + 1} → {_towerCurrentMultiplier:0.00}× ({ProfileTitleDefinition.FormatCompactUsd(pot)})! Climb higher or Cash Out!";
        TowerStatusColorHex = "#4ADE80";
    }

    [RelayCommand]
    private void CashOutTower()
    {
        if (!IsTowerRoundActive || !TowerCanCashOut) return;

        double payout = Math.Round(_towerActiveWager * _towerCurrentMultiplier * GetMinigamePayoutMultiplier(), 2);
        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);

        IsTowerRoundActive = false;
        TowerCanCashOut = false;
        TowerStatusHeadline = $"💰 ESCAPED THE TOWER at {_towerCurrentMultiplier:0.00}× (Floor {_towerCurrentFloor}/8)! Won {ProfileTitleDefinition.FormatCompactUsd(payout)}!";
        TowerStatusColorHex = "#4ADE80";
        _caseAudio.PlaySlotWin();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // =========================================================================
    // 3. GALACTIC VENTURES (New Deep Money Sink -> Passive Dividends + 💎 Mining!)
    // =========================================================================
    private static readonly VentureDefinition[] AllVentureDefs =
    [
        new("mining_rig", "Orbital Mining Rig", "🛰", "Extracts precious space metals for steady passive Cash dividends every minute.", 50_000_000, 350_000, 0.5, "#38BDF8"),
        new("lunar_base", "Lunar Helium-3 Base", "🌙", "Refines clean fusion fuel on the Moon with a chance to mine Diamonds.", 1_000_000_000, 8_000_000, 0.8, "#60A5FA"),
        new("asteroid_harvester", "Asteroid Belt Harvester", "☄", "Autonomous fleet stripping platinum-rich asteroids every 60 seconds.", 25_000_000_000, 220_000_000, 1.2, "#FACC15"),
        new("solar_siphon", "Solar Siphon Array", "☀", "Harvests plasma energy directly from the Sun for steady dividends.", 500_000_000_000, 5_000_000_000, 1.6, "#FB923C"),
        new("wormhole_gate", "Wormhole Trade Gate", "🌀", "Tolls intergalactic cargo freighters passing through your singularity.", 15_000_000_000_000, 180_000_000_000, 2.2, "#A855F7"),
        new("multiverse_engine", "Multiverse Singularity Engine", "🌌", "Ultimate cosmic money sink generating steady mega-dividends & Diamonds.", 500_000_000_000_000, 7_000_000_000_000, 3.0, "#FF7AF5")
    ];

    [ObservableProperty] private bool _isVenturesViewActive;
    [ObservableProperty] private string _venturesTotalYieldText = "$0 / min · 0% 💎 chance";
    [ObservableProperty] private string _venturesCountdownText = "Next dividend in 01:00";
    [ObservableProperty] private string _venturesStatusHeadline = "Fund deep-space megaprojects that pay automatic Cash Dividends into your Wallet every 60 seconds AND mine free 💎 Ascension Diamonds!";
    [ObservableProperty] private string _venturesStatusColorHex = "#38BDF8";

    public ObservableCollection<VentureItemVm> VentureItems { get; } = [];

    private readonly Dictionary<string, int> _ownedVentureLevels = new(StringComparer.OrdinalIgnoreCase);
    private DispatcherTimer? _venturesTimer;
    private int _venturesSecondsRemaining = 60;

    private void InitializeVentures(UserProfileState prof)
    {
        _ownedVentureLevels.Clear();
        if (prof.OwnedVentures is not null)
        {
            foreach (var v in prof.OwnedVentures)
                if (v.Level > 0) _ownedVentureLevels[v.VentureId] = v.Level;
        }

        if (VentureItems.Count == 0)
        {
            foreach (var def in AllVentureDefs)
                VentureItems.Add(new VentureItemVm(def));
        }

        RefreshVenturesUi();

        if (_venturesTimer is null)
        {
            _venturesTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _venturesTimer.Tick += (_, _) =>
            {
                if (_ownedVentureLevels.Values.Sum() > 0)
                {
                    _venturesSecondsRemaining--;
                    if (_venturesSecondsRemaining <= 0)
                    {
                        _venturesSecondsRemaining = 60;
                        PayVentureDividendsTick();
                    }
                    VenturesCountdownText = $"Next dividend in 00:{_venturesSecondsRemaining:00}";
                }
                else
                {
                    _venturesSecondsRemaining = 60;
                    VenturesCountdownText = "Fund a venture to earn dividends";
                }
            };
            _venturesTimer.Start();
        }
    }

    private List<OwnedVentureEntry> ExportOwnedVentures() =>
        _ownedVentureLevels.Where(kv => kv.Value > 0).Select(kv => new OwnedVentureEntry(kv.Key, kv.Value)).ToList();

    private void PayVentureDividendsTick()
    {
        double totalCash = 0;
        double diamondChancePct = 0;
        foreach (var def in AllVentureDefs)
        {
            if (!_ownedVentureLevels.TryGetValue(def.Id, out int lv) || lv <= 0) continue;
            totalCash += def.DividendPerMinUsd * lv;
            diamondChancePct += def.DiamondChancePerLevelPct * lv;
        }

        if (totalCash <= 0) return;
        totalCash = Math.Round(totalCash * _rpgUpgrades.VentureDividendMultiplier, 2);
        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(_walletBalanceUsd + totalCash, 2);

        double clampedChance = Math.Min(20.0, diamondChancePct);
        bool minedDiamond = _caseRng.NextDouble() * 100.0 < clampedChance;
        if (minedDiamond) _diamonds++;

        VenturesStatusHeadline = minedDiamond
            ? $"🚀 DIVIDEND + 💎 DIAMOND MINED! Received +{ProfileTitleDefinition.FormatCompactUsd(totalCash)} & +1 💎 Ascension Diamond!"
            : $"🚀 Galactic Dividends Paid: +{ProfileTitleDefinition.FormatCompactUsd(totalCash)} straight to your Wallet!";
        VenturesStatusColorHex = minedDiamond ? "#38E8FF" : "#4ADE80";
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    private void RefreshVenturesUi()
    {
        double totalPerMin = 0;
        double totalDiaPct = 0;
        foreach (var vm in VentureItems)
        {
            _ownedVentureLevels.TryGetValue(vm.Def.Id, out int lv);
            double nextCost = Math.Round(vm.Def.BaseCostUsd * Math.Pow(2.6, lv), 0);
            double cashYield = vm.Def.DividendPerMinUsd * lv;
            double diaPct = vm.Def.DiamondChancePerLevelPct * lv;

            vm.Level = lv;
            vm.NextCostUsd = nextCost;
            vm.LevelText = $"Lv. {lv:N0}";
            vm.YieldText = lv > 0
                ? $"+{ProfileTitleDefinition.FormatCompactUsd(cashYield)} / min · +{diaPct:0.#}% 💎/min"
                : $"Base: +{ProfileTitleDefinition.FormatCompactUsd(vm.Def.DividendPerMinUsd)} / min · +{vm.Def.DiamondChancePerLevelPct:0.#}% 💎/min";
            vm.BuyButtonLabel = $"Fund ({ProfileTitleDefinition.FormatCompactUsd(nextCost)})";

            totalPerMin += cashYield;
            totalDiaPct += diaPct;
        }

        VenturesTotalYieldText = $"+{ProfileTitleDefinition.FormatCompactUsd(totalPerMin)} / min · {Math.Min(20.0, totalDiaPct):0.#}% 💎 chance/min";
    }

    [RelayCommand]
    private void FundGalacticVenture(VentureItemVm? vm)
    {
        if (vm is null) return;
        double cost = vm.NextCostUsd;
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < cost)
        {
            VenturesStatusHeadline = $"Need {ProfileTitleDefinition.FormatCompactUsd(cost)} to fund {vm.Def.Name}!";
            VenturesStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - cost), 2);

        _ownedVentureLevels.TryGetValue(vm.Def.Id, out int cur);
        _ownedVentureLevels[vm.Def.Id] = cur + 1;

        VenturesStatusHeadline = $"🚀 Launched {vm.Def.Emoji} {vm.Def.Name} Lv. {cur + 1} for {ProfileTitleDefinition.FormatCompactUsd(cost)}!";
        VenturesStatusColorHex = "#4ADE80";
        _caseAudio.PlaySlotWin();
        RefreshVenturesUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }
}
