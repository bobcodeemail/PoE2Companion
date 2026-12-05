using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.ViewModels;

public sealed partial class KenoNumberVm : ObservableObject
{
    public int Number { get; }
    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private bool _isDrawn;
    [ObservableProperty] private string _backgroundHex = "#171C2C";
    [ObservableProperty] private string _borderHex = "#334155";
    [ObservableProperty] private string _foregroundHex = "#CBD5E1";

    public KenoNumberVm(int number) => Number = number;

    public void RefreshVisuals()
    {
        if (IsSelected && IsDrawn)
        {
            BackgroundHex = "#14532D";
            BorderHex = "#4ADE80";
            ForegroundHex = "#FFFFFF";
        }
        else if (IsDrawn)
        {
            BackgroundHex = "#3B1D0A";
            BorderHex = "#F59E0B";
            ForegroundHex = "#FEF08A";
        }
        else if (IsSelected)
        {
            BackgroundHex = "#1E3A8A";
            BorderHex = "#38BDF8";
            ForegroundHex = "#FFFFFF";
        }
        else
        {
            BackgroundHex = "#171C2C";
            BorderHex = "#334155";
            ForegroundHex = "#CBD5E1";
        }
    }
}

public sealed partial class MainViewModel
{
    // =========================================================================
    // 1. LIMBO MINIGAME (Pick Target Multiplier 1.2×–100×, Beat the Roll!)
    // =========================================================================
    [ObservableProperty] private bool _isLimboViewActive;
    [ObservableProperty] private string _limboWagerText = "25";
    [ObservableProperty] private string _limboTargetMultText = "2.0";
    [ObservableProperty] private bool _isLimboRolling;
    [ObservableProperty] private string _limboResultDisplay = "1.00×";
    [ObservableProperty] private string _limboResultColorHex = "#38BDF8";
    [ObservableProperty] private string _limboWinChanceLabel = "Win Chance: ~39.0%";
    [ObservableProperty] private string _limboStatusHeadline = "Choose your Target Multiplier (1.2× to 100×) and roll! If the Limbo surge hits or passes your target, you win Wager × Target!";
    [ObservableProperty] private string _limboStatusColorHex = "#38BDF8";

    partial void OnLimboTargetMultTextChanged(string value)
    {
        if (double.TryParse(value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double target) && target >= 1.2)
        {
            double clamped = Math.Clamp(target, 1.2, 100.0);
            double chance = Math.Clamp((0.78 / clamped) * 100.0, 0.78, 65.0);
            LimboWinChanceLabel = $"Win Chance: ~{chance:0.0}%";
        }
    }

    [RelayCommand]
    private void SetLimboWagerPreset(string? preset)
    {
        if (!string.IsNullOrWhiteSpace(preset))
            LimboWagerText = ComputePercentWager(preset);
    }

    [RelayCommand]
    private void SetLimboTargetPreset(string? preset)
    {
        if (!string.IsNullOrWhiteSpace(preset))
            LimboTargetMultText = preset;
    }

    [RelayCommand]
    private async Task RollLimboAsync()
    {
        if (IsLimboRolling) return;

        if (!double.TryParse(LimboWagerText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double wager) || wager < 1.0)
        {
            LimboStatusHeadline = "Enter a valid wager ($1.00 minimum).";
            LimboStatusColorHex = "#F87171";
            return;
        }
        if (!double.TryParse(LimboTargetMultText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double target) || target < 1.2 || target > 100.0)
        {
            LimboStatusHeadline = "Target Multiplier must be between 1.2× and 100×.";
            LimboStatusColorHex = "#F87171";
            return;
        }

        wager = Math.Round(wager, 2);
        target = Math.Round(target, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            LimboStatusHeadline = $"Insufficient Wallet Balance (Need {ProfileTitleDefinition.FormatCompactUsd(wager)}).";
            LimboStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            RefreshCaseKpis();
        }

        IsLimboRolling = true;
        LimboResultColorHex = "#FACC15";
        _caseAudio.PlayUnlock();

        // Rebalanced Limbo roll: 78% base RTP -> P(roll >= T) = 0.78 / T
        double u = Math.Max(0.0001, _caseRng.NextDouble());
        double rolled = Math.Min(500.0, Math.Round(0.78 / u, 2));
        if (rolled < 1.00) rolled = 1.00;

        // Crisp surge animation
        for (int step = 1; step <= 8; step++)
        {
            double frac = step / 8.0;
            double shown = Math.Round(1.0 + ((rolled - 1.0) * frac * frac), 2);
            LimboResultDisplay = $"{shown:0.00}×";
            _caseAudio.PlayReelTick();
            await Task.Delay(38);
        }

        LimboResultDisplay = $"{rolled:0.00}×";
        bool won = rolled >= target;
        if (won)
        {
            double cappedMult = Math.Min(1.25, GetMinigamePayoutMultiplier());
            double payout = Math.Round(wager * target * cappedMult, 2);
            if (!IsDevInfiniteMoneyActive)
                _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);
            LimboResultColorHex = "#4ADE80";
            LimboStatusHeadline = $"🎯 LIMBO HIT! Rolled {rolled:0.00}× (Target {target:0.00}×) → Won {ProfileTitleDefinition.FormatCompactUsd(payout)}!";
            LimboStatusColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
            if (target >= 5.0)
                TriggerBigWinCelebration("Limbo", target, payout, "#A855F7", $"Rolled {rolled:0.00}× (Target {target:0.00}×)!");
        }
        else
        {
            LimboResultColorHex = "#F87171";
            LimboStatusHeadline = $"💥 SHORT! Rolled {rolled:0.00}× (needed {target:0.00}×) — lost {ProfileTitleDefinition.FormatCompactUsd(wager)}.";
            LimboStatusColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        IsLimboRolling = false;
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // =========================================================================
    // 2. KENO MINIGAME (20-Number Grid — Pick 1 to 6 Lucky Numbers!)
    // =========================================================================
    [ObservableProperty] private bool _isKenoViewActive;
    [ObservableProperty] private string _kenoWagerText = "25";
    [ObservableProperty] private bool _isKenoDrawing;
    [ObservableProperty] private string _kenoPickedBadge = "Picked: 0 / 6";
    [ObservableProperty] private string _kenoStatusHeadline = "Select 1 to 6 lucky numbers (1–20), place your wager, and draw 6 winning balls! Match up to 6/6 for 50×!";
    [ObservableProperty] private string _kenoStatusColorHex = "#A855F7";

    public ObservableCollection<KenoNumberVm> KenoNumbers { get; } = [];

    private void EnsureKenoBoardInitialized()
    {
        if (KenoNumbers.Count == 20) return;
        KenoNumbers.Clear();
        for (int n = 1; n <= 20; n++)
            KenoNumbers.Add(new KenoNumberVm(n));
    }

    [RelayCommand]
    private void SetKenoWagerPreset(string? preset)
    {
        if (!string.IsNullOrWhiteSpace(preset))
            KenoWagerText = ComputePercentWager(preset);
    }

    [RelayCommand]
    private void ToggleKenoNumber(KenoNumberVm? num)
    {
        if (IsKenoDrawing || num is null) return;
        EnsureKenoBoardInitialized();

        if (num.IsSelected)
        {
            num.IsSelected = false;
        }
        else
        {
            int curCount = KenoNumbers.Count(x => x.IsSelected);
            if (curCount >= 6)
            {
                KenoStatusHeadline = "Maximum 6 numbers selected — deselect one or click Draw Keno!";
                KenoStatusColorHex = "#FACC15";
                return;
            }
            num.IsSelected = true;
        }

        foreach (var k in KenoNumbers)
        {
            k.IsDrawn = false;
            k.RefreshVisuals();
        }
        KenoPickedBadge = $"Picked: {KenoNumbers.Count(x => x.IsSelected)} / 6";
    }

    [RelayCommand]
    private void QuickPickKeno()
    {
        if (IsKenoDrawing) return;
        EnsureKenoBoardInitialized();
        var picks = Enumerable.Range(1, 20).OrderBy(_ => _caseRng.Next()).Take(6).ToHashSet();
        foreach (var k in KenoNumbers)
        {
            k.IsSelected = picks.Contains(k.Number);
            k.IsDrawn = false;
            k.RefreshVisuals();
        }
        KenoPickedBadge = "Picked: 6 / 6";
    }

    [RelayCommand]
    private async Task DrawKenoAsync()
    {
        if (IsKenoDrawing) return;
        EnsureKenoBoardInitialized();

        var selected = KenoNumbers.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0)
        {
            KenoStatusHeadline = "Pick 1 to 6 numbers (or click Quick Pick) before drawing!";
            KenoStatusColorHex = "#FACC15";
            return;
        }

        if (!double.TryParse(KenoWagerText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double wager) || wager < 1.0)
        {
            KenoStatusHeadline = "Enter a valid wager ($1.00 minimum).";
            KenoStatusColorHex = "#F87171";
            return;
        }

        wager = Math.Round(wager, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            KenoStatusHeadline = $"Insufficient Wallet Balance (Need {ProfileTitleDefinition.FormatCompactUsd(wager)}).";
            KenoStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            RefreshCaseKpis();
        }

        IsKenoDrawing = true;
        foreach (var k in KenoNumbers)
        {
            k.IsDrawn = false;
            k.RefreshVisuals();
        }

        var drawnNumbers = Enumerable.Range(1, 20).OrderBy(_ => _caseRng.Next()).Take(6).ToList();
        int hits = 0;
        foreach (int n in drawnNumbers)
        {
            await Task.Delay(160);
            var cell = KenoNumbers[n - 1];
            cell.IsDrawn = true;
            cell.RefreshVisuals();
            if (cell.IsSelected)
            {
                hits++;
                _caseAudio.PlaySlotWin();
            }
            else
            {
                _caseAudio.PlayReelTick();
            }
        }

        double mult = GetKenoMultiplier(selected.Count, hits);
        if (mult > 0)
        {
            double payout = Math.Round(wager * mult * GetMinigamePayoutMultiplier(), 2);
            if (!IsDevInfiniteMoneyActive)
                _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);
            KenoStatusHeadline = $"🔢 KENO HIT! Matched {hits}/{selected.Count} ({mult:0.##}×) → Won {ProfileTitleDefinition.FormatCompactUsd(payout)}!";
            KenoStatusColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
            if (mult >= 5.0)
                TriggerBigWinCelebration("Keno", mult, payout, "#22D3EE", $"Matched {hits}/{selected.Count} numbers!");
        }
        else
        {
            KenoStatusHeadline = $"💥 Only matched {hits}/{selected.Count} — lost {ProfileTitleDefinition.FormatCompactUsd(wager)}. Try again!";
            KenoStatusColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        IsKenoDrawing = false;
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    private static double GetKenoMultiplier(int picked, int hits) => (picked, hits) switch
    {
        (1, 1) => 3.0,
        (2, 2) => 8.5,
        (3, 2) => 2.2,
        (3, 3) => 16.0,
        (4, 2) => 1.5,
        (4, 3) => 6.0,
        (4, 4) => 28.0,
        (5, 3) => 3.5,
        (5, 4) => 14.0,
        (5, 5) => 40.0,
        (6, 3) => 2.2,
        (6, 4) => 8.0,
        (6, 5) => 22.0,
        (6, 6) => 50.0,
        _ => 0.0
    };

    // =========================================================================
    // 3. THE GOLDEN FOUNDATION — PHILANTHROPY MONEY SINK (Permanent Ranks + 💎!)
    // =========================================================================
    private static readonly (string Name, double ThresholdUsd, string ColorHex)[] PhilanthropyTiers =
    [
        ("Bronze Patron", 100_000_000, "#CD7F32"),
        ("Silver Benefactor", 1_000_000_000, "#CBD5E1"),
        ("Gold Tycoon", 10_000_000_000, "#FACC15"),
        ("Platinum Legend", 100_000_000_000, "#38BDF8"),
        ("Diamond Sovereign", 1_000_000_000_000, "#38E8FF"),
        ("Cosmic Saint", 10_000_000_000_000, "#A855F7"),
        ("Galactic Savior", 100_000_000_000_000, "#FF7AF5"),
        ("Universal Architect", 1_000_000_000_000_000, "#FB7185"),
        ("Eternal Legend", 25_000_000_000_000_000, "#F97316"),
        ("Supreme God of Generosity", 500_000_000_000_000_000, "#FFFFFF")
    ];

    [ObservableProperty] private bool _isPhilanthropyViewActive;
    [ObservableProperty] private string _philanthropyRankBadge = "Rank 0 / 10 — Unranked";
    [ObservableProperty] private string _philanthropyTotalDonatedText = "Lifetime Donated: $0.00";
    [ObservableProperty] private string _philanthropyNextRankText = "Next Rank: Bronze Patron ($100M)";
    [ObservableProperty] private string _philanthropyBonusSummary = "Current Permanent Buff: +0% Luck · +0% Variant Odds";
    [ObservableProperty] private string _philanthropyStatusHeadline = "Donate massive fortunes to The Golden Foundation! Each of the 10 Philanthropist Ranks grants +5% permanent Luck, +8% Variant Odds & +1 💎 Diamond!";
    [ObservableProperty] private string _philanthropyStatusColorHex = "#FACC15";

    private double _totalDonatedUsd;
    private int _philanthropyDiamondsAwarded;

    public int PhilanthropyRank => PhilanthropyTiers.Count(t => _totalDonatedUsd >= t.ThresholdUsd);
    public double PhilanthropyLuckBonus => PhilanthropyRank * 0.05;
    public double PhilanthropyVariantBonus => PhilanthropyRank * 0.08;

    private void InitializePhilanthropy(UserProfileState prof)
    {
        _totalDonatedUsd = Math.Max(0, prof.TotalDonatedUsd);
        _philanthropyDiamondsAwarded = Math.Max(0, prof.PhilanthropyDiamondsAwarded);
        RefreshPhilanthropyUi();
    }

    private void RefreshPhilanthropyUi()
    {
        int rank = PhilanthropyRank;
        string rankName = rank > 0 ? PhilanthropyTiers[rank - 1].Name : "Unranked";
        PhilanthropyRankBadge = $"🌟 Rank {rank} / {PhilanthropyTiers.Length} — {rankName}";
        PhilanthropyTotalDonatedText = $"Lifetime Donated: {ProfileTitleDefinition.FormatCompactUsd(_totalDonatedUsd)}";
        PhilanthropyBonusSummary = $"Permanent Buff: +{rank * 5}% Case Luck · +{rank * 8}% Variant Odds · {rank} 💎 Earned";
        PhilanthropyNextRankText = rank >= PhilanthropyTiers.Length
            ? "👑 MAX PHILANTHROPIST RANK ACHIEVED!"
            : $"Next Rank: {PhilanthropyTiers[rank].Name} ({ProfileTitleDefinition.FormatCompactUsd(PhilanthropyTiers[rank].ThresholdUsd)})";
    }

    [RelayCommand]
    private void DonateToFoundation(string? amountSpec)
    {
        if (string.IsNullOrWhiteSpace(amountSpec)) return;

        double amount = amountSpec switch
        {
            "50%" => Math.Round(Math.Max(0, _walletBalanceUsd * 0.50), 2),
            "100M" => 100_000_000,
            "10B" => 10_000_000_000,
            "1T" => 1_000_000_000_000,
            "100T" => 100_000_000_000_000,
            "10Q" => 10_000_000_000_000_000,
            _ => 0
        };

        if (amount < 1_000_000)
        {
            PhilanthropyStatusHeadline = "Minimum foundation donation is $1M!";
            PhilanthropyStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < amount)
        {
            PhilanthropyStatusHeadline = $"Need {ProfileTitleDefinition.FormatCompactUsd(amount)} in Wallet to donate!";
            PhilanthropyStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - amount), 2);

        _totalDonatedUsd = Math.Round(_totalDonatedUsd + amount, 2);
        int newRank = PhilanthropyRank;
        int diamondsEarned = 0;
        if (newRank > _philanthropyDiamondsAwarded)
        {
            diamondsEarned = newRank - _philanthropyDiamondsAwarded;
            _diamonds += diamondsEarned;
            _philanthropyDiamondsAwarded = newRank;
        }

        PhilanthropyStatusHeadline = diamondsEarned > 0
            ? $"🏆 RANK UP! Donated {ProfileTitleDefinition.FormatCompactUsd(amount)} → Reached '{PhilanthropyTiers[newRank - 1].Name}' & earned +{diamondsEarned} 💎 Diamond{(diamondsEarned == 1 ? "" : "s")}!"
            : $"🌟 Donated {ProfileTitleDefinition.FormatCompactUsd(amount)} to The Golden Foundation! Lifetime: {ProfileTitleDefinition.FormatCompactUsd(_totalDonatedUsd)}.";
        PhilanthropyStatusColorHex = diamondsEarned > 0 ? "#38E8FF" : "#4ADE80";
        _caseAudio.PlaySlotWin();
        RefreshPhilanthropyUi();
        RefreshRpgUpgradesUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }
}
