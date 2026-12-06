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
    [ObservableProperty] private string _modifierCaseRiskSummary = "No modifiers: 0% loss · 100% chance to add one";
    [ObservableProperty] private string _modifierCaseImpactLabel = string.Empty;
    [ObservableProperty] private double _modifierCaseImpactScale = 1.0;

    public ObservableCollection<CaseRolledItem> ModifierCaseAvailableItems { get; } = [];

    private readonly DispatcherTimer _modifierCaseTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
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
        int totalMods = Enum.GetValues<CaseItemVariant>().Length - 1;
        double lossChance = GetModifierCaseLossChance(item);
        ModifierCaseRiskSummary = $"{item.ModifierForgeAttempts + 1}{GetOrdinalSuffix(item.ModifierForgeAttempts + 1)} attempt · {1.0 - lossChance:P0} chance to add a modifier · {lossChance:P0} item-loss chance · {applied}/{totalMods} modifiers";
    }

    private double GetModifierCaseLossChance(CaseRolledItem item) =>
        Math.Max(0, Math.Min(0.88, item.AllVariants.Count * 0.08) - _rpgUpgrades.ModifierForgeProtection);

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
        ModifierCaseImpactScale = 1.0;
        ModifierCaseImpactLabel = string.Empty;
        ModifierCaseReelBadge = "SPINNING…";
        ModifierCaseReelGlyph = "◇";
        ModifierCaseStatus = $"Risking {item.DisplayTitle} · {item.ValueDisplay}";
        IsModifierCaseSpinning = true;
        _caseAudio.PlayModifierCharge();
        _modifierCaseTimer.Tick -= OnModifierCaseTimerTick;
        _modifierCaseTimer.Tick += OnModifierCaseTimerTick;
        _modifierCaseTimer.Start();
    }

    private void OnModifierCaseTimerTick(object? sender, EventArgs e)
    {
        const double durationSeconds = 3.6;
        double elapsed = _modifierCaseStopwatch.Elapsed.TotalSeconds;
        double progress = Math.Clamp(elapsed / durationSeconds, 0, 1);
        double easedSpin = 1.0 - Math.Pow(1.0 - progress, 3.0);
        ModifierCaseProgress = progress * 100.0;
        ModifierCaseReelAngle = easedSpin * 360.0 * 12.0;
        ModifierCaseImpactScale = 1.0 + (Math.Sin(elapsed * 17.0) * 0.018 * (1.0 - progress));

        if (_modifierCasePreviewVariants.Length > 0 && progress < 1.0)
        {
            int previewIndex = (int)(easedSpin * 42.0) % _modifierCasePreviewVariants.Length;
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
            ModifierCaseImpactScale = 0.84;
            ModifierCaseImpactLabel = "CONSUMED";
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
                RecordProfileCraftPull(modified);
                _modifierCasePendingItem = modified;
                SelectedModifierCaseItem = modified;
                ModifierCaseReelBadge = CaseItemVariantPresentation.Badge(_modifierCaseResultVariant);
                ModifierCaseReelGlyph = CaseItemVariantPresentation.Sigil(_modifierCaseResultVariant);
                ModifierCaseReelColorHex = CaseItemVariantPresentation.Accent(_modifierCaseResultVariant);
                var multiplier = CaseSimulatorService.GetVariantMultiplier(_modifierCaseResultVariant);
                ModifierCaseImpactScale = multiplier >= 20 ? 1.32 : multiplier >= 8 ? 1.22 : 1.08;
                ModifierCaseImpactLabel = multiplier >= 20 ? $"MYTHIC HIT · {multiplier:0.#}×" : multiplier >= 8 ? $"HUGE HIT · {multiplier:0.#}×" : $"MODIFIER ADDED · {multiplier:0.#}×";
                ModifierCaseReelBadge = $"{CaseItemVariantPresentation.Badge(_modifierCaseResultVariant)} · {multiplier:0.#}×";
                ModifierCaseStatus = $"Success! Added {CaseItemVariantPresentation.Badge(_modifierCaseResultVariant)} ({multiplier:0.#}×) · {modified.DisplayTitle} is now worth {modified.ValueDisplay}.";
                _caseAudio.PlayReveal(modified.Item.Rarity, _modifierCaseResultVariant);
                if (EnableCelebrationAnimations && CaseShowPopups && MeetsPopupThreshold(modified) && (multiplier >= 4.0 || CaseItemVariantPresentation.Tier(_modifierCaseResultVariant) >= CaseItemVariantPresentation.Tier(CaseItemVariant.Pearlescent)))
                    GoldItemUnboxedRequested?.Invoke(this, new CaseRevealEventArgs(modified, 1, modified.ValueUsd));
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
