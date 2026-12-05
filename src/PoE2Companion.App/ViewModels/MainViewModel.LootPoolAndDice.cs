using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.ViewModels;

public sealed partial class LootPoolSelectableItemVm : ObservableObject
{
    public required CaseRolledItem Item { get; init; }
    [ObservableProperty] private bool _isSelected;
    public string DisplayTitle => Item.DisplayTitle;
    public string ValueDisplay => Item.ValueDisplay;
    public string RarityColorHex => Item.VariantAccentHex;
    public string? ImageUrl => Item.ImageUrl;
}

public sealed record LootPoolParticipantVm(
    string PlayerName,
    string ColorHex,
    int ItemCount,
    double TotalValueUsd,
    double WinChancePercent,
    bool IsSelf)
{
    public string SummaryDisplay => $"{PlayerName} · {ItemCount} items · ${TotalValueUsd:N2} ({WinChancePercent:0.0}%)";
}

public sealed record LootPoolReelCardVm(
    string PlayerName,
    string ColorHex,
    string SubText,
    bool IsSelf);

public sealed record DiceHistoryPillVm(string Label, string ColorHex);

public sealed partial class MainViewModel
{
    // =========================================================================
    // 1. JACKPOT LOOT POOL MINIGAME (Deposit up to 25 items vs Fake Players!)
    // =========================================================================
    [ObservableProperty] private bool _isLootPoolViewActive;
    [ObservableProperty] private bool _isLootPoolSpinning;
    [ObservableProperty] private double _lootPoolReelOffsetX;
    [ObservableProperty] private string _lootPoolSelectionSummary = "Selected: 0 / 25 items ($0.00)";
    [ObservableProperty] private string _lootPoolHeadline = "Select up to 25 items from your Inventory. Higher AI difficulties add more and pricier items to the pool.";
    [ObservableProperty] private string _lootPoolHeadlineColorHex = "#38BDF8";
    [ObservableProperty] private string _lootPoolPotSummary = "Total Pool Value: $0.00 · Your Win Chance: 0.0%";
    [ObservableProperty] private string _selectedLootPoolDifficulty = "Standard";
    [ObservableProperty] private string _lootPoolDifficultySummary = "Rivals choose from the more expensive half of cases.";

    public IReadOnlyList<string> LootPoolDifficultyOptions { get; } = ["Easy", "Standard", "Hard", "Nightmare", "Abyssal"];

    partial void OnSelectedLootPoolDifficultyChanged(string value)
    {
        LootPoolDifficultySummary = value switch
        {
            "Easy" => "3–4 rivals · 24-item target · cheaper half of cases.",
            "Hard" => "4–5 rivals · 36-item target · top quarter cases · 1.4× luck.",
            "Nightmare" => "4–6 rivals · 42-item target · top 10% cases · 1.5× luck.",
            "Standard" => "3–5 rivals · 30-item target · higher half of cases · 1.15× luck.",
            "Abyssal" => "5–6 rivals · up to 50 pool items · top 3% cases · 2.5× luck.",
            _ => "3–5 rivals · 30-item target · higher half of cases · 1.15× luck."
        };
    }

    public ObservableCollection<LootPoolSelectableItemVm> LootPoolSelectableItems { get; } = [];
    public ObservableCollection<LootPoolParticipantVm> LootPoolParticipants { get; } = [];
    public ObservableCollection<LootPoolReelCardVm> LootPoolReelCards { get; } = [];

    private readonly Stopwatch _lootPoolStopwatch = new();
    private bool _isLootPoolRenderHooked;
    private double _lootPoolStartOffsetX;
    private double _lootPoolTargetOffsetX;
    private int _lootPoolLastTickIdx = -1;
    private bool _lootPoolUserWon;
    private string _lootPoolWinnerName = string.Empty;
    private readonly List<CaseRolledItem> _lootPoolAllItems = [];
    private double _lootPoolTotalPotUsd;

    private static readonly (string Name, string Color)[] FakePoolPlayers =
    [
        ("xX_MirrorLord_Xx", "#EF4444"),
        ("KalandraWhale", "#A855F7"),
        ("VaalGambit", "#F97316"),
        ("BlackIceSniper", "#38E8FF"),
        ("RiotWhale99", "#F472B6"),
        ("ExileTycoon", "#FACC15")
    ];

    private void RefreshLootPoolSelectableInventory()
    {
        LootPoolSelectableItems.Clear();
        foreach (var item in CaseInventory.OrderByDescending(i => i.ValueUsd).Take(60))
            LootPoolSelectableItems.Add(new LootPoolSelectableItemVm { Item = item });
        UpdateLootPoolSelectionSummary();
    }

    private void UpdateLootPoolSelectionSummary()
    {
        var sel = LootPoolSelectableItems.Where(x => x.IsSelected).ToList();
        double val = sel.Sum(x => x.Item.ValueUsd);
        LootPoolSelectionSummary = $"Selected: {sel.Count} / 25 items (${val:N2})";
    }

    [RelayCommand]
    private void ToggleLootPoolItem(LootPoolSelectableItemVm? vm)
    {
        if (vm is null || IsLootPoolSpinning || IsModifierCaseItemLocked(vm.Item)) return;
        if (!vm.IsSelected && LootPoolSelectableItems.Count(x => x.IsSelected) >= 25)
        {
            LootPoolHeadline = "Maximum of 25 items can be submitted to the Loot Pool!";
            LootPoolHeadlineColorHex = "#FACC15";
            return;
        }
        vm.IsSelected = !vm.IsSelected;
        UpdateLootPoolSelectionSummary();
    }

    [RelayCommand]
    private void AutoSelectLootPoolItems()
    {
        if (IsLootPoolSpinning || IsModifierCaseSpinning) return;
        int added = 0;
        foreach (var vm in LootPoolSelectableItems)
        {
            if (added >= 5) break;
            if (!vm.IsSelected && LootPoolSelectableItems.Count(x => x.IsSelected) < 25)
            {
                vm.IsSelected = true;
                added++;
            }
        }
        UpdateLootPoolSelectionSummary();
    }

    [RelayCommand]
    private void ClearLootPoolSelection()
    {
        if (IsLootPoolSpinning || IsModifierCaseSpinning) return;
        foreach (var vm in LootPoolSelectableItems)
            vm.IsSelected = false;
        UpdateLootPoolSelectionSummary();
    }

    [RelayCommand]
    private void StartLootPoolSpin()
    {
        if (IsLootPoolSpinning || IsModifierCaseSpinning) return;

        if (IsModifierCaseSpinning) return;
        var selectedVms = LootPoolSelectableItems.Where(x => x.IsSelected && !IsModifierCaseItemLocked(x.Item)).Take(25).ToList();
        if (selectedVms.Count == 0)
        {
            LootPoolHeadline = "Select at least 1 item from your inventory (up to 25) to enter the Loot Pool!";
            LootPoolHeadlineColorHex = "#EB4B4B";
            return;
        }

        var userItems = new List<CaseRolledItem>();
        foreach (var vm in selectedVms)
        {
            if (!IsModifierCaseItemLocked(vm.Item) && CaseInventory.Remove(vm.Item))
                userItems.Add(vm.Item);
        }
        if (userItems.Count == 0)
        {
            RefreshLootPoolSelectableInventory();
            return;
        }

        double userVal = userItems.Sum(i => i.ValueUsd);
        _lootPoolAllItems.Clear();
        _lootPoolAllItems.AddRange(userItems);

        // Fill the rest of the 25-item Loot Pool with 3-4 simulated rival players contributing random items!
        var participants = new List<(string Name, string Color, List<CaseRolledItem> Items, double Val, bool IsSelf)>
        {
            (ProfileDisplayName, "#4ADE80", userItems, userVal, true)
        };

        int rivalCount = SelectedLootPoolDifficulty switch
        {
            "Easy" => _caseRng.Next(3, 5),
            "Standard" => _caseRng.Next(3, 6),
            "Hard" => _caseRng.Next(4, 6),
            "Nightmare" => _caseRng.Next(4, 7),
            _ => _caseRng.Next(5, 7)
        };
        var shuffledRivals = FakePoolPlayers.ToArray();
        for (int i = shuffledRivals.Length - 1; i > 0; i--)
        {
            int swap = _caseRng.Next(i + 1);
            (shuffledRivals[i], shuffledRivals[swap]) = (shuffledRivals[swap], shuffledRivals[i]);
        }

        // Filter and sort cases once per spin. Reusing this pool avoids allocating
        // a new case list for every one of up to 50 rival item rolls.
        var pricedCases = AvailableCases.Where(c => c.OpenCostUsd > 0).OrderBy(c => c.OpenCostUsd).ToArray();
        int startCaseIndex = SelectedLootPoolDifficulty switch
        {
            "Easy" => 0,
            "Hard" => (int)Math.Floor(pricedCases.Length * 0.75),
            "Nightmare" => (int)Math.Floor(pricedCases.Length * 0.90),
            "Abyssal" => (int)Math.Floor(pricedCases.Length * 0.97),
            _ => pricedCases.Length / 2
        };
        var rivalCasePool = pricedCases.Skip(Math.Min(startCaseIndex, Math.Max(0, pricedCases.Length - 1))).ToArray();
        if (rivalCasePool.Length == 0) rivalCasePool = AvailableCases.Take(1).ToArray();
        double rivalLuck = SelectedLootPoolDifficulty switch
        {
            "Hard" => 1.4,
            "Nightmare" => 1.5,
            "Abyssal" => 2.5,
            "Standard" => 1.15,
            _ => 1.0
        };

        int targetPoolSize = SelectedLootPoolDifficulty switch
        {
            "Easy" => 24,
            "Standard" => 30,
            "Hard" => 36,
            "Nightmare" => 42,
            _ => 50
        };
        int remainingSlots = Math.Max(rivalCount, targetPoolSize - userItems.Count);

        for (int r = 0; r < shuffledRivals.Length && r < rivalCount; r++)
        {
            int slotsForThisRival = r == rivalCount - 1
                ? Math.Max(1, remainingSlots)
                : Math.Max(1, _caseRng.Next(1, Math.Max(2, remainingSlots - (rivalCount - r - 1))));
            remainingSlots = Math.Max(0, remainingSlots - slotsForThisRival);

            var rivalItems = new List<CaseRolledItem>(slotsForThisRival);
            for (int k = 0; k < slotsForThisRival; k++)
            {
                var chosenCase = rivalCasePool[_caseRng.Next(rivalCasePool.Length)];
                var rolled = _caseSimService.RollSingleItem(chosenCase, _caseRng, luckMultiplier: rivalLuck);
                rivalItems.Add(rolled);
                _lootPoolAllItems.Add(rolled);
            }

            double rivalVal = rivalItems.Sum(i => i.ValueUsd);
            participants.Add((shuffledRivals[r].Name, shuffledRivals[r].Color, rivalItems, rivalVal, false));
        }

        // Scale AI rival items dynamically to the player's submitted value so win odds are ALWAYS 25%–60%!
        double rawRivalTotal = participants.Where(p => !p.IsSelf).Sum(p => p.Val);
        double userEffectiveWeight = Math.Max(0.01, userVal * _rpgUpgrades.LootPoolWeightMultiplier);
        double targetWinProb = 0.25 + (_caseRng.NextDouble() * 0.35);
        double targetRivalTotal = Math.Round(userEffectiveWeight * ((1.0 - targetWinProb) / targetWinProb), 2);
        if (rawRivalTotal > 0.001 && targetRivalTotal > 0.01)
        {
            double scale = targetRivalTotal / rawRivalTotal;
            _lootPoolAllItems.Clear();
            _lootPoolAllItems.AddRange(userItems);
            for (int pIdx = 1; pIdx < participants.Count; pIdx++)
            {
                var rp = participants[pIdx];
                var scaledItems = rp.Items
                    .Select(it => it with { ValueUsd = Math.Round(Math.Max(1.0, it.ValueUsd * scale), 2) })
                    .ToList();
                double scaledVal = scaledItems.Sum(i => i.ValueUsd);
                participants[pIdx] = (rp.Name, rp.Color, scaledItems, scaledVal, false);
                _lootPoolAllItems.AddRange(scaledItems);
            }
        }

        double totalPot = participants.Sum(p => p.Val);
        _lootPoolTotalPotUsd = Math.Round(totalPot, 2);

        // Proportional odds: User's effective weight = userVal * LootPoolWeightMultiplier; rival weight = rivalVal
        double totalWeight = participants.Sum(p => p.IsSelf ? p.Val * _rpgUpgrades.LootPoolWeightMultiplier : p.Val);
        LootPoolParticipants.Clear();
        double userChancePct = 0;
        foreach (var p in participants)
        {
            double w = p.IsSelf ? p.Val * _rpgUpgrades.LootPoolWeightMultiplier : p.Val;
            double pct = totalWeight > 0 ? (w / totalWeight) * 100.0 : 0;
            if (p.IsSelf) userChancePct = pct;
            LootPoolParticipants.Add(new LootPoolParticipantVm(p.Name, p.Color, p.Items.Count, Math.Round(p.Val, 2), Math.Round(pct, 1), p.IsSelf));
        }

        // Roll weighted winner!
        double roll = _caseRng.NextDouble() * totalWeight;
        double acc = 0;
        var winner = participants[0];
        foreach (var p in participants)
        {
            acc += p.IsSelf ? p.Val * _rpgUpgrades.LootPoolWeightMultiplier : p.Val;
            if (roll <= acc) { winner = p; break; }
        }

        _lootPoolUserWon = winner.IsSelf;
        _lootPoolWinnerName = winner.Name;

        // Build 62-card horizontal case-style reel weighted by each player's pool share
        const int reelLen = 62;
        const int winIdx = 48;
        LootPoolReelCards.Clear();
        for (int i = 0; i < reelLen; i++)
        {
            var cardOwner = i == winIdx ? winner : PickWeightedParticipant(participants, totalWeight);
            LootPoolReelCards.Add(new LootPoolReelCardVm(
                cardOwner.Name,
                cardOwner.Color,
                cardOwner.IsSelf ? "YOU" : $"{cardOwner.Items.Count} items",
                cardOwner.IsSelf));
        }

        // Stride = 114px card + 6px gap = 120px; center needle at 320px
        const double stride = 120.0;
        const double viewportCenter = 320.0;
        double jitter = (_caseRng.NextDouble() - 0.5) * 60.0;
        _lootPoolStartOffsetX = 0;
        _lootPoolTargetOffsetX = viewportCenter - (winIdx * stride + 57.0 + jitter);
        LootPoolReelOffsetX = 0;
        _lootPoolLastTickIdx = -1;

        IsLootPoolSpinning = true;
        LootPoolPotSummary = $"Total Pool: ${_lootPoolTotalPotUsd:N2} ({_lootPoolAllItems.Count} items) · Your Win Chance: {userChancePct:0.0}%";
        LootPoolHeadline = $"🎰 Rolling {_lootPoolAllItems.Count}-item Jackpot Pool (${_lootPoolTotalPotUsd:N2})...";
        LootPoolHeadlineColorHex = "#FACC15";
        _caseAudio.PlayUnlock();
        RefreshCaseKpis();
        RebuildFilteredInventory();

        _lootPoolStopwatch.Restart();
        if (!_isLootPoolRenderHooked)
        {
            CompositionTarget.Rendering += OnLootPoolRenderFrame;
            _isLootPoolRenderHooked = true;
        }
    }

    private (string Name, string Color, List<CaseRolledItem> Items, double Val, bool IsSelf) PickWeightedParticipant(
        List<(string Name, string Color, List<CaseRolledItem> Items, double Val, bool IsSelf)> list, double totalWeight)
    {
        double r = _caseRng.NextDouble() * totalWeight;
        double a = 0;
        foreach (var p in list)
        {
            a += p.IsSelf ? p.Val * _rpgUpgrades.LootPoolWeightMultiplier : p.Val;
            if (r <= a) return p;
        }
        return list[^1];
    }

    private void OnLootPoolRenderFrame(object? sender, EventArgs e)
    {
        const double duration = 4.5;
        double elapsed = _lootPoolStopwatch.Elapsed.TotalSeconds;
        double t = Math.Clamp(elapsed / duration, 0.0, 1.0);
        double eased = 1.0 - Math.Pow(1.0 - t, 4.2);

        LootPoolReelOffsetX = _lootPoolStartOffsetX + (_lootPoolTargetOffsetX - _lootPoolStartOffsetX) * eased;

        int cardIdx = (int)Math.Floor((320.0 - LootPoolReelOffsetX) / 120.0);
        if (cardIdx != _lootPoolLastTickIdx && t < 0.98)
        {
            _lootPoolLastTickIdx = cardIdx;
            _caseAudio.PlayReelTick();
        }

        if (t >= 1.0)
        {
            StopLootPoolRenderLoop();
            IsLootPoolSpinning = false;

            if (_lootPoolUserWon)
            {
            foreach (var item in _lootPoolAllItems)
                    CaseInventory.Insert(0, item);
                while (CaseInventory.Count > MaxStoredInventoryItems)
                    CaseInventory.RemoveAt(CaseInventory.Count - 1);

                LootPoolHeadline = $"🎉 JACKPOT WON!! You won ALL {_lootPoolAllItems.Count} items worth ${_lootPoolTotalPotUsd:N2}!";
                LootPoolHeadlineColorHex = "#4ADE80";
                _caseAudio.PlaySlotWin();
            }
            else
            {
                LootPoolHeadline = $"💀 {_lootPoolWinnerName} won the ${_lootPoolTotalPotUsd:N2} Loot Pool! Your submitted items were claimed.";
                LootPoolHeadlineColorHex = "#F87171";
                _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
            }

            RefreshCaseKpis();
            RebuildFilteredInventory();
            RefreshLootPoolSelectableInventory();
            SaveCaseSimState();
        }
    }

    private void StopLootPoolRenderLoop()
    {
        if (_isLootPoolRenderHooked)
        {
            CompositionTarget.Rendering -= OnLootPoolRenderFrame;
            _isLootPoolRenderHooked = false;
        }
        _lootPoolStopwatch.Stop();
    }

    // =========================================================================
    // 2. ANIMATED DICE MINIGAME (Tumbling 2d6 — Bet Exact Sum / Doubles / High-Low!)
    // =========================================================================
    [ObservableProperty] private bool _isDiceViewActive;
    [ObservableProperty] private string _diceWagerText = "25";
    [ObservableProperty] private string _selectedDiceBetMode = "Exact";
    [ObservableProperty] private int _selectedDiceTargetSum = 7;
    [ObservableProperty] private bool _isDiceRolling;
    [ObservableProperty] private string _dice1Face = "⚅";
    [ObservableProperty] private string _dice2Face = "⚀";
    [ObservableProperty] private double _dice1Angle;
    [ObservableProperty] private double _dice2Angle;
    [ObservableProperty] private double _diceBounceY;
    [ObservableProperty] private string _diceHeadline = "Bet on Exact Sum (up to 30×!), Doubles (5.5×), or High/Low (2.2×) and roll the dice!";
    [ObservableProperty] private string _diceHeadlineColorHex = "#64748B";
    [ObservableProperty] private string _dicePayoutPreview = "Exact 7 pays 5.0×";

    public IReadOnlyList<int> AvailableDiceSums { get; } = [2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];
    public ObservableCollection<DiceHistoryPillVm> DiceHistory { get; } = [];

    private readonly Stopwatch _diceStopwatch = new();
    private bool _isDiceRenderHooked;
    private int _diceFinal1 = 6;
    private int _diceFinal2 = 1;
    private double _dicePendingWager;
    private string _dicePendingMode = "Exact";
    private int _dicePendingSum = 7;
    private int _diceLastTumbleTick = -1;

    private static readonly string[] DiceUnicodeFaces = ["⚀", "⚁", "⚂", "⚃", "⚄", "⚅"];

    partial void OnSelectedDiceTargetSumChanged(int value) => UpdateDicePayoutPreview();
    partial void OnSelectedDiceBetModeChanged(string value) => UpdateDicePayoutPreview();

    private static double GetExactDiceMultiplier(int sum) => sum switch
    {
        2 or 12 => 30.0,
        3 or 11 => 15.0,
        4 or 10 => 10.0,
        5 or 9 => 7.5,
        6 or 8 => 6.0,
        _ => 5.0
    };

    private void UpdateDicePayoutPreview()
    {
        DicePayoutPreview = SelectedDiceBetMode switch
        {
            "Doubles" => "Any Doubles pays 5.5×",
            "High" => "High (8–12) pays 2.2×",
            "Low" => "Low (2–6) pays 2.2×",
            _ => $"Exact {SelectedDiceTargetSum} pays {GetExactDiceMultiplier(SelectedDiceTargetSum):0.#}×"
        };
    }

    [RelayCommand]
    private void SetDiceWagerPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset)) return;
        if (preset == "Half")
            DiceWagerText = Math.Max(1, Math.Round(_walletBalanceUsd / 2.0, 2)).ToString("0.##");
        else if (preset == "AllIn")
            DiceWagerText = Math.Max(1, Math.Round(_walletBalanceUsd, 2)).ToString("0.##");
        else
            DiceWagerText = preset;
    }

    [RelayCommand]
    private void SelectDiceBetMode(string? mode)
    {
        if (!string.IsNullOrWhiteSpace(mode))
            SelectedDiceBetMode = mode;
    }

    [RelayCommand]
    private void RollDice()
    {
        if (IsDiceRolling) return;

        if (!double.TryParse(DiceWagerText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double wager) || wager < 1.0)
        {
            DiceHeadline = "Enter a valid wager ($1.00 minimum).";
            DiceHeadlineColorHex = "#EB4B4B";
            return;
        }

        wager = Math.Round(wager, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            DiceHeadline = $"Insufficient Wallet Balance (Need ${wager:N2}, Have ${_walletBalanceUsd:N2}).";
            DiceHeadlineColorHex = "#EB4B4B";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            RefreshCaseKpis();
        }

        _diceFinal1 = _caseRng.Next(1, 7);
        _diceFinal2 = _caseRng.Next(1, 7);
        _dicePendingWager = wager;
        _dicePendingMode = SelectedDiceBetMode;
        _dicePendingSum = SelectedDiceTargetSum;
        _diceLastTumbleTick = -1;

        IsDiceRolling = true;
        DiceHeadline = $"🎲 Rolling dice for ${wager:N2} ({DicePayoutPreview})...";
        DiceHeadlineColorHex = "#94A3B8";
        _caseAudio.PlayUnlock();

        _diceStopwatch.Restart();
        if (!_isDiceRenderHooked)
        {
            CompositionTarget.Rendering += OnDiceRenderFrame;
            _isDiceRenderHooked = true;
        }
    }

    private void OnDiceRenderFrame(object? sender, EventArgs e)
    {
        const double duration = 1.25;
        double elapsed = _diceStopwatch.Elapsed.TotalSeconds;
        double t = Math.Clamp(elapsed / duration, 0.0, 1.0);
        double eased = 1.0 - Math.Pow(1.0 - t, 3.0);

        Dice1Angle = eased * 720.0;
        Dice2Angle = -eased * 720.0;
        DiceBounceY = -Math.Abs(Math.Sin(t * Math.PI * 3.0)) * (1.0 - t) * 44.0;

        int tick = (int)Math.Floor(elapsed * 14.0);
        if (tick != _diceLastTumbleTick && t < 0.92)
        {
            _diceLastTumbleTick = tick;
            Dice1Face = DiceUnicodeFaces[_caseRng.Next(6)];
            Dice2Face = DiceUnicodeFaces[_caseRng.Next(6)];
            _caseAudio.PlayReelTick();
        }

        if (t >= 1.0)
        {
            StopDiceRenderLoop();
            IsDiceRolling = false;
            Dice1Angle = 0;
            Dice2Angle = 0;
            DiceBounceY = 0;
            Dice1Face = DiceUnicodeFaces[_diceFinal1 - 1];
            Dice2Face = DiceUnicodeFaces[_diceFinal2 - 1];
            ResolveDiceRoll();
        }
    }

    private void ResolveDiceRoll()
    {
        int sum = _diceFinal1 + _diceFinal2;
        bool isDoubles = _diceFinal1 == _diceFinal2;

        double mult = _dicePendingMode switch
        {
            "Doubles" => isDoubles ? 5.5 : 0.0,
            "High" => sum >= 8 ? 2.2 : 0.0,
            "Low" => sum <= 6 ? 2.2 : 0.0,
            _ => sum == _dicePendingSum ? GetExactDiceMultiplier(_dicePendingSum) : 0.0
        };

        DiceHistory.Insert(0, new DiceHistoryPillVm($"{_diceFinal1}+{_diceFinal2}={sum}", mult > 0 ? "#16A34A" : "#334155"));
        while (DiceHistory.Count > 12)
            DiceHistory.RemoveAt(DiceHistory.Count - 1);

        if (mult > 0)
        {
            double payout = Math.Round(_dicePendingWager * mult * GetMinigamePayoutMultiplier() * _rpgUpgrades.DiceSingularityMultiplier, 2);
            double net = Math.Round(payout - _dicePendingWager, 2);
            if (!IsDevInfiniteMoneyActive)
                _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);

            DiceHeadline = $"🎉 ROLLED {_diceFinal1} + {_diceFinal2} = {sum}! Won ${payout:N2} ({mult:0.#}× · Net +${net:N2})!";
            DiceHeadlineColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else
        {
            DiceHeadline = $"Rolled {_diceFinal1} + {_diceFinal2} = {sum}. Lost ${_dicePendingWager:N2}.";
            DiceHeadlineColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        RefreshCaseKpis();
        SaveCaseSimState();
    }

    private void StopDiceRenderLoop()
    {
        if (_isDiceRenderHooked)
        {
            CompositionTarget.Rendering -= OnDiceRenderFrame;
            _isDiceRenderHooked = false;
        }
        _diceStopwatch.Stop();
    }
}
