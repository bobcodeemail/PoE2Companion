using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;
using PoE2Companion.Core.Services;

namespace PoE2Companion.App.ViewModels;

public sealed partial class PlinkoPegVm : ObservableObject
{
    public double X { get; init; }
    public double Y { get; init; }
    [ObservableProperty] private bool _isLit;
}

public sealed partial class PlinkoBucketVm : ObservableObject
{
    public int Index { get; init; }
    public string Label { get; init; } = string.Empty;
    public string BackgroundHex { get; init; } = "#252B3B";
    [ObservableProperty] private bool _isHit;
}

public sealed record ProfileTitleItemVm(
    ProfileTitleDefinition Def,
    bool IsOwned,
    bool IsEquipped,
    string ActionButtonLabel)
{
    public string Id => Def.Id;
    public string Title => Def.Title;
    public string ColorHex => Def.ColorHex;
    public string Description => Def.Description;
    public string PriceDisplay => IsOwned ? (IsEquipped ? "EQUIPPED" : "OWNED") : Def.PriceDisplay;
}

public sealed partial class MainViewModel
{
    // Additional Minigames View Flags
    [ObservableProperty] private bool _isPlinkoViewActive;
    [ObservableProperty] private bool _isBlackjackViewActive;
    [ObservableProperty] private bool _isSlotsViewActive;
    [ObservableProperty] private bool _isUpgraderViewActive;

    // ==================== PLINKO (SYMMETRICAL 8-ROW PYRAMID + VSYNC BOUNCE PHYSICS) ====================
    public IReadOnlyList<string> PlinkoRiskModes { get; } = ["Low", "Medium", "High"];
    public ObservableCollection<PlinkoPegVm> PlinkoPegs { get; } = [];
    public ObservableCollection<PlinkoBucketVm> PlinkoBuckets { get; } = [];

    [ObservableProperty] private string _selectedPlinkoRisk = "Medium";
    [ObservableProperty] private string _plinkoWagerText = "25";
    [ObservableProperty] private double _plinkoBallX = 232;
    [ObservableProperty] private double _plinkoBallY = 6;
    [ObservableProperty] private bool _isPlinkoBallVisible;
    [ObservableProperty] private bool _isPlinkoDropping;
    [ObservableProperty] private string _plinkoStatusText = "Choose risk & wager, then drop the ball through 8 symmetrical rows of pegs!";
    [ObservableProperty] private string _plinkoStatusColorHex = "#64748B";
    public ObservableCollection<string> PlinkoRecentDrops { get; } = [];

    private readonly Stopwatch _plinkoStopwatch = new();
    private bool _isPlinkoRenderHooked;
    private double _plinkoCurrentWager;
    private readonly List<(double X, double Y, int PegIdx)> _plinkoWaypoints = [];
    private int _plinkoFinalBucketIndex;
    private int _plinkoLastBounceSegment = -1;
    private const double PlinkoSegmentSeconds = 0.145;

    private double[] GetPlinkoMultipliers() => SelectedPlinkoRisk switch
    {
        "Low" => [4.0, 2.0, 1.3, 1.0, 0.7, 1.0, 1.3, 2.0, 4.0],
        "High" => [25.0, 5.0, 1.5, 0.3, 0.1, 0.3, 1.5, 5.0, 25.0],
        _ => [10.0, 3.0, 1.5, 0.6, 0.3, 0.6, 1.5, 3.0, 10.0]
    };

    private void BuildPlinkoBoard()
    {
        PlinkoPegs.Clear();
        const double centerX = 240.0;
        const double colGap = 44.0;
        const double rowGap = 25.0;
        const double topY = 26.0;

        for (int r = 0; r < 8; r++)
        {
            int count = r + 3;
            for (int c = 0; c < count; c++)
            {
                double x = centerX + (c - (count - 1) / 2.0) * colGap;
                double y = topY + r * rowGap;
                PlinkoPegs.Add(new PlinkoPegVm { X = x - 4.0, Y = y - 4.0 });
            }
        }
        RebuildPlinkoBuckets();
    }

    private void RebuildPlinkoBuckets()
    {
        PlinkoBuckets.Clear();
        var mults = GetPlinkoMultipliers();
        for (int i = 0; i < mults.Length; i++)
        {
            double m = mults[i];
            string bg = m >= 10.0 ? "#B91C1C"
                : m >= 3.0 ? "#D97706"
                : m >= 1.3 ? "#15803D"
                : "#1E293B";
            PlinkoBuckets.Add(new PlinkoBucketVm { Index = i, Label = $"{m:0.#}×", BackgroundHex = bg });
        }
    }

    partial void OnSelectedPlinkoRiskChanged(string value)
    {
        RebuildPlinkoBuckets();
    }

    [RelayCommand]
    private void DropPlinkoBall()
    {
        if (IsPlinkoDropping) return;
        if (!TryChargeWallet(PlinkoWagerText, out double wager, out string err))
        {
            PlinkoStatusText = err;
            PlinkoStatusColorHex = "#EB4B4B";
            return;
        }

        foreach (var p in PlinkoPegs) p.IsLit = false;
        foreach (var b in PlinkoBuckets) b.IsHit = false;

        _plinkoCurrentWager = wager;
        _plinkoWaypoints.Clear();

        const double centerX = 240.0;
        const double colGap = 44.0;
        const double rowGap = 25.0;
        const double topY = 26.0;

        // Start right above the top center peg
        _plinkoWaypoints.Add((centerX, 6.0, -1));
        int rightCount = 0;

        for (int r = 0; r < 8; r++)
        {
            int dir = _caseRng.Next(2); // 0 = left, 1 = right
            // Peg hit on row r sits at col = rightCount + 1 (since row 0 has 3 pegs: 0, 1, 2)
            int pegStartIndex = (r * (r + 5)) / 2;
            int pegIdx = pegStartIndex + rightCount + 1;

            double pegX = centerX + ((rightCount + 1) - (r + 2) / 2.0) * colGap;
            double pegY = topY + r * rowGap;
            _plinkoWaypoints.Add((pegX, pegY - 10.0, pegIdx));
            rightCount += dir;
        }

        // Final landing inside bucket [0..8]
        _plinkoFinalBucketIndex = Math.Clamp(rightCount, 0, 8);
        double finalX = centerX + (_plinkoFinalBucketIndex - 4.0) * colGap;
        _plinkoWaypoints.Add((finalX, topY + 8 * rowGap + 4.0, -1));

        _plinkoLastBounceSegment = -1;
        PlinkoBallX = centerX - 8.0;
        PlinkoBallY = 0;
        IsPlinkoBallVisible = true;
        IsPlinkoDropping = true;
        PlinkoStatusText = $"Dropping ${wager:N2} ball ({SelectedPlinkoRisk} Risk)...";
        PlinkoStatusColorHex = "#94A3B8";

        _plinkoStopwatch.Restart();
        if (!_isPlinkoRenderHooked)
        {
            CompositionTarget.Rendering += OnPlinkoRenderFrame;
            _isPlinkoRenderHooked = true;
        }
    }

    private void OnPlinkoRenderFrame(object? sender, EventArgs e)
    {
        int totalSegments = _plinkoWaypoints.Count - 1;
        if (totalSegments <= 0)
        {
            StopPlinkoRenderLoop();
            return;
        }

        double elapsed = _plinkoStopwatch.Elapsed.TotalSeconds;
        double totalDuration = totalSegments * PlinkoSegmentSeconds;
        double progress = elapsed / PlinkoSegmentSeconds;
        int seg = Math.Min((int)Math.Floor(progress), totalSegments - 1);
        double t = Math.Clamp(progress - seg, 0.0, 1.0);

        if (seg != _plinkoLastBounceSegment)
        {
            _plinkoLastBounceSegment = seg;
            int pegIdx = _plinkoWaypoints[seg].PegIdx;
            if (pegIdx >= 0 && pegIdx < PlinkoPegs.Count)
            {
                PlinkoPegs[pegIdx].IsLit = true;
                _caseAudio.PlayPlinkoPeg();
            }
        }

        var from = _plinkoWaypoints[seg];
        var to = _plinkoWaypoints[seg + 1];

        // Smooth horizontal ease + realistic parabolic hop arc off every peg
        double easeX = t * t * (3.0 - 2.0 * t);
        double curX = from.X + (to.X - from.X) * easeX;
        double arcHeight = seg == 0 ? 0.0 : 14.0;
        double curY = from.Y + (to.Y - from.Y) * t - Math.Sin(Math.PI * t) * arcHeight;

        PlinkoBallX = curX - 8.0;
        PlinkoBallY = curY - 8.0;

        if (elapsed >= totalDuration)
        {
            StopPlinkoRenderLoop();
            IsPlinkoDropping = false;
            var mults = GetPlinkoMultipliers();
            double mult = mults[_plinkoFinalBucketIndex];
            if (_plinkoFinalBucketIndex < PlinkoBuckets.Count)
                PlinkoBuckets[_plinkoFinalBucketIndex].IsHit = true;

            double payout = Math.Round(_plinkoCurrentWager * mult, 2);
            if (!IsDevInfiniteMoneyActive && payout > 0)
                _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);

            bool win = mult >= 1.0;
            PlinkoStatusText = $"Landed {mult:0.#}×! Payout: ${payout:N2} (Net {(payout - _plinkoCurrentWager >= 0 ? "+" : "-")}${Math.Abs(payout - _plinkoCurrentWager):N2})";
            PlinkoStatusColorHex = mult >= 5.0 ? "#FFD700" : (win ? "#4ADE80" : "#F87171");
            PlinkoRecentDrops.Insert(0, $"{mult:0.#}× → ${payout:N2}");
            while (PlinkoRecentDrops.Count > 10) PlinkoRecentDrops.RemoveAt(PlinkoRecentDrops.Count - 1);

            if (mult >= 5.0) _caseAudio.PlaySlotWin();
            RefreshCaseKpis();
            SaveCaseSimState();
        }
    }

    private void StopPlinkoRenderLoop()
    {
        if (_isPlinkoRenderHooked)
        {
            CompositionTarget.Rendering -= OnPlinkoRenderFrame;
            _isPlinkoRenderHooked = false;
        }
        _plinkoStopwatch.Stop();
    }

    // ==================== BLACKJACK ====================
    [ObservableProperty] private string _blackjackWagerText = "50";
    [ObservableProperty] private string _dealerCardsDisplay = "—";
    [ObservableProperty] private string _playerCardsDisplay = "—";
    [ObservableProperty] private string _dealerScoreText = "Dealer: —";
    [ObservableProperty] private string _playerScoreText = "You: —";
    [ObservableProperty] private bool _isBlackjackRoundActive;
    [ObservableProperty] private string _blackjackStatusText = "Set your wager and click Deal to play Blackjack (3:2 Blackjack payout)!";
    [ObservableProperty] private string _blackjackStatusColorHex = "#64748B";

    private readonly List<(string Label, int Value)> _bjPlayer = [];
    private readonly List<(string Label, int Value)> _bjDealer = [];
    private double _bjCurrentWager;

    private (string Label, int Value) DrawBlackjackCard()
    {
        string[] suits = ["♠", "♥", "♦", "♣"];
        string[] ranks = ["A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K"];
        int rIdx = _caseRng.Next(ranks.Length);
        string suit = suits[_caseRng.Next(suits.Length)];
        int val = rIdx == 0 ? 11 : Math.Min(10, rIdx + 1);
        return ($"{ranks[rIdx]}{suit}", val);
    }

    private static int ComputeBlackjackScore(List<(string Label, int Value)> hand)
    {
        int sum = hand.Sum(c => c.Value);
        int aces = hand.Count(c => c.Value == 11);
        while (sum > 21 && aces > 0)
        {
            sum -= 10;
            aces--;
        }
        return sum;
    }

    private void RefreshBlackjackDisplays(bool hideDealerHole)
    {
        PlayerCardsDisplay = string.Join("   ", _bjPlayer.Select(c => c.Label));
        PlayerScoreText = $"You: {ComputeBlackjackScore(_bjPlayer)}";

        if (hideDealerHole && _bjDealer.Count >= 2)
        {
            DealerCardsDisplay = $"{_bjDealer[0].Label}   🂠";
            DealerScoreText = $"Dealer: {_bjDealer[0].Value} + ?";
        }
        else
        {
            DealerCardsDisplay = string.Join("   ", _bjDealer.Select(c => c.Label));
            DealerScoreText = $"Dealer: {ComputeBlackjackScore(_bjDealer)}";
        }
    }

    [RelayCommand]
    private void DealBlackjack()
    {
        if (IsBlackjackRoundActive) return;
        if (!TryChargeWallet(BlackjackWagerText, out double wager, out string err))
        {
            BlackjackStatusText = err;
            BlackjackStatusColorHex = "#EB4B4B";
            return;
        }

        _bjCurrentWager = wager;
        _bjPlayer.Clear();
        _bjDealer.Clear();
        _bjPlayer.Add(DrawBlackjackCard());
        _bjDealer.Add(DrawBlackjackCard());
        _bjPlayer.Add(DrawBlackjackCard());
        _bjDealer.Add(DrawBlackjackCard());

        _caseAudio.PlayUnlock();

        int pScore = ComputeBlackjackScore(_bjPlayer);
        if (pScore == 21)
        {
            RefreshBlackjackDisplays(hideDealerHole: false);
            double payout = Math.Round(_bjCurrentWager * 2.5, 2);
            if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);
            BlackjackStatusText = $"BLACKJACK! Natural 21 — Won ${payout:N2} (3:2)!";
            BlackjackStatusColorHex = "#FFD700";
            _caseAudio.PlaySlotWin();
            RefreshCaseKpis();
            SaveCaseSimState();
            return;
        }

        IsBlackjackRoundActive = true;
        RefreshBlackjackDisplays(hideDealerHole: true);
        BlackjackStatusText = $"Wager: ${_bjCurrentWager:N2} — Hit, Stand, or Double Down.";
        BlackjackStatusColorHex = "#60A5FA";
    }

    [RelayCommand]
    private void HitBlackjack()
    {
        if (!IsBlackjackRoundActive) return;
        _bjPlayer.Add(DrawBlackjackCard());
        _caseAudio.PlayReelTick();
        int pScore = ComputeBlackjackScore(_bjPlayer);
        RefreshBlackjackDisplays(hideDealerHole: true);

        if (pScore > 21)
        {
            IsBlackjackRoundActive = false;
            RefreshBlackjackDisplays(hideDealerHole: false);
            BlackjackStatusText = $"BUST ({pScore})! Lost ${_bjCurrentWager:N2}.";
            BlackjackStatusColorHex = "#F87171";
            SaveCaseSimState();
        }
        else if (pScore == 21)
        {
            StandBlackjack();
        }
    }

    [RelayCommand]
    private void DoubleDownBlackjack()
    {
        if (!IsBlackjackRoundActive) return;
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < _bjCurrentWager)
        {
            BlackjackStatusText = "Not enough in wallet to Double Down.";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(_walletBalanceUsd - _bjCurrentWager, 2);
            _caseTotalSpentUsd = Math.Round(_caseTotalSpentUsd + _bjCurrentWager, 2);
        }
        _bjCurrentWager = Math.Round(_bjCurrentWager * 2.0, 2);
        RefreshCaseKpis();

        _bjPlayer.Add(DrawBlackjackCard());
        if (ComputeBlackjackScore(_bjPlayer) > 21)
        {
            IsBlackjackRoundActive = false;
            RefreshBlackjackDisplays(hideDealerHole: false);
            BlackjackStatusText = $"DOUBLE BUST ({ComputeBlackjackScore(_bjPlayer)})! Lost ${_bjCurrentWager:N2}.";
            BlackjackStatusColorHex = "#F87171";
            SaveCaseSimState();
            return;
        }
        StandBlackjack();
    }

    [RelayCommand]
    private void StandBlackjack()
    {
        if (!IsBlackjackRoundActive) return;
        IsBlackjackRoundActive = false;

        while (ComputeBlackjackScore(_bjDealer) < 17)
            _bjDealer.Add(DrawBlackjackCard());

        RefreshBlackjackDisplays(hideDealerHole: false);
        int pScore = ComputeBlackjackScore(_bjPlayer);
        int dScore = ComputeBlackjackScore(_bjDealer);

        if (dScore > 21 || pScore > dScore)
        {
            double payout = Math.Round(_bjCurrentWager * 2.0, 2);
            if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);
            BlackjackStatusText = $"YOU WIN! ({pScore} vs {dScore}) — Payout: ${payout:N2}!";
            BlackjackStatusColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else if (pScore == dScore)
        {
            if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + _bjCurrentWager, 2);
            BlackjackStatusText = $"PUSH ({pScore} vs {dScore}) — Wager ${_bjCurrentWager:N2} returned.";
            BlackjackStatusColorHex = "#FACC15";
        }
        else
        {
            BlackjackStatusText = $"DEALER WINS ({dScore} vs {pScore}) — Lost ${_bjCurrentWager:N2}.";
            BlackjackStatusColorHex = "#F87171";
        }

        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // ==================== SLOTS ====================
    private static readonly string[] SlotSymbols = ["🍒", "🍀", "🔔", "💎", "🪞", "7️⃣"];
    [ObservableProperty] private string _slotsWagerText = "20";
    [ObservableProperty] private string _slotReel1 = "7️⃣";
    [ObservableProperty] private string _slotReel2 = "🪞";
    [ObservableProperty] private string _slotReel3 = "💎";
    [ObservableProperty] private bool _isSlotsSpinning;
    [ObservableProperty] private string _slotsStatusText = "Triple 7️⃣ = 50× · Triple 🪞 = 25× · Triple 💎 = 15× · Any Pair = 2×!";
    [ObservableProperty] private string _slotsStatusColorHex = "#64748B";

    private readonly DispatcherTimer _slotsTimer = new() { Interval = TimeSpan.FromMilliseconds(65) };
    private int _slotsTicks;
    private double _slotsCurrentWager;

    [RelayCommand]
    private void SpinSlots()
    {
        if (IsSlotsSpinning) return;
        if (!TryChargeWallet(SlotsWagerText, out double wager, out string err))
        {
            SlotsStatusText = err;
            SlotsStatusColorHex = "#EB4B4B";
            return;
        }

        _slotsCurrentWager = wager;
        _slotsTicks = 0;
        IsSlotsSpinning = true;
        SlotsStatusText = $"Spinning (${wager:N2})...";
        SlotsStatusColorHex = "#94A3B8";
        _caseAudio.PlayUnlock();
        _slotsTimer.Start();
    }

    private void OnSlotsTick(object? sender, EventArgs e)
    {
        _slotsTicks++;
        if (_slotsTicks < 14) SlotReel1 = SlotSymbols[_caseRng.Next(SlotSymbols.Length)];
        if (_slotsTicks < 20) SlotReel2 = SlotSymbols[_caseRng.Next(SlotSymbols.Length)];
        if (_slotsTicks < 26) SlotReel3 = SlotSymbols[_caseRng.Next(SlotSymbols.Length)];
        _caseAudio.PlayReelTick();

        if (_slotsTicks < 26) return;

        _slotsTimer.Stop();
        IsSlotsSpinning = false;

        double mult = 0;
        if (SlotReel1 == SlotReel2 && SlotReel2 == SlotReel3)
        {
            mult = SlotReel1 switch
            {
                "7️⃣" => 50.0,
                "🪞" => 25.0,
                "💎" => 15.0,
                "🔔" => 10.0,
                "🍀" => 6.0,
                _ => 4.0
            };
        }
        else if (SlotReel1 == SlotReel2 || SlotReel2 == SlotReel3 || SlotReel1 == SlotReel3)
        {
            mult = 1.8;
        }

        double payout = Math.Round(_slotsCurrentWager * mult, 2);
        if (payout > 0)
        {
            if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);
            SlotsStatusText = mult >= 15
                ? $"JACKPOT {mult:0.#}×!! {SlotReel1} {SlotReel2} {SlotReel3} — Won ${payout:N2}!"
                : $"WIN {mult:0.#}×! {SlotReel1} {SlotReel2} {SlotReel3} — Won ${payout:N2}!";
            SlotsStatusColorHex = mult >= 15 ? "#FFD700" : "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else
        {
            SlotsStatusText = $"No match ({SlotReel1} {SlotReel2} {SlotReel3}). Better luck next spin!";
            SlotsStatusColorHex = "#F87171";
        }

        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // ==================== ITEM UPGRADER (VISUAL ICON GRID WITH GAME & RARITY SORT) ====================
    public IReadOnlyList<string> UpgraderMultipliers { get; } = ["1.5× (62% Win)", "2× (47% Win)", "5× (19% Win)", "10× (9.5% Win)"];
    public IReadOnlyList<string> UpgraderGameFilters { get; } = ["All Games", "CS:GO / CS2", "Path of Exile 2", "Minecraft", "Luxury Cars"];
    public IReadOnlyList<string> UpgraderSortModes { get; } = ["Highest Rarity", "Highest Value", "Lowest Value", "Newest First"];

    public ObservableCollection<CaseRolledItem> FilteredUpgraderItems { get; } = [];

    [ObservableProperty] private CaseRolledItem? _selectedUpgraderItem;
    [ObservableProperty] private string _selectedUpgraderMultiplier = "2× (47% Win)";
    [ObservableProperty] private string _selectedUpgraderGameFilter = "All Games";
    [ObservableProperty] private string _selectedUpgraderSortMode = "Highest Rarity";
    [ObservableProperty] private string _upgraderTargetSummary = "Click any item card below to stake it for an upgrade!";
    [ObservableProperty] private double _upgraderRollMeter;
    [ObservableProperty] private string _upgraderResultHeadline = "Pick an item and multiplier — WIN to upgrade into a rarer item, LOSE and the item is consumed!";
    [ObservableProperty] private string _upgraderResultColorHex = "#64748B";

    partial void OnSelectedUpgraderItemChanged(CaseRolledItem? value) => RefreshUpgraderSummary();
    partial void OnSelectedUpgraderMultiplierChanged(string value) => RefreshUpgraderSummary();
    partial void OnSelectedUpgraderGameFilterChanged(string value) => RebuildFilteredUpgraderItems();
    partial void OnSelectedUpgraderSortModeChanged(string value) => RebuildFilteredUpgraderItems();

    [RelayCommand]
    private void SelectUpgraderItem(CaseRolledItem? item)
    {
        if (item is not null)
            SelectedUpgraderItem = item;
    }

    private static string ClassifyItemGame(CaseRolledItem item)
    {
        var c = item.CaseName ?? string.Empty;
        if (c.Contains("PoE", StringComparison.OrdinalIgnoreCase) || c.Contains("Reliquary", StringComparison.OrdinalIgnoreCase))
            return "Path of Exile 2";
        if (c.Contains("Minecraft", StringComparison.OrdinalIgnoreCase))
            return "Minecraft";
        if (c.Contains("Supercar", StringComparison.OrdinalIgnoreCase) || c.Contains("Car", StringComparison.OrdinalIgnoreCase))
            return "Luxury Cars";
        return "CS:GO / CS2";
    }

    private void RebuildFilteredUpgraderItems()
    {
        if (!IsUpgraderViewActive)
            return;

        IEnumerable<CaseRolledItem> q = CaseInventory;

        if (!string.IsNullOrWhiteSpace(SelectedUpgraderGameFilter) && SelectedUpgraderGameFilter != "All Games")
            q = q.Where(i => ClassifyItemGame(i).Equals(SelectedUpgraderGameFilter, StringComparison.OrdinalIgnoreCase));

        q = SelectedUpgraderSortMode switch
        {
            "Highest Value" => q.OrderByDescending(i => i.ValueUsd),
            "Lowest Value" => q.OrderBy(i => i.ValueUsd),
            "Newest First" => q,
            _ => q.OrderByDescending(i => i.RarityRankScore).ThenByDescending(i => i.ValueUsd)
        };

        FilteredUpgraderItems.Clear();
        foreach (var it in q.Take(48))
            FilteredUpgraderItems.Add(it);

        if (SelectedUpgraderItem is null || !CaseInventory.Contains(SelectedUpgraderItem))
            SelectedUpgraderItem = FilteredUpgraderItems.FirstOrDefault();
    }

    private (double Mult, double WinChance) ParseUpgraderMode() => SelectedUpgraderMultiplier switch
    {
        "1.5× (62% Win)" => (1.5, 0.62),
        "5× (19% Win)" => (5.0, 0.19),
        "10× (9.5% Win)" => (10.0, 0.095),
        _ => (2.0, 0.47)
    };

    private void RefreshUpgraderSummary()
    {
        if (SelectedUpgraderItem is null)
        {
            UpgraderTargetSummary = "No item selected. Unbox items in Case Simulator first!";
            return;
        }
        var (mult, chance) = ParseUpgraderMode();
        double targetVal = Math.Round(SelectedUpgraderItem.ValueUsd * mult, 2);
        UpgraderTargetSummary = $"Gambling: {SelectedUpgraderItem.DisplayTitle} ({SelectedUpgraderItem.ValueDisplay})  →  Target Value: ~${targetVal:N2}  ({chance * 100:0.#}% Chance)";
    }

    [RelayCommand]
    private void RollItemUpgrade()
    {
        if (SelectedUpgraderItem is null || IsCaseSpinning) return;
        var source = SelectedUpgraderItem;
        if (!CaseInventory.Remove(source)) return;

        var (mult, chance) = ParseUpgraderMode();
        double roll = _caseRng.NextDouble();
        UpgraderRollMeter = Math.Round(roll * 100.0, 1);

        if (roll < chance)
        {
            double targetVal = Math.Round(source.ValueUsd * mult, 2);
            var upgraded = _caseSimService.RollUpgradedReward(targetVal, _caseRng);
            CaseInventory.Insert(0, upgraded);
            SelectedUpgraderItem = upgraded;
            UpgraderResultHeadline = $"UPGRADE SUCCESS! Rolled {UpgraderRollMeter:0.0}% (< {chance * 100:0.#}%) → {upgraded.DisplayTitle} ({upgraded.ValueDisplay})!";
            UpgraderResultColorHex = upgraded.VariantAccentHex;

            if (upgraded.Item.Rarity == CaseItemRarity.ExceedinglyRare || upgraded.HasSpecialVariant)
            {
                _caseAudio.PlayReveal(upgraded.Item.Rarity, upgraded.Variant);
                if (EnableCelebrationAnimations && CaseShowPopups)
                    GoldItemUnboxedRequested?.Invoke(this, upgraded);
            }
            else
            {
                _caseAudio.PlaySlotWin();
            }
        }
        else
        {
            SelectedUpgraderItem = CaseInventory.FirstOrDefault();
            UpgraderResultHeadline = $"UPGRADE FAILED! Rolled {UpgraderRollMeter:0.0}% (needed < {chance * 100:0.#}%). {source.DisplayTitle} was destroyed.";
            UpgraderResultColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        RefreshCaseKpis();
        RebuildFilteredInventory();
        SaveCaseSimState();
    }

    // ==================== PROFILE & PRESTIGE TITLE SHOP ====================
    public IReadOnlyList<string> ProfileAvatarOptions { get; } = ["⚔", "👑", "💎", "🔥", "⚡", "🏎", "💀", "🌙", "★"];
    public IReadOnlyList<string> ProfileAccentOptions { get; } = ["#F59E0B", "#38BDF8", "#F472B6", "#4ADE80", "#A855F7", "#FF1E56", "#E2E8F0"];

    [ObservableProperty] private string _profileDisplayName = "Exile";
    [ObservableProperty] private string _profileTagline = "Chasing Mirrors & MetaBreaks in Wraeclast";
    [ObservableProperty] private string _profileAvatarBadge = "⚔";
    [ObservableProperty] private string _profileAvatarAccentHex = "#F59E0B";
    [ObservableProperty] private string? _profileCustomAvatarPath;
    [ObservableProperty] private ImageSource? _profileCustomAvatarImage;
    [ObservableProperty] private bool _hasCustomProfileAvatar;
    [ObservableProperty] private string _equippedTitleDisplay = "Exile";
    [ObservableProperty] private string _equippedTitleColorHex = "#94A3B8";
    [ObservableProperty] private bool _isMetaBreakTitleEquipped;
    [ObservableProperty] private bool _isPrestigeTitleEquipped;
    [ObservableProperty] private string _profileShopStatus = "Earn money from Cases & Minigames to unlock prestigious titles!";

    private string _equippedTitleId = "exile";
    private readonly HashSet<string> _ownedTitleIds = new(StringComparer.OrdinalIgnoreCase) { "exile" };

    public ObservableCollection<CaseRolledItem> ProfileTopTrophies { get; } = [];
    public ObservableCollection<ProfileTitleItemVm> PrestigeTitleShopItems { get; } = [];

    private void InitializeProfileAndExtraMinigames(UserProfileState? savedProfile)
    {
        _slotsTimer.Tick += OnSlotsTick;
        BuildPlinkoBoard();
        RebuildFilteredUpgraderItems();

        var prof = savedProfile ?? UserProfileState.Default();
        ProfileDisplayName = string.IsNullOrWhiteSpace(prof.DisplayName) ? "Exile" : prof.DisplayName;
        ProfileTagline = prof.Tagline ?? string.Empty;
        ProfileAvatarBadge = string.IsNullOrWhiteSpace(prof.AvatarBadge) ? "⚔" : prof.AvatarBadge;
        ProfileAvatarAccentHex = string.IsNullOrWhiteSpace(prof.AvatarAccentHex) ? "#F59E0B" : prof.AvatarAccentHex;
        _equippedTitleId = string.IsNullOrWhiteSpace(prof.EquippedTitleId) ? "exile" : prof.EquippedTitleId;
        LoadProfileAvatarFromPath(prof.CustomAvatarPath);

        _ownedTitleIds.Clear();
        _ownedTitleIds.Add("exile");
        if (prof.OwnedTitleIds is not null)
        {
            foreach (var id in prof.OwnedTitleIds)
                _ownedTitleIds.Add(id);
        }

        RefreshTitleShop();
        RefreshProfileTrophies();
    }

    private UserProfileState BuildCurrentProfileState() => new(
        ProfileDisplayName.Trim(),
        ProfileTagline.Trim(),
        ProfileAvatarBadge,
        ProfileAvatarAccentHex,
        _equippedTitleId,
        _ownedTitleIds.ToList(),
        ProfileCustomAvatarPath);

    private void LoadProfileAvatarFromPath(string? path)
    {
        if (!string.IsNullOrWhiteSpace(path) && System.IO.File.Exists(path))
        {
            try
            {
                var bmp = new System.Windows.Media.Imaging.BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.DecodePixelWidth = 180;
                bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();

                ProfileCustomAvatarPath = path;
                ProfileCustomAvatarImage = bmp;
                HasCustomProfileAvatar = true;
                return;
            }
            catch
            {
                // Fall back to icon badge
            }
        }

        ProfileCustomAvatarPath = null;
        ProfileCustomAvatarImage = null;
        HasCustomProfileAvatar = false;
    }

    [RelayCommand]
    private void UploadProfilePicture()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Choose Custom Profile Picture",
            Filter = "Image Files (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp"
        };
        if (dlg.ShowDialog() != true)
            return;

        try
        {
            var dir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PoE2Companion");
            System.IO.Directory.CreateDirectory(dir);

            var ext = System.IO.Path.GetExtension(dlg.FileName);
            if (string.IsNullOrWhiteSpace(ext)) ext = ".png";

            // Remove old saved custom avatar files so disk stays clean
            foreach (var old in System.IO.Directory.GetFiles(dir, "profile_avatar_*"))
            {
                try { System.IO.File.Delete(old); } catch { }
            }

            var destPath = System.IO.Path.Combine(dir, $"profile_avatar_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}{ext}");
            System.IO.File.Copy(dlg.FileName, destPath, overwrite: true);
            LoadProfileAvatarFromPath(destPath);
            ProfileShopStatus = "Custom profile picture uploaded & saved!";
            SaveCaseSimState();
        }
        catch (Exception ex)
        {
            ProfileShopStatus = $"Could not upload image: {ex.Message}";
        }
    }

    [RelayCommand]
    private void ClearProfilePicture()
    {
        LoadProfileAvatarFromPath(null);
        ProfileShopStatus = "Reverted to Avatar Icon badge.";
        SaveCaseSimState();
    }

    private void RefreshProfileTrophies()
    {
        ProfileTopTrophies.Clear();
        var top = CaseInventory
            .OrderByDescending(i => i.RarityRankScore)
            .ThenByDescending(i => i.ValueUsd)
            .Take(6);
        foreach (var item in top)
            ProfileTopTrophies.Add(item);
    }

    private void RefreshTitleShop()
    {
        PrestigeTitleShopItems.Clear();
        var equippedDef = CaseSimulatorService.AllPrestigeTitles.FirstOrDefault(t => t.Id == _equippedTitleId)
            ?? CaseSimulatorService.AllPrestigeTitles[0];
        EquippedTitleDisplay = equippedDef.Title;
        EquippedTitleColorHex = equippedDef.ColorHex;
        IsMetaBreakTitleEquipped = equippedDef.Id.Equals("metabreaker", StringComparison.OrdinalIgnoreCase);
        IsPrestigeTitleEquipped = equippedDef.PriceUsd >= 1_000_000;

        foreach (var t in CaseSimulatorService.AllPrestigeTitles)
        {
            bool owned = _ownedTitleIds.Contains(t.Id);
            bool equipped = t.Id.Equals(_equippedTitleId, StringComparison.OrdinalIgnoreCase);
            string label = equipped ? "Equipped ✓" : owned ? "Equip" : $"Buy ({t.PriceDisplay})";
            PrestigeTitleShopItems.Add(new ProfileTitleItemVm(t, owned, equipped, label));
        }
    }

    [RelayCommand]
    private void SaveProfileCustomization()
    {
        if (string.IsNullOrWhiteSpace(ProfileDisplayName))
            ProfileDisplayName = "Exile";
        ProfileShopStatus = "Profile saved!";
        SaveCaseSimState();
    }

    [RelayCommand]
    private void BuyOrEquipTitle(ProfileTitleItemVm? item)
    {
        if (item is null) return;
        if (_ownedTitleIds.Contains(item.Id))
        {
            _equippedTitleId = item.Id;
            ProfileShopStatus = $"Equipped title: {item.Title}";
            RefreshTitleShop();
            SaveCaseSimState();
            return;
        }

        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < item.Def.PriceUsd)
        {
            ProfileShopStatus = $"Need ${item.Def.PriceUsd:N0} in Wallet to buy '{item.Title}' (Have ${_walletBalanceUsd:N2}).";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(_walletBalanceUsd - item.Def.PriceUsd, 2);

        _ownedTitleIds.Add(item.Id);
        _equippedTitleId = item.Id;
        ProfileShopStatus = $"Purchased & equipped '{item.Title}'!";
        _caseAudio.PlaySlotWin();
        RefreshCaseKpis();
        RefreshTitleShop();
        SaveCaseSimState();
    }

    private bool TryChargeWallet(string wagerText, out double wager, out string error)
    {
        error = string.Empty;
        if (!double.TryParse(wagerText, out wager) || wager <= 0)
        {
            error = "Enter a valid wager above $0.";
            return false;
        }

        wager = Math.Round(wager, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            error = $"Not enough in Wallet (Need ${wager:N2}, Have ${_walletBalanceUsd:N2}).";
            return false;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            _caseTotalSpentUsd = Math.Round(_caseTotalSpentUsd + wager, 2);
            RefreshCaseKpis();
        }
        return true;
    }
}
