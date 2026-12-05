using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;
using PoE2Companion.Core.Services;

namespace PoE2Companion.App.ViewModels;

public sealed partial class MainViewModel
{
    [ObservableProperty] private bool _isModifierCaseViewActive;
    [ObservableProperty] private bool _isModifierCaseSpinning;
    [ObservableProperty] private CaseRolledItem? _selectedModifierCaseItem;
    [ObservableProperty] private double _modifierCaseProgress;
    [ObservableProperty] private double _modifierCaseReelAngle;
    [ObservableProperty] private string _modifierCaseReelBadge = "READY";
    [ObservableProperty] private string _modifierCaseReelGlyph = "◇";
    [ObservableProperty] private string _modifierCaseReelColorHex = "#38E8FF";
    [ObservableProperty] private string _modifierCaseStatus = "Choose an item and risk it for an extra variant.";
    [ObservableProperty] private string _modifierCaseRiskSummary = "First attempt: 8% item loss · 92% success";

    public ObservableCollection<CaseRolledItem> ModifierCaseAvailableItems { get; } = [];

    private readonly DispatcherTimer _modifierCaseTimer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly Stopwatch _modifierCaseStopwatch = new();
    private CaseRolledItem? _modifierCasePendingItem;
    private CaseItemVariant _modifierCaseResultVariant;
    private bool _modifierCaseWillLoseItem;
    private CaseItemVariant[] _modifierCasePreviewVariants = [];

    partial void OnSelectedModifierCaseItemChanged(CaseRolledItem? value)
    {
        if (IsModifierCaseSpinning && _modifierCasePendingItem is not null && value != _modifierCasePendingItem)
        {
            SelectedModifierCaseItem = _modifierCasePendingItem;
            return;
        }
        UpdateModifierCaseRiskSummary();
    }

    private void RefreshModifierCaseItems()
    {
        ModifierCaseAvailableItems.Clear();
        foreach (var item in CaseInventory.OrderByDescending(i => i.ValueUsd).Take(60))
            ModifierCaseAvailableItems.Add(item);

        if (SelectedModifierCaseItem is null || !CaseInventory.Contains(SelectedModifierCaseItem))
            SelectedModifierCaseItem = ModifierCaseAvailableItems.FirstOrDefault();
        UpdateModifierCaseRiskSummary();
    }

    private void UpdateModifierCaseRiskSummary()
    {
        if (SelectedModifierCaseItem is not { } item)
        {
            ModifierCaseRiskSummary = "Choose an item to see its current risk.";
            return;
        }

        int applied = item.AllVariants.Count;
        double lossChance = GetModifierCaseLossChance(item);
        ModifierCaseRiskSummary = $"{item.ModifierForgeAttempts + 1}{GetOrdinalSuffix(item.ModifierForgeAttempts + 1)} attempt · {lossChance:P0} item loss · {1.0 - lossChance:P0} chance to add a new variant · {applied}/16 variants";
    }

    private static double GetModifierCaseLossChance(CaseRolledItem item) =>
        Math.Min(0.88, 0.08 + (item.ModifierForgeAttempts * 0.08));

    private static string GetOrdinalSuffix(int value) => value % 100 is >= 11 and <= 13
        ? "th"
        : (value % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };

    public bool IsModifierCaseItemLocked(CaseRolledItem item) =>
        IsModifierCaseSpinning && _modifierCasePendingItem == item;

    [RelayCommand]
    private void StartModifierCaseSpin()
    {
        if (IsModifierCaseSpinning || IsCaseSpinning || IsLootPoolSpinning || IsUpgraderRolling || IsJackpotEventOpen || AscensionModalFlipping)
            return;

        var item = SelectedModifierCaseItem;
        if (item is null || !CaseInventory.Contains(item))
        {
            ModifierCaseStatus = "Choose an item currently in your inventory.";
            return;
        }

        var alreadyApplied = item.AllVariants;
        var available = Enum.GetValues<CaseItemVariant>()
            .Where(v => v != CaseItemVariant.Normal && !alreadyApplied.Contains(v))
            .OrderByDescending(CaseItemVariantPresentation.Tier)
            .ToArray();
        if (available.Length == 0)
        {
            ModifierCaseStatus = "This item already has every available variant.";
            return;
        }

        _modifierCasePendingItem = item;
        _modifierCasePreviewVariants = available;
        _modifierCaseResultVariant = _caseSimService.RollModifierVariant(_caseRng, alreadyApplied);
        _modifierCaseWillLoseItem = _caseRng.NextDouble() < GetModifierCaseLossChance(item);
        _modifierCaseStopwatch.Restart();
        ModifierCaseProgress = 0;
        ModifierCaseReelBadge = "SPINNING…";
        ModifierCaseReelGlyph = "◇";
        ModifierCaseStatus = $"Risking {item.DisplayTitle} · {item.ValueDisplay}";
        IsModifierCaseSpinning = true;
        _modifierCaseTimer.Tick -= OnModifierCaseTimerTick;
        _modifierCaseTimer.Tick += OnModifierCaseTimerTick;
        _modifierCaseTimer.Start();
    }

    private void OnModifierCaseTimerTick(object? sender, EventArgs e)
    {
        const double durationSeconds = 2.4;
        double elapsed = _modifierCaseStopwatch.Elapsed.TotalSeconds;
        double progress = Math.Clamp(elapsed / durationSeconds, 0, 1);
        ModifierCaseProgress = progress * 100.0;
        ModifierCaseReelAngle = elapsed * 900.0;

        if (_modifierCasePreviewVariants.Length > 0 && progress < 1.0)
        {
            int previewIndex = (int)(elapsed * 16.0) % _modifierCasePreviewVariants.Length;
            var preview = _modifierCasePreviewVariants[previewIndex];
            ModifierCaseReelBadge = CaseItemVariantPresentation.Badge(preview);
            ModifierCaseReelGlyph = CaseItemVariantPresentation.Sigil(preview);
            ModifierCaseReelColorHex = CaseItemVariantPresentation.Accent(preview);
        }

        if (progress >= 1.0)
            FinishModifierCaseSpin();
    }

    private void FinishModifierCaseSpin()
    {
        _modifierCaseTimer.Stop();
        _modifierCaseStopwatch.Stop();

        var item = _modifierCasePendingItem;
        if (item is null)
        {
            IsModifierCaseSpinning = false;
            return;
        }

        if (_modifierCaseWillLoseItem)
        {
            CaseInventory.Remove(item);
            ModifierCaseReelBadge = "ITEM LOST";
            ModifierCaseReelGlyph = "×";
            ModifierCaseReelColorHex = "#F87171";
            ModifierCaseStatus = $"The case consumed {item.DisplayTitle}. The next attempt would have had a higher loss chance.";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }
        else
        {
            int itemIndex = CaseInventory.IndexOf(item);
            if (itemIndex >= 0)
            {
                var variants = item.AllVariants
                    .Append(_modifierCaseResultVariant)
                    .Distinct()
                    .OrderByDescending(CaseItemVariantPresentation.Tier)
                    .ToArray();
                double newValue = Math.Round(item.ValueUsd * CaseSimulatorService.GetVariantMultiplier(_modifierCaseResultVariant), 2);
                var modified = item with
                {
                    Variant = variants[0],
                    ExtraVariants = variants.Skip(1).ToArray(),
                    ValueUsd = newValue,
                    ModifierForgeAttempts = item.ModifierForgeAttempts + 1
                };
                CaseInventory[itemIndex] = modified;
                _modifierCasePendingItem = modified;
                SelectedModifierCaseItem = modified;
                ModifierCaseReelBadge = CaseItemVariantPresentation.Badge(_modifierCaseResultVariant);
                ModifierCaseReelGlyph = CaseItemVariantPresentation.Sigil(_modifierCaseResultVariant);
                ModifierCaseReelColorHex = CaseItemVariantPresentation.Accent(_modifierCaseResultVariant);
                ModifierCaseStatus = $"Success! Added {CaseItemVariantPresentation.Badge(_modifierCaseResultVariant)} · {modified.DisplayTitle} is now worth {modified.ValueDisplay}.";
                _caseAudio.PlayReveal(modified.Item.Rarity, modified.Variant);
            }
            else
            {
                ModifierCaseStatus = "The selected item is no longer in your inventory; no modifier was applied.";
            }
        }

        _modifierCasePendingItem = null;
        _modifierCasePreviewVariants = [];
        IsModifierCaseSpinning = false;
        _lastSpinItems.Remove(item);
        RefreshLastSpinSellState();
        RefreshCaseKpis();
        RebuildFilteredInventory();
        RefreshModifierCaseItems();
        SaveCaseSimState();
    }

    private void StopModifierCaseSpin()
    {
        _modifierCaseTimer.Stop();
        _modifierCaseTimer.Tick -= OnModifierCaseTimerTick;
        _modifierCaseStopwatch.Stop();
        if (IsModifierCaseSpinning)
            ModifierCaseStatus = "Spin stopped. The item remains in your inventory.";
        _modifierCasePendingItem = null;
        _modifierCasePreviewVariants = [];
        IsModifierCaseSpinning = false;
    }
}
