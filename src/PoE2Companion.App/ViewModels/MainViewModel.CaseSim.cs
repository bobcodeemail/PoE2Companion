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

    public event EventHandler<CaseRolledItem>? GoldItemUnboxedRequested;

    public IReadOnlyList<int> AvailableSpinCounts { get; } = [1, 2, 3, 4, 5, 6, 8, 10];

    public ObservableCollection<CaseDefinition> AvailableCases { get; } = [];
    public ObservableCollection<CaseReelTrackVm> CaseReelTracks { get; } = [];
    public ObservableCollection<CaseRolledItem> CaseInventory { get; } = [];
    public ObservableCollection<CaseRolledItem> RecentCasePulls { get; } = [];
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
    [ObservableProperty] private bool _caseSoundEnabled = true;
    [ObservableProperty] private bool _isAutoSpinActive;
    [ObservableProperty] private string _autoSpinButtonLabel = "Auto Spin: OFF";
    [ObservableProperty] private bool _caseShowPopups = true;
    [ObservableProperty] private double _caseTrackHeight = 128.0;
    [ObservableProperty] private double _caseCardHeight = 112.0;
    [ObservableProperty] private double _caseCardWidth = 132.0;
    [ObservableProperty] private double _caseCardImageHeight = 62.0;
    [ObservableProperty] private double _caseCardTopOffset = 7.0;
    [ObservableProperty] private string _caseOpenButtonLabel = "Spin 1× ($3.34)";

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

    // Vault Coin Flip Minigame State (VSync 3D-spin animated!)
    [ObservableProperty] private string _coinFlipWagerText = "25";
    [ObservableProperty] private string _coinFlipResultHeadline = "Call Heads (Divine) or Tails (Chaos) — 2× Payout!";
    [ObservableProperty] private string _coinFlipResultColorHex = "#64748B";
    [ObservableProperty] private string _coinFlipStreakText = "Streak: 0";
    [ObservableProperty] private bool _isCoinFlipping;
    [ObservableProperty] private double _coinFlipScaleX = 1.0;
    [ObservableProperty] private double _coinFlipOffsetY;
    [ObservableProperty] private string _coinFlipFaceText = "DIVINE";
    [ObservableProperty] private string _coinFlipFaceColorHex = "#FFD700";
    private int _coinFlipStreak;
    private readonly Stopwatch _coinFlipStopwatch = new();
    private bool _isCoinFlipRenderHooked;
    private double _coinFlipPendingWager;
    private string _coinFlipPendingCall = "Heads";
    private string _coinFlipPendingLanded = "Heads";
    private int _coinFlipLastHalfTurn = -1;

    private void InitializeCaseSimulator()
    {
        AvailableCases.Clear();
        foreach (var c in CaseSimulatorService.AllCases)
            AvailableCases.Add(c);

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
        if (SelectedCase.OpenCostUsd <= 0)
        {
            CaseOpenButtonLabel = $"Spin {count}× (FREE)";
            return;
        }
        double total = SelectedCase.OpenCostUsd * count;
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
        double availableHeight = Math.Max(260.0, CaseWindowHeight - 365.0);
        double headerAndMargin = count >= 4 ? 22.0 : 27.0;
        // Keep healthy minimum height (86px) so icons stay crisp and NEVER squash into thin rectangles
        double trackH = Math.Clamp((availableHeight / count) - headerAndMargin, 86.0, 128.0);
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
        GoldItemUnboxedRequested?.Invoke(this, previewItem);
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

        double totalCost = Math.Round(SelectedCase.OpenCostUsd * trackCount, 2);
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
        CaseReelTracks.Clear();

        // Pre-compute track scaling BEFORE building tracks so stride math matches rendered card width!
        double availableHeight = Math.Max(260.0, CaseWindowHeight - 365.0);
        double headerAndMargin = trackCount >= 4 ? 22.0 : 27.0;
        double trackH = Math.Clamp((availableHeight / trackCount) - headerAndMargin, 86.0, 128.0);
        double cardH = Math.Max(74.0, trackH - 12.0);
        double cardW = Math.Clamp(cardH * 1.18, 96.0, 132.0);
        CaseTrackHeight = Math.Round(trackH, 1);
        CaseCardHeight = Math.Round(cardH, 1);
        CaseCardWidth = Math.Round(cardW, 1);
        CaseCardImageHeight = Math.Round(Math.Max(38.0, cardH - 36.0), 1);
        CaseCardTopOffset = Math.Round(Math.Max(3.0, (trackH - cardH) / 2.0), 1);

        double stride = CaseCardWidth + CaseCardGap;
        double baseDuration = CaseQuickSpin ? 0.55 : 3.45;
        double staggerStep = CaseQuickSpin ? 0.08 : 0.22;

        // Use leaner 34-card strips on 4+ simultaneous tracks to cut GPU quad count by ~40% with identical visual speed
        int reelLen = trackCount >= 4 ? 34 : CaseSimulatorService.ReelLength;
        int winIdx = trackCount >= 4 ? 26 : CaseSimulatorService.WinnerReelIndex;
        double luck = GetActiveLuckMultiplier();

        for (int i = 0; i < trackCount; i++)
        {
            var spin = _caseSimService.GenerateSpin(SelectedCase, _caseRng, reelLen, winIdx, luck);
            double winnerCenterX = spin.WinnerIndex * stride + (CaseCardWidth / 2.0) + (spin.SubCardOffsetFraction * CaseCardWidth);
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
                LastTickCardIndex = -1,
                StatusBadge = trackCount > 1 ? $"#{i + 1} SPINNING..." : "SPINNING...",
                StatusColorHex = "#8E8E96"
            };

            foreach (var card in spin.ReelCards)
                track.Cards.Add(card);

            CaseReelTracks.Add(track);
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
        bool allDone = true;
        bool tickedThisFrame = false;

        foreach (var track in CaseReelTracks)
        {
            if (track.IsCompleted || track.ActiveSpin is null)
                continue;

            double t = Math.Clamp(elapsed / track.DurationSeconds, 0.0, 1.0);
            double eased = 1.0 - Math.Pow(1.0 - t, 4.0);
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
            if (_currentSpinWinners.Count > 1 && best is not null)
            {
                double batchTotal = _currentSpinWinners.Sum(w => w.ValueUsd);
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

            // Pick highest-tier special drop for celebration overlay + sound (MetaBreak > Holo > Pearl > Foil > Gold > Shiny > Glitter)
            var specialDrop = _currentSpinWinners
                .Where(w => w.Item.Rarity == CaseItemRarity.ExceedinglyRare || w.HasSpecialVariant)
                .OrderByDescending(w => w.RarityRankScore)
                .ThenByDescending(w => w.ValueUsd)
                .FirstOrDefault();

            bool showedPopup = false;
            if (specialDrop is not null)
            {
                _caseAudio.PlayReveal(specialDrop.Item.Rarity, specialDrop.Variant);
                if (EnableCelebrationAnimations && CaseShowPopups)
                {
                    showedPopup = true;
                    GoldItemUnboxedRequested?.Invoke(this, specialDrop);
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
        if (!double.TryParse(CoinFlipWagerText, out double wager) || wager <= 0)
        {
            CoinFlipResultHeadline = "Enter a valid wager amount above $0.";
            CoinFlipResultColorHex = "#EB4B4B";
            return;
        }

        wager = Math.Round(wager, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            CoinFlipResultHeadline = $"Not enough in Wallet (Need ${wager:N2}, Have ${_walletBalanceUsd:N2}).";
            CoinFlipResultColorHex = "#EB4B4B";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            RefreshCaseKpis();
        }

        _coinFlipPendingWager = wager;
        _coinFlipPendingCall = callSide;
        _coinFlipPendingLanded = _caseRng.Next(2) == 0 ? "Heads" : "Tails";
        _coinFlipLastHalfTurn = -1;
        IsCoinFlipping = true;
        CoinFlipResultHeadline = $"Flipping ${wager:N2} on {callSide} ({(callSide == "Heads" ? "Divine" : "Chaos")})...";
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
        double t = Math.Clamp(elapsed / duration, 0.0, 1.0);
        // Decelerating ease-out spin (10.5 half-turns or 11.5 half-turns so it lands cleanly on target face)
        double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
        int targetHalfTurns = _coinFlipPendingLanded == "Heads" ? 12 : 13;
        double angle = eased * targetHalfTurns * Math.PI;
        double cos = Math.Cos(angle);

        CoinFlipScaleX = Math.Abs(cos) < 0.08 ? 0.08 : Math.Abs(cos);
        CoinFlipOffsetY = -Math.Sin(Math.PI * t) * 46.0;

        int halfTurn = (int)Math.Floor(eased * targetHalfTurns);
        if (halfTurn != _coinFlipLastHalfTurn)
        {
            _coinFlipLastHalfTurn = halfTurn;
            bool showingHeads = (halfTurn % 2) == 0;
            CoinFlipFaceText = showingHeads ? "DIVINE" : "CHAOS";
            CoinFlipFaceColorHex = showingHeads ? "#FFD700" : "#A855F7";
            if (t < 0.96) _caseAudio.PlayReelTick();
        }

        if (t >= 1.0)
        {
            StopCoinFlipRenderLoop();
            IsCoinFlipping = false;
            CoinFlipScaleX = 1.0;
            CoinFlipOffsetY = 0;

            bool landedHeads = _coinFlipPendingLanded == "Heads";
            CoinFlipFaceText = landedHeads ? "DIVINE" : "CHAOS";
            CoinFlipFaceColorHex = landedHeads ? "#FFD700" : "#A855F7";

            bool won = _coinFlipPendingLanded.Equals(_coinFlipPendingCall, StringComparison.OrdinalIgnoreCase);
            if (won)
            {
                if (!IsDevInfiniteMoneyActive)
                    _walletBalanceUsd = Math.Round(_walletBalanceUsd + (_coinFlipPendingWager * 2.0), 2);
                _coinFlipStreak = _coinFlipStreak >= 0 ? _coinFlipStreak + 1 : 1;
                CoinFlipResultHeadline = $"WIN! Landed {_coinFlipPendingLanded} ({CoinFlipFaceText}) — Won +${_coinFlipPendingWager:N2}!";
                CoinFlipResultColorHex = "#4ADE80";
                _caseAudio.PlaySlotWin();
            }
            else
            {
                _coinFlipStreak = _coinFlipStreak <= 0 ? _coinFlipStreak - 1 : -1;
                CoinFlipResultHeadline = $"BUST! Landed {_coinFlipPendingLanded} ({CoinFlipFaceText}) — Lost -${_coinFlipPendingWager:N2}.";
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
        RefreshFriendsLeaderboard();
    }
}
