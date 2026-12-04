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

public sealed partial class MemoryCardVm : ObservableObject
{
    public int Index { get; init; }
    public string Symbol { get; init; } = string.Empty;
    public string AccentHex { get; init; } = "#38BDF8";

    [ObservableProperty] private bool _isFlipped;
    [ObservableProperty] private bool _isMatched;

    public string DisplayFace => (IsFlipped || IsMatched) ? Symbol : "?";
    public string CardBgHex => IsMatched ? "#163024" : (IsFlipped ? "#252B40" : "#141824");
    public string CardBorderHex => IsMatched ? "#4ADE80" : (IsFlipped ? AccentHex : "#334155");

    partial void OnIsFlippedChanged(bool value)
    {
        OnPropertyChanged(nameof(DisplayFace));
        OnPropertyChanged(nameof(CardBgHex));
        OnPropertyChanged(nameof(CardBorderHex));
    }

    partial void OnIsMatchedChanged(bool value)
    {
        OnPropertyChanged(nameof(DisplayFace));
        OnPropertyChanged(nameof(CardBgHex));
        OnPropertyChanged(nameof(CardBorderHex));
    }
}

public sealed partial class UpgraderCardVm : ObservableObject
{
    public required CaseRolledItem Item { get; init; }
    [ObservableProperty] private bool _isSelected;

    public string BorderHex => IsSelected ? "#FFD700" : Item.VariantAccentHex;
    public string BackgroundHex => IsSelected ? "#2C240E" : "#181C28";
    public string SelectedCheck => IsSelected ? "✓ STAKED" : "";

    partial void OnIsSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(BorderHex));
        OnPropertyChanged(nameof(BackgroundHex));
        OnPropertyChanged(nameof(SelectedCheck));
    }
}

public sealed record LeaderboardRowVm(
    string RankDisplay,
    string DisplayName,
    string EquippedTitle,
    string EquippedTitleColorHex,
    string AvatarBadge,
    string AvatarAccentHex,
    string FriendCode,
    bool IsSelf,
    string NetWorthDisplay,
    string WalletDisplay,
    string CasesOpenedText,
    string GoldsHitText);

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
    [ObservableProperty] private bool _isMemoryViewActive;

    // ==================== MEMORY GAME + LUCK BOOST ====================
    public ObservableCollection<MemoryCardVm> MemoryCards { get; } = [];
    [ObservableProperty] private int _memoryMoves;
    [ObservableProperty] private int _memoryPairsMatched;
    [ObservableProperty] private string _memoryStatusText = "Match all 8 pairs to earn a Cash Bonus + 3-Minute Rare & Variant Luck Boost!";
    [ObservableProperty] private string _memoryStatusColorHex = "#38BDF8";
    [ObservableProperty] private bool _isLuckBoostActive;
    [ObservableProperty] private string _luckBoostBadgeText = string.Empty;

    private double _activeLuckMultiplier = 1.0;
    private DateTimeOffset _luckBoostExpiresUtc = DateTimeOffset.MinValue;
    private readonly DispatcherTimer _luckBoostTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private MemoryCardVm? _memoryFirstPick;
    private bool _memoryInputLocked;

    public double GetActiveLuckMultiplier() =>
        DateTimeOffset.UtcNow < _luckBoostExpiresUtc ? _activeLuckMultiplier : 1.0;

    private void RefreshLuckBoostTicker()
    {
        var rem = _luckBoostExpiresUtc - DateTimeOffset.UtcNow;
        if (rem.TotalSeconds <= 0)
        {
            _activeLuckMultiplier = 1.0;
            IsLuckBoostActive = false;
            LuckBoostBadgeText = string.Empty;
            _luckBoostTimer.Stop();
            return;
        }

        IsLuckBoostActive = true;
        LuckBoostBadgeText = $"🍀 LUCK BOOST {_activeLuckMultiplier:0.0}× ({rem.Minutes:00}:{rem.Seconds:00})";
    }

    [RelayCommand]
    private void StartNewMemoryGame()
    {
        _memoryFirstPick = null;
        _memoryInputLocked = false;
        MemoryMoves = 0;
        MemoryPairsMatched = 0;
        MemoryStatusText = "Flip 2 cards at a time — finish in ≤14 moves for 2.5× Luck Boost!";
        MemoryStatusColorHex = "#38BDF8";

        var pairs = new (string Symbol, string Color)[]
        {
            ("🪞", "#FFD700"), ("💎", "#38BDF8"), ("⚔", "#F97316"), ("🏎", "#EF4444"),
            ("👑", "#FACC15"), ("⚡", "#FF1E56"), ("🔥", "#FB923C"), ("🍀", "#4ADE80")
        };

        var deck = pairs.Concat(pairs).OrderBy(_ => _caseRng.Next()).ToList();
        MemoryCards.Clear();
        for (int i = 0; i < deck.Count; i++)
        {
            MemoryCards.Add(new MemoryCardVm
            {
                Index = i,
                Symbol = deck[i].Symbol,
                AccentHex = deck[i].Color
            });
        }
    }

    [RelayCommand]
    private async Task FlipMemoryCardAsync(MemoryCardVm? card)
    {
        if (card is null || _memoryInputLocked || card.IsFlipped || card.IsMatched)
            return;

        card.IsFlipped = true;
        _caseAudio.PlayReelTick();

        if (_memoryFirstPick is null)
        {
            _memoryFirstPick = card;
            return;
        }

        MemoryMoves++;
        var first = _memoryFirstPick;
        _memoryFirstPick = null;

        if (first.Symbol == card.Symbol)
        {
            first.IsMatched = true;
            card.IsMatched = true;
            MemoryPairsMatched++;
            _caseAudio.PlayPlinkoPeg();

            if (MemoryPairsMatched >= 8)
            {
                double mult = MemoryMoves <= 14 ? 2.5 : (MemoryMoves <= 18 ? 2.0 : 1.6);
                double bonusCash = MemoryMoves <= 14 ? 150.0 : (MemoryMoves <= 18 ? 95.0 : 55.0);
                _activeLuckMultiplier = mult;
                _luckBoostExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(3);
                RefreshLuckBoostTicker();
                _luckBoostTimer.Start();

                if (!IsDevInfiniteMoneyActive)
                    _walletBalanceUsd = Math.Round(_walletBalanceUsd + bonusCash, 2);

                MemoryStatusText = $"CLEARED in {MemoryMoves} moves! +${bonusCash:N2} Wallet & {mult:0.0}× LUCK BOOST active for 3 minutes!";
                MemoryStatusColorHex = "#4ADE80";
                _caseAudio.PlaySlotWin();
                RefreshCaseKpis();
                SaveCaseSimState();
            }
        }
        else
        {
            _memoryInputLocked = true;
            await Task.Delay(580);
            first.IsFlipped = false;
            card.IsFlipped = false;
            _memoryInputLocked = false;
        }
    }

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
    [ObservableProperty] private bool _isBlackjackAnimating;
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
        PlayerCardsDisplay = _bjPlayer.Count == 0 ? "—" : string.Join("   ", _bjPlayer.Select(c => c.Label));
        PlayerScoreText = _bjPlayer.Count == 0 ? "You: —" : $"You: {ComputeBlackjackScore(_bjPlayer)}";

        if (_bjDealer.Count == 0)
        {
            DealerCardsDisplay = "—";
            DealerScoreText = "Dealer: —";
        }
        else if (hideDealerHole && _bjDealer.Count >= 2)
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
    private async Task DealBlackjackAsync()
    {
        if (IsBlackjackRoundActive || IsBlackjackAnimating) return;
        if (!TryChargeWallet(BlackjackWagerText, out double wager, out string err))
        {
            BlackjackStatusText = err;
            BlackjackStatusColorHex = "#EB4B4B";
            return;
        }

        IsBlackjackAnimating = true;
        _bjCurrentWager = wager;
        _bjPlayer.Clear();
        _bjDealer.Clear();
        RefreshBlackjackDisplays(hideDealerHole: true);
        BlackjackStatusText = $"Dealing ${_bjCurrentWager:N2} hand...";
        BlackjackStatusColorHex = "#94A3B8";
        _caseAudio.PlayUnlock();

        // Sequential anticipation deal animation (Player -> Dealer -> Player -> Dealer Hole)
        await Task.Delay(170);
        _bjPlayer.Add(DrawBlackjackCard());
        _caseAudio.PlayReelTick();
        RefreshBlackjackDisplays(hideDealerHole: true);

        await Task.Delay(180);
        _bjDealer.Add(DrawBlackjackCard());
        _caseAudio.PlayReelTick();
        RefreshBlackjackDisplays(hideDealerHole: true);

        await Task.Delay(180);
        _bjPlayer.Add(DrawBlackjackCard());
        _caseAudio.PlayReelTick();
        RefreshBlackjackDisplays(hideDealerHole: true);

        await Task.Delay(190);
        _bjDealer.Add(DrawBlackjackCard());
        _caseAudio.PlayReelTick();
        RefreshBlackjackDisplays(hideDealerHole: true);

        IsBlackjackAnimating = false;

        int pScore = ComputeBlackjackScore(_bjPlayer);
        if (pScore == 21)
        {
            await Task.Delay(220);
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
        BlackjackStatusText = $"Wager: ${_bjCurrentWager:N2} — Hit, Stand, or Double Down.";
        BlackjackStatusColorHex = "#60A5FA";
    }

    [RelayCommand]
    private async Task HitBlackjackAsync()
    {
        if (!IsBlackjackRoundActive || IsBlackjackAnimating) return;
        IsBlackjackAnimating = true;
        await Task.Delay(150);
        _bjPlayer.Add(DrawBlackjackCard());
        _caseAudio.PlayReelTick();
        int pScore = ComputeBlackjackScore(_bjPlayer);
        RefreshBlackjackDisplays(hideDealerHole: true);
        IsBlackjackAnimating = false;

        if (pScore > 21)
        {
            IsBlackjackRoundActive = false;
            await Task.Delay(200);
            RefreshBlackjackDisplays(hideDealerHole: false);
            BlackjackStatusText = $"BUST ({pScore})! Lost ${_bjCurrentWager:N2}.";
            BlackjackStatusColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
            SaveCaseSimState();
        }
        else if (pScore == 21)
        {
            await StandBlackjackAsync();
        }
    }

    [RelayCommand]
    private async Task DoubleDownBlackjackAsync()
    {
        if (!IsBlackjackRoundActive || IsBlackjackAnimating) return;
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

        IsBlackjackAnimating = true;
        BlackjackStatusText = $"Doubling down for ${_bjCurrentWager:N2}...";
        await Task.Delay(240);
        _bjPlayer.Add(DrawBlackjackCard());
        _caseAudio.PlayReelTick();
        RefreshBlackjackDisplays(hideDealerHole: true);
        IsBlackjackAnimating = false;

        if (ComputeBlackjackScore(_bjPlayer) > 21)
        {
            IsBlackjackRoundActive = false;
            await Task.Delay(220);
            RefreshBlackjackDisplays(hideDealerHole: false);
            BlackjackStatusText = $"DOUBLE BUST ({ComputeBlackjackScore(_bjPlayer)})! Lost ${_bjCurrentWager:N2}.";
            BlackjackStatusColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
            SaveCaseSimState();
            return;
        }
        await StandBlackjackAsync();
    }

    [RelayCommand]
    private async Task StandBlackjackAsync()
    {
        if (!IsBlackjackRoundActive || IsBlackjackAnimating) return;
        IsBlackjackRoundActive = false;
        IsBlackjackAnimating = true;

        BlackjackStatusText = "Dealer revealing hole card...";
        BlackjackStatusColorHex = "#FACC15";
        await Task.Delay(280);
        RefreshBlackjackDisplays(hideDealerHole: false);
        _caseAudio.PlayReelTick();

        while (ComputeBlackjackScore(_bjDealer) < 17)
        {
            await Task.Delay(340);
            _bjDealer.Add(DrawBlackjackCard());
            _caseAudio.PlayReelTick();
            RefreshBlackjackDisplays(hideDealerHole: false);
        }

        IsBlackjackAnimating = false;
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
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // ==================== SLOTS (STAGGERED ANTICIPATION REEL LOCKS) ====================
    private static readonly string[] SlotSymbols = ["🍒", "🍀", "🔔", "💎", "🪞", "7️⃣"];
    [ObservableProperty] private string _slotsWagerText = "20";
    [ObservableProperty] private string _slotReel1 = "7️⃣";
    [ObservableProperty] private string _slotReel2 = "🪞";
    [ObservableProperty] private string _slotReel3 = "💎";
    [ObservableProperty] private string _slotReel1BorderHex = "#334155";
    [ObservableProperty] private string _slotReel2BorderHex = "#334155";
    [ObservableProperty] private string _slotReel3BorderHex = "#334155";
    [ObservableProperty] private bool _isSlotsSpinning;
    [ObservableProperty] private string _slotsStatusText = "Triple 7️⃣ = 50× · Triple 🪞 = 25× · Triple 💎 = 15× · Any Pair = 1.8×!";
    [ObservableProperty] private string _slotsStatusColorHex = "#64748B";

    private readonly DispatcherTimer _slotsTimer = new() { Interval = TimeSpan.FromMilliseconds(58) };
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
        SlotReel1BorderHex = "#38BDF8";
        SlotReel2BorderHex = "#38BDF8";
        SlotReel3BorderHex = "#38BDF8";
        SlotsStatusText = $"Spinning (${wager:N2})...";
        SlotsStatusColorHex = "#94A3B8";
        _caseAudio.PlayUnlock();
        _slotsTimer.Interval = TimeSpan.FromMilliseconds(55);
        _slotsTimer.Start();
    }

    private void OnSlotsTick(object? sender, EventArgs e)
    {
        _slotsTicks++;
        if (_slotsTicks <= 12)
        {
            SlotReel1 = SlotSymbols[_caseRng.Next(SlotSymbols.Length)];
            if (_slotsTicks == 12)
            {
                SlotReel1BorderHex = "#FFD700";
                _caseAudio.PlayPlinkoPeg();
            }
        }
        if (_slotsTicks <= 21)
        {
            SlotReel2 = SlotSymbols[_caseRng.Next(SlotSymbols.Length)];
            if (_slotsTicks == 21)
            {
                SlotReel2BorderHex = "#FFD700";
                _caseAudio.PlayPlinkoPeg();
                // Extra nail-biting slowdown on Reel 3 if Reels 1 & 2 already match!
                _slotsTimer.Interval = TimeSpan.FromMilliseconds(SlotReel1 == SlotReel2 ? 125 : 85);
            }
        }
        if (_slotsTicks <= 30)
        {
            SlotReel3 = SlotSymbols[_caseRng.Next(SlotSymbols.Length)];
            if (_slotsTicks == 30)
            {
                SlotReel3BorderHex = "#FFD700";
                _caseAudio.PlayPlinkoPeg();
            }
        }

        if (_slotsTicks != 12 && _slotsTicks != 21 && _slotsTicks != 30)
            _caseAudio.PlayReelTick();

        if (_slotsTicks < 30) return;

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
            SlotReel1BorderHex = SlotReel2BorderHex = SlotReel3BorderHex = mult >= 15 ? "#FFD700" : "#4ADE80";
            SlotsStatusText = mult >= 15
                ? $"JACKPOT {mult:0.#}×!! {SlotReel1} {SlotReel2} {SlotReel3} — Won ${payout:N2}!"
                : $"WIN {mult:0.#}×! {SlotReel1} {SlotReel2} {SlotReel3} — Won ${payout:N2}!";
            SlotsStatusColorHex = mult >= 15 ? "#FFD700" : "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else
        {
            SlotReel1BorderHex = SlotReel2BorderHex = SlotReel3BorderHex = "#475569";
            SlotsStatusText = $"No match ({SlotReel1} {SlotReel2} {SlotReel3}). Better luck next spin!";
            SlotsStatusColorHex = "#F87171";
        }

        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // ==================== MULTI-ITEM RARITY-SCALED ANIMATED UPGRADER ====================
    public IReadOnlyList<string> UpgraderMultipliers { get; } = ["1.5× Base (62%)", "2× Base (46%)", "3× Base (30%)", "5× Base (18%)", "10× Base (9%)"];
    public IReadOnlyList<string> UpgraderGameFilters { get; } = ["All Games", "CS:GO / CS2", "Path of Exile 2", "Minecraft", "Luxury Cars"];
    public IReadOnlyList<string> UpgraderSortModes { get; } = ["Highest Rarity", "Highest Value", "Lowest Value", "Newest First"];

    public ObservableCollection<UpgraderCardVm> FilteredUpgraderItems { get; } = [];
    private readonly List<CaseRolledItem> _selectedUpgraderItems = [];

    [ObservableProperty] private string _selectedUpgraderMultiplier = "2× Base (46%)";
    [ObservableProperty] private string _selectedUpgraderGameFilter = "All Games";
    [ObservableProperty] private string _selectedUpgraderSortMode = "Highest Rarity";
    [ObservableProperty] private string _upgraderTargetSummary = "Click 1 or more item cards below to stake them together!";
    [ObservableProperty] private double _upgraderRollMeter;
    [ObservableProperty] private double _upgraderWinZonePercent = 46.0;
    [ObservableProperty] private bool _isUpgraderRolling;
    [ObservableProperty] private string _upgraderResultHeadline = "Select 1 or multiple items (e.g. 5 items at once) — higher rarity items have tougher odds!";
    [ObservableProperty] private string _upgraderResultColorHex = "#64748B";

    private readonly Stopwatch _upgraderStopwatch = new();
    private bool _isUpgraderRenderHooked;
    private double _upgraderPendingRollPercent;
    private double _upgraderPendingChancePercent;
    private double _upgraderPendingTargetValue;
    private int _upgraderPendingItemCount;
    private int _upgraderLastTickStep = -1;

    partial void OnSelectedUpgraderMultiplierChanged(string value) => RefreshUpgraderSummary();
    partial void OnSelectedUpgraderGameFilterChanged(string value) => RebuildFilteredUpgraderItems();
    partial void OnSelectedUpgraderSortModeChanged(string value) => RebuildFilteredUpgraderItems();

    [RelayCommand]
    private void ToggleUpgraderItemSelection(UpgraderCardVm? card)
    {
        if (card is null || IsUpgraderRolling) return;
        if (card.IsSelected)
        {
            card.IsSelected = false;
            _selectedUpgraderItems.Remove(card.Item);
        }
        else
        {
            card.IsSelected = true;
            if (!_selectedUpgraderItems.Contains(card.Item))
                _selectedUpgraderItems.Add(card.Item);
        }
        RefreshUpgraderSummary();
    }

    [RelayCommand]
    private void ClearUpgraderSelection()
    {
        if (IsUpgraderRolling) return;
        _selectedUpgraderItems.Clear();
        foreach (var c in FilteredUpgraderItems)
            c.IsSelected = false;
        RefreshUpgraderSummary();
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

        // Prune any selected items no longer in inventory
        _selectedUpgraderItems.RemoveAll(i => !CaseInventory.Contains(i));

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
        {
            FilteredUpgraderItems.Add(new UpgraderCardVm
            {
                Item = it,
                IsSelected = _selectedUpgraderItems.Contains(it)
            });
        }

        RefreshUpgraderSummary();
    }

    private (double Mult, double BaseChance) ParseUpgraderMode() => SelectedUpgraderMultiplier switch
    {
        "1.5× Base (62%)" => (1.5, 0.62),
        "3× Base (30%)" => (3.0, 0.30),
        "5× Base (18%)" => (5.0, 0.18),
        "10× Base (9%)" => (10.0, 0.09),
        _ => (2.0, 0.46)
    };

    private (double Mult, double EffectiveChance, double RarityPenalty) ComputeEffectiveUpgraderOdds()
    {
        var (mult, baseChance) = ParseUpgraderMode();
        if (_selectedUpgraderItems.Count == 0)
            return (mult, baseChance, 0.0);

        // Higher rarity & special variants progressively reduce upgrade odds!
        var highestRarity = _selectedUpgraderItems.Max(i => i.Item.Rarity);
        double rarityPenalty = highestRarity switch
        {
            CaseItemRarity.ExceedinglyRare => 0.22,
            CaseItemRarity.Covert => 0.15,
            CaseItemRarity.Classified => 0.09,
            CaseItemRarity.Restricted => 0.04,
            _ => 0.0
        };

        int maxVariants = _selectedUpgraderItems.Max(i => i.AllVariants.Count);
        bool hasMeta = _selectedUpgraderItems.Any(i => i.IsMetaBreak);
        double variantPenalty = hasMeta ? 0.15 : (maxVariants * 0.06);

        double totalPenalty = rarityPenalty + variantPenalty;
        double effective = Math.Clamp(baseChance - totalPenalty, 0.03, 0.85);
        return (mult, effective, totalPenalty);
    }

    private void RefreshUpgraderSummary()
    {
        var (mult, effective, penalty) = ComputeEffectiveUpgraderOdds();
        UpgraderWinZonePercent = Math.Round(effective * 100.0, 1);

        if (_selectedUpgraderItems.Count == 0)
        {
            UpgraderTargetSummary = "Click 1 or more item cards below to stake them together (higher rarity = tougher odds)!";
            return;
        }

        double totalStake = Math.Round(_selectedUpgraderItems.Sum(i => i.ValueUsd), 2);
        double targetVal = Math.Round(totalStake * mult, 2);
        string penText = penalty > 0 ? $" (Rarity Penalty -{penalty * 100:0.#}%)" : "";
        UpgraderTargetSummary = $"Staking {_selectedUpgraderItems.Count} item(s) (${totalStake:N2}) → Target ~${targetVal:N2}  |  Win Chance: {effective * 100:0.#}%{penText}";
    }

    [RelayCommand]
    private void RollItemUpgrade()
    {
        if (IsUpgraderRolling || IsCaseSpinning || _selectedUpgraderItems.Count == 0) return;

        var staked = _selectedUpgraderItems.Where(i => CaseInventory.Contains(i)).ToList();
        if (staked.Count == 0) return;

        var (mult, effectiveChance, _) = ComputeEffectiveUpgraderOdds();
        double totalStake = staked.Sum(i => i.ValueUsd);

        foreach (var item in staked)
            CaseInventory.Remove(item);
        _selectedUpgraderItems.Clear();

        _upgraderPendingTargetValue = Math.Round(totalStake * mult, 2);
        _upgraderPendingItemCount = staked.Count;
        _upgraderPendingChancePercent = Math.Round(effectiveChance * 100.0, 1);
        _upgraderPendingRollPercent = Math.Round(_caseRng.NextDouble() * 100.0, 1);
        _upgraderLastTickStep = -1;

        IsUpgraderRolling = true;
        UpgraderRollMeter = 0;
        UpgraderResultHeadline = $"Rolling upgrade for {staked.Count} item(s) (${totalStake:N2} → ~${_upgraderPendingTargetValue:N2}) — Need < {_upgraderPendingChancePercent:0.#}%...";
        UpgraderResultColorHex = "#94A3B8";
        _caseAudio.PlayUnlock();

        _upgraderStopwatch.Restart();
        if (!_isUpgraderRenderHooked)
        {
            CompositionTarget.Rendering += OnUpgraderRenderFrame;
            _isUpgraderRenderHooked = true;
        }
    }

    private void OnUpgraderRenderFrame(object? sender, EventArgs e)
    {
        const double duration = 1.75;
        double elapsed = _upgraderStopwatch.Elapsed.TotalSeconds;
        double t = Math.Clamp(elapsed / duration, 0.0, 1.0);
        double eased = 1.0 - Math.Pow(1.0 - t, 3.6);

        // Sweep across 200% (wraps smoothly around 0..100%) before locking onto the exact rolled percent
        double totalTravel = 200.0 + _upgraderPendingRollPercent;
        double pos = (eased * totalTravel) % 100.0;
        if (t >= 1.0) pos = _upgraderPendingRollPercent;
        UpgraderRollMeter = Math.Round(pos, 1);

        int tickStep = (int)Math.Floor((eased * totalTravel) / 7.5);
        if (tickStep != _upgraderLastTickStep && t < 0.98)
        {
            _upgraderLastTickStep = tickStep;
            _caseAudio.PlayReelTick();
        }

        if (t >= 1.0)
        {
            StopUpgraderRenderLoop();
            IsUpgraderRolling = false;

            if (_upgraderPendingRollPercent < _upgraderPendingChancePercent)
            {
                var upgraded = _caseSimService.RollUpgradedReward(_upgraderPendingTargetValue, _caseRng);
                CaseInventory.Insert(0, upgraded);
                UpgraderResultHeadline = $"UPGRADE SUCCESS! Rolled {_upgraderPendingRollPercent:0.0}% (< {_upgraderPendingChancePercent:0.#}%) → {upgraded.DisplayTitle} ({upgraded.ValueDisplay})!";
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
                UpgraderResultHeadline = $"UPGRADE FAILED! Rolled {_upgraderPendingRollPercent:0.0}% (needed < {_upgraderPendingChancePercent:0.#}%). {_upgraderPendingItemCount} staked item(s) destroyed.";
                UpgraderResultColorHex = "#F87171";
                _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
            }

            RefreshCaseKpis();
            RebuildFilteredInventory();
            RebuildFilteredUpgraderItems();
            SaveCaseSimState();
        }
    }

    private void StopUpgraderRenderLoop()
    {
        if (_isUpgraderRenderHooked)
        {
            CompositionTarget.Rendering -= OnUpgraderRenderFrame;
            _isUpgraderRenderHooked = false;
        }
        _upgraderStopwatch.Stop();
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
    private string _myFriendCode = string.Empty;
    private readonly List<FriendProfileEntry> _friends = [];

    [ObservableProperty] private string _myFriendCodeDisplay = string.Empty;
    [ObservableProperty] private string _addFriendCodeInput = string.Empty;
    [ObservableProperty] private string _friendsStatusText = "Copy your Share Code to send to friends, or paste theirs to compare on the Leaderboard!";
    [ObservableProperty] private string _selectedLeaderboardSort = "Net Worth";

    public IReadOnlyList<string> LeaderboardSortOptions { get; } = ["Net Worth", "Wallet", "Cases Opened", "★ Golds"];

    public ObservableCollection<CaseRolledItem> ProfileTopTrophies { get; } = [];
    public ObservableCollection<ProfileTitleItemVm> PrestigeTitleShopItems { get; } = [];
    public ObservableCollection<LeaderboardRowVm> FriendsLeaderboard { get; } = [];

    partial void OnSelectedLeaderboardSortChanged(string value) => RefreshFriendsLeaderboard();

    private void InitializeProfileAndExtraMinigames(UserProfileState? savedProfile)
    {
        _slotsTimer.Tick += OnSlotsTick;
        _luckBoostTimer.Tick += (_, _) => RefreshLuckBoostTicker();
        BuildPlinkoBoard();
        StartNewMemoryGame();
        RebuildFilteredUpgraderItems();

        var prof = savedProfile ?? UserProfileState.Default();
        ProfileDisplayName = string.IsNullOrWhiteSpace(prof.DisplayName) ? "Exile" : prof.DisplayName;
        ProfileTagline = prof.Tagline ?? string.Empty;
        ProfileAvatarBadge = string.IsNullOrWhiteSpace(prof.AvatarBadge) ? "⚔" : prof.AvatarBadge;
        ProfileAvatarAccentHex = string.IsNullOrWhiteSpace(prof.AvatarAccentHex) ? "#F59E0B" : prof.AvatarAccentHex;
        _equippedTitleId = string.IsNullOrWhiteSpace(prof.EquippedTitleId) ? "exile" : prof.EquippedTitleId;
        LoadProfileAvatarFromPath(prof.CustomAvatarPath);

        _myFriendCode = string.IsNullOrWhiteSpace(prof.FriendCode)
            ? CaseSimulatorService.GenerateFriendCode(_caseRng)
            : prof.FriendCode;
        MyFriendCodeDisplay = _myFriendCode;

        _friends.Clear();
        if (prof.Friends is not null)
            _friends.AddRange(prof.Friends);

        _ownedTitleIds.Clear();
        _ownedTitleIds.Add("exile");
        if (prof.OwnedTitleIds is not null)
        {
            foreach (var id in prof.OwnedTitleIds)
                _ownedTitleIds.Add(id);
        }

        RefreshTitleShop();
        RefreshProfileTrophies();
        RefreshFriendsLeaderboard();
    }

    private UserProfileState BuildCurrentProfileState() => new(
        ProfileDisplayName.Trim(),
        ProfileTagline.Trim(),
        ProfileAvatarBadge,
        ProfileAvatarAccentHex,
        _equippedTitleId,
        _ownedTitleIds.ToList(),
        ProfileCustomAvatarPath,
        _myFriendCode,
        _friends.ToList());

    private FriendProfileEntry BuildSelfFriendEntry()
    {
        double invVal = Math.Round(CaseInventory.Sum(i => i.ValueUsd), 2);
        double netWorth = Math.Round(_walletBalanceUsd + invVal, 2);
        return new FriendProfileEntry(
            _myFriendCode,
            string.IsNullOrWhiteSpace(ProfileDisplayName) ? "Exile" : ProfileDisplayName.Trim(),
            EquippedTitleDisplay,
            EquippedTitleColorHex,
            ProfileAvatarBadge,
            ProfileAvatarAccentHex,
            Math.Round(_walletBalanceUsd, 2),
            invVal,
            netWorth,
            _casesOpenedCount,
            _caseGoldsHitCount,
            DateTimeOffset.UtcNow);
    }

    private void RefreshFriendsLeaderboard()
    {
        FriendsLeaderboard.Clear();
        var self = BuildSelfFriendEntry();
        var entries = new List<(FriendProfileEntry Entry, bool IsSelf)> { (self, true) };
        foreach (var f in _friends)
        {
            if (!f.FriendCode.Equals(_myFriendCode, StringComparison.OrdinalIgnoreCase))
                entries.Add((f, false));
        }

        var ordered = SelectedLeaderboardSort switch
        {
            "Wallet" => entries.OrderByDescending(x => x.Entry.WalletBalanceUsd),
            "Cases Opened" => entries.OrderByDescending(x => x.Entry.CasesOpenedCount),
            "★ Golds" => entries.OrderByDescending(x => x.Entry.GoldsHitCount).ThenByDescending(x => x.Entry.NetWorthUsd),
            _ => entries.OrderByDescending(x => x.Entry.NetWorthUsd)
        };

        int rank = 1;
        foreach (var (e, isSelf) in ordered)
        {
            string rankStr = rank switch
            {
                1 => "#1 🥇",
                2 => "#2 🥈",
                3 => "#3 🥉",
                _ => $"#{rank}"
            };
            FriendsLeaderboard.Add(new LeaderboardRowVm(
                rankStr,
                isSelf ? $"{e.DisplayName} (You)" : e.DisplayName,
                e.EquippedTitle,
                e.EquippedTitleColorHex,
                e.AvatarBadge,
                e.AvatarAccentHex,
                e.FriendCode,
                isSelf,
                $"${e.NetWorthUsd:N2}",
                $"${e.WalletBalanceUsd:N2}",
                $"{e.CasesOpenedCount:N0} cases",
                $"★ {e.GoldsHitCount}"));
            rank++;
        }
    }

    [RelayCommand]
    private void CopyMyFriendShareCode()
    {
        try
        {
            var code = CaseSimulatorService.EncodeFriendShareCode(BuildSelfFriendEntry());
            System.Windows.Clipboard.SetText(code);
            FriendsStatusText = $"Copied your live Friend Share Code ({_myFriendCode})! Send it to friends so they can add/update you on their Leaderboard.";
        }
        catch (Exception ex)
        {
            FriendsStatusText = $"Could not copy share code: {ex.Message}";
        }
    }

    [RelayCommand]
    private void AddOrUpdateFriend()
    {
        if (!CaseSimulatorService.TryDecodeFriendShareCode(AddFriendCodeInput, out var friend) || friend is null)
        {
            FriendsStatusText = "Invalid Friend Share Code. Ask your friend to click 'Copy Share Code' in their Profile tab (starts with POE2F1:).";
            return;
        }

        if (friend.FriendCode.Equals(_myFriendCode, StringComparison.OrdinalIgnoreCase))
        {
            FriendsStatusText = "That's your own Friend Code — you're already on your Leaderboard!";
            return;
        }

        int existingIdx = _friends.FindIndex(f => f.FriendCode.Equals(friend.FriendCode, StringComparison.OrdinalIgnoreCase));
        if (existingIdx >= 0)
        {
            _friends[existingIdx] = friend;
            FriendsStatusText = $"Updated friend '{friend.DisplayName}' ({friend.FriendCode}) on your Leaderboard!";
        }
        else
        {
            _friends.Add(friend);
            FriendsStatusText = $"Added friend '{friend.DisplayName}' ({friend.FriendCode}) to your Leaderboard!";
        }

        AddFriendCodeInput = string.Empty;
        RefreshFriendsLeaderboard();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void RemoveFriend(LeaderboardRowVm? row)
    {
        if (row is null || row.IsSelf) return;
        int removed = _friends.RemoveAll(f => f.FriendCode.Equals(row.FriendCode, StringComparison.OrdinalIgnoreCase));
        if (removed > 0)
        {
            FriendsStatusText = $"Removed '{row.DisplayName}' from your Friends list.";
            RefreshFriendsLeaderboard();
            SaveCaseSimState();
        }
    }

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
