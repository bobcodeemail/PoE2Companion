using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.ViewModels;

public sealed partial class MainViewModel
{
    // =========================================================================
    // 1. OVER / UNDER 100 PERCENTAGE DIE MINIGAME
    // =========================================================================
    [ObservableProperty] private bool _isOverUnderViewActive;
    [ObservableProperty] private string _overUnderWagerText = "25";
    [ObservableProperty] private string _overUnderThresholdText = "50";
    [ObservableProperty] private bool _isOverUnderRolling;
    [ObservableProperty] private string _overUnderRollDisplay = "50.00";
    [ObservableProperty] private string _overUnderRollColorHex = "#38BDF8";
    [ObservableProperty] private string _overUnderPayoutPreview = "Roll Over 50 → 1.88× (50% win chance)";
    [ObservableProperty] private string _overUnderStatusHeadline = "Set any Roll-Over threshold (5–95) and roll the 0–100 die! Higher threshold = bigger multiplier (up to 18.8×)!";
    [ObservableProperty] private string _overUnderStatusColorHex = "#38BDF8";

    partial void OnOverUnderThresholdTextChanged(string value)
    {
        if (double.TryParse(value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double th))
        {
            double clamped = Math.Clamp(th, 5.0, 95.0);
            double chance = 100.0 - clamped;
            double mult = Math.Round(94.0 / chance, 2);
            OverUnderPayoutPreview = $"Roll Over {clamped:0} → {mult:0.00}× ({chance:0}% win chance)";
        }
    }

    [RelayCommand]
    private void SetOverUnderWagerPreset(string? preset)
    {
        if (!string.IsNullOrWhiteSpace(preset))
            OverUnderWagerText = ComputePercentWager(preset);
    }

    [RelayCommand]
    private void SetOverUnderThresholdPreset(string? preset)
    {
        if (!string.IsNullOrWhiteSpace(preset))
            OverUnderThresholdText = preset;
    }

    [RelayCommand]
    private async Task RollOverUnderAsync()
    {
        if (IsOverUnderRolling) return;

        if (!double.TryParse(OverUnderWagerText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double wager) || wager < 1.0)
        {
            OverUnderStatusHeadline = "Enter a valid wager ($1.00 minimum).";
            OverUnderStatusColorHex = "#F87171";
            return;
        }
        if (!double.TryParse(OverUnderThresholdText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double threshold) || threshold < 5.0 || threshold > 95.0)
        {
            OverUnderStatusHeadline = "Threshold must be between 5 and 95.";
            OverUnderStatusColorHex = "#F87171";
            return;
        }

        wager = Math.Round(wager, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            OverUnderStatusHeadline = $"Insufficient Wallet Balance (Need {ProfileTitleDefinition.FormatCompactUsd(wager)}).";
            OverUnderStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            RefreshCaseKpis();
        }

        IsOverUnderRolling = true;
        OverUnderRollColorHex = "#FACC15";
        _caseAudio.PlayUnlock();

        for (int i = 0; i < 6; i++)
        {
            OverUnderRollDisplay = $"{_caseRng.NextDouble() * 100.0:0.00}";
            _caseAudio.PlayReelTick();
            await Task.Delay(45);
        }

        double roll = Math.Round(_caseRng.NextDouble() * 100.0, 2);
        OverUnderRollDisplay = $"{roll:0.00}";
        double mult = Math.Round(94.0 / (100.0 - threshold), 2);

        if (roll > threshold)
        {
            double payout = Math.Round(wager * mult * Math.Min(1.30, GetMinigamePayoutMultiplier()), 2);
            if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);
            OverUnderRollColorHex = "#4ADE80";
            OverUnderStatusHeadline = $"🎲 OVER! Rolled {roll:0.00} (> {threshold:0}) at {mult:0.00}× → Won {ProfileTitleDefinition.FormatCompactUsd(payout)}!";
            OverUnderStatusColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else
        {
            OverUnderRollColorHex = "#F87171";
            OverUnderStatusHeadline = $"💥 UNDER! Rolled {roll:0.00} (needed > {threshold:0}) — lost {ProfileTitleDefinition.FormatCompactUsd(wager)}.";
            OverUnderStatusColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        IsOverUnderRolling = false;
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // =========================================================================
    // 2. MYSTERY BOX 3-CHEST SHELL GAME (2.6× Jackpot · 0.5× Half · 0× Trap!)
    // =========================================================================
    [ObservableProperty] private bool _isMysteryBoxViewActive;
    [ObservableProperty] private string _mysteryBoxWagerText = "25";
    [ObservableProperty] private bool _isMysteryBoxRevealing;
    [ObservableProperty] private string _mysteryBox1Glyph = "📦";
    [ObservableProperty] private string _mysteryBox2Glyph = "📦";
    [ObservableProperty] private string _mysteryBox3Glyph = "📦";
    [ObservableProperty] private string _mysteryBox1Label = "Chest #1";
    [ObservableProperty] private string _mysteryBox2Label = "Chest #2";
    [ObservableProperty] private string _mysteryBox3Label = "Chest #3";
    [ObservableProperty] private string _mysteryBoxStatusHeadline = "Pick 1 of the 3 Mystery Chests! One hides 2.6× your wager, one hides 0.5× consolation, and one is a 💀 Trap (0×)!";
    [ObservableProperty] private string _mysteryBoxStatusColorHex = "#FACC15";

    [RelayCommand]
    private void SetMysteryBoxWagerPreset(string? preset)
    {
        if (!string.IsNullOrWhiteSpace(preset))
            MysteryBoxWagerText = ComputePercentWager(preset);
    }

    [RelayCommand]
    private async Task PickMysteryBoxAsync(string? boxIndexStr)
    {
        if (IsMysteryBoxRevealing || !int.TryParse(boxIndexStr, out int picked) || picked < 0 || picked > 2) return;

        if (!double.TryParse(MysteryBoxWagerText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double wager) || wager < 1.0)
        {
            MysteryBoxStatusHeadline = "Enter a valid wager ($1.00 minimum).";
            MysteryBoxStatusColorHex = "#F87171";
            return;
        }

        wager = Math.Round(wager, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            MysteryBoxStatusHeadline = $"Insufficient Wallet Balance (Need {ProfileTitleDefinition.FormatCompactUsd(wager)}).";
            MysteryBoxStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            RefreshCaseKpis();
        }

        IsMysteryBoxRevealing = true;
        MysteryBox1Glyph = "✨"; MysteryBox2Glyph = "✨"; MysteryBox3Glyph = "✨";
        _caseAudio.PlayUnlock();
        await Task.Delay(240);

        // Randomly shuffle the 3 chest outcomes: [2.6x, 0.5x, 0.0x]
        var outcomes = new[] { (Mult: 2.6, Glyph: "👑", Label: "2.6× JACKPOT"), (Mult: 0.5, Glyph: "🪙", Label: "0.5× HALF"), (Mult: 0.0, Glyph: "💀", Label: "EMPTY TRAP") }
            .OrderBy(_ => _caseRng.Next())
            .ToArray();

        MysteryBox1Glyph = outcomes[0].Glyph; MysteryBox1Label = outcomes[0].Label;
        MysteryBox2Glyph = outcomes[1].Glyph; MysteryBox2Label = outcomes[1].Label;
        MysteryBox3Glyph = outcomes[2].Glyph; MysteryBox3Label = outcomes[2].Label;

        var chosen = outcomes[picked];
        if (chosen.Mult >= 2.0)
        {
            double payout = Math.Round(wager * chosen.Mult * Math.Min(1.25, GetMinigamePayoutMultiplier()), 2);
            if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);
            MysteryBoxStatusHeadline = $"👑 JACKPOT CHEST #{picked + 1}! Won {ProfileTitleDefinition.FormatCompactUsd(payout)}!";
            MysteryBoxStatusColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else if (chosen.Mult > 0)
        {
            double payout = Math.Round(wager * chosen.Mult, 2);
            if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);
            MysteryBoxStatusHeadline = $"🪙 Chest #{picked + 1} held 0.5× Consolation ({ProfileTitleDefinition.FormatCompactUsd(payout)} returned).";
            MysteryBoxStatusColorHex = "#FACC15";
            _caseAudio.PlayReelTick();
        }
        else
        {
            MysteryBoxStatusHeadline = $"💀 TRAP! Chest #{picked + 1} was empty — lost {ProfileTitleDefinition.FormatCompactUsd(wager)}.";
            MysteryBoxStatusColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        IsMysteryBoxRevealing = false;
        RefreshCaseKpis();
        SaveCaseSimState();
    }
}
