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

public sealed partial class MainViewModel
{
    private const double CaseCardWidth = 132.0;
    private const double CaseCardGap = 6.0;
    private const double CaseCardStride = CaseCardWidth + CaseCardGap;

    private readonly CaseSimulatorService _caseSimService = new();
    private readonly Random _caseRng = new();
    private readonly DispatcherTimer _caseSpinTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };

    private CaseSpinResult? _activeSpin;
    private DateTime _spinStartUtc;
    private double _spinDurationSeconds = 3.8;
    private double _spinStartOffsetX;
    private double _spinTargetOffsetX;

    private int _casesOpenedCount;
    private int _caseGoldsHitCount;
    private double _caseTotalSpentUsd;
    private double _caseSoldProceedsUsd;

    public double CaseReelViewportHalfWidth { get; set; } = 420.0;

    public ObservableCollection<CaseDefinition> AvailableCases { get; } = [];
    public ObservableCollection<CaseReelCard> CaseReelCards { get; } = [];
    public ObservableCollection<CaseRolledItem> CaseInventory { get; } = [];
    public ObservableCollection<CasePreviewSkinVm> SelectedCaseContents { get; } = [];

    [ObservableProperty] private CaseDefinition? _selectedCase;
    [ObservableProperty] private bool _isCaseSpinning;
    [ObservableProperty] private bool _caseQuickSpin;
    [ObservableProperty] private double _caseReelOffsetX;
    [ObservableProperty] private string _caseOpenButtonLabel = "Open Case ($3.34)";
    [ObservableProperty] private string _caseLastPullHeadline = "Pick a case and click Open Case to spin!";
    [ObservableProperty] private string _caseLastPullSubline = "Authentic CS:GO odds: 79.92% Blue · 15.98% Purple · 3.20% Pink · 0.64% Red · 0.26% Gold ★";
    [ObservableProperty] private string _caseLastPullColorHex = "#4B69FF";
    [ObservableProperty] private string? _caseLastPullImageUrl;
    [ObservableProperty] private bool _hasCaseLastPullImage;
    [ObservableProperty] private string _caseOpenedKpi = "Opened: 0";
    [ObservableProperty] private string _caseSpentKpi = "Spent: $0.00";
    [ObservableProperty] private string _caseValueKpi = "Inventory + Cash: $0.00";
    [ObservableProperty] private string _caseProfitKpi = "Net: $0.00";
    [ObservableProperty] private string _caseGoldsKpi = "★ Golds: 0";

    private void InitializeCaseSimulator()
    {
        _caseSpinTimer.Tick += OnCaseSpinTick;

        AvailableCases.Clear();
        foreach (var c in CaseSimulatorService.AllCases)
            AvailableCases.Add(c);

        SelectedCase = AvailableCases.FirstOrDefault();
    }

    partial void OnSelectedCaseChanged(CaseDefinition? value)
    {
        if (value is null) return;
        CaseOpenButtonLabel = $"Open Case (${value.OpenCostUsd:0.00})";
        RebuildSelectedCaseContents(value);

        // Populate idle preview reel so the roulette strip looks alive immediately
        if (!IsCaseSpinning)
        {
            var preview = _caseSimService.GenerateSpin(value, _caseRng);
            CaseReelCards.Clear();
            foreach (var card in preview.ReelCards)
                CaseReelCards.Add(card);
            CaseReelOffsetX = 0;
        }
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
    private void OpenCase()
    {
        if (IsCaseSpinning || SelectedCase is null)
            return;

        _activeSpin = _caseSimService.GenerateSpin(SelectedCase, _caseRng);
        CaseReelCards.Clear();
        foreach (var card in _activeSpin.ReelCards)
            CaseReelCards.Add(card);

        IsCaseSpinning = true;
        CaseLastPullHeadline = $"Opening {SelectedCase.Name}...";
        CaseLastPullSubline = "Rolling rarity, StatTrak™ & float...";
        CaseLastPullColorHex = "#8E8E96";
        CaseLastPullImageUrl = null;
        HasCaseLastPullImage = false;

        _spinStartOffsetX = 0;
        double winnerCenterX = _activeSpin.WinnerIndex * CaseCardStride + (CaseCardWidth / 2.0) + (_activeSpin.SubCardOffsetFraction * CaseCardWidth);
        _spinTargetOffsetX = CaseReelViewportHalfWidth - winnerCenterX;
        _spinDurationSeconds = CaseQuickSpin ? 0.55 : 3.85;
        _spinStartUtc = DateTime.UtcNow;

        CaseReelOffsetX = _spinStartOffsetX;
        _caseSpinTimer.Start();
    }

    private void OnCaseSpinTick(object? sender, EventArgs e)
    {
        if (_activeSpin is null)
        {
            _caseSpinTimer.Stop();
            IsCaseSpinning = false;
            return;
        }

        double elapsed = (DateTime.UtcNow - _spinStartUtc).TotalSeconds;
        double t = Math.Clamp(elapsed / _spinDurationSeconds, 0.0, 1.0);

        // Quartic ease-out for authentic CS:GO roulette deceleration
        double eased = 1.0 - Math.Pow(1.0 - t, 4.0);
        CaseReelOffsetX = _spinStartOffsetX + (_spinTargetOffsetX - _spinStartOffsetX) * eased;

        if (t >= 1.0)
        {
            _caseSpinTimer.Stop();
            IsCaseSpinning = false;
            CompleteCaseRoll(_activeSpin.Winner, SelectedCase?.OpenCostUsd ?? 0);
            _activeSpin = null;
        }
    }

    [RelayCommand]
    private void OpenFiveCasesInstant()
    {
        if (IsCaseSpinning || SelectedCase is null)
            return;

        CaseRolledItem? best = null;
        for (int i = 0; i < 5; i++)
        {
            var rolled = _caseSimService.RollSingleItem(SelectedCase, _caseRng);
            CompleteCaseRoll(rolled, SelectedCase.OpenCostUsd, updateHeadline: false);
            if (best is null || rolled.ValueUsd > best.ValueUsd)
                best = rolled;
        }

        if (best is not null)
        {
            CaseLastPullHeadline = $"5× Instant Best Pull: {best.DisplayTitle} ({best.ValueDisplay})";
            CaseLastPullSubline = $"{best.RarityLabel} · {best.WearName} ({best.FloatValue:0.0000})";
            CaseLastPullColorHex = best.RarityColorHex;
            CaseLastPullImageUrl = best.ImageUrl;
            HasCaseLastPullImage = best.HasImage;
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
}
