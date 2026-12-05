using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;
using PoE2Companion.Core.Services;

namespace PoE2Companion.App.ViewModels;

public sealed partial class MarketListingVm : ObservableObject
{
    public CaseRolledItem Item { get; }
    public double PriceUsd { get; }
    public string PriceDisplay => ProfileTitleDefinition.FormatCompactUsd(PriceUsd);
    public string ModCountBadge => Item.AllVariants.Count switch
    {
        0 => "CLEAN",
        1 => "1 MOD",
        >= 5 => $"🔥 {Item.AllVariants.Count} MODS",
        _ => $"{Item.AllVariants.Count} MODS"
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBuy))]
    private bool _isSold;
    public bool CanBuy => !IsSold;
    [ObservableProperty] private string _buyButtonLabel;

    public MarketListingVm(CaseRolledItem item, double priceUsd)
    {
        Item = item;
        PriceUsd = priceUsd;
        _buyButtonLabel = $"Buy ({ProfileTitleDefinition.FormatCompactUsd(priceUsd)})";
    }
}

public sealed partial class DiamondMarketListingVm : ObservableObject
{
    public CaseRolledItem Item { get; }
    public int PriceDiamonds { get; }
    public string PriceDisplay => $"💎 {PriceDiamonds}";
    public string ModCountBadge => Item.AllVariants.Count switch
    {
        1 => "1 MOD",
        >= 5 => $"🔥 {Item.AllVariants.Count} MODS",
        _ => $"{Item.AllVariants.Count} MODS"
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBuy))]
    private bool _isSold;
    public bool CanBuy => !IsSold;
    [ObservableProperty] private string _buyButtonLabel;

    public DiamondMarketListingVm(CaseRolledItem item, int priceDiamonds)
    {
        Item = item;
        PriceDiamonds = priceDiamonds;
        _buyButtonLabel = $"Buy (💎 {priceDiamonds})";
    }
}

public sealed partial class MainViewModel
{
    // =========================================================================
    // 1. RANDOM WEAPON MARKETPLACE (5-min refresh + 20% Wallet Reroll)
    // =========================================================================
    [ObservableProperty] private bool _isMarketViewActive;
    [ObservableProperty] private string _marketCountdownDisplay = "05:00";
    [ObservableProperty] private string _marketRerollCostLabel = "🎲 Reroll Market (20% Wallet: $0.00)";
    [ObservableProperty] private string _marketStatusHeadline = "Fresh black-market weapons arrive every 5 minutes with random rarities & 0–7 stacked modifiers!";
    [ObservableProperty] private string _marketStatusColorHex = "#38BDF8";

    public ObservableCollection<MarketListingVm> MarketListings { get; } = [];

    private DispatcherTimer? _marketTimer;
    private int _marketSecondsRemaining = 300;
    private bool _marketInitialized;

    private void EnsureMarketInitialized()
    {
        if (!_marketInitialized)
        {
            _marketInitialized = true;
            GenerateMarketStock();
        }

        if (_marketTimer is null)
        {
            _marketTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _marketTimer.Tick += (_, _) =>
            {
                _marketSecondsRemaining--;
                if (_marketSecondsRemaining <= 0)
                {
                    _marketSecondsRemaining = 300;
                    GenerateMarketStock();
                    MarketStatusHeadline = "🔔 Market stock refreshed! 8 new random weapons are now available.";
                    MarketStatusColorHex = "#4ADE80";
                }
                int m = _marketSecondsRemaining / 60;
                int s = _marketSecondsRemaining % 60;
                MarketCountdownDisplay = $"{m:00}:{s:00}";
            };
            _marketTimer.Start();
        }

        RefreshMarketRerollLabel();
    }

    private void RefreshMarketRerollLabel()
    {
        double cost = Math.Round(Math.Max(0, _walletBalanceUsd * 0.20), 2);
        string costStr = ProfileTitleDefinition.FormatCompactUsd(cost);
        MarketRerollCostLabel = $"🎲 Reroll Market (20% Wallet: {costStr})";
    }

    private void GenerateMarketStock()
    {
        MarketListings.Clear();
        var allCases = CaseSimulatorService.AllCases;
        if (allCases.Count == 0) return;

        var allVariantPool = Enum.GetValues<CaseItemVariant>()
            .Where(v => v != CaseItemVariant.Normal)
            .ToArray();

        for (int i = 0; i < 8; i++)
        {
            var srcCase = allCases[_caseRng.Next(allCases.Count)];
            if (srcCase.Items.Count == 0) continue;

            double r = _caseRng.NextDouble();
            CaseItemRarity targetRarity = r switch
            {
                < 0.08 => CaseItemRarity.ExceedinglyRare,
                < 0.22 => CaseItemRarity.Covert,
                < 0.46 => CaseItemRarity.Classified,
                < 0.75 => CaseItemRarity.Restricted,
                _ => CaseItemRarity.MilSpec
            };

            var pool = srcCase.Items.Where(x => x.Rarity == targetRarity).ToList();
            if (pool.Count == 0) pool = srcCase.Items.ToList();
            var def = pool[_caseRng.Next(pool.Count)];

            double mv = _caseRng.NextDouble();
            int modCount = mv switch
            {
                < 0.22 => 0,
                < 0.48 => 1,
                < 0.68 => 2,
                < 0.82 => 3,
                < 0.91 => 4,
                < 0.96 => 5,
                < 0.99 => 6,
                _ => 7
            };

            var pickedVariants = new List<CaseItemVariant>();
            for (int m = 0; m < modCount; m++)
            {
                var candidate = PickMarketVariant(pickedVariants, allVariantPool);
                if (candidate != CaseItemVariant.Normal)
                    pickedVariants.Add(candidate);
            }

            pickedVariants.Sort((a, b) => CaseItemVariantPresentation.Tier(b).CompareTo(CaseItemVariantPresentation.Tier(a)));
            var primary = pickedVariants.Count > 0 ? pickedVariants[0] : CaseItemVariant.Normal;
            var extras = pickedVariants.Count > 1 ? pickedVariants.Skip(1).ToList() : null;

            double floatVal = Math.Round(def.MinFloat + _caseRng.NextDouble() * Math.Max(0.01, def.MaxFloat - def.MinFloat), 4);
            var (wearName, wearShort, wearMult) = floatVal switch
            {
                < 0.07 => ("Factory New", "FN", 1.75),
                < 0.15 => ("Minimal Wear", "MW", 1.30),
                < 0.38 => ("Field-Tested", "FT", 1.00),
                < 0.45 => ("Well-Worn", "WW", 0.85),
                _ => ("Battle-Scarred", "BS", 0.72)
            };

            bool isStatTrak = srcCase.HasStatTrak && def.CanBeStatTrak && _caseRng.NextDouble() < 0.14;
            double varMult = 1.0;
            foreach (var v in pickedVariants)
                varMult *= CaseSimulatorService.GetVariantMultiplier(v);

            double itemValue = Math.Round(def.BaseFieldTestedValueUsd * wearMult * (isStatTrak ? 1.45 : 1.0) * varMult, 2);
            double priceFactor = 0.85 + (_caseRng.NextDouble() * 0.50);
            double askPrice = Math.Round(Math.Max(10.0, itemValue * priceFactor), 2);

            string? img = CaseSkinImageCatalog.ResolveImageUrl(def.Weapon, def.SkinName);
            var rolled = new CaseRolledItem(
                def,
                $"Market · {srcCase.Name}",
                isStatTrak,
                floatVal,
                wearName,
                wearShort,
                itemValue,
                DateTimeOffset.UtcNow,
                img,
                primary,
                extras);

            MarketListings.Add(new MarketListingVm(rolled, askPrice));
        }

        _marketSecondsRemaining = 300;
        MarketCountdownDisplay = "05:00";
        RefreshMarketRerollLabel();
    }

    private CaseItemVariant PickMarketVariant(List<CaseItemVariant> exclude, CaseItemVariant[] allPool)
    {
        var weighted = new List<(CaseItemVariant V, double W)>();
        foreach (var v in allPool)
        {
            if (exclude.Contains(v)) continue;
            int tier = CaseItemVariantPresentation.Tier(v);
            double w = tier switch
            {
                21 => 0.04,
                20 => 0.08,
                19 => 0.16,
                18 => 0.30,
                17 => 0.55,
                16 => 0.90,
                15 => 1.8,
                14 => 3.0,
                13 => 4.5,
                >= 10 => 7.5,
                >= 6 => 13.0,
                _ => 22.0
            };
            weighted.Add((v, w));
        }

        if (weighted.Count == 0) return CaseItemVariant.Normal;
        double total = weighted.Sum(x => x.W);
        double pick = _caseRng.NextDouble() * total;
        double acc = 0;
        foreach (var (v, w) in weighted)
        {
            acc += w;
            if (pick <= acc) return v;
        }
        return weighted[^1].V;
    }

    [RelayCommand]
    private void RerollMarket()
    {
        double cost = Math.Round(Math.Max(0, _walletBalanceUsd * 0.20), 2);
        if (!IsDevInfiniteMoneyActive)
        {
            if (cost < 1.00 || _walletBalanceUsd + 0.001 < cost)
            {
                MarketStatusHeadline = "Need at least $5.00 in Wallet to reroll the Market (minimum $1.00 reroll cost).";
                MarketStatusColorHex = "#F87171";
                return;
            }
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - cost), 2);
        }

        GenerateMarketStock();
        string costStr = cost >= 1e15 ? ProfileTitleDefinition.FormatCompactUsd(cost) : $"${cost:N2}";
        MarketStatusHeadline = $"🎲 Rerolled Black Market for {costStr} (20% of Wallet)! 8 fresh weapons stocked.";
        MarketStatusColorHex = "#FACC15";
        _caseAudio.PlayUnlock();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void BuyMarketItem(MarketListingVm? listing)
    {
        if (listing is null || listing.IsSold)
            return;

        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < listing.PriceUsd)
        {
            MarketStatusHeadline = $"Insufficient Wallet Balance (Need {listing.PriceDisplay}, Have ${(_walletBalanceUsd >= 1e15 ? ProfileTitleDefinition.FormatCompactUsd(_walletBalanceUsd).TrimStart('$') : $"{_walletBalanceUsd:N2}")}).";
            MarketStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - listing.PriceUsd), 2);

        listing.IsSold = true;
        listing.BuyButtonLabel = "SOLD ✓";

        CaseInventory.Insert(0, listing.Item);
        while (CaseInventory.Count > MaxStoredInventoryItems)
            CaseInventory.RemoveAt(CaseInventory.Count - 1);

        RecordProfileLifetimePull(listing.Item);
        RecordCollectionBookPull(listing.Item);

        MarketStatusHeadline = $"🛒 Purchased {listing.Item.DisplayTitle} ({listing.ModCountBadge}) for {listing.PriceDisplay}! Added to Inventory.";
        MarketStatusColorHex = "#4ADE80";
        _caseAudio.PlaySlotWin();
        RefreshCaseKpis();
        RefreshMarketRerollLabel();
        SaveCaseSimState();
    }

    // =========================================================================
    // 2. DIAMOND MYTHIC+ MARKET (ONLY Mythic, Primordial, OneAboveAll, ImagineDying!)
    // =========================================================================
    [ObservableProperty] private bool _isDiamondMarketViewActive;
    [ObservableProperty] private string _diamondMarketCountdownDisplay = "05:00";
    [ObservableProperty] private string _diamondMarketStatusHeadline = "Exclusive Ascension Vault — ONLY Mythic, Primordial, OneAboveAll & ImagineDying weapons! Earn 💎 Diamonds by Ascending.";
    [ObservableProperty] private string _diamondMarketStatusColorHex = "#38E8FF";

    public ObservableCollection<DiamondMarketListingVm> DiamondMarketListings { get; } = [];

    private DispatcherTimer? _diamondMarketTimer;
    private int _diamondMarketSecondsRemaining = 300;
    private bool _diamondMarketInitialized;

    private void EnsureDiamondMarketInitialized()
    {
        if (!_diamondMarketInitialized)
        {
            _diamondMarketInitialized = true;
            GenerateDiamondMarketStock();
        }

        if (_diamondMarketTimer is null)
        {
            _diamondMarketTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _diamondMarketTimer.Tick += (_, _) =>
            {
                _diamondMarketSecondsRemaining--;
                if (_diamondMarketSecondsRemaining <= 0)
                {
                    _diamondMarketSecondsRemaining = 300;
                    GenerateDiamondMarketStock();
                    DiamondMarketStatusHeadline = "💎 Mythic Diamond Market refreshed! 8 new Mythic+ weapons stocked.";
                    DiamondMarketStatusColorHex = "#38E8FF";
                }
                int m = _diamondMarketSecondsRemaining / 60;
                int s = _diamondMarketSecondsRemaining % 60;
                DiamondMarketCountdownDisplay = $"{m:00}:{s:00}";
            };
            _diamondMarketTimer.Start();
        }
    }

    private void GenerateDiamondMarketStock()
    {
        DiamondMarketListings.Clear();
        var allCases = CaseSimulatorService.AllCases;
        if (allCases.Count == 0) return;

        var bonusVariantPool = Enum.GetValues<CaseItemVariant>()
            .Where(v => v != CaseItemVariant.Normal)
            .ToArray();

        for (int i = 0; i < 8; i++)
        {
            var srcCase = allCases[_caseRng.Next(allCases.Count)];
            var highItems = srcCase.Items
                .Where(x => x.Rarity is CaseItemRarity.ExceedinglyRare or CaseItemRarity.Covert or CaseItemRarity.Classified)
                .ToList();
            if (highItems.Count == 0) highItems = srcCase.Items.ToList();
            var def = highItems[_caseRng.Next(highItems.Count)];

            // Strictly Mythic (17), Primordial (18), OneAboveAll (19), ImagineDying (20), or Galaxy (21)!
            double tierRoll = _caseRng.NextDouble();
            CaseItemVariant primary = tierRoll switch
            {
                < 0.05 => CaseItemVariant.Galaxy,
                < 0.14 => CaseItemVariant.ImagineDying,
                < 0.30 => CaseItemVariant.OneAboveAll,
                < 0.60 => CaseItemVariant.Primordial,
                _ => CaseItemVariant.Mythic
            };

            // 1 to 7 total stacked variants
            int totalMods = _caseRng.Next(1, 8);
            var picked = new List<CaseItemVariant> { primary };
            for (int m = 1; m < totalMods; m++)
            {
                var cand = PickMarketVariant(picked, bonusVariantPool);
                if (cand != CaseItemVariant.Normal && !picked.Contains(cand))
                    picked.Add(cand);
            }
            picked.Sort((a, b) => CaseItemVariantPresentation.Tier(b).CompareTo(CaseItemVariantPresentation.Tier(a)));
            primary = picked[0];
            var extras = picked.Count > 1 ? picked.Skip(1).ToList() : null;

            double floatVal = Math.Round(_caseRng.NextDouble() * 0.14, 4);
            var (wearName, wearShort, wearMult) = floatVal < 0.07
                ? ("Factory New", "FN", 1.75)
                : ("Minimal Wear", "MW", 1.30);

            bool isStatTrak = srcCase.HasStatTrak && def.CanBeStatTrak && _caseRng.NextDouble() < 0.55;
            double varMult = 1.0;
            foreach (var v in picked)
                varMult *= CaseSimulatorService.GetVariantMultiplier(v);

            double itemValue = Math.Round(def.BaseFieldTestedValueUsd * wearMult * (isStatTrak ? 1.45 : 1.0) * varMult, 2);

            int baseDiamondCost = primary switch
            {
                CaseItemVariant.Galaxy => 26 + _caseRng.Next(0, 9),
                CaseItemVariant.ImagineDying => 18 + _caseRng.Next(0, 7),
                CaseItemVariant.OneAboveAll => 11 + _caseRng.Next(0, 5),
                CaseItemVariant.Primordial => 6 + _caseRng.Next(0, 4),
                _ => 3 + _caseRng.Next(0, 3)
            };
            int modSurcharge = Math.Max(0, picked.Count - 2);
            int totalDiamonds = baseDiamondCost + modSurcharge;

            string? img = CaseSkinImageCatalog.ResolveImageUrl(def.Weapon, def.SkinName);
            var rolled = new CaseRolledItem(
                def,
                $"💎 Mythic Market · {srcCase.Name}",
                isStatTrak,
                floatVal,
                wearName,
                wearShort,
                itemValue,
                DateTimeOffset.UtcNow,
                img,
                primary,
                extras);

            DiamondMarketListings.Add(new DiamondMarketListingVm(rolled, totalDiamonds));
        }

        _diamondMarketSecondsRemaining = 300;
        DiamondMarketCountdownDisplay = "05:00";
    }

    [RelayCommand]
    private void RerollDiamondMarket()
    {
        const int rerollCost = 1;
        if (!IsDevInfiniteMoneyActive && _diamonds < rerollCost)
        {
            DiamondMarketStatusHeadline = "Need 💎 1 Diamond to reroll the Mythic Market! Ascend to earn more Diamonds.";
            DiamondMarketStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _diamonds -= rerollCost;

        GenerateDiamondMarketStock();
        DiamondMarketStatusHeadline = "🎲 Rerolled Mythic Diamond Market for 💎 1! 8 fresh Mythic+ weapons stocked.";
        DiamondMarketStatusColorHex = "#38E8FF";
        _caseAudio.PlayUnlock();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void BuyDiamondMarketItem(DiamondMarketListingVm? listing)
    {
        if (listing is null || listing.IsSold)
            return;

        if (!IsDevInfiniteMoneyActive && _diamonds < listing.PriceDiamonds)
        {
            DiamondMarketStatusHeadline = $"Need 💎 {listing.PriceDiamonds} Diamonds (Have 💎 {_diamonds}). Ascend to earn more!";
            DiamondMarketStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _diamonds -= listing.PriceDiamonds;

        listing.IsSold = true;
        listing.BuyButtonLabel = "OWNED ✓";

        CaseInventory.Insert(0, listing.Item);
        while (CaseInventory.Count > MaxStoredInventoryItems)
            CaseInventory.RemoveAt(CaseInventory.Count - 1);

        RecordProfileLifetimePull(listing.Item);
        RecordCollectionBookPull(listing.Item);

        DiamondMarketStatusHeadline = $"💎 Acquired {listing.Item.DisplayTitle} ({listing.Item.VariantBadge}) for 💎 {listing.PriceDiamonds}!";
        DiamondMarketStatusColorHex = "#4ADE80";
        GoldItemUnboxedRequested?.Invoke(this, new CaseRevealEventArgs(listing.Item, 1, listing.Item.ValueUsd));
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // =========================================================================
    // 3. THE ETERNAL MONUMENT (Max 10 per pillar + Reset for 2 💎 Diamonds)
    // =========================================================================
    public const int MaxMonumentPillarLevel = 10;
    public const int MonumentResetDiamondReward = 2;

    [ObservableProperty] private bool _isMonumentViewActive;
    [ObservableProperty] private string _monumentHeadline = "Fund all 4 Eternal Pillars to Lv. 10/10! Every 5 combined levels forges a FREE Mythic+ Relic — max all 40 levels to reset & EARN +2 💎 Diamonds + 15% Rebirth Power!";
    [ObservableProperty] private string _monumentStatusColorHex = "#FACC15";
    [ObservableProperty] private string _monumentTotalLevelBadge = "Monument Tier 0 / 40 · Rebirth #0 (+0%)";

    [ObservableProperty] private string _monumentFortuneLevelText = "Lv. 0 / 10";
    [ObservableProperty] private string _monumentFortuneBonusText = "+0.00× Permanent Luck";
    [ObservableProperty] private string _monumentFortuneCostText = "Fund ($10,000,000)";

    [ObservableProperty] private string _monumentAnomalyLevelText = "Lv. 0 / 10";
    [ObservableProperty] private string _monumentAnomalyBonusText = "+0% Variant Odds";
    [ObservableProperty] private string _monumentAnomalyCostText = "Fund ($10,000,000)";

    [ObservableProperty] private string _monumentMidasLevelText = "Lv. 0 / 10";
    [ObservableProperty] private string _monumentMidasBonusText = "+0% Sell · +0% Minigame Payouts";
    [ObservableProperty] private string _monumentMidasCostText = "Fund ($10,000,000)";

    [ObservableProperty] private string _monumentEternityLevelText = "Lv. 0 / 10";
    [ObservableProperty] private string _monumentEternityBonusText = "+0% Bank Cap · +0.0% Bank Rate";
    [ObservableProperty] private string _monumentEternityCostText = "Fund ($10,000,000)";

    private int _monumentFortuneLevel;
    private int _monumentAnomalyLevel;
    private int _monumentMidasLevel;
    private int _monumentEternityLevel;
    private int _monumentRebirthCount;

    public double MonumentRebirthMultiplier => 1.0 + (_monumentRebirthCount * 0.15);
    public double MonumentLuckBonus => Math.Round(_monumentFortuneLevel * 0.35 * MonumentRebirthMultiplier, 2);
    public double MonumentVariantOddsBonus => Math.Round(_monumentAnomalyLevel * 0.35 * MonumentRebirthMultiplier, 2);
    public double MonumentSellMultiplier => 1.0 + (_monumentMidasLevel * 0.20 * MonumentRebirthMultiplier);
    public double MonumentMinigameMultiplier => 1.0 + (_monumentMidasLevel * 0.12 * MonumentRebirthMultiplier);
    public double MonumentBankCapMultiplier => 1.0 + (_monumentEternityLevel * 0.50 * MonumentRebirthMultiplier);
    public double MonumentBankRateBonus => Math.Round(_monumentEternityLevel * 1.5 * MonumentRebirthMultiplier, 1);

    private static double GetMonumentPillarCost(int level) =>
        Math.Round(10_000_000.0 * Math.Pow(3.2, level), 0);

    private void RefreshMonumentUi()
    {
        int total = _monumentFortuneLevel + _monumentAnomalyLevel + _monumentMidasLevel + _monumentEternityLevel;
        int toNext = total >= 40 ? 0 : (5 - (total % 5));
        string nextRelic = total >= 40
            ? "MAXED — Reset for +2 💎!"
            : $"Next Relic in {toNext} lv";
        MonumentTotalLevelBadge = $"🏛 Tier {total}/40 · Rebirth #{_monumentRebirthCount} (+{_monumentRebirthCount * 15}%) · {nextRelic}";

        MonumentFortuneLevelText = $"Lv. {_monumentFortuneLevel} / {MaxMonumentPillarLevel}";
        MonumentFortuneBonusText = $"+{MonumentLuckBonus:0.00}× Permanent Luck";
        MonumentFortuneCostText = _monumentFortuneLevel >= MaxMonumentPillarLevel
            ? "MAXED (10/10) ✓"
            : $"Fund ({ProfileTitleDefinition.FormatCompactUsd(GetMonumentPillarCost(_monumentFortuneLevel))})";

        MonumentAnomalyLevelText = $"Lv. {_monumentAnomalyLevel} / {MaxMonumentPillarLevel}";
        MonumentAnomalyBonusText = $"+{MonumentVariantOddsBonus * 100:0}% Variant Odds";
        MonumentAnomalyCostText = _monumentAnomalyLevel >= MaxMonumentPillarLevel
            ? "MAXED (10/10) ✓"
            : $"Fund ({ProfileTitleDefinition.FormatCompactUsd(GetMonumentPillarCost(_monumentAnomalyLevel))})";

        MonumentMidasLevelText = $"Lv. {_monumentMidasLevel} / {MaxMonumentPillarLevel}";
        MonumentMidasBonusText = $"+{(MonumentSellMultiplier - 1.0) * 100:0}% Sell · +{(MonumentMinigameMultiplier - 1.0) * 100:0}% Minigame Payouts";
        MonumentMidasCostText = _monumentMidasLevel >= MaxMonumentPillarLevel
            ? "MAXED (10/10) ✓"
            : $"Fund ({ProfileTitleDefinition.FormatCompactUsd(GetMonumentPillarCost(_monumentMidasLevel))})";

        MonumentEternityLevelText = $"Lv. {_monumentEternityLevel} / {MaxMonumentPillarLevel}";
        MonumentEternityBonusText = $"+{(MonumentBankCapMultiplier - 1.0) * 100:0}% Bank Cap · +{MonumentBankRateBonus:0.0}% Bank Rate";
        MonumentEternityCostText = _monumentEternityLevel >= MaxMonumentPillarLevel
            ? "MAXED (10/10) ✓"
            : $"Fund ({ProfileTitleDefinition.FormatCompactUsd(GetMonumentPillarCost(_monumentEternityLevel))})";
    }

    [RelayCommand]
    private void UpgradeMonumentPillar(string? pillar)
    {
        if (string.IsNullOrWhiteSpace(pillar)) return;

        int currentLevel = pillar switch
        {
            "Fortune" => _monumentFortuneLevel,
            "Anomaly" => _monumentAnomalyLevel,
            "Midas" => _monumentMidasLevel,
            "Eternity" => _monumentEternityLevel,
            _ => -1
        };
        if (currentLevel < 0) return;

        if (currentLevel >= MaxMonumentPillarLevel)
        {
            MonumentHeadline = $"Pillar of {pillar} is already MAXED ({MaxMonumentPillarLevel}/{MaxMonumentPillarLevel})! Max all 4 pillars (40/40) to reset & earn +{MonumentResetDiamondReward} 💎 Diamonds!";
            MonumentStatusColorHex = "#38E8FF";
            return;
        }

        double cost = GetMonumentPillarCost(currentLevel);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < cost)
        {
            MonumentHeadline = $"Need {ProfileTitleDefinition.FormatCompactUsd(cost)} to fund the Pillar of {pillar}!";
            MonumentStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - cost), 2);

        switch (pillar)
        {
            case "Fortune": _monumentFortuneLevel++; break;
            case "Anomaly": _monumentAnomalyLevel++; break;
            case "Midas": _monumentMidasLevel++; break;
            case "Eternity": _monumentEternityLevel++; break;
        }

        int total = _monumentFortuneLevel + _monumentAnomalyLevel + _monumentMidasLevel + _monumentEternityLevel;
        if (total % 5 == 0)
        {
            var relic = ForgeMonumentMilestoneRelic(total + (_monumentRebirthCount * 10));
            if (relic is not null)
            {
                CaseInventory.Insert(0, relic);
                while (CaseInventory.Count > MaxStoredInventoryItems)
                    CaseInventory.RemoveAt(CaseInventory.Count - 1);
                RecordProfileLifetimePull(relic);
                RecordCollectionBookPull(relic);
                MonumentHeadline = $"🏆 MILESTONE TIER {total}! Forged FREE RELIC: {relic.DisplayTitle} ({relic.VariantBadge}) — {relic.ValueDisplay}!";
                MonumentStatusColorHex = "#FF7AF5";
                GoldItemUnboxedRequested?.Invoke(this, new CaseRevealEventArgs(relic, 1, relic.ValueUsd));
            }
        }
        else
        {
            MonumentHeadline = $"🏛 Upgraded Pillar of {pillar} to Lv. {currentLevel + 1}/{MaxMonumentPillarLevel} for {ProfileTitleDefinition.FormatCompactUsd(cost)}!";
            MonumentStatusColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }

        RefreshMonumentUi();
        RefreshBankUi();
        RefreshRpgUpgradesUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void ResetMonumentForDiamonds()
    {
        int total = _monumentFortuneLevel + _monumentAnomalyLevel + _monumentMidasLevel + _monumentEternityLevel;
        int maxTotal = MaxMonumentPillarLevel * 4;
        if (total < maxTotal)
        {
            MonumentHeadline = $"Max all 4 Monument pillars ({total}/{maxTotal}) before resetting to earn +{MonumentResetDiamondReward} 💎 Diamonds!";
            MonumentStatusColorHex = "#FACC15";
            return;
        }

        _monumentFortuneLevel = 0;
        _monumentAnomalyLevel = 0;
        _monumentMidasLevel = 0;
        _monumentEternityLevel = 0;
        _monumentRebirthCount++;
        _diamonds += MonumentResetDiamondReward;

        MonumentHeadline = $"💎 MONUMENT REBIRTH #{_monumentRebirthCount}! Earned +{MonumentResetDiamondReward} 💎 Diamonds (Total: 💎 {_diamonds:N0}) + permanent +{_monumentRebirthCount * 15}% Monument Power! All 4 pillars reset to Lv. 0/10.";
        MonumentStatusColorHex = "#38E8FF";
        _caseAudio.PlaySlotWin();
        RefreshMonumentUi();
        RefreshBankUi();
        RefreshRpgUpgradesUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    private void RecordProfileLifetimePull(CaseRolledItem item)
    {
        var updated = ProfileAllTimePulls
            .Append(item)
            .OrderByDescending(i => i.ValueUsd)
            .Take(12)
            .ToList();
        ProfileAllTimePulls.Clear();
        foreach (var entry in updated)
            ProfileAllTimePulls.Add(entry);
    }

    private void RecordProfileCraftPull(CaseRolledItem item)
    {
        if (item.ModifierForgeAttempts <= 0) return;
        var updated = ProfileAllTimeCrafts
            .Where(c => !(c.RolledAtUtc == item.RolledAtUtc && c.Item.FullName == item.Item.FullName && c.FloatValue == item.FloatValue))
            .Append(item)
            .OrderByDescending(i => i.ValueUsd)
            .Take(12)
            .ToList();
        ProfileAllTimeCrafts.Clear();
        foreach (var entry in updated)
            ProfileAllTimeCrafts.Add(entry);
    }

    // =========================================================================
    // 4. ASTRAL REFINERY (Additional Deep Money Sink: Cash -> 💎 Diamonds & Hyper-Overclock!)
    // =========================================================================
    [ObservableProperty] private bool _isRefineryViewActive;
    [ObservableProperty] private string _refineryHeadline = "Refine massive Cash fortunes directly into 💎 Ascension Diamonds or fund uncapped Astral Overclock multipliers!";
    [ObservableProperty] private string _refineryStatusColorHex = "#A855F7";
    [ObservableProperty] private string _refineryDiamondCountText = "Synthesized: 0 💎";
    [ObservableProperty] private string _refineryDiamondCostText = "Synthesize 💎 1 ($500,000,000)";
    [ObservableProperty] private string _refineryOverclockLevelText = "Overclock Lv. 0";
    [ObservableProperty] private string _refineryOverclockBonusText = "+0% Sell · +0% Minigame Payouts";
    [ObservableProperty] private string _refineryOverclockCostText = "Overclock ($250,000,000)";

    private int _refineryDiamondsSynthesized;
    private int _refineryOverclockLevel;

    public double RefinerySellMultiplier => 1.0 + (_refineryOverclockLevel * 0.25);
    public double RefineryMinigameMultiplier => 1.0 + (_refineryOverclockLevel * 0.15);

    private double GetRefineryDiamondCost() =>
        Math.Round(500_000_000.0 * Math.Pow(3.8, _refineryDiamondsSynthesized), 0);

    private double GetRefineryOverclockCost() =>
        Math.Round(250_000_000.0 * Math.Pow(3.5, _refineryOverclockLevel), 0);

    private void RefreshRefineryUi()
    {
        RefineryDiamondCountText = $"Synthesized: {_refineryDiamondsSynthesized:N0} 💎";
        RefineryDiamondCostText = $"Synthesize 💎 1 ({ProfileTitleDefinition.FormatCompactUsd(GetRefineryDiamondCost())})";
        RefineryOverclockLevelText = $"Overclock Lv. {_refineryOverclockLevel:N0}";
        RefineryOverclockBonusText = $"+{_refineryOverclockLevel * 25}% Sell · +{_refineryOverclockLevel * 15}% Minigame Payouts";
        RefineryOverclockCostText = $"Overclock ({ProfileTitleDefinition.FormatCompactUsd(GetRefineryOverclockCost())})";
    }

    [RelayCommand]
    private void SynthesizeRefineryDiamond()
    {
        double cost = GetRefineryDiamondCost();
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < cost)
        {
            RefineryHeadline = $"Need {ProfileTitleDefinition.FormatCompactUsd(cost)} in Wallet to synthesize 💎 1 Diamond!";
            RefineryStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - cost), 2);

        _refineryDiamondsSynthesized++;
        _diamonds++;
        RefineryHeadline = $"💎 SYNTHESIS COMPLETE! Converted {ProfileTitleDefinition.FormatCompactUsd(cost)} into +1 💎 Diamond (Total: 💎 {_diamonds:N0})!";
        RefineryStatusColorHex = "#38E8FF";
        _caseAudio.PlaySlotWin();
        RefreshRefineryUi();
        RefreshRpgUpgradesUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void UpgradeRefineryOverclock()
    {
        double cost = GetRefineryOverclockCost();
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < cost)
        {
            RefineryHeadline = $"Need {ProfileTitleDefinition.FormatCompactUsd(cost)} in Wallet for Astral Overclock Lv. {_refineryOverclockLevel + 1}!";
            RefineryStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - cost), 2);

        _refineryOverclockLevel++;
        RefineryHeadline = $"⚡ ASTRAL OVERCLOCK LV. {_refineryOverclockLevel}! Permanent +{_refineryOverclockLevel * 25}% Sell Value & +{_refineryOverclockLevel * 15}% Minigame Payouts!";
        RefineryStatusColorHex = "#A855F7";
        _caseAudio.PlaySlotWin();
        RefreshRefineryUi();
        RefreshRpgUpgradesUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    private CaseRolledItem? ForgeMonumentMilestoneRelic(int totalLevel)
    {
        var allCases = CaseSimulatorService.AllCases;
        if (allCases.Count == 0) return null;
        var srcCase = allCases[_caseRng.Next(allCases.Count)];
        var highItems = srcCase.Items.Where(i => i.Rarity is CaseItemRarity.ExceedinglyRare or CaseItemRarity.Covert).ToList();
        if (highItems.Count == 0) highItems = srcCase.Items.ToList();
        var def = highItems[_caseRng.Next(highItems.Count)];

        double roll = _caseRng.NextDouble();
        CaseItemVariant primary = totalLevel >= 25 && roll < 0.08
            ? CaseItemVariant.Galaxy
            : totalLevel >= 20 && roll < 0.18
                ? CaseItemVariant.ImagineDying
                : totalLevel >= 15 && roll < 0.38
                    ? CaseItemVariant.OneAboveAll
                    : totalLevel >= 10 && roll < 0.68
                        ? CaseItemVariant.Primordial
                        : CaseItemVariant.Mythic;

        var extras = new List<CaseItemVariant>();
        var bonusPool = new[]
        {
            CaseItemVariant.Omnipotent, CaseItemVariant.Glitch, CaseItemVariant.Dark,
            CaseItemVariant.Void, CaseItemVariant.MetaBreak, CaseItemVariant.Holographic, CaseItemVariant.BlackIce
        };
        int extraCount = Math.Clamp(1 + (totalLevel / 10), 1, 6);
        foreach (var cand in bonusPool.OrderBy(_ => _caseRng.Next()).Take(extraCount))
        {
            if (cand != primary) extras.Add(cand);
        }

        double varMult = CaseSimulatorService.GetVariantMultiplier(primary);
        foreach (var e in extras)
            varMult *= CaseSimulatorService.GetVariantMultiplier(e);

        double val = Math.Round(def.BaseFieldTestedValueUsd * 1.75 * 1.45 * varMult, 2);
        string? img = CaseSkinImageCatalog.ResolveImageUrl(def.Weapon, def.SkinName);
        return new CaseRolledItem(
            def,
            $"🏛 Eternal Monument Tier {totalLevel}",
            true,
            0.0001,
            "Factory New",
            "FN",
            val,
            DateTimeOffset.UtcNow,
            img,
            primary,
            extras);
    }
}
