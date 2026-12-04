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

    private readonly CaseSimulatorService _caseSimService = new();
    private readonly Random _caseRng = new();
    private readonly DispatcherTimer _caseSpinTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };

    private DateTime _spinStartUtc;
    private double _activeSpinCostPerTrackUsd;
    private readonly List<CaseRolledItem> _currentSpinWinners = [];

    private int _casesOpenedCount;
    private int _caseGoldsHitCount;
    private double _caseTotalSpentUsd;
    private double _caseSoldProceedsUsd;

    public double CaseReelViewportHalfWidth { get; set; } = 420.0;

    public ObservableCollection<CaseDefinition> AvailableCases { get; } = [];
    public ObservableCollection<CaseReelTrackVm> CaseReelTracks { get; } = [];
    public ObservableCollection<CaseRolledItem> CaseInventory { get; } = [];
    public ObservableCollection<CasePreviewSkinVm> SelectedCaseContents { get; } = [];

    [ObservableProperty] private CaseDefinition? _selectedCase;
    [ObservableProperty] private bool _isCaseSpinning;
    [ObservableProperty] private bool _caseQuickSpin;
    [ObservableProperty] private string _caseOpenButtonLabel = "Open Case ($3.34)";
    [ObservableProperty] private string _caseMultiSpinButtonLabel = "Multi-Spin 5× ($16.70)";
    [ObservableProperty] private string _caseLastPullHeadline = "Pick a case and click Open Case or Multi-Spin 5×!";
    [ObservableProperty] private string _caseLastPullSubline = "Authentic CS:GO odds: 79.92% Blue · 15.98% Purple · 3.20% Pink · 0.64% Red · 0.26% Gold ★";
    [ObservableProperty] private string _caseLastPullColorHex = "#4B69FF";
    [ObservableProperty] private string? _caseLastPullImageUrl;
    [ObservableProperty] private bool _hasCaseLastPullImage;
    [ObservableProperty] private string _caseOpenedKpi = "Opened: 0";
    [ObservableProperty] private string _caseSpentKpi = "Spent: $0.00";
    [ObservableProperty] private string _caseValueKpi = "Value: $0.00";
    [ObservableProperty] private string _caseProfitKpi = "Net: $0.00";
    [ObservableProperty] private string _caseGoldsKpi = "★ Golds: 0";

    private void InitializeCaseSimulator()
    {
        _caseSpinTimer.Tick += OnCaseSpinTick;

        AvailableCases.Clear();
        foreach (var c in CaseSimulatorService.AllCases)
            AvailableCases.Add(c);

        // Restore persisted stats & inventory across restarts and auto-updates
        var saved = CaseSimulatorService.LoadPersistentState();
        _casesOpenedCount = saved.CasesOpenedCount;
        _caseGoldsHitCount = saved.GoldsHitCount;
        _caseTotalSpentUsd = saved.TotalSpentUsd;
        _caseSoldProceedsUsd = saved.SoldProceedsUsd;

        CaseInventory.Clear();
        foreach (var item in saved.Inventory.Take(150))
        {
            // Backfill image URL if saved from an older build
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

        var restoredCase = !string.IsNullOrWhiteSpace(saved.LastSelectedCaseId)
            ? AvailableCases.FirstOrDefault(c => c.Id.Equals(saved.LastSelectedCaseId, StringComparison.OrdinalIgnoreCase))
            : null;
        SelectedCase = restoredCase ?? AvailableCases.FirstOrDefault();
    }

    partial void OnSelectedCaseChanged(CaseDefinition? value)
    {
        if (value is null) return;
        CaseOpenButtonLabel = $"Open Case (${value.OpenCostUsd:0.00})";
        CaseMultiSpinButtonLabel = $"Multi-Spin 5× (${value.OpenCostUsd * 5.0:0.00})";
        RebuildSelectedCaseContents(value);

        // Populate a single idle preview track so the reel looks alive immediately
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
        }

        SaveCaseSimState();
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
    private void OpenCase() => StartMultiTrackSpin(1);

    [RelayCommand]
    private void OpenFiveCasesMultiSpin() => StartMultiTrackSpin(5);

    private void StartMultiTrackSpin(int trackCount)
    {
        if (IsCaseSpinning || SelectedCase is null)
            return;

        _currentSpinWinners.Clear();
        _activeSpinCostPerTrackUsd = SelectedCase.OpenCostUsd;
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
            // Quartic ease-out for authentic CS:GO roulette deceleration
            double eased = 1.0 - Math.Pow(1.0 - t, 4.0);
            track.OffsetX = track.StartOffsetX + (track.TargetOffsetX - track.StartOffsetX) * eased;

            if (t >= 1.0)
            {
                track.IsCompleted = true;
                var winner = track.ActiveSpin.Winner;
                track.StatusBadge = $"{winner.DisplayTitle}  ({winner.ValueDisplay})";
                track.StatusColorHex = winner.RarityColorHex;

                _currentSpinWinners.Add(winner);
                CompleteCaseRoll(winner, _activeSpinCostPerTrackUsd, updateHeadline: CaseReelTracks.Count == 1);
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
                CaseLastPullHeadline = $"{goldTag}5× Best Pull: {best.DisplayTitle} ({best.ValueDisplay})";
                CaseLastPullSubline = $"5-Case Total: ${batchTotal:N2} · Best: {best.RarityLabel} · {best.WearName} ({best.FloatValue:0.0000})";
                CaseLastPullColorHex = best.RarityColorHex;
                CaseLastPullImageUrl = best.ImageUrl;
                HasCaseLastPullImage = best.HasImage;
            }

            SaveCaseSimState();
        }
    }

    private void CompleteCaseRoll(CaseRolledItem rolled, double costUsd, bool updateHeadline = true)
    {
        _casesOpenedCount++;
        _caseTotalSpentUsd += costUsd;
        if (rolled.Item.Rarity == CaseItemRarity.ExceedinglyRare)
            _caseGoldsHitCount++;

        CaseInventory.Insert(0, rolled);
        while (CaseInventory.Count > 150)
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
    private void SellLowTierCaseItems()
    {
        if (IsCaseSpinning)
            return;

        var toSell = CaseInventory
            .Where(i => i.Item.Rarity is CaseItemRarity.MilSpec or CaseItemRarity.Restricted)
            .ToList();

        if (toSell.Count == 0)
        {
            CaseLastPullSubline = "No Mil-Spec (Blue) or Restricted (Purple) skins left to sell.";
            return;
        }

        double gained = 0;
        foreach (var item in toSell)
        {
            gained += item.ValueUsd;
            CaseInventory.Remove(item);
        }

        _caseSoldProceedsUsd += gained;
        CaseLastPullSubline = $"Sold {toSell.Count} Blue/Purple skins for +${gained:N2} cash.";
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
        CaseInventory.Clear();
        CaseLastPullHeadline = "Stats & inventory reset. Ready to spin!";
        CaseLastPullSubline = "Authentic CS:GO odds: 79.92% Blue · 15.98% Purple · 3.20% Pink · 0.64% Red · 0.26% Gold ★";
        CaseLastPullColorHex = "#4B69FF";
        CaseLastPullImageUrl = null;
        HasCaseLastPullImage = false;
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    private void RefreshCaseKpis()
    {
        double invVal = CaseInventory.Sum(i => i.ValueUsd);
        double totalAssets = invVal + _caseSoldProceedsUsd;
        double net = totalAssets - _caseTotalSpentUsd;

        CaseOpenedKpi = $"Opened: {_casesOpenedCount:N0}";
        CaseSpentKpi = $"Spent: ${_caseTotalSpentUsd:N2}";
        CaseValueKpi = $"Value: ${totalAssets:N2}";
        CaseProfitKpi = net >= 0 ? $"Net: +${net:N2}" : $"Net: -${Math.Abs(net):N2}";
        CaseGoldsKpi = $"★ Golds: {_caseGoldsHitCount}";
    }

    private void SaveCaseSimState()
    {
        var state = new CaseSimPersistentState(
            _casesOpenedCount,
            _caseGoldsHitCount,
            _caseTotalSpentUsd,
            _caseSoldProceedsUsd,
            SelectedCase?.Id,
            CaseInventory.Take(150).ToList());
        CaseSimulatorService.SavePersistentState(state);
    }
}
