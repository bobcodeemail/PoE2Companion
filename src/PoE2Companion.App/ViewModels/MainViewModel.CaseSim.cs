using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;
using PoE2Companion.Core.Services;

namespace PoE2Companion.App.ViewModels;

public sealed record CasePreviewSkinVm(
    string Weapon,
    string SkinName,
    string RarityLabel,
    string RarityColorHex,
    string BasePriceDisplay,
    string? ImageUrl)
{
    public bool HasImage => !string.IsNullOrWhiteSpace(ImageUrl);
}

public sealed partial class CaseReelTrackVm : ObservableObject
{
    public int TrackNumber { get; init; }
    public ObservableCollection<CaseReelCard> Cards { get; } = [];

    [ObservableProperty] private double _offsetX;
    [ObservableProperty] private string _statusBadge = "READY";
    [ObservableProperty] private string _statusColorHex = "#64748B";

    internal CaseSpinResult? ActiveSpin { get; set; }
    internal double StartOffsetX { get; set; }
    internal double TargetOffsetX { get; set; }
    internal double DurationSeconds { get; set; }
    internal bool IsCompleted { get; set; }
}

public sealed partial class MainViewModel
{
    private const double CaseCardWidth = 132.0;
    private const double CaseCardGap = 6.0;
    private const double CaseCardStride = CaseCardWidth + CaseCardGap;
    private const int MaxStoredInventoryItems = 2000;

    private readonly CaseSimulatorService _caseSimService = new();
    private readonly Random _caseRng = new();
    private readonly DispatcherTimer _caseSpinTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };

    private DateTime _spinStartUtc;
    private readonly List<CaseRolledItem> _currentSpinWinners = [];

    private int _casesOpenedCount;
    private int _caseGoldsHitCount;
    private double _caseTotalSpentUsd;
    private double _caseSoldProceedsUsd;
    private double _walletBalanceUsd = CaseSimulatorService.DefaultStartingWalletUsd;

    public double CaseReelViewportHalfWidth { get; set; } = 420.0;
    public double CaseWindowHeight { get; set; } = 780.0;

    public event EventHandler<CaseRolledItem>? GoldItemUnboxedRequested;

    public IReadOnlyList<int> AvailableSpinCounts { get; } = [1, 2, 3, 4, 5, 6, 8, 10];

    public ObservableCollection<CaseDefinition> AvailableCases { get; } = [];
    public ObservableCollection<CaseReelTrackVm> CaseReelTracks { get; } = [];
    public ObservableCollection<CaseRolledItem> CaseInventory { get; } = [];
    public ObservableCollection<CaseRolledItem> FilteredCaseInventory { get; } = [];
    public ObservableCollection<CasePreviewSkinVm> SelectedCaseContents { get; } = [];

    public IReadOnlyList<string> InventoryRarityFilters { get; } =
        ["All Rarities", "★ Rare Special", "Covert", "Classified", "Restricted", "Mil-Spec"];

    public IReadOnlyList<string> InventorySortModes { get; } =
        ["Newest First", "Highest Value", "Lowest Float"];

    // Minigames Sub-Menu Selection ("CaseSim", "Inventory", "CoinFlip")
    [ObservableProperty] private string _selectedMinigameView = "CaseSim";
    [ObservableProperty] private bool _isCaseSimViewActive = true;
    [ObservableProperty] private bool _isInventoryViewActive;
    [ObservableProperty] private bool _isCoinFlipViewActive;

    // Persistent Wallet & KPIs
    [ObservableProperty] private string _walletBalanceDisplay = "$500.00";
    [ObservableProperty] private string _caseOpenedKpi = "Opened: 0";
    [ObservableProperty] private string _caseSpentKpi = "Spent: $0.00";
    [ObservableProperty] private string _caseValueKpi = "Inventory: $0.00";
    [ObservableProperty] private string _caseProfitKpi = "Net: $0.00";
    [ObservableProperty] private string _caseGoldsKpi = "★ Golds: 0";
    [ObservableProperty] private string _inventoryCountBadge = "Inventory (0)";
    [ObservableProperty] private string _inventorySummaryText = "0 items · Total Value: $0.00";

    // Inventory Search / Filter / Sort
    [ObservableProperty] private string _inventorySearchText = string.Empty;
    [ObservableProperty] private string _selectedInventoryRarityFilter = "All Rarities";
    [ObservableProperty] private string _selectedInventorySortMode = "Newest First";

    // Case Sim State
    [ObservableProperty] private CaseDefinition? _selectedCase;
    [ObservableProperty] private int _selectedSpinCount = 1;
    [ObservableProperty] private bool _isCaseSpinning;
    [ObservableProperty] private bool _caseQuickSpin;
    [ObservableProperty] private double _caseTrackHeight = 128.0;
    [ObservableProperty] private double _caseCardHeight = 112.0;
    [ObservableProperty] private double _caseCardImageHeight = 62.0;
    [ObservableProperty] private double _caseCardTopOffset = 7.0;
    [ObservableProperty] private string _caseOpenButtonLabel = "Spin 1× ($3.34)";
    [ObservableProperty] private string _caseLastPullHeadline = "Pick a case and click Open Case or Multi-Spin 5×!";
    [ObservableProperty] private string _caseLastPullSubline = "Authentic CS:GO odds: 79.92% Blue · 15.98% Purple · 3.20% Pink · 0.64% Red · 0.26% Gold ★";
    [ObservableProperty] private string _caseLastPullColorHex = "#4B69FF";
    [ObservableProperty] private string? _caseLastPullImageUrl;
    [ObservableProperty] private bool _hasCaseLastPullImage;

    // Vault Coin Flip Minigame State
    [ObservableProperty] private string _coinFlipWagerText = "25";
    [ObservableProperty] private string _coinFlipResultHeadline = "Call Heads (Divine) or Tails (Chaos) — 2× Payout!";
    [ObservableProperty] private string _coinFlipResultColorHex = "#64748B";
    [ObservableProperty] private string _coinFlipStreakText = "Streak: 0";
    private int _coinFlipStreak;

    private void InitializeCaseSimulator()
    {
        _caseSpinTimer.Tick += OnCaseSpinTick;

        AvailableCases.Clear();
        foreach (var c in CaseSimulatorService.AllCases)
            AvailableCases.Add(c);

        // Restore persisted wallet, stats & full inventory across restarts and auto-updates
        var saved = CaseSimulatorService.LoadPersistentState();
        _casesOpenedCount = saved.CasesOpenedCount;
        _caseGoldsHitCount = saved.GoldsHitCount;
        _caseTotalSpentUsd = saved.TotalSpentUsd;
        _caseSoldProceedsUsd = saved.SoldProceedsUsd;
        _walletBalanceUsd = Math.Round(saved.WalletBalanceUsd ?? CaseSimulatorService.DefaultStartingWalletUsd, 2);

        CaseInventory.Clear();
        foreach (var item in saved.Inventory.Take(MaxStoredInventoryItems))
        {
            var hydrated = item.HasImage
                ? item
                : item with { ImageUrl = CaseSkinImageCatalog.ResolveImageUrl(item.Item.Weapon, item.Item.SkinName) };
            CaseInventory.Add(hydrated);
        }

        if (CaseInventory.Count > 0)
        {
            var latest = CaseInventory[0];
            CaseLastPullHeadline = $"Last Pull: {latest.DisplayTitle}  —  {latest.ValueDisplay}";
            CaseLastPullSubline = $"{latest.RarityLabel} · {latest.WearName} (Float {latest.FloatValue:0.0000}) · {latest.CaseName}";
            CaseLastPullColorHex = latest.RarityColorHex;
            CaseLastPullImageUrl = latest.ImageUrl;
            HasCaseLastPullImage = latest.HasImage;
        }

        RefreshCaseKpis();
        RebuildFilteredInventory();

        var restoredCase = !string.IsNullOrWhiteSpace(saved.LastSelectedCaseId)
            ? AvailableCases.FirstOrDefault(c => c.Id.Equals(saved.LastSelectedCaseId, StringComparison.OrdinalIgnoreCase))
            : null;
        SelectedCase = restoredCase ?? AvailableCases.FirstOrDefault();
    }

    [RelayCommand]
    private void SelectMinigameView(string? viewName)
    {
        if (string.IsNullOrWhiteSpace(viewName)) return;
        SelectedMinigameView = viewName;
        IsCaseSimViewActive = viewName.Equals("CaseSim", StringComparison.OrdinalIgnoreCase);
        IsInventoryViewActive = viewName.Equals("Inventory", StringComparison.OrdinalIgnoreCase);
        IsCoinFlipViewActive = viewName.Equals("CoinFlip", StringComparison.OrdinalIgnoreCase);
        if (IsInventoryViewActive)
            RebuildFilteredInventory();
    }

    partial void OnInventorySearchTextChanged(string value) => RebuildFilteredInventory();
    partial void OnSelectedInventoryRarityFilterChanged(string value) => RebuildFilteredInventory();
    partial void OnSelectedInventorySortModeChanged(string value) => RebuildFilteredInventory();

    private void RebuildFilteredInventory()
    {
        IEnumerable<CaseRolledItem> query = CaseInventory;

        if (!string.IsNullOrWhiteSpace(InventorySearchText))
        {
            var q = InventorySearchText.Trim();
            query = query.Where(i =>
                i.DisplayTitle.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.CaseName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.WearName.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(SelectedInventoryRarityFilter) && SelectedInventoryRarityFilter != "All Rarities")
        {
            query = query.Where(i => i.RarityLabel.Equals(SelectedInventoryRarityFilter, StringComparison.OrdinalIgnoreCase));
        }

        query = SelectedInventorySortMode switch
        {
            "Highest Value" => query.OrderByDescending(i => i.ValueUsd),
            "Lowest Float" => query.OrderBy(i => i.FloatValue),
            _ => query // Newest First (already inserted at 0)
        };

        FilteredCaseInventory.Clear();
        foreach (var item in query)
            FilteredCaseInventory.Add(item);

        double filteredVal = FilteredCaseInventory.Sum(i => i.ValueUsd);
        InventorySummaryText = $"Showing {FilteredCaseInventory.Count:N0} of {CaseInventory.Count:N0} items · Value: ${filteredVal:N2}";
    }

    partial void OnSelectedCaseChanged(CaseDefinition? value)
    {
        if (value is null) return;
        UpdateCaseSpinButtonLabel();
        RebuildSelectedCaseContents(value);

        if (!IsCaseSpinning)
        {
            var preview = _caseSimService.GenerateSpin(value, _caseRng);
            var track = new CaseReelTrackVm
            {
                TrackNumber = 1,
                OffsetX = 0,
                StatusBadge = "READY",
                StatusColorHex = "#64748B"
            };
            foreach (var card in preview.ReelCards)
                track.Cards.Add(card);

            CaseReelTracks.Clear();
            CaseReelTracks.Add(track);
            RecalculateTrackScale();
        }

        SaveCaseSimState();
    }

    partial void OnSelectedSpinCountChanged(int value)
    {
        UpdateCaseSpinButtonLabel();
    }

    private void UpdateCaseSpinButtonLabel()
    {
        if (SelectedCase is null) return;
        int count = Math.Clamp(SelectedSpinCount, 1, 10);
        double total = SelectedCase.OpenCostUsd * count;
        CaseOpenButtonLabel = count == 1
            ? $"Spin 1× (${total:N2})"
            : $"Spin {count}× (${total:N2})";
    }

    public void UpdateCaseWindowMetrics(double windowHeight)
    {
        if (windowHeight > 200)
        {
            CaseWindowHeight = windowHeight;
            RecalculateTrackScale();
        }
    }

    private void RecalculateTrackScale()
    {
        int count = Math.Max(1, CaseReelTracks.Count);
        double availableHeight = Math.Max(220.0, CaseWindowHeight - 365.0);
        double headerAndMargin = count >= 6 ? 21.0 : 27.0;
        double trackH = Math.Clamp((availableHeight / count) - headerAndMargin, 50.0, 128.0);
        double cardH = Math.Max(42.0, trackH - 10.0);
        double imgH = Math.Max(18.0, cardH - 36.0);
        double topOff = Math.Max(2.0, (trackH - cardH) / 2.0);

        CaseTrackHeight = Math.Round(trackH, 1);
        CaseCardHeight = Math.Round(cardH, 1);
        CaseCardImageHeight = Math.Round(imgH, 1);
        CaseCardTopOffset = Math.Round(topOff, 1);
    }

    private void RebuildSelectedCaseContents(CaseDefinition caseDef)
    {
        SelectedCaseContents.Clear();
        foreach (var item in caseDef.Items.OrderByDescending(i => i.Rarity).ThenByDescending(i => i.BaseFieldTestedValueUsd))
        {
            string rarityLabel = item.Rarity switch
            {
                CaseItemRarity.ExceedinglyRare => "★ Gold (0.26%)",
                CaseItemRarity.Covert => "Covert (0.64%)",
                CaseItemRarity.Classified => "Classified (3.20%)",
                CaseItemRarity.Restricted => "Restricted (15.98%)",
                _ => "Mil-Spec (79.92%)"
            };
            SelectedCaseContents.Add(new CasePreviewSkinVm(
                item.Weapon,
                item.SkinName,
                rarityLabel,
                CaseSimulatorService.GetRarityColorHex(item.Rarity),
                $"~${item.BaseFieldTestedValueUsd:N2}",
                CaseSkinImageCatalog.ResolveImageUrl(item.Weapon, item.SkinName)));
        }
    }

    [RelayCommand]
    private void OpenCase() => StartMultiTrackSpin(Math.Clamp(SelectedSpinCount, 1, 10));

    [RelayCommand]
    private void PreviewGoldDropAnimation()
    {
        var poeCase = AvailableCases.FirstOrDefault(c => c.Id == "poe2_reliquary") ?? AvailableCases.FirstOrDefault();
        var goldDef = poeCase?.Items.FirstOrDefault(i => i.Rarity == CaseItemRarity.ExceedinglyRare)
            ?? new CaseItemDefinition("★ Reliquary", "Mirror of Kalandra (Foil)", CaseItemRarity.ExceedinglyRare, 1650, 0.00, 0.05);

        var previewItem = new CaseRolledItem(
            goldDef,
            poeCase?.Name ?? "PoE 2 Mirror Reliquary",
            IsStatTrak: true,
            FloatValue: 0.0042,
            WearName: "Factory New",
            WearShort: "FN",
            ValueUsd: Math.Round(goldDef.BaseFieldTestedValueUsd * 2.35 * 1.85, 2),
            RolledAtUtc: DateTimeOffset.UtcNow,
            ImageUrl: CaseSkinImageCatalog.ResolveImageUrl(goldDef.Weapon, goldDef.SkinName));

        GoldItemUnboxedRequested?.Invoke(this, previewItem);
    }

    private void StartMultiTrackSpin(int trackCount)
    {
        if (IsCaseSpinning || SelectedCase is null)
            return;

        double totalCost = Math.Round(SelectedCase.OpenCostUsd * trackCount, 2);
        if (_walletBalanceUsd + 0.001 < totalCost)
        {
            CaseLastPullHeadline = $"Insufficient Wallet Balance (Need ${totalCost:N2}, Have ${_walletBalanceUsd:N2})";
            CaseLastPullSubline = "Sell items in your Inventory or click '+$100 Refill' in the wallet bar!";
            CaseLastPullColorHex = "#EB4B4B";
            return;
        }

        // Deduct from persistent wallet upfront
        _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - totalCost), 2);
        _caseTotalSpentUsd = Math.Round(_caseTotalSpentUsd + totalCost, 2);
        RefreshCaseKpis();

        _currentSpinWinners.Clear();
        CaseReelTracks.Clear();

        double baseDuration = CaseQuickSpin ? 0.55 : 3.45;
        double staggerStep = CaseQuickSpin ? 0.08 : 0.22;

        for (int i = 0; i < trackCount; i++)
        {
            var spin = _caseSimService.GenerateSpin(SelectedCase, _caseRng);
            double winnerCenterX = spin.WinnerIndex * CaseCardStride + (CaseCardWidth / 2.0) + (spin.SubCardOffsetFraction * CaseCardWidth);
            double targetX = CaseReelViewportHalfWidth - winnerCenterX;

            var track = new CaseReelTrackVm
            {
                TrackNumber = i + 1,
                ActiveSpin = spin,
                StartOffsetX = 0,
                TargetOffsetX = targetX,
                DurationSeconds = baseDuration + (i * staggerStep),
                OffsetX = 0,
                IsCompleted = false,
                StatusBadge = trackCount > 1 ? $"#{i + 1} SPINNING..." : "SPINNING...",
                StatusColorHex = "#8E8E96"
            };

            foreach (var card in spin.ReelCards)
                track.Cards.Add(card);

            CaseReelTracks.Add(track);
        }

        RecalculateTrackScale();
        IsCaseSpinning = true;
        CaseLastPullHeadline = trackCount > 1
            ? $"Multi-Spinning {trackCount}× {SelectedCase.Name}..."
            : $"Opening {SelectedCase.Name}...";
        CaseLastPullSubline = "Rolling rarity, StatTrak™ & float across all tracks...";
        CaseLastPullColorHex = "#8E8E96";
        CaseLastPullImageUrl = null;
        HasCaseLastPullImage = false;

        _spinStartUtc = DateTime.UtcNow;
        _caseSpinTimer.Start();
    }

    private void OnCaseSpinTick(object? sender, EventArgs e)
    {
        if (CaseReelTracks.Count == 0)
        {
            _caseSpinTimer.Stop();
            IsCaseSpinning = false;
            return;
        }

        double elapsed = (DateTime.UtcNow - _spinStartUtc).TotalSeconds;
        bool allDone = true;

        foreach (var track in CaseReelTracks)
        {
            if (track.IsCompleted || track.ActiveSpin is null)
                continue;

            double t = Math.Clamp(elapsed / track.DurationSeconds, 0.0, 1.0);
            double eased = 1.0 - Math.Pow(1.0 - t, 4.0);
            track.OffsetX = track.StartOffsetX + (track.TargetOffsetX - track.StartOffsetX) * eased;

            if (t >= 1.0)
            {
                track.IsCompleted = true;
                var winner = track.ActiveSpin.Winner;
                track.StatusBadge = $"{winner.DisplayTitle}  ({winner.ValueDisplay})";
                track.StatusColorHex = winner.RarityColorHex;

                _currentSpinWinners.Add(winner);
                CompleteCaseRoll(winner, updateHeadline: CaseReelTracks.Count == 1);
            }
            else
            {
                allDone = false;
            }
        }

        if (allDone)
        {
            _caseSpinTimer.Stop();
            IsCaseSpinning = false;

            if (_currentSpinWinners.Count > 1)
            {
                var best = _currentSpinWinners.OrderByDescending(w => w.ValueUsd).First();
                double batchTotal = _currentSpinWinners.Sum(w => w.ValueUsd);
                string goldTag = _currentSpinWinners.Any(w => w.Item.Rarity == CaseItemRarity.ExceedinglyRare) ? "★ GOLD HIT! " : string.Empty;
                CaseLastPullHeadline = $"{goldTag}{_currentSpinWinners.Count}× Best Pull: {best.DisplayTitle} ({best.ValueDisplay})";
                CaseLastPullSubline = $"{_currentSpinWinners.Count}-Case Total: ${batchTotal:N2} · Best: {best.RarityLabel} · {best.WearName} ({best.FloatValue:0.0000})";
                CaseLastPullColorHex = best.RarityColorHex;
                CaseLastPullImageUrl = best.ImageUrl;
                HasCaseLastPullImage = best.HasImage;
            }

            // Trigger cinematic Gold Drop celebration if any track hit a Rare Special (★ Gold)!
            var topGold = _currentSpinWinners
                .Where(w => w.Item.Rarity == CaseItemRarity.ExceedinglyRare)
                .OrderByDescending(w => w.ValueUsd)
                .FirstOrDefault();
            if (topGold is not null)
                GoldItemUnboxedRequested?.Invoke(this, topGold);

            RebuildFilteredInventory();
            SaveCaseSimState();
        }
    }

    private void CompleteCaseRoll(CaseRolledItem rolled, bool updateHeadline = true)
    {
        _casesOpenedCount++;
        if (rolled.Item.Rarity == CaseItemRarity.ExceedinglyRare)
            _caseGoldsHitCount++;

        CaseInventory.Insert(0, rolled);
        while (CaseInventory.Count > MaxStoredInventoryItems)
            CaseInventory.RemoveAt(CaseInventory.Count - 1);

        if (updateHeadline)
        {
            string prefix = rolled.Item.Rarity == CaseItemRarity.ExceedinglyRare ? "★ GOLD UNBOXED! " : "Unboxed: ";
            CaseLastPullHeadline = $"{prefix}{rolled.DisplayTitle}  —  {rolled.ValueDisplay}";
            CaseLastPullSubline = $"{rolled.RarityLabel} · {rolled.WearName} (Float {rolled.FloatValue:0.0000}) · {rolled.CaseName}";
            CaseLastPullColorHex = rolled.RarityColorHex;
            CaseLastPullImageUrl = rolled.ImageUrl;
            HasCaseLastPullImage = rolled.HasImage;
        }

        RefreshCaseKpis();
    }

    [RelayCommand]
    private void SellCaseItem(CaseRolledItem? item)
    {
        if (item is null || IsCaseSpinning)
            return;

        if (!CaseInventory.Remove(item))
            return;

        _walletBalanceUsd = Math.Round(_walletBalanceUsd + item.ValueUsd, 2);
        _caseSoldProceedsUsd = Math.Round(_caseSoldProceedsUsd + item.ValueUsd, 2);
        CaseLastPullSubline = $"Sold {item.DisplayTitle} for +{item.ValueDisplay} → Wallet: ${_walletBalanceUsd:N2}";
        RefreshCaseKpis();
        RebuildFilteredInventory();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void SellLowTierCaseItems()
    {
        if (IsCaseSpinning)
            return;

        var toSell = CaseInventory
            .Where(i => i.Item.Rarity is CaseItemRarity.MilSpec or CaseItemRarity.Restricted)
            .ToList();

        if (toSell.Count == 0)
        {
            CaseLastPullSubline = "No Mil-Spec (Blue) or Restricted (Purple) items left to sell.";
            return;
        }

        double gained = 0;
        foreach (var item in toSell)
        {
            gained += item.ValueUsd;
            CaseInventory.Remove(item);
        }

        _walletBalanceUsd = Math.Round(_walletBalanceUsd + gained, 2);
        _caseSoldProceedsUsd = Math.Round(_caseSoldProceedsUsd + gained, 2);
        CaseLastPullSubline = $"Sold {toSell.Count} Blue/Purple items for +${gained:N2} → Wallet: ${_walletBalanceUsd:N2}";
        RefreshCaseKpis();
        RebuildFilteredInventory();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void SellAllCaseItems()
    {
        if (IsCaseSpinning || CaseInventory.Count == 0)
            return;

        double gained = CaseInventory.Sum(i => i.ValueUsd);
        int count = CaseInventory.Count;
        CaseInventory.Clear();

        _walletBalanceUsd = Math.Round(_walletBalanceUsd + gained, 2);
        _caseSoldProceedsUsd = Math.Round(_caseSoldProceedsUsd + gained, 2);
        CaseLastPullSubline = $"Sold all {count} items for +${gained:N2} → Wallet: ${_walletBalanceUsd:N2}";
        RefreshCaseKpis();
        RebuildFilteredInventory();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void RefillWallet()
    {
        _walletBalanceUsd = Math.Round(_walletBalanceUsd + 100.0, 2);
        CaseLastPullSubline = $"Added +$100.00 free bankroll refill → Wallet: ${_walletBalanceUsd:N2}";
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void SetCoinFlipWagerPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset)) return;
        CoinFlipWagerText = preset switch
        {
            "Half" => Math.Max(1, Math.Floor(_walletBalanceUsd / 2.0)).ToString("0"),
            "AllIn" => Math.Max(1, Math.Floor(_walletBalanceUsd)).ToString("0"),
            _ => preset
        };
    }

    [RelayCommand]
    private void PlayCoinFlip(string? callSide)
    {
        if (string.IsNullOrWhiteSpace(callSide)) return;
        if (!double.TryParse(CoinFlipWagerText, out double wager) || wager <= 0)
        {
            CoinFlipResultHeadline = "Enter a valid wager amount above $0.";
            CoinFlipResultColorHex = "#EB4B4B";
            return;
        }

        wager = Math.Round(wager, 2);
        if (_walletBalanceUsd + 0.001 < wager)
        {
            CoinFlipResultHeadline = $"Not enough in Wallet (Need ${wager:N2}, Have ${_walletBalanceUsd:N2}).";
            CoinFlipResultColorHex = "#EB4B4B";
            return;
        }

        string landed = _caseRng.Next(2) == 0 ? "Heads" : "Tails";
        bool won = landed.Equals(callSide, StringComparison.OrdinalIgnoreCase);

        if (won)
        {
            _walletBalanceUsd = Math.Round(_walletBalanceUsd + wager, 2);
            _coinFlipStreak = _coinFlipStreak >= 0 ? _coinFlipStreak + 1 : 1;
            CoinFlipResultHeadline = $"WIN! Landed {landed} ({(landed == "Heads" ? "Divine" : "Chaos")}) — Won +${wager:N2}!";
            CoinFlipResultColorHex = "#4ADE80";
        }
        else
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            _coinFlipStreak = _coinFlipStreak <= 0 ? _coinFlipStreak - 1 : -1;
            CoinFlipResultHeadline = $"BUST! Landed {landed} ({(landed == "Heads" ? "Divine" : "Chaos")}) — Lost -${wager:N2}.";
            CoinFlipResultColorHex = "#F87171";
        }

        CoinFlipStreakText = _coinFlipStreak > 0 ? $"Win Streak: {_coinFlipStreak} 🔥" : $"Loss Streak: {Math.Abs(_coinFlipStreak)}";
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void ResetCaseSimStats()
    {
        if (IsCaseSpinning)
            return;

        _casesOpenedCount = 0;
        _caseGoldsHitCount = 0;
        _caseTotalSpentUsd = 0;
        _caseSoldProceedsUsd = 0;
        _walletBalanceUsd = CaseSimulatorService.DefaultStartingWalletUsd;
        CaseInventory.Clear();
        CaseLastPullHeadline = "Wallet reset to $500.00 & inventory cleared. Ready to spin!";
        CaseLastPullSubline = "Authentic CS:GO odds: 79.92% Blue · 15.98% Purple · 3.20% Pink · 0.64% Red · 0.26% Gold ★";
        CaseLastPullColorHex = "#4B69FF";
        CaseLastPullImageUrl = null;
        HasCaseLastPullImage = false;
        RefreshCaseKpis();
        RebuildFilteredInventory();
        SaveCaseSimState();
    }

    private void RefreshCaseKpis()
    {
        double invVal = CaseInventory.Sum(i => i.ValueUsd);
        double net = (invVal + _walletBalanceUsd) - CaseSimulatorService.DefaultStartingWalletUsd;

        WalletBalanceDisplay = $"${_walletBalanceUsd:N2}";
        CaseOpenedKpi = $"Opened: {_casesOpenedCount:N0}";
        CaseSpentKpi = $"Spent: ${_caseTotalSpentUsd:N2}";
        CaseValueKpi = $"Inventory: ${invVal:N2}";
        CaseProfitKpi = net >= 0 ? $"Net: +${net:N2}" : $"Net: -${Math.Abs(net):N2}";
        CaseGoldsKpi = $"★ Golds: {_caseGoldsHitCount}";
        InventoryCountBadge = $"Inventory ({CaseInventory.Count:N0})";
    }

    private void SaveCaseSimState()
    {
        var state = new CaseSimPersistentState(
            _casesOpenedCount,
            _caseGoldsHitCount,
            _caseTotalSpentUsd,
            _caseSoldProceedsUsd,
            SelectedCase?.Id,
            CaseInventory.Take(MaxStoredInventoryItems).ToList(),
            _walletBalanceUsd);
        CaseSimulatorService.SavePersistentState(state);
    }
}
