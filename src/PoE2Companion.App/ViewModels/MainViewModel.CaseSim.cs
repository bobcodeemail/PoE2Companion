using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.App.Services;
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

public sealed record VariantCatalogItemVm(string Badge, string MultText, string OddsText, string ColorHex);

public sealed partial class CoinFlipCoinVm : ObservableObject
{
    public int CoinNumber { get; init; }
    [ObservableProperty] private double _scaleX = 1.0;
    [ObservableProperty] private double _offsetY;
    [ObservableProperty] private string _faceText = "DIVINE";
    [ObservableProperty] private string _faceColorHex = "#FFD700";
    [ObservableProperty] private string _resultBadge = string.Empty;

    internal string TargetSide { get; set; } = "Heads";
    internal int TargetHalfTurns { get; set; } = 12;
    internal int LastHalfTurn { get; set; } = -1;
    internal double DelaySeconds { get; set; }
    internal bool Completed { get; set; }
}

public sealed partial class CaseReelTrackVm : ObservableObject
{
    public int TrackNumber { get; init; }

    [ObservableProperty] private IReadOnlyList<CaseReelCard> _cards = [];
    [ObservableProperty] private double _offsetX;
    [ObservableProperty] private string _statusBadge = "READY";
    [ObservableProperty] private string _statusColorHex = "#64748B";

    internal CaseSpinResult? ActiveSpin { get; set; }
    internal double StartOffsetX { get; set; }
    internal double TargetOffsetX { get; set; }
    internal double DurationSeconds { get; set; }
    internal bool IsCompleted { get; set; }
    internal int LastTickCardIndex { get; set; } = -1;
}

public sealed partial class MainViewModel
{
    private const double CaseCardGap = 6.0;
    private const int MaxStoredInventoryItems = 2000;

    private readonly CaseSimulatorService _caseSimService = new();
    private readonly CaseAudioService _caseAudio = new();
    private readonly Random _caseRng = new();
    private readonly Stopwatch _caseSpinStopwatch = new();
    private bool _isCaseRenderHooked;
    private readonly List<CaseRolledItem> _currentSpinWinners = [];
    private System.Windows.Threading.DispatcherTimer? _autoSpinTimer;

    private int _casesOpenedCount;
    private int _caseGoldsHitCount;
    private double _caseTotalSpentUsd;
    private double _caseSoldProceedsUsd;
    private double _walletBalanceUsd = CaseSimulatorService.DefaultStartingWalletUsd;

    public double CaseReelViewportHalfWidth { get; set; } = 420.0;
    public double CaseWindowHeight { get; set; } = 780.0;

    public event EventHandler<CaseRevealEventArgs>? GoldItemUnboxedRequested;

    public IReadOnlyList<int> AvailableSpinCounts { get; } = [1, 2, 3, 4, 5, 6, 8, 10];
    public IReadOnlyList<int> AvailableCoinFlipCounts { get; } = [1, 2, 3, 4, 5];

    public ObservableCollection<CaseDefinition> AvailableCases { get; } = [];
    public ObservableCollection<CaseReelTrackVm> CaseReelTracks { get; } = [];
    public ObservableCollection<CaseRolledItem> CaseInventory { get; } = [];
    public ObservableCollection<CaseRolledItem> RecentCasePulls { get; } = [];
    public ObservableCollection<CaseRolledItem> FilteredCaseInventory { get; } = [];
    public ObservableCollection<CasePreviewSkinVm> SelectedCaseContents { get; } = [];
    public IReadOnlyList<VariantCatalogItemVm> PossibleVariants { get; } =
        CaseSimulatorService.VariantCatalogDisplay
            .Select(v => new VariantCatalogItemVm(v.Badge, v.MultText, v.OddsText, v.ColorHex))
            .ToList();
    public ObservableCollection<CoinFlipCoinVm> CoinFlipCoins { get; } = [];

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
    [ObservableProperty] private bool _caseSoundEnabled = true;
    [ObservableProperty] private bool _isAutoSpinActive;
    [ObservableProperty] private string _autoSpinButtonLabel = "Auto Spin: OFF";
    [ObservableProperty] private bool _caseShowPopups = true;
    [ObservableProperty] private double _caseTrackHeight = 128.0;
    [ObservableProperty] private double _caseCardHeight = 112.0;
    [ObservableProperty] private double _caseCardWidth = 132.0;
    [ObservableProperty] private double _caseCardImageHeight = 62.0;
    [ObservableProperty] private double _caseCardTopOffset = 7.0;
    [ObservableProperty] private int _caseReelColumns = 1;
    [ObservableProperty] private string _caseOpenButtonLabel = "Spin 1× ($3.34)";
    [ObservableProperty] private double _variantShimmerOpacity = 0.28;

    // Temporary Dev Mode (Password: okok)
    [ObservableProperty] private string _devModePasswordInput = string.Empty;
    [ObservableProperty] private bool _isDevInfiniteMoneyActive;
    [ObservableProperty] private string _devModeStatusText = "Enter dev password to enable temporary infinite wallet (resets on restart).";

    partial void OnCaseSoundEnabledChanged(bool value) => _caseAudio.IsEnabled = value;
    [ObservableProperty] private string _caseLastPullHeadline = "Pick a case and click Open Case or Multi-Spin 5×!";
    [ObservableProperty] private string _caseLastPullSubline = "Authentic CS:GO odds: 79.92% Blue · 15.98% Purple · 3.20% Pink · 0.64% Red · 0.26% Gold ★";
    [ObservableProperty] private string _caseLastPullColorHex = "#4B69FF";
    [ObservableProperty] private string? _caseLastPullImageUrl;
    [ObservableProperty] private bool _hasCaseLastPullImage;

    // Vault Coin Flip Minigame State (Up to 5 simultaneous VSync 3D-spin coins!)
    [ObservableProperty] private string _coinFlipWagerText = "25";
    [ObservableProperty] private int _selectedCoinFlipCount = 1;
    [ObservableProperty] private string _coinFlipResultHeadline = "Call Heads (Divine) or Tails (Chaos) — 2× Payout per winning coin!";
    [ObservableProperty] private string _coinFlipResultColorHex = "#64748B";
    [ObservableProperty] private string _coinFlipStreakText = "Streak: 0";
    [ObservableProperty] private bool _isCoinFlipping;
    private int _coinFlipStreak;
    private readonly Stopwatch _coinFlipStopwatch = new();
    private bool _isCoinFlipRenderHooked;
    private double _coinFlipPendingWagerPerCoin;
    private string _coinFlipPendingCall = "Heads";

    partial void OnSelectedCoinFlipCountChanged(int value)
    {
        if (!IsCoinFlipping)
            RebuildIdleCoinFlipCoins();
    }

    private void RebuildIdleCoinFlipCoins()
    {
        int n = Math.Clamp(SelectedCoinFlipCount, 1, 5);
        CoinFlipCoins.Clear();
        for (int i = 0; i < n; i++)
            CoinFlipCoins.Add(new CoinFlipCoinVm { CoinNumber = i + 1 });
    }

    private void InitializeCaseSimulator()
    {
        AvailableCases.Clear();
        foreach (var c in CaseSimulatorService.AllCases)
            AvailableCases.Add(c);
        RebuildIdleCoinFlipCoins();

        // Restore persisted wallet, stats & full inventory across restarts and auto-updates
        var saved = CaseSimulatorService.LoadPersistentState();
        bool needsSeasonReset = saved.EconomyResetVersion < CaseSimulatorService.CurrentEconomyResetVersion;

        if (needsSeasonReset)
        {
            // One-time Season 2 Economy & Titles Reset (preserves DisplayName, Bio, Custom Avatar & Friends!)
            _casesOpenedCount = 0;
            _caseGoldsHitCount = 0;
            _caseTotalSpentUsd = 0;
            _caseSoldProceedsUsd = 0;
            _walletBalanceUsd = CaseSimulatorService.DefaultStartingWalletUsd;
            CaseInventory.Clear();

            var preservedProfile = saved.Profile is not null
                ? saved.Profile with { EquippedTitleId = "exile", OwnedTitleIds = ["exile"] }
                : UserProfileState.Default();

            CaseLastPullHeadline = "Season 2 Reset: Wallet reset to $500.00 & Titles reset! Good luck!";
            CaseLastPullSubline = "Rarer pulls, Multi-Variant stacking (e.g. Shiny + Foil!), Memory Luck Boost & Friends Leaderboards are live!";
            CaseLastPullColorHex = "#FFD700";

            RefreshCaseKpis();
            RebuildRecentPulls();
            InitializeProfileAndExtraMinigames(preservedProfile);
            SelectedCase = AvailableCases.FirstOrDefault();
            SaveCaseSimState();
            return;
        }

        _casesOpenedCount = saved.CasesOpenedCount;
        _caseGoldsHitCount = saved.GoldsHitCount;
        _caseTotalSpentUsd = saved.TotalSpentUsd;
        _caseSoldProceedsUsd = saved.SoldProceedsUsd;
        _walletBalanceUsd = Math.Round(saved.WalletBalanceUsd ?? CaseSimulatorService.DefaultStartingWalletUsd, 2);

        CaseInventory.Clear();
        foreach (var item in saved.Inventory.Take(MaxStoredInventoryItems))
        {
            // Always resolve latest verified image URL so fixes (e.g. Doppler Ruby) apply to saved items too
            var resolvedUrl = CaseSkinImageCatalog.ResolveImageUrl(item.Item.Weapon, item.Item.SkinName) ?? item.ImageUrl;
            CaseInventory.Add(item with { ImageUrl = resolvedUrl });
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
        RebuildRecentPulls();
        InitializeProfileAndExtraMinigames(saved.Profile);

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
        IsPlinkoViewActive = viewName.Equals("Plinko", StringComparison.OrdinalIgnoreCase);
        IsBlackjackViewActive = viewName.Equals("Blackjack", StringComparison.OrdinalIgnoreCase);
        IsSlotsViewActive = viewName.Equals("Slots", StringComparison.OrdinalIgnoreCase);
        IsUpgraderViewActive = viewName.Equals("Upgrader", StringComparison.OrdinalIgnoreCase);
        IsMemoryViewActive = viewName.Equals("Memory", StringComparison.OrdinalIgnoreCase);

        if (!IsCaseSimViewActive)
            StopAutoSpin();

        // Lazy-load heavy item grids ONLY when their view is active, and clear hidden ones to keep RAM tiny!
        if (IsInventoryViewActive)
            RebuildFilteredInventory();
        else
            FilteredCaseInventory.Clear();

        if (IsUpgraderViewActive)
        {
            RebuildFilteredUpgraderItems();
        }
        else
        {
            FilteredUpgraderItems.Clear();
        }
    }

    private void RebuildRecentPulls()
    {
        RecentCasePulls.Clear();
        foreach (var item in CaseInventory.Take(15))
            RecentCasePulls.Add(item);
    }

    partial void OnInventorySearchTextChanged(string value) => RebuildFilteredInventory();
    partial void OnSelectedInventoryRarityFilterChanged(string value) => RebuildFilteredInventory();
    partial void OnSelectedInventorySortModeChanged(string value) => RebuildFilteredInventory();

    private void RebuildFilteredInventory()
    {
        RebuildRecentPulls();

        if (!IsInventoryViewActive)
        {
            if (IsUpgraderViewActive) RebuildFilteredUpgraderItems();
            return;
        }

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
            _ => query
        };

        var list = query.ToList();
        double totalMatchVal = list.Sum(i => i.ValueUsd);

        // Cap rendered WPF cards to 60 at a time so large inventories stay instant and low-RAM
        FilteredCaseInventory.Clear();
        foreach (var item in list.Take(60))
            FilteredCaseInventory.Add(item);

        InventorySummaryText = list.Count > 60
            ? $"Showing top 60 of {list.Count:N0} matching items (use Search/Filter to narrow) · Total Value: ${totalMatchVal:N2}"
            : $"Showing {list.Count:N0} of {CaseInventory.Count:N0} items · Value: ${totalMatchVal:N2}";
    }

    partial void OnSelectedCaseChanged(CaseDefinition? value)
    {
        if (value is null) return;
        UpdateCaseSpinButtonLabel();
        RebuildSelectedCaseContents(value);

        if (!IsCaseSpinning)
        {
            var preview = _caseSimService.GenerateSpin(value, _caseRng, 32, 16);
            var track = new CaseReelTrackVm
            {
                TrackNumber = 1,
                OffsetX = 0,
                StatusBadge = "READY",
                StatusColorHex = "#64748B",
                Cards = preview.ReelCards
            };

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
        if (SelectedCase.OpenCostUsd <= 0)
        {
            CaseOpenButtonLabel = $"Spin {count}× (FREE)";
            return;
        }
        double unitCost = GetEffectiveCaseCost(SelectedCase.OpenCostUsd);
        double total = Math.Round(unitCost * count, 2);
        CaseOpenButtonLabel = IsDevInfiniteMoneyActive
            ? $"Spin {count}× (DEV ∞)"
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
        CaseReelColumns = count >= 6 ? 2 : 1;
        int rows = CaseReelColumns == 2 ? (int)Math.Ceiling(count / 2.0) : count;
        double availableHeight = Math.Max(260.0, CaseWindowHeight - 365.0);
        double headerAndMargin = rows >= 4 ? 22.0 : 27.0;
        // Keep healthy minimum height (86px) so icons stay crisp and NEVER squash into thin rectangles
        double trackH = Math.Clamp((availableHeight / rows) - headerAndMargin, 86.0, 128.0);
        double cardH = Math.Max(74.0, trackH - 12.0);
        double cardW = Math.Clamp(cardH * 1.18, 96.0, 132.0);
        double imgH = Math.Max(38.0, cardH - 36.0);
        double topOff = Math.Max(3.0, (trackH - cardH) / 2.0);

        CaseTrackHeight = Math.Round(trackH, 1);
        CaseCardHeight = Math.Round(cardH, 1);
        CaseCardWidth = Math.Round(cardW, 1);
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

    public void StopAutoSpin()
    {
        if (IsAutoSpinActive)
        {
            IsAutoSpinActive = false;
            AutoSpinButtonLabel = "Auto Spin: OFF";
        }
        _autoSpinTimer?.Stop();
    }

    [RelayCommand]
    private void ToggleAutoSpin()
    {
        if (IsAutoSpinActive)
        {
            StopAutoSpin();
            return;
        }

        IsAutoSpinActive = true;
        AutoSpinButtonLabel = "Stop Auto Spin ■";
        if (!IsCaseSpinning)
            StartMultiTrackSpin(Math.Clamp(SelectedSpinCount, 1, 10));
    }

    private void ScheduleNextAutoSpin(bool showedPopup)
    {
        if (!IsAutoSpinActive)
            return;

        _autoSpinTimer ??= new System.Windows.Threading.DispatcherTimer();
        _autoSpinTimer.Stop();
        _autoSpinTimer.Interval = TimeSpan.FromMilliseconds(showedPopup ? 1650 : (CaseQuickSpin ? 240 : 420));
        _autoSpinTimer.Tick -= OnAutoSpinTimerTick;
        _autoSpinTimer.Tick += OnAutoSpinTimerTick;
        _autoSpinTimer.Start();
    }

    private void OnAutoSpinTimerTick(object? sender, EventArgs e)
    {
        _autoSpinTimer?.Stop();
        if (!IsAutoSpinActive || IsCaseSpinning)
            return;
        StartMultiTrackSpin(Math.Clamp(SelectedSpinCount, 1, 10));
    }

    [RelayCommand]
    private void PreviewGoldDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.ExceedinglyRare, CaseItemVariant.Normal);

    [RelayCommand]
    private void PreviewGlitterDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.Classified, CaseItemVariant.Glitter);

    [RelayCommand]
    private void PreviewShinyDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.Covert, CaseItemVariant.Shiny);

    [RelayCommand]
    private void PreviewFoilDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.Covert, CaseItemVariant.Foil);

    [RelayCommand]
    private void PreviewPearlescentDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.ExceedinglyRare, CaseItemVariant.Pearlescent);

    [RelayCommand]
    private void PreviewBlackIceDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.ExceedinglyRare, CaseItemVariant.BlackIce);

    [RelayCommand]
    private void PreviewHoloDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.ExceedinglyRare, CaseItemVariant.Holographic);

    [RelayCommand]
    private void PreviewMetaBreakDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.ExceedinglyRare, CaseItemVariant.MetaBreak);

    private void TriggerPreviewCelebration(CaseItemRarity rarity, CaseItemVariant variant)
    {
        var poeCase = AvailableCases.FirstOrDefault(c => c.Id == "poe2_reliquary") ?? AvailableCases.FirstOrDefault();
        var itemDef = poeCase?.Items.FirstOrDefault(i => i.Rarity == rarity)
            ?? new CaseItemDefinition("★ Reliquary", "Mirror of Kalandra (Foil)", CaseItemRarity.ExceedinglyRare, 1650, 0.00, 0.05);

        double mult = CaseSimulatorService.GetVariantMultiplier(variant);
        var previewItem = new CaseRolledItem(
            itemDef,
            poeCase?.Name ?? "PoE 2 Mirror Reliquary",
            IsStatTrak: true,
            FloatValue: 0.0042,
            WearName: "Factory New",
            WearShort: "FN",
            ValueUsd: Math.Round(itemDef.BaseFieldTestedValueUsd * 2.35 * 1.85 * mult, 2),
            RolledAtUtc: DateTimeOffset.UtcNow,
            ImageUrl: CaseSkinImageCatalog.ResolveImageUrl(itemDef.Weapon, itemDef.SkinName),
            Variant: variant);

        _caseAudio.PlayReveal(previewItem.Item.Rarity, previewItem.Variant);
        GoldItemUnboxedRequested?.Invoke(this, new CaseRevealEventArgs(previewItem, 1, previewItem.ValueUsd));
    }

    [RelayCommand]
    private void ToggleDevMode()
    {
        if (IsDevInfiniteMoneyActive)
        {
            IsDevInfiniteMoneyActive = false;
            DevModeStatusText = "Dev Mode disabled. Restored your saved wallet balance.";
            RefreshCaseKpis();
            UpdateCaseSpinButtonLabel();
            return;
        }

        if (string.Equals(DevModePasswordInput.Trim(), "12345", StringComparison.Ordinal))
        {
            IsDevInfiniteMoneyActive = true;
            DevModePasswordInput = string.Empty;
            DevModeStatusText = "Dev Mode ACTIVE — Temporary Infinite Wallet enabled (does not overwrite saved wallet).";
            RefreshCaseKpis();
            UpdateCaseSpinButtonLabel();
        }
        else
        {
            DevModeStatusText = "Incorrect dev password.";
        }
    }

    private void StartMultiTrackSpin(int trackCount)
    {
        if (IsCaseSpinning || SelectedCase is null)
            return;

        double unitCost = GetEffectiveCaseCost(SelectedCase.OpenCostUsd);
        double totalCost = Math.Round(unitCost * trackCount, 2);
        if (!IsDevInfiniteMoneyActive && totalCost > 0 && _walletBalanceUsd + 0.001 < totalCost)
        {
            if (IsAutoSpinActive)
            {
                IsAutoSpinActive = false;
                AutoSpinButtonLabel = "Auto Spin: OFF";
                _autoSpinTimer?.Stop();
            }
            CaseLastPullHeadline = $"Insufficient Wallet Balance (Need ${totalCost:N2}, Have ${_walletBalanceUsd:N2})";
            CaseLastPullSubline = "Sell items in your Inventory, open the FREE Minecraft Loot Chest, or play the Memory Game!";
            CaseLastPullColorHex = "#EB4B4B";
            return;
        }

        if (!IsDevInfiniteMoneyActive && totalCost > 0)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - totalCost), 2);
            _caseTotalSpentUsd = Math.Round(_caseTotalSpentUsd + totalCost, 2);
            RefreshCaseKpis();
        }

        _currentSpinWinners.Clear();

        // Pre-compute 2-column layout (5 left + 5 right for 10-spin!) and track scaling BEFORE building tracks
        CaseReelColumns = trackCount >= 6 ? 2 : 1;
        int rows = CaseReelColumns == 2 ? (int)Math.Ceiling(trackCount / 2.0) : trackCount;
        double effectiveHalfWidth = CaseReelColumns == 2
            ? Math.Max(140.0, (CaseReelViewportHalfWidth / 2.0) - 8.0)
            : CaseReelViewportHalfWidth;

        double availableHeight = Math.Max(260.0, CaseWindowHeight - 365.0);
        double headerAndMargin = rows >= 4 ? 22.0 : 27.0;
        double trackH = Math.Clamp((availableHeight / rows) - headerAndMargin, 86.0, 128.0);
        double cardH = Math.Max(74.0, trackH - 12.0);
        double cardW = Math.Clamp(cardH * 1.18, 96.0, 132.0);
        CaseTrackHeight = Math.Round(trackH, 1);
        CaseCardHeight = Math.Round(cardH, 1);
        CaseCardWidth = Math.Round(cardW, 1);
        CaseCardImageHeight = Math.Round(Math.Max(38.0, cardH - 36.0), 1);
        CaseCardTopOffset = Math.Round(Math.Max(3.0, (trackH - cardH) / 2.0), 1);

        double stride = CaseCardWidth + CaseCardGap;
        double baseDuration = CaseQuickSpin ? 0.85 : 4.75;
        double staggerStep = CaseQuickSpin ? 0.10 : 0.25;

        // Dynamically calculate right-side tail cards from actual column width so there is NEVER a blank gap on the right!
        int tailCards = Math.Max(14, (int)Math.Ceiling(effectiveHalfWidth / stride) + 5);
        int winIdx = trackCount >= 4 ? 46 : 56;
        int reelLen = winIdx + tailCards;
        double luck = GetTotalLuckMultiplier();

        // Recycle existing track containers instead of tearing down the whole WPF visual tree (eliminates start-of-spin lag!)
        while (CaseReelTracks.Count > trackCount)
            CaseReelTracks.RemoveAt(CaseReelTracks.Count - 1);

        for (int i = 0; i < trackCount; i++)
        {
            var spin = _caseSimService.GenerateSpin(SelectedCase, _caseRng, reelLen, winIdx, luck);
            double winnerCenterX = spin.WinnerIndex * stride + (CaseCardWidth / 2.0) + (spin.SubCardOffsetFraction * CaseCardWidth);
            double targetX = effectiveHalfWidth - winnerCenterX;

            if (i < CaseReelTracks.Count)
            {
                var track = CaseReelTracks[i];
                track.ActiveSpin = spin;
                track.StartOffsetX = 0;
                track.TargetOffsetX = targetX;
                track.DurationSeconds = baseDuration + (i * staggerStep);
                track.OffsetX = 0;
                track.IsCompleted = false;
                track.LastTickCardIndex = -1;
                track.StatusBadge = trackCount > 1 ? $"#{i + 1} SPINNING..." : "SPINNING...";
                track.StatusColorHex = "#8E8E96";
                track.Cards = spin.ReelCards;
            }
            else
            {
                var track = new CaseReelTrackVm
                {
                    TrackNumber = i + 1,
                    ActiveSpin = spin,
                    StartOffsetX = 0,
                    TargetOffsetX = targetX,
                    DurationSeconds = baseDuration + (i * staggerStep),
                    OffsetX = 0,
                    IsCompleted = false,
                    LastTickCardIndex = -1,
                    StatusBadge = trackCount > 1 ? $"#{i + 1} SPINNING..." : "SPINNING...",
                    StatusColorHex = "#8E8E96",
                    Cards = spin.ReelCards
                };
                CaseReelTracks.Add(track);
            }
        }

        _caseAudio.PlayUnlock();
        IsCaseSpinning = true;
        CaseLastPullHeadline = trackCount > 1
            ? $"Multi-Spinning {trackCount}× {SelectedCase.Name}..."
            : $"Opening {SelectedCase.Name}...";
        CaseLastPullSubline = "Rolling rarity, StatTrak™ & float across all tracks...";
        CaseLastPullColorHex = "#8E8E96";
        CaseLastPullImageUrl = null;
        HasCaseLastPullImage = false;

        _caseSpinStopwatch.Restart();
        if (!_isCaseRenderHooked)
        {
            CompositionTarget.Rendering += OnCaseSpinRenderFrame;
            _isCaseRenderHooked = true;
        }
    }

    private void StopCaseSpinRenderLoop()
    {
        if (_isCaseRenderHooked)
        {
            CompositionTarget.Rendering -= OnCaseSpinRenderFrame;
            _isCaseRenderHooked = false;
        }
        _caseSpinStopwatch.Stop();
    }

    private void OnCaseSpinRenderFrame(object? sender, EventArgs e)
    {
        if (CaseReelTracks.Count == 0)
        {
            StopCaseSpinRenderLoop();
            IsCaseSpinning = false;
            return;
        }

        double elapsed = _caseSpinStopwatch.Elapsed.TotalSeconds;
        double stride = CaseCardWidth + CaseCardGap;
        VariantShimmerOpacity = 0.20 + 0.34 * Math.Abs(Math.Sin(elapsed * 7.2));
        bool allDone = true;
        bool tickedThisFrame = false;

        foreach (var track in CaseReelTracks)
        {
            if (track.IsCompleted || track.ActiveSpin is null)
                continue;

            double t = Math.Clamp(elapsed / track.DurationSeconds, 0.0, 1.0);
            double eased = 1.0 - Math.Pow(1.0 - t, 4.2);
            track.OffsetX = track.StartOffsetX + (track.TargetOffsetX - track.StartOffsetX) * eased;

            // Trigger authentic CS:GO card-crossing tick sound as cards pass the golden center needle
            int currentCardIdx = (int)Math.Floor((CaseReelViewportHalfWidth - track.OffsetX) / stride);
            if (currentCardIdx != track.LastTickCardIndex)
            {
                track.LastTickCardIndex = currentCardIdx;
                if (!tickedThisFrame && t < 0.99)
                {
                    _caseAudio.PlayReelTick();
                    tickedThisFrame = true;
                }
            }

            if (t >= 1.0)
            {
                track.IsCompleted = true;
                var winner = track.ActiveSpin.Winner;
                track.StatusBadge = $"{winner.DisplayTitle}  ({winner.ValueDisplay})";
                track.StatusColorHex = winner.VariantAccentHex;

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
            StopCaseSpinRenderLoop();
            IsCaseSpinning = false;

            var best = _currentSpinWinners.OrderByDescending(w => w.ValueUsd).FirstOrDefault();
            double batchTotal = _currentSpinWinners.Sum(w => w.ValueUsd);
            if (_currentSpinWinners.Count > 1 && best is not null)
            {
                string tag = _currentSpinWinners.Any(w => w.IsHolographic) ? "🌈 HOLO HIT! "
                    : _currentSpinWinners.Any(w => w.Item.Rarity == CaseItemRarity.ExceedinglyRare) ? "★ GOLD HIT! "
                    : _currentSpinWinners.Any(w => w.IsShiny) ? "✨ SHINY HIT! "
                    : string.Empty;
                CaseLastPullHeadline = $"{tag}{_currentSpinWinners.Count}× Best Pull: {best.DisplayTitle} ({best.ValueDisplay})";
                CaseLastPullSubline = $"{_currentSpinWinners.Count}-Case Total: ${batchTotal:N2} · Best: {best.RarityLabel} · {best.WearName} ({best.FloatValue:0.0000})";
                CaseLastPullColorHex = best.VariantAccentHex;
                CaseLastPullImageUrl = best.ImageUrl;
                HasCaseLastPullImage = best.HasImage;
            }

            // Check if any item in this spin warrants a celebration popup
            bool hasSpecialDrop = _currentSpinWinners.Any(w => w.Item.Rarity == CaseItemRarity.ExceedinglyRare || w.HasSpecialVariant);
            // For multi-spins (> 1x), ALWAYS showcase the most valuable item pulled instead of the rarest-variant one
            var showcaseItem = _currentSpinWinners.Count > 1
                ? best
                : _currentSpinWinners
                    .Where(w => w.Item.Rarity == CaseItemRarity.ExceedinglyRare || w.HasSpecialVariant)
                    .OrderByDescending(w => w.ValueUsd)
                    .FirstOrDefault();

            bool showedPopup = false;
            if (hasSpecialDrop && showcaseItem is not null)
            {
                _caseAudio.PlayReveal(showcaseItem.Item.Rarity, showcaseItem.Variant);
                if (EnableCelebrationAnimations && CaseShowPopups)
                {
                    showedPopup = true;
                    GoldItemUnboxedRequested?.Invoke(this, new CaseRevealEventArgs(showcaseItem, _currentSpinWinners.Count, batchTotal));
                }
            }
            else if (best is not null)
            {
                _caseAudio.PlayReveal(best.Item.Rarity, best.Variant);
            }

            RebuildFilteredInventory();
            SaveCaseSimState();

            if (IsAutoSpinActive)
                ScheduleNextAutoSpin(showedPopup);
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

        double sellVal = GetEffectiveSellValue(item.ValueUsd);
        _walletBalanceUsd = Math.Round(_walletBalanceUsd + sellVal, 2);
        _caseSoldProceedsUsd = Math.Round(_caseSoldProceedsUsd + sellVal, 2);
        CaseLastPullSubline = $"Sold {item.DisplayTitle} for +${sellVal:N2} → Wallet: ${_walletBalanceUsd:N2}";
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
            gained += GetEffectiveSellValue(item.ValueUsd);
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

        double gained = CaseInventory.Sum(i => GetEffectiveSellValue(i.ValueUsd));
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
        if (IsCoinFlipping || string.IsNullOrWhiteSpace(callSide)) return;
        if (!double.TryParse(CoinFlipWagerText, out double wagerPerCoin) || wagerPerCoin <= 0)
        {
            CoinFlipResultHeadline = "Enter a valid wager amount per coin above $0.";
            CoinFlipResultColorHex = "#EB4B4B";
            return;
        }

        int count = Math.Clamp(SelectedCoinFlipCount, 1, 5);
        wagerPerCoin = Math.Round(wagerPerCoin, 2);
        double totalWager = Math.Round(wagerPerCoin * count, 2);

        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < totalWager)
        {
            CoinFlipResultHeadline = $"Not enough in Wallet for {count}× ${wagerPerCoin:N2} (Need ${totalWager:N2}, Have ${_walletBalanceUsd:N2}).";
            CoinFlipResultColorHex = "#EB4B4B";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - totalWager), 2);
            RefreshCaseKpis();
        }

        _coinFlipPendingWagerPerCoin = wagerPerCoin;
        _coinFlipPendingCall = callSide;

        CoinFlipCoins.Clear();
        for (int i = 0; i < count; i++)
        {
            string landed = _caseRng.Next(2) == 0 ? "Heads" : "Tails";
            CoinFlipCoins.Add(new CoinFlipCoinVm
            {
                CoinNumber = i + 1,
                TargetSide = landed,
                TargetHalfTurns = landed == "Heads" ? 12 : 13,
                LastHalfTurn = -1,
                DelaySeconds = i * 0.12,
                Completed = false,
                ResultBadge = "..."
            });
        }

        IsCoinFlipping = true;
        CoinFlipResultHeadline = $"Flipping {count}× ${wagerPerCoin:N2} (${totalWager:N2} total) on {callSide}...";
        CoinFlipResultColorHex = "#94A3B8";
        _caseAudio.PlayUnlock();

        _coinFlipStopwatch.Restart();
        if (!_isCoinFlipRenderHooked)
        {
            CompositionTarget.Rendering += OnCoinFlipRenderFrame;
            _isCoinFlipRenderHooked = true;
        }
    }

    private void OnCoinFlipRenderFrame(object? sender, EventArgs e)
    {
        const double duration = 1.35;
        double elapsed = _coinFlipStopwatch.Elapsed.TotalSeconds;
        bool allDone = true;
        bool ticked = false;

        foreach (var coin in CoinFlipCoins)
        {
            if (coin.Completed) continue;
            double localElapsed = elapsed - coin.DelaySeconds;
            if (localElapsed < 0)
            {
                allDone = false;
                continue;
            }

            double t = Math.Clamp(localElapsed / duration, 0.0, 1.0);
            double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
            double angle = eased * coin.TargetHalfTurns * Math.PI;
            double cos = Math.Cos(angle);

            coin.ScaleX = Math.Abs(cos) < 0.08 ? 0.08 : Math.Abs(cos);
            coin.OffsetY = -Math.Sin(Math.PI * t) * 44.0;

            int halfTurn = (int)Math.Floor(eased * coin.TargetHalfTurns);
            if (halfTurn != coin.LastHalfTurn)
            {
                coin.LastHalfTurn = halfTurn;
                bool showingHeads = (halfTurn % 2) == 0;
                coin.FaceText = showingHeads ? "DIVINE" : "CHAOS";
                coin.FaceColorHex = showingHeads ? "#FFD700" : "#A855F7";
                if (!ticked && t < 0.96)
                {
                    _caseAudio.PlayReelTick();
                    ticked = true;
                }
            }

            if (t >= 1.0)
            {
                coin.Completed = true;
                coin.ScaleX = 1.0;
                coin.OffsetY = 0;
                bool landedHeads = coin.TargetSide == "Heads";
                coin.FaceText = landedHeads ? "DIVINE" : "CHAOS";
                coin.FaceColorHex = landedHeads ? "#FFD700" : "#A855F7";
                bool won = coin.TargetSide.Equals(_coinFlipPendingCall, StringComparison.OrdinalIgnoreCase);
                coin.ResultBadge = won ? "WIN ✓" : "BUST";
            }
            else
            {
                allDone = false;
            }
        }

        if (allDone)
        {
            StopCoinFlipRenderLoop();
            IsCoinFlipping = false;

            int wins = CoinFlipCoins.Count(c => c.TargetSide.Equals(_coinFlipPendingCall, StringComparison.OrdinalIgnoreCase));
            int total = CoinFlipCoins.Count;
            double totalStaked = Math.Round(_coinFlipPendingWagerPerCoin * total, 2);
            double payout = Math.Round(wins * _coinFlipPendingWagerPerCoin * 2.0 * GetMinigamePayoutMultiplier(), 2);

            if (payout > 0 && !IsDevInfiniteMoneyActive)
                _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);

            double net = Math.Round(payout - totalStaked, 2);
            if (net >= 0)
            {
                _coinFlipStreak = _coinFlipStreak >= 0 ? _coinFlipStreak + 1 : 1;
                CoinFlipResultHeadline = $"WIN! {wins}/{total} landed {_coinFlipPendingCall} — Payout ${payout:N2} (Net +${net:N2})!";
                CoinFlipResultColorHex = "#4ADE80";
                _caseAudio.PlaySlotWin();
            }
            else
            {
                _coinFlipStreak = _coinFlipStreak <= 0 ? _coinFlipStreak - 1 : -1;
                CoinFlipResultHeadline = $"BUST! {wins}/{total} landed {_coinFlipPendingCall} — Payout ${payout:N2} (Net -${Math.Abs(net):N2}).";
                CoinFlipResultColorHex = "#F87171";
                _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
            }

            CoinFlipStreakText = _coinFlipStreak > 0 ? $"Win Streak: {_coinFlipStreak} 🔥" : $"Loss Streak: {Math.Abs(_coinFlipStreak)}";
            RefreshCaseKpis();
            SaveCaseSimState();
        }
    }

    private void StopCoinFlipRenderLoop()
    {
        if (_isCoinFlipRenderHooked)
        {
            CompositionTarget.Rendering -= OnCoinFlipRenderFrame;
            _isCoinFlipRenderHooked = false;
        }
        _coinFlipStopwatch.Stop();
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

        WalletBalanceDisplay = IsDevInfiniteMoneyActive ? "∞ (DEV)" : $"${_walletBalanceUsd:N2}";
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
            _walletBalanceUsd,
            BuildCurrentProfileState(),
            CaseSimulatorService.CurrentEconomyResetVersion);
        CaseSimulatorService.SavePersistentState(state);
        RefreshProfileTrophies();
        SyncFriendsFolder();
        RefreshFriendsLeaderboard();
    }
}

public sealed record CaseRevealEventArgs(
    CaseRolledItem Item,
    int SpinCount = 1,
    double TotalSpinValueUsd = 0);
