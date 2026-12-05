using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.ViewModels;

public sealed record PropertyDefinition(
    string Id,
    string Name,
    string Emoji,
    string Description,
    double BasePriceUsd,
    double AppreciationRatePercentPerMin,
    string AccentHex);

public sealed partial class RealEstateItemVm : ObservableObject
{
    public PropertyDefinition Def { get; }

    [ObservableProperty] private int _ownedCount;
    [ObservableProperty] private double _nextBuyPriceUsd;
    [ObservableProperty] private double _currentMarketValueUsd;
    [ObservableProperty] private double _totalCostBasisUsd;
    [ObservableProperty] private string _ownedText = "Owned: 0";
    [ObservableProperty] private string _buyButtonLabel = string.Empty;
    [ObservableProperty] private string _sellButtonLabel = "Sell All ($0)";
    [ObservableProperty] private string _profitText = "Appreciation: +$0.00";
    [ObservableProperty] private string _profitColorHex = "#94A3B8";
    [ObservableProperty] private bool _canSell;

    public string RateBadge => $"+{Def.AppreciationRatePercentPerMin:0.0}% / min";

    public RealEstateItemVm(PropertyDefinition def)
    {
        Def = def;
        NextBuyPriceUsd = def.BasePriceUsd;
        BuyButtonLabel = $"Buy ({ProfileTitleDefinition.FormatCompactUsd(def.BasePriceUsd)})";
    }
}

public sealed partial class MainViewModel
{
    // =========================================================================
    // 1. REAL ESTATE PORTFOLIO (Money Sink: Properties That Appreciate Over Time!)
    // =========================================================================
    private static readonly PropertyDefinition[] AllPropertyDefs =
    [
        new("condo", "Suburban Condo", "🏡", "Cozy starter estate that steadily compounds in value every minute.", 250_000, 2.5, "#38BDF8"),
        new("villa", "Beachfront Villa", "🏖", "Ocean-view luxury villa with prime coastal appreciation.", 2_500_000, 3.0, "#4ADE80"),
        new("penthouse", "Manhattan Penthouse", "🏙", "Glass-walled skyline residence above the financial district.", 25_000_000, 3.5, "#FACC15"),
        new("island", "Private Island Resort", "🏝", "Secluded tropical archipelago with private airstrip & marina.", 250_000_000, 4.0, "#2DD4BF"),
        new("castle", "Alpine Castle Estate", "🏰", "Historic mountain fortress refurbished in solid gold.", 2_500_000_000, 4.5, "#FB923C"),
        new("station", "Orbital Space Station", "🛰", "Zero-gravity luxury hotel orbiting high above Earth.", 50_000_000_000, 5.0, "#A855F7"),
        new("dyson", "Dyson Ring Citadel", "🪐", "Solar-harvesting megastructure appreciating at cosmic scale.", 1_000_000_000_000, 5.5, "#FF7AF5"),
        new("palace", "Galactic Sovereign Palace", "🌌", "An entire star system converted into your personal estate.", 50_000_000_000_000, 6.0, "#FFD700")
    ];

    [ObservableProperty] private bool _isRealEstateViewActive;
    [ObservableProperty] private string _realEstatePortfolioValueText = "$0.00";
    [ObservableProperty] private string _realEstateCountdownText = "Next appreciation in 01:00";
    [ObservableProperty] private string _realEstateStatusHeadline = "Buy luxury properties & estates — they compound in value every 60 seconds! Sell anytime to lock in appreciated profit.";
    [ObservableProperty] private string _realEstateStatusColorHex = "#4ADE80";

    public ObservableCollection<RealEstateItemVm> RealEstateItems { get; } = [];

    private readonly Dictionary<string, OwnedPropertyEntry> _ownedProperties = new(StringComparer.OrdinalIgnoreCase);
    private DispatcherTimer? _realEstateTimer;
    private int _realEstateSecondsRemaining = 60;

    public double GetTotalRealEstateValueUsd() => _ownedProperties.Values.Sum(p => p.CurrentMarketValueUsd);

    private void InitializeRealEstateAndWheel(UserProfileState prof)
    {
        _ownedProperties.Clear();
        var now = DateTimeOffset.UtcNow;
        if (prof.OwnedProperties is not null)
        {
            foreach (var entry in prof.OwnedProperties)
            {
                if (entry.Quantity <= 0) continue;
                var def = AllPropertyDefs.FirstOrDefault(d => d.Id.Equals(entry.PropertyId, StringComparison.OrdinalIgnoreCase));
                if (def is null) continue;

                // Apply offline appreciation (capped at 12 hours / 720 ticks so values stay sensible!)
                int elapsedMins = (int)Math.Clamp((now - entry.LastAppreciatedUtc).TotalMinutes, 0, 720);
                double appreciated = elapsedMins > 0
                    ? Math.Round(entry.CurrentMarketValueUsd * Math.Pow(1.0 + (def.AppreciationRatePercentPerMin / 100.0), elapsedMins), 2)
                    : entry.CurrentMarketValueUsd;

                _ownedProperties[def.Id] = entry with
                {
                    CurrentMarketValueUsd = appreciated,
                    LastAppreciatedUtc = now
                };
            }
        }

        if (RealEstateItems.Count == 0)
        {
            foreach (var def in AllPropertyDefs)
                RealEstateItems.Add(new RealEstateItemVm(def));
        }

        RefreshRealEstateUi();

        if (_realEstateTimer is null)
        {
            _realEstateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _realEstateTimer.Tick += (_, _) =>
            {
                if (_ownedProperties.Count > 0)
                {
                    _realEstateSecondsRemaining--;
                    if (_realEstateSecondsRemaining <= 0)
                    {
                        _realEstateSecondsRemaining = 60;
                        ApplyRealEstateAppreciationTick();
                    }
                    RealEstateCountdownText = $"Next appreciation in 00:{_realEstateSecondsRemaining:00}";
                }
                else
                {
                    _realEstateSecondsRemaining = 60;
                    RealEstateCountdownText = "Buy a property to start appreciation";
                }

                RefreshWheelCooldownUi();
            };
            _realEstateTimer.Start();
        }

        _lastWheelSpinUtc = prof.LastWheelSpinUtc;
        RefreshWheelCooldownUi();
    }

    private List<OwnedPropertyEntry> ExportOwnedProperties() =>
        _ownedProperties.Values.Where(p => p.Quantity > 0).ToList();

    private void ApplyRealEstateAppreciationTick()
    {
        var now = DateTimeOffset.UtcNow;
        double totalGain = 0;
        foreach (var def in AllPropertyDefs)
        {
            if (!_ownedProperties.TryGetValue(def.Id, out var cur) || cur.Quantity <= 0) continue;
            double gain = Math.Round(cur.CurrentMarketValueUsd * ((def.AppreciationRatePercentPerMin * _rpgUpgrades.EstateAppreciationMultiplier) / 100.0), 2);
            double updated = Math.Round(cur.CurrentMarketValueUsd + gain, 2);
            totalGain += gain;
            _ownedProperties[def.Id] = cur with { CurrentMarketValueUsd = updated, LastAppreciatedUtc = now };
        }
        if (totalGain > 0)
        {
            RealEstateStatusHeadline = $"📈 Market Appreciation Tick! Your estates grew by +{ProfileTitleDefinition.FormatCompactUsd(totalGain)}!";
            RealEstateStatusColorHex = "#4ADE80";
            RefreshRealEstateUi();
            SaveCaseSimState();
        }
    }

    private void RefreshRealEstateUi()
    {
        double totalPortfolio = 0;
        foreach (var vm in RealEstateItems)
        {
            _ownedProperties.TryGetValue(vm.Def.Id, out var entry);
            int qty = entry?.Quantity ?? 0;
            double mktVal = entry?.CurrentMarketValueUsd ?? 0;
            double costBasis = entry?.TotalCostBasisUsd ?? 0;
            double nextPrice = Math.Round(vm.Def.BasePriceUsd * Math.Pow(1.35, qty), 0);

            vm.OwnedCount = qty;
            vm.NextBuyPriceUsd = nextPrice;
            vm.CurrentMarketValueUsd = mktVal;
            vm.TotalCostBasisUsd = costBasis;
            vm.OwnedText = $"Owned: {qty:N0}";
            vm.BuyButtonLabel = $"Buy ({ProfileTitleDefinition.FormatCompactUsd(nextPrice)})";
            vm.SellButtonLabel = qty > 0 ? $"Sell ({ProfileTitleDefinition.FormatCompactUsd(mktVal)})" : "Sell ($0)";
            vm.CanSell = qty > 0;

            double profit = Math.Round(mktVal - costBasis, 2);
            vm.ProfitText = qty > 0
                ? $"Value: {ProfileTitleDefinition.FormatCompactUsd(mktVal)} (Gain: {(profit >= 0 ? "+" : "-")}{ProfileTitleDefinition.FormatCompactUsd(Math.Abs(profit))})"
                : "Not owned yet";
            vm.ProfitColorHex = profit > 0 ? "#4ADE80" : "#94A3B8";
            totalPortfolio += mktVal;
        }
        RealEstatePortfolioValueText = $"Portfolio Value: {ProfileTitleDefinition.FormatCompactUsd(totalPortfolio)}";
    }

    [RelayCommand]
    private void BuyRealEstate(RealEstateItemVm? vm)
    {
        if (vm is null) return;
        double price = vm.NextBuyPriceUsd;
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < price)
        {
            RealEstateStatusHeadline = $"Need {ProfileTitleDefinition.FormatCompactUsd(price)} to buy {vm.Def.Name}!";
            RealEstateStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - price), 2);

        var now = DateTimeOffset.UtcNow;
        if (_ownedProperties.TryGetValue(vm.Def.Id, out var cur) && cur.Quantity > 0)
        {
            _ownedProperties[vm.Def.Id] = cur with
            {
                Quantity = cur.Quantity + 1,
                TotalCostBasisUsd = Math.Round(cur.TotalCostBasisUsd + price, 2),
                CurrentMarketValueUsd = Math.Round(cur.CurrentMarketValueUsd + price, 2),
                LastAppreciatedUtc = now
            };
        }
        else
        {
            _ownedProperties[vm.Def.Id] = new OwnedPropertyEntry(vm.Def.Id, 1, price, price, now);
        }

        RealEstateStatusHeadline = $"🏠 Purchased {vm.Def.Emoji} {vm.Def.Name} for {ProfileTitleDefinition.FormatCompactUsd(price)}! Appreciating +{vm.Def.AppreciationRatePercentPerMin:0.0}%/min.";
        RealEstateStatusColorHex = "#4ADE80";
        _caseAudio.PlaySlotWin();
        RefreshRealEstateUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void SellRealEstate(RealEstateItemVm? vm)
    {
        if (vm is null || !_ownedProperties.TryGetValue(vm.Def.Id, out var cur) || cur.Quantity <= 0)
            return;

        double proceeds = Math.Round(cur.CurrentMarketValueUsd, 2);
        double profit = Math.Round(proceeds - cur.TotalCostBasisUsd, 2);
        _ownedProperties.Remove(vm.Def.Id);

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(_walletBalanceUsd + proceeds, 2);

        RealEstateStatusHeadline = $"💰 Sold {cur.Quantity}× {vm.Def.Name} for {ProfileTitleDefinition.FormatCompactUsd(proceeds)} (Net {(profit >= 0 ? "+" : "-")}{ProfileTitleDefinition.FormatCompactUsd(Math.Abs(profit))})!";
        RealEstateStatusColorHex = "#FACC15";
        _caseAudio.PlaySlotWin();
        RefreshRealEstateUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // =========================================================================
    // 2. SPIN THE WHEEL MINIGAME (10-Minute Cooldown · 5% Chance at 5× Wallet!)
    // =========================================================================
    private const int WheelCooldownSeconds = 600; // 10 minutes

    [ObservableProperty] private bool _isSpinWheelViewActive;
    [ObservableProperty] private bool _isWheelSpinning;
    [ObservableProperty] private bool _canSpinWheel = true;
    [ObservableProperty] private double _wheelAngle;
    [ObservableProperty] private string _wheelCooldownDisplay = "READY TO SPIN!";
    [ObservableProperty] private string _wheelSpinButtonLabel = "🎡 SPIN THE WHEEL (FREE · 10m Cooldown)";
    [ObservableProperty] private string _wheelStatusHeadline = "Spin the Fortune Wheel every 10 minutes! 5% chance to multiply your current Wallet by 5×, plus Diamonds, Cash & Luck Boosts!";
    [ObservableProperty] private string _wheelStatusColorHex = "#FACC15";
    [ObservableProperty] private bool _isWheelBoostActive;
    [ObservableProperty] private string _wheelBoostBadgeText = string.Empty;

    private DateTimeOffset _wheelBoostExpiresUtc = DateTimeOffset.MinValue;

    private DateTimeOffset? _lastWheelSpinUtc;
    private readonly DispatcherTimer _wheelAnimTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Stopwatch _wheelStopwatch = new();
    private double _wheelStartAngle;
    private double _wheelTargetAngle;
    private int _wheelOutcomeIndex;

    private void RefreshWheelCooldownUi()
    {
        if (_wheelBoostExpiresUtc > DateTimeOffset.UtcNow)
        {
            var rem = _wheelBoostExpiresUtc - DateTimeOffset.UtcNow;
            IsWheelBoostActive = true;
            WheelBoostBadgeText = $"🎡 Wheel Boost: 2.0× Luck ({(int)rem.TotalMinutes:00}:{rem.Seconds:00})";
        }
        else
        {
            IsWheelBoostActive = false;
            WheelBoostBadgeText = string.Empty;
        }

        if (IsWheelSpinning)
        {
            CanSpinWheel = false;
            WheelCooldownDisplay = "SPINNING...";
            return;
        }

        if (_lastWheelSpinUtc is null)
        {
            CanSpinWheel = true;
            WheelCooldownDisplay = "READY TO SPIN!";
            WheelSpinButtonLabel = "🎡 SPIN THE WHEEL (READY!)";
            return;
        }

        double elapsed = (DateTimeOffset.UtcNow - _lastWheelSpinUtc.Value).TotalSeconds;
        int remaining = (int)Math.Ceiling(WheelCooldownSeconds - elapsed);
        if (remaining <= 0)
        {
            CanSpinWheel = true;
            WheelCooldownDisplay = "READY TO SPIN!";
            WheelSpinButtonLabel = "🎡 SPIN THE WHEEL (READY!)";
        }
        else
        {
            CanSpinWheel = false;
            int m = remaining / 60;
            int s = remaining % 60;
            WheelCooldownDisplay = $"Cooldown: {m:00}:{s:00}";
            WheelSpinButtonLabel = $"⏱ Next Spin in {m:00}:{s:00}";
        }
    }

    [RelayCommand]
    private void SpinFortuneWheel()
    {
        if (IsWheelSpinning || !CanSpinWheel) return;

        // Exact probabilities:
        // 0: 5%  -> 5× Current Wallet!
        // 1: 10% -> +1 Ascension Diamond
        // 2: 15% -> +50% Current Wallet
        // 3: 20% -> +25% Current Wallet
        // 4: 25% -> 10-Min 2× Luck Boost
        // 5: 25% -> +10% Current Wallet
        double r = _caseRng.NextDouble();
        _wheelOutcomeIndex = r switch
        {
            < 0.05 => 0,
            < 0.15 => 1,
            < 0.30 => 2,
            < 0.50 => 3,
            < 0.75 => 4,
            _ => 5
        };

        // 6 equal 60-degree visual wedges; pointer is at top (0 deg), wedge i center = i * 60 + 30
        double targetWedgeAngle = 360.0 - (_wheelOutcomeIndex * 60.0 + 30.0);
        _wheelStartAngle = WheelAngle % 360.0;
        _wheelTargetAngle = _wheelStartAngle + (360.0 * 7.0) + ((targetWedgeAngle - _wheelStartAngle + 360.0) % 360.0);

        IsWheelSpinning = true;
        CanSpinWheel = false;
        _lastWheelSpinUtc = DateTimeOffset.UtcNow;
        WheelStatusHeadline = "🎡 Spinning the Fortune Wheel... aiming for that 5% 5× WALLET JACKPOT!";
        WheelStatusColorHex = "#38BDF8";
        _caseAudio.PlayUnlock();

        _wheelStopwatch.Restart();
        _wheelAnimTimer.Tick -= OnWheelAnimTick;
        _wheelAnimTimer.Tick += OnWheelAnimTick;
        _wheelAnimTimer.Start();
    }

    private void OnWheelAnimTick(object? sender, EventArgs e)
    {
        const double durationSec = 4.2;
        double progress = Math.Clamp(_wheelStopwatch.Elapsed.TotalSeconds / durationSec, 0.0, 1.0);
        double eased = 1.0 - Math.Pow(1.0 - progress, 4.0);
        WheelAngle = _wheelStartAngle + ((_wheelTargetAngle - _wheelStartAngle) * eased);

        if (progress >= 1.0)
        {
            _wheelAnimTimer.Stop();
            _wheelStopwatch.Stop();
            IsWheelSpinning = false;
            ApplyWheelReward(_wheelOutcomeIndex);
            RefreshWheelCooldownUi();
            RefreshCaseKpis();
            SaveCaseSimState();
        }
    }

    private void ApplyWheelReward(int outcome)
    {
        switch (outcome)
        {
            case 0: // 5% -> 5x Current Wallet!
            {
                double bonus = Math.Round(Math.Max(5_000.0, _walletBalanceUsd * 4.0), 2);
                if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + bonus, 2);
                WheelStatusHeadline = $"🔥👑 5% JACKPOT HIT — 5× CURRENT WALLET! Won +{ProfileTitleDefinition.FormatCompactUsd(bonus)} → Wallet: {ProfileTitleDefinition.FormatCompactUsd(_walletBalanceUsd)}!";
                WheelStatusColorHex = "#FFD700";
                _caseAudio.PlaySlotWin();
                TriggerBigWinCelebration("Wheel of Fortune", 5.0, bonus, "#FFD700", "5% ULTRA JACKPOT — 5× CURRENT WALLET!");
                break;
            }
            case 1: // 10% -> +1 Diamond
            {
                _diamonds++;
                WheelStatusHeadline = $"💎 DIAMOND WEDGE! Won +1 💎 Ascension Diamond (Total: 💎 {_diamonds:N0})!";
                WheelStatusColorHex = "#38E8FF";
                _caseAudio.PlaySlotWin();
                break;
            }
            case 2: // 15% -> +50% Wallet
            {
                double bonus = Math.Round(Math.Max(1_500.0, _walletBalanceUsd * 0.50), 2);
                if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + bonus, 2);
                WheelStatusHeadline = $"💰 +50% WALLET BONUS! Won +{ProfileTitleDefinition.FormatCompactUsd(bonus)}!";
                WheelStatusColorHex = "#4ADE80";
                _caseAudio.PlaySlotWin();
                break;
            }
            case 3: // 20% -> +25% Wallet
            {
                double bonus = Math.Round(Math.Max(750.0, _walletBalanceUsd * 0.25), 2);
                if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + bonus, 2);
                WheelStatusHeadline = $"💵 +25% WALLET BONUS! Won +{ProfileTitleDefinition.FormatCompactUsd(bonus)}!";
                WheelStatusColorHex = "#4ADE80";
                _caseAudio.PlaySlotWin();
                break;
            }
            case 4: // 25% -> 10-min 2x Luck Boost
            {
                _activeLuckMultiplier = Math.Max(_activeLuckMultiplier, 2.0);
                _luckBoostExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(10);
                _wheelBoostExpiresUtc = _luckBoostExpiresUtc;
                IsWheelBoostActive = true;
                WheelBoostBadgeText = "🎡 Wheel Boost: 2.0× Luck (10:00)";
                RefreshLuckBoostTicker();
                _luckBoostTimer.Start();
                WheelStatusHeadline = "🍀 LUCKY SPIN! Activated a 10-minute 2.0× Case Luck Boost!";
                WheelStatusColorHex = "#A855F7";
                _caseAudio.PlaySlotWin();
                break;
            }
            default: // 25% -> +10% Wallet
            {
                double bonus = Math.Round(Math.Max(500.0, _walletBalanceUsd * 0.10), 2);
                if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + bonus, 2);
                WheelStatusHeadline = $"💵 +10% WALLET BONUS! Won +{ProfileTitleDefinition.FormatCompactUsd(bonus)}!";
                WheelStatusColorHex = "#38BDF8";
                _caseAudio.PlayUnlock();
                break;
            }
        }
    }
}
