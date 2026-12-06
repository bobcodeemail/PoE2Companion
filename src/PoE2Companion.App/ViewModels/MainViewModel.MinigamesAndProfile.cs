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

public sealed partial class PlinkoBallVm : ObservableObject
{
    [ObservableProperty] private double _x = 232;
    [ObservableProperty] private double _y = 0;
    public string FillHex { get; init; } = "#FFD700";

    internal List<(double X, double Y, int PegIdx)> Waypoints { get; } = [];
    internal int FinalBucketIndex { get; set; }
    internal int LastBounceSegment { get; set; } = -1;
    internal double DelaySeconds { get; set; }
    internal bool Completed { get; set; }
}

public sealed record BlackjackCardVm(
    string Rank,
    string Suit,
    bool IsFaceDown)
{
    public bool IsRed => !IsFaceDown && (Suit == "♥" || Suit == "♦");
    public string TextColorHex => IsFaceDown ? "#FFD700" : (IsRed ? "#EF4444" : "#1E293B");
    public string CardBgHex => IsFaceDown ? "#1E1B4B" : "#F8FAFC";
    public string CardBorderHex => IsFaceDown ? "#FFD700" : (IsRed ? "#FCA5A5" : "#CBD5E1");
    public string CornerText => IsFaceDown ? "★" : Rank;
    public string CenterSuit => IsFaceDown ? "❖" : Suit;
}

public sealed record RpgUpgradeItemVm(
    string Id,
    string Name,
    string Description,
    int Level,
    int MaxLevel,
    double NextCostUsd,
    string CurrentBonusText,
    string ColorHex)
{
    public bool IsMaxed => Level >= MaxLevel;
    public bool CanBuy => !IsMaxed;
    public string LevelDisplay => $"Lv {Level} / {MaxLevel}";
    public string ButtonLabel => IsMaxed ? "MAXED ✓" : $"Upgrade ({ProfileTitleDefinition.FormatCompactUsd(NextCostUsd)})";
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
    string GoldsHitText,
    string TotalEarnedDisplay = "$0.00",
    string ResetsDisplay = "0",
    string AscensionsDisplay = "0 / 30",
    string? EmblemImageUri = null)
{
    public bool HasEmblem => !string.IsNullOrWhiteSpace(EmblemImageUri);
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
    public string ActionLabel => ActionButtonLabel;
    public int TierRank => GetTierRank(Id, Def.PriceUsd, Def.DiamondPrice);
    public bool ShowFlair => !Def.HasBannerImage;
    public bool ShowPlainTitle => Def.HasBannerImage;

    public static int GetTierRank(string id, double priceUsd, int diamondPrice = 0)
    {
        if (diamondPrice > 0) return diamondPrice >= 30 ? 6 : 5;
        if (id.StartsWith("asc_", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(id.AsSpan(4), out int ascension))
        {
            return ascension switch
            {
                >= 18 => 6,
                >= 15 => 5,
                >= 11 => 4,
                >= 7 => 3,
                >= 4 => 2,
                _ => 1
            };
        }

        return priceUsd switch
        {
            <= 0 => 0,
            < 50_000 => 1,
            < 1_500_000 => 2,
            < 7_500_000 => 3,
            < 100_000_000_000 => 4,
            < 1_000_000_000_000 => 5,
            _ => 6
        };
    }

    public static string GetTierLabel(int tierRank) => tierRank switch
    {
        0 => "STARTER",
        1 => "RARE",
        2 => "EPIC",
        3 => "LEGENDARY",
        4 => "MYTHIC",
        5 => "TRANSCENDENT",
        _ => "APEX"
    };

    public string TierLabel => GetTierLabel(TierRank);
    public string PriceDisplay => IsOwned ? (IsEquipped ? "EQUIPPED" : "OWNED") : Def.PriceDisplay;
}

public sealed partial class MainViewModel
{
    // Equipped title data for the animated TitleFlairControl in the top bar & profile chips
    [ObservableProperty] private string _equippedTitleFlairId = "exile";
    [ObservableProperty] private double _equippedTitleFlairPriceUsd;
    [ObservableProperty] private int _equippedTitleFlairDiamondPrice;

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
    private readonly DispatcherTimer _liveEventTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Random _liveEventRng = new();
    private DateTimeOffset _nextLiveEventUtc = DateTimeOffset.UtcNow.AddMinutes(5);
    private DateTimeOffset _liveEventEndsUtc = DateTimeOffset.MinValue;
    private string _liveEventType = string.Empty;
    private double _liveEventMultiplier = 1.0;
    [ObservableProperty] private string _liveEventNameText = "Next event in";
    [ObservableProperty] private string _liveEventTimerText = "05:00";
    [ObservableProperty] private bool _isLiveEventActive;
    private MemoryCardVm? _memoryFirstPick;
    private bool _memoryInputLocked;

    public double GetActiveLuckMultiplier() =>
        DateTimeOffset.UtcNow < _luckBoostExpiresUtc ? _activeLuckMultiplier : 1.0;

    private double GetLiveEventMultiplier(string type) => IsLiveEventActive && _liveEventType == type ? Math.Min(10.0, _liveEventMultiplier * _rpgUpgrades.EventPowerMultiplier) : 1.0;

    private void OnLiveEventTimerTick(object? sender, EventArgs e)
    {
        var now = DateTimeOffset.UtcNow;
        if (IsLiveEventActive && now >= _liveEventEndsUtc)
        {
            IsLiveEventActive = false; _liveEventType = string.Empty; _liveEventMultiplier = 1.0;
            LiveEventNameText = "Next event in";
        }
        if (!IsLiveEventActive && now >= _nextLiveEventUtc)
        {
            string[] types = ["Luck", "Variant Chance", "Sell Value", "Minigame Luck"];
            _liveEventType = types[_liveEventRng.Next(types.Length)];
            _liveEventMultiplier = _liveEventRng.Next(2, 11);
            IsLiveEventActive = true; _liveEventEndsUtc = now.AddMinutes(2); _nextLiveEventUtc = now.AddMinutes(5);
            LiveEventNameText = $"⚡ {_liveEventType.ToUpperInvariant()} · {_liveEventMultiplier:0}×";
        }
        var remaining = (IsLiveEventActive ? _liveEventEndsUtc : _nextLiveEventUtc) - now;
        LiveEventTimerText = $"{Math.Max(0, (int)remaining.TotalMinutes):00}:{Math.Max(0, remaining.Seconds):00}";
        RefreshActiveBuffsSummary();
    }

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
        RefreshActiveBuffsSummary();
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

    // ==================== PLINKO (SYMMETRICAL 8-ROW PYRAMID + UP TO 10 BALLS AT ONCE) ====================
    public IReadOnlyList<string> PlinkoRiskModes { get; } = ["Low", "Medium", "High", "Max"];
    public IReadOnlyList<int> AvailablePlinkoBallCounts { get; } = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public ObservableCollection<PlinkoPegVm> PlinkoPegs { get; } = [];
    public ObservableCollection<PlinkoBucketVm> PlinkoBuckets { get; } = [];
    public ObservableCollection<PlinkoBallVm> ActivePlinkoBalls { get; } = [];

    [ObservableProperty] private string _selectedPlinkoRisk = "Medium";
    [ObservableProperty] private int _selectedPlinkoBallCount = 1;
    [ObservableProperty] private string _plinkoWagerText = "25";
    [ObservableProperty] private bool _isPlinkoDropping;
    [ObservableProperty] private string _plinkoStatusText = "Choose risk, wager & up to 10 balls, then drop them through 8 symmetrical rows of pegs!";
    [ObservableProperty] private string _plinkoStatusColorHex = "#64748B";
    public ObservableCollection<string> PlinkoRecentDrops { get; } = [];

    private readonly Stopwatch _plinkoStopwatch = new();
    private bool _isPlinkoRenderHooked;
    private double _plinkoWagerPerBall;
    private const double PlinkoSegmentSeconds = 0.145;
    private static readonly string[] PlinkoBallColors = ["#FFD700", "#38E8FF", "#F472B6", "#4ADE80", "#FB923C"];

    private double[] GetPlinkoMultipliers() => SelectedPlinkoRisk switch
    {
        "Low" => [3.2, 1.7, 1.1, 0.8, 0.5, 0.8, 1.1, 1.7, 3.2],
        "High" => [22.0, 4.0, 1.2, 0.2, 0.1, 0.2, 1.2, 4.0, 22.0],
        "Max" => [28.0, 5.0, 1.0, 0.0, 0.0, 0.0, 1.0, 5.0, 28.0],
        _ => [8.0, 2.5, 1.2, 0.5, 0.2, 0.5, 1.2, 2.5, 8.0]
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
        if (!double.TryParse(PlinkoWagerText, out double wagerPerBall) || wagerPerBall <= 0)
        {
            PlinkoStatusText = "Enter a valid wager per ball above $0.";
            PlinkoStatusColorHex = "#EB4B4B";
            return;
        }

        int ballCount = Math.Clamp(SelectedPlinkoBallCount, 1, 10);
        wagerPerBall = Math.Round(wagerPerBall, 2);
        double totalWager = Math.Round(wagerPerBall * ballCount, 2);

        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < totalWager)
        {
            PlinkoStatusText = $"Not enough in Wallet for {ballCount}× ${wagerPerBall:N2} (Need ${totalWager:N2}, Have ${_walletBalanceUsd:N2}).";
            PlinkoStatusColorHex = "#EB4B4B";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - totalWager), 2);
            _caseTotalSpentUsd = Math.Round(_caseTotalSpentUsd + totalWager, 2);
            RefreshCaseKpis();
        }

        foreach (var p in PlinkoPegs) p.IsLit = false;
        foreach (var b in PlinkoBuckets) b.IsHit = false;

        _plinkoWagerPerBall = wagerPerBall;
        ActivePlinkoBalls.Clear();

        const double centerX = 240.0;
        const double colGap = 44.0;
        const double rowGap = 25.0;
        const double topY = 26.0;

        for (int bIdx = 0; bIdx < ballCount; bIdx++)
        {
            var ball = new PlinkoBallVm
            {
                X = centerX - 8.0,
                Y = 0,
                FillHex = PlinkoBallColors[bIdx % PlinkoBallColors.Length],
                DelaySeconds = bIdx * 0.14
            };

            ball.Waypoints.Add((centerX, 6.0, -1));
            int rightCount = 0;

            for (int r = 0; r < 8; r++)
            {
                // Subtle inward bias toward lower-payout center buckets
                double centerBias = rightCount > (r / 2.0) ? 0.42 : (rightCount < (r / 2.0) ? 0.58 : 0.50);
                int dir = _caseRng.NextDouble() < centerBias ? 1 : 0;
                int pegStartIndex = (r * (r + 5)) / 2;
                int pegIdx = pegStartIndex + rightCount + 1;
                double pegX = centerX + ((rightCount + 1) - (r + 2) / 2.0) * colGap;
                double pegY = topY + r * rowGap;
                ball.Waypoints.Add((pegX, pegY - 10.0, pegIdx));
                rightCount += dir;
            }

            ball.FinalBucketIndex = Math.Clamp(rightCount, 0, 8);
            double finalX = centerX + (ball.FinalBucketIndex - 4.0) * colGap;
            ball.Waypoints.Add((finalX, topY + 8 * rowGap + 4.0, -1));
            ActivePlinkoBalls.Add(ball);
        }

        IsPlinkoDropping = true;
        PlinkoStatusText = $"Dropping {ballCount}× ${wagerPerBall:N2} ball(s) ({SelectedPlinkoRisk} Risk)...";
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
        if (ActivePlinkoBalls.Count == 0)
        {
            StopPlinkoRenderLoop();
            IsPlinkoDropping = false;
            return;
        }

        double elapsed = _plinkoStopwatch.Elapsed.TotalSeconds;
        bool allDone = true;
        bool playedPegSound = false;

        foreach (var ball in ActivePlinkoBalls)
        {
            if (ball.Completed) continue;

            double localElapsed = elapsed - ball.DelaySeconds;
            if (localElapsed < 0)
            {
                allDone = false;
                continue;
            }

            int totalSegments = ball.Waypoints.Count - 1;
            double totalDuration = totalSegments * PlinkoSegmentSeconds;
            double progress = localElapsed / PlinkoSegmentSeconds;
            int seg = Math.Min((int)Math.Floor(progress), totalSegments - 1);
            double t = Math.Clamp(progress - seg, 0.0, 1.0);

            if (seg != ball.LastBounceSegment)
            {
                ball.LastBounceSegment = seg;
                int pegIdx = ball.Waypoints[seg].PegIdx;
                if (pegIdx >= 0 && pegIdx < PlinkoPegs.Count)
                {
                    PlinkoPegs[pegIdx].IsLit = true;
                    if (!playedPegSound)
                    {
                        _caseAudio.PlayPlinkoPeg();
                        playedPegSound = true;
                    }
                }
            }

            var from = ball.Waypoints[seg];
            var to = ball.Waypoints[seg + 1];
            double easeX = t * t * (3.0 - 2.0 * t);
            double curX = from.X + (to.X - from.X) * easeX;
            double arcHeight = seg == 0 ? 0.0 : 14.0;
            double curY = from.Y + (to.Y - from.Y) * t - Math.Sin(Math.PI * t) * arcHeight;

            ball.X = curX - 8.0;
            ball.Y = curY - 8.0;

            if (localElapsed >= totalDuration)
            {
                ball.Completed = true;
                if (ball.FinalBucketIndex < PlinkoBuckets.Count)
                    PlinkoBuckets[ball.FinalBucketIndex].IsHit = true;
            }
            else
            {
                allDone = false;
            }
        }

        if (allDone)
        {
            StopPlinkoRenderLoop();
            IsPlinkoDropping = false;
            var mults = GetPlinkoMultipliers();
            double totalStaked = Math.Round(_plinkoWagerPerBall * ActivePlinkoBalls.Count, 2);
            double totalPayout = 0;
            double bestMult = 0;
            var labels = new List<string>();

            foreach (var ball in ActivePlinkoBalls)
            {
                double m = mults[ball.FinalBucketIndex];
                if (m > bestMult) bestMult = m;
                double p = Math.Round(_plinkoWagerPerBall * m * GetMinigamePayoutMultiplier(), 2);
                totalPayout += p;
                labels.Add($"{m:0.#}×");
            }

            totalPayout = Math.Round(totalPayout, 2);
            if (!IsDevInfiniteMoneyActive && totalPayout > 0)
                _walletBalanceUsd = Math.Round(_walletBalanceUsd + totalPayout, 2);

            double net = Math.Round(totalPayout - totalStaked, 2);
            PlinkoStatusText = $"Landed [{string.Join(", ", labels)}] — Payout: ${totalPayout:N2} (Net {(net >= 0 ? "+" : "-")}${Math.Abs(net):N2})";
            PlinkoStatusColorHex = bestMult >= 5.0 ? "#FFD700" : (net >= 0 ? "#4ADE80" : "#F87171");
            PlinkoRecentDrops.Insert(0, $"{ActivePlinkoBalls.Count}× [{string.Join(",", labels)}] → ${totalPayout:N2}");
            while (PlinkoRecentDrops.Count > 10) PlinkoRecentDrops.RemoveAt(PlinkoRecentDrops.Count - 1);

            if (bestMult >= 5.0 || net > 0) _caseAudio.PlaySlotWin();
            if (bestMult >= 5.0)
                TriggerBigWinCelebration("Plinko", bestMult, totalPayout, "#FACC15", $"Landed [{string.Join(", ", labels)}]!");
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

    // ==================== BLACKJACK (REAL VISUAL PLAYING CARDS + DEAL ANIMATION) ====================
    public ObservableCollection<BlackjackCardVm> DealerVisualCards { get; } = [];
    public ObservableCollection<BlackjackCardVm> PlayerVisualCards { get; } = [];
    [ObservableProperty] private string _blackjackWagerText = "50";
    [ObservableProperty] private string _dealerCardsDisplay = "—";
    [ObservableProperty] private string _playerCardsDisplay = "—";
    [ObservableProperty] private string _dealerScoreText = "Dealer: —";
    [ObservableProperty] private string _playerScoreText = "You: —";
    [ObservableProperty] private bool _isBlackjackRoundActive;
    [ObservableProperty] private bool _isBlackjackAnimating;
    [ObservableProperty] private string _blackjackStatusText = "Set your wager and click Deal to play Blackjack (3:2 Blackjack payout)!";
    [ObservableProperty] private string _blackjackStatusColorHex = "#64748B";

    private readonly List<(string Rank, string Suit, int Value)> _bjPlayer = [];
    private readonly List<(string Rank, string Suit, int Value)> _bjDealer = [];
    private double _bjCurrentWager;

    private (string Rank, string Suit, int Value) DrawBlackjackCard()
    {
        string[] suits = ["♠", "♥", "♦", "♣"];
        string[] ranks = ["A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K"];
        int rIdx = _caseRng.Next(ranks.Length);
        string suit = suits[_caseRng.Next(suits.Length)];
        int val = rIdx == 0 ? 11 : Math.Min(10, rIdx + 1);
        return (ranks[rIdx], suit, val);
    }

    private static int ComputeBlackjackScore(List<(string Rank, string Suit, int Value)> hand)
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
        PlayerCardsDisplay = _bjPlayer.Count == 0 ? "—" : string.Join("   ", _bjPlayer.Select(c => c.Rank + c.Suit));
        PlayerScoreText = _bjPlayer.Count == 0 ? "You: —" : $"You: {ComputeBlackjackScore(_bjPlayer)}";

        PlayerVisualCards.Clear();
        foreach (var c in _bjPlayer)
            PlayerVisualCards.Add(new BlackjackCardVm(c.Rank, c.Suit, IsFaceDown: false));

        DealerVisualCards.Clear();
        if (_bjDealer.Count == 0)
        {
            DealerCardsDisplay = "—";
            DealerScoreText = "Dealer: —";
        }
        else if (hideDealerHole && _bjDealer.Count >= 2)
        {
            DealerCardsDisplay = $"{_bjDealer[0].Rank}{_bjDealer[0].Suit}   🂠";
            DealerScoreText = $"Dealer: {_bjDealer[0].Value} + ?";
            DealerVisualCards.Add(new BlackjackCardVm(_bjDealer[0].Rank, _bjDealer[0].Suit, IsFaceDown: false));
            DealerVisualCards.Add(new BlackjackCardVm(_bjDealer[1].Rank, _bjDealer[1].Suit, IsFaceDown: true));
        }
        else
        {
            DealerCardsDisplay = string.Join("   ", _bjDealer.Select(c => c.Rank + c.Suit));
            DealerScoreText = $"Dealer: {ComputeBlackjackScore(_bjDealer)}";
            foreach (var c in _bjDealer)
                DealerVisualCards.Add(new BlackjackCardVm(c.Rank, c.Suit, IsFaceDown: false));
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
            double profit = Math.Round(_bjCurrentWager * _rpgUpgrades.BlackjackPokerMultiplier, 2);
            double payout = Math.Round(_bjCurrentWager + profit, 2);
            if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);
            BlackjackStatusText = $"YOU WIN! ({pScore} vs {dScore}) — Payout: {ProfileTitleDefinition.FormatCompactUsd(payout)}!";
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
        if (card is null || IsUpgraderRolling || IsModifierCaseItemLocked(card.Item)) return;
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
        if (IsUpgraderRolling || IsCaseSpinning || IsModifierCaseSpinning || _selectedUpgraderItems.Count == 0) return;

        var staked = _selectedUpgraderItems.Where(i => CaseInventory.Contains(i) && !IsModifierCaseItemLocked(i)).ToList();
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
                        GoldItemUnboxedRequested?.Invoke(this, new CaseRevealEventArgs(upgraded, 1, upgraded.ValueUsd));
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
    [ObservableProperty] private int _equippedTitleTierRank;
    [ObservableProperty] private string _equippedTitleTierLabel = "STARTER";
    [ObservableProperty] private bool _isMetaBreakTitleEquipped;
    [ObservableProperty] private bool _isTranscendentTitleEquipped;
    [ObservableProperty] private bool _isDiamondTitleEquipped;
    [ObservableProperty] private bool _isPrestigeTitleEquipped;
    [ObservableProperty] private string _profileShopStatus = "Earn money from Cases & Minigames to unlock prestigious titles!";

    private string _equippedTitleId = "exile";
    private readonly HashSet<string> _ownedTitleIds = new(StringComparer.OrdinalIgnoreCase) { "exile" };
    private string _myFriendCode = string.Empty;
    private readonly List<FriendProfileEntry> _friends = [];
    private RpgUpgradeState _rpgUpgrades = new();
    private string _friendsSyncFolderPath = string.Empty;
    private readonly DispatcherTimer _friendsAutoSyncTimer = new() { Interval = TimeSpan.FromSeconds(6) };
    private readonly DispatcherTimer _socialInboxTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private int _socialBgTickCount;

    [ObservableProperty] private string _myFriendCodeDisplay = string.Empty;
    [ObservableProperty] private string _addFriendCodeInput = string.Empty;
    [ObservableProperty] private string _friendsStatusText = "Copy your Share Code or pick a shared Sync Folder (OneDrive/Dropbox/LAN) for live auto-updating Friends!";
    [ObservableProperty] private string _friendsSyncFolderDisplay = "Local Auto-Sync (Click to set shared folder)";
    [ObservableProperty] private string _selectedLeaderboardSort = "Net Worth";

    // Roguelike RPG Upgrades & Ascension Prestige (up to 10x, +0.5x permanent luck each!)
    [ObservableProperty] private string _ascensionStatusBadge = "Ascension Prestige 0 / 10  (+0.0× Permanent Luck)";
    [ObservableProperty] private string _ascensionButtonLabel = "ASCEND (Max all 12 upgrades first)";
    [ObservableProperty] private bool _isUpgradesViewActive;
    [ObservableProperty] private bool _isLeaderboardViewActive;
    [ObservableProperty] private bool _canAscendNow;
    [ObservableProperty] private string _diamondsBalanceDisplay = "💎 0";
    [ObservableProperty] private bool _canFreshStart = true;
    [ObservableProperty] private string _freshStartCycleBadge = "Cycle #1 · Ascensions 0 / 30";

    private int _diamonds;
    private int _retroactiveAscensionDiamondsAwarded;
    private int _freshStartCount;
    [ObservableProperty] private string _rpgUpgradeStatusText = "Buy incremental upgrades to power up your luck, sell prices, discounts & payouts. Max all 12 to Ascend (+0.5× permanent luck & exclusive title, up to 10×)!";

    // Ascension Confirmation & 50/50 Inventory Coinflip Modal
    [ObservableProperty] private bool _isAscensionModalOpen;
    [ObservableProperty] private string _ascensionModalHeadline = "⚡  ASCENSION PRESTIGE  ⚡";
    [ObservableProperty] private string _ascensionModalSummary = string.Empty;
    [ObservableProperty] private string _ascensionModalResultText = string.Empty;
    [ObservableProperty] private bool _ascensionModalFlipping;
    [ObservableProperty] private bool _ascensionModalDone;

    // Vault Bank (1% base interest every 3 minutes + +2% interest & +$100K max deposit per Ascension!)
    [ObservableProperty] private string _bankBalanceDisplay = "$0.00";
    [ObservableProperty] private string _bankWithdrawableDisplay = "Available interest: $0.00";
    [ObservableProperty] private string _bankCapDisplay = "Max Deposit: $100,000";
    [ObservableProperty] private string _bankInterestRateDisplay = "Interest: 1% / 3 min";
    [ObservableProperty] private string _bankCountdownDisplay = "Next interest in 03:00";
    [ObservableProperty] private string _bankAmountInput = "10000";
    [ObservableProperty] private string _bankStatusText = "Deposits stay locked. Withdraw earned interest anytime. Earns 1% (+ 2%/Ascension) every 3 minutes.";
    private double _bankBalanceUsd;
    private double _bankPrincipalUsd;
    private int _bankSecondsRemaining = 180;
    private System.Windows.Threading.DispatcherTimer? _bankInterestTimer;

    // Active Buffs Culmination Dashboard (Profile Tab)
    [ObservableProperty] private string _buffTotalLuckText = "1.00×";
    [ObservableProperty] private string _buffTotalLuckBreakdown = "Base 1.00×";
    [ObservableProperty] private string _buffVariantPowerText = "1.00× (+0%)";
    [ObservableProperty] private string _buffSellValueText = "1.00× (+0%)";
    [ObservableProperty] private string _buffCaseDiscountText = "0% Off";
    [ObservableProperty] private string _buffMinigamePayoutText = "1.00× (+0%)";
    [ObservableProperty] private string _profileInventorySummaryText = "0 items · Total Value: $0.00";

    public IReadOnlyList<string> LeaderboardSortOptions { get; } = ["Net Worth", "Total Earned", "Ascensions", "Resets", "Wallet", "Cases Opened", "★ Golds"];

    public ObservableCollection<CaseRolledItem> ProfileTopTrophies { get; } = [];
    public ObservableCollection<CaseRolledItem> ProfileAllTimePulls { get; } = [];
    public ObservableCollection<CaseRolledItem> ProfileAllTimeCrafts { get; } = [];
    public ObservableCollection<CaseRolledItem> ProfileInventoryItems { get; } = [];
    public ObservableCollection<ProfileTitleItemVm> PrestigeTitleShopItems { get; } = [];
    public ObservableCollection<LeaderboardRowVm> FriendsLeaderboard { get; } = [];
    public ObservableCollection<RpgUpgradeItemVm> RpgUpgradeItems { get; } = [];

    partial void OnSelectedLeaderboardSortChanged(string value) => RefreshFriendsLeaderboard();

    public double GetTotalLuckMultiplier() =>
        Math.Round((GetActiveLuckMultiplier() + _rpgUpgrades.PermanentLuckBonus + CollectionBookLuckBonus + MonumentLuckBonus + PhilanthropyLuckBonus + SinkHallLuckBonus) * GetLiveEventMultiplier("Luck"), 2);

    public double GetTitleVariantOddsMultiplier()
    {
        double bonus = MonumentVariantOddsBonus + PhilanthropyVariantBonus + SinkHallVariantBonus;
        foreach (var tid in _ownedTitleIds)
            bonus += CaseSimulatorService.GetTitleVariantOddsBonus(tid);
        return Math.Round((1.0 + bonus) * GetLiveEventMultiplier("Variant Chance"), 2);
    }

    public double GetEffectiveCaseCost(double baseCost) =>
        baseCost <= 0 ? 0 : Math.Round(baseCost * _rpgUpgrades.CaseCostMultiplier * SinkHallCaseCostMultiplier * Math.Pow(1.3, _rpgUpgrades.AscensionLevel), 2);

    public double GetEffectiveSellValue(double baseVal) =>
        Math.Round(baseVal * _rpgUpgrades.SellValueMultiplier * MonumentSellMultiplier * RefinerySellMultiplier * MuseumSellMultiplier * SinkHallSellMultiplier * (1.0 + _rpgUpgrades.AscensionLevel * 0.10) * GetLiveEventMultiplier("Sell Value"), 2);

    public double GetMinigamePayoutMultiplier() =>
        _rpgUpgrades.MinigamePayoutMultiplier * MonumentMinigameMultiplier * RefineryMinigameMultiplier * MuseumMinigameMultiplier * SinkHallPayoutMultiplier * GetLiveEventMultiplier("Minigame Luck");

    private void InitializeProfileAndExtraMinigames(UserProfileState? savedProfile)
    {
        _slotsTimer.Tick += OnSlotsTick;
        _luckBoostTimer.Tick += (_, _) => RefreshLuckBoostTicker();
        _friendsAutoSyncTimer.Tick += (_, _) =>
        {
            if (IsCaseSpinning) return;
            _friendsAutoSyncTimer.Interval = IsLeaderboardViewActive
                ? TimeSpan.FromSeconds(5)
                : TimeSpan.FromSeconds(12);
            SyncFriendsFolder();
            _ = SyncFriendsCloudAsync();
        };
        _socialInboxTimer.Tick += (_, _) =>
        {
            if (IsCaseSpinning) return;
            _socialBgTickCount++;
            if (IsLeaderboardViewActive || _socialBgTickCount % 2 == 0)
                _ = PollSocialInboxAsync();
        };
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

        ProfileAllTimePulls.Clear();
        var savedLifetimePulls = (prof.AllTimeBestPulls ?? [])
            .Concat(CaseInventory)
            .GroupBy(i => (i.RolledAtUtc, i.CaseName, i.Item.Weapon, i.Item.SkinName, i.Variant, i.FloatValue))
            .Select(group => group.First())
            .OrderByDescending(i => i.ValueUsd)
            .Take(12);
        foreach (var item in savedLifetimePulls)
            ProfileAllTimePulls.Add(item);

        ProfileAllTimeCrafts.Clear();
        var savedCrafts = (prof.AllTimeBestCrafts ?? [])
            .Concat(CaseInventory.Where(i => i.ModifierForgeAttempts > 0))
            .Where(i => i.ModifierForgeAttempts > 0)
            .GroupBy(i => (i.RolledAtUtc, i.Item.Weapon, i.Item.SkinName, i.FloatValue))
            .Select(g => g.OrderByDescending(x => x.ValueUsd).First())
            .OrderByDescending(i => i.ValueUsd)
            .Take(12);
        foreach (var cItem in savedCrafts)
            ProfileAllTimeCrafts.Add(cItem);

        _recentCasePullHistory.Clear();
        var recentPulls = prof.Last30CasePulls is { Count: > 0 }
            ? prof.Last30CasePulls
            : CaseInventory.OrderByDescending(i => i.RolledAtUtc).Take(30).ToList();
        _recentCasePullHistory.AddRange(recentPulls
            .GroupBy(i => (i.RolledAtUtc, i.CaseName, i.Item.Weapon, i.Item.SkinName, i.Variant, i.FloatValue))
            .Select(g => g.First())
            .OrderByDescending(i => i.RolledAtUtc)
            .Take(30));
        RebuildRecentPulls();

        InitializeCollectionBook(prof);

        _rpgUpgrades = prof.RpgUpgrades ?? new RpgUpgradeState();
        RefreshCollectionBookItems();
        _liveEventTimer.Tick -= OnLiveEventTimerTick;
        _liveEventTimer.Tick += OnLiveEventTimerTick;
        _liveEventTimer.Start();
        _myFriendCode = string.IsNullOrWhiteSpace(prof.FriendCode)
            ? CaseSimulatorService.GenerateFriendCode(_caseRng)
            : prof.FriendCode;
        MyFriendCodeDisplay = _myFriendCode;

        var defaultSyncDir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PoE2Companion", "FriendsSync");
        _friendsSyncFolderPath = !string.IsNullOrWhiteSpace(prof.FriendsSyncFolderPath) && System.IO.Directory.Exists(prof.FriendsSyncFolderPath)
            ? prof.FriendsSyncFolderPath
            : defaultSyncDir;
        FriendsSyncFolderDisplay = _friendsSyncFolderPath;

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

        _bankBalanceUsd = Math.Max(0, prof.BankBalanceUsd);
        _bankPrincipalUsd = Math.Clamp(prof.BankPrincipalUsd ?? _bankBalanceUsd, 0, _bankBalanceUsd);
        _hiLoMaxStreakBonus = Math.Max(0, prof.HiLoMaxStreakBonus);
        _monumentFortuneLevel = Math.Clamp(prof.MonumentFortuneLevel, 0, MaxMonumentPillarLevel);
        _monumentAnomalyLevel = Math.Clamp(prof.MonumentAnomalyLevel, 0, MaxMonumentPillarLevel);
        _monumentMidasLevel = Math.Clamp(prof.MonumentMidasLevel, 0, MaxMonumentPillarLevel);
        _monumentEternityLevel = Math.Clamp(prof.MonumentEternityLevel, 0, MaxMonumentPillarLevel);
        _monumentRebirthCount = Math.Max(0, prof.MonumentRebirthCount);
        _diamonds = Math.Max(0, prof.Diamonds);
        _retroactiveAscensionDiamondsAwarded = Math.Max(0, prof.RetroactiveAscensionDiamondsAwarded);
        _freshStartCount = Math.Max(0, prof.FreshStartCount);
        _refineryDiamondsSynthesized = Math.Max(0, prof.RefineryDiamondsSynthesized);
        _refineryOverclockLevel = Math.Max(0, prof.RefineryOverclockLevel);

        // Retroactively grant 1 Diamond per Ascension already achieved in the current cycle!
        if (_rpgUpgrades.AscensionLevel > _retroactiveAscensionDiamondsAwarded)
        {
            int owed = _rpgUpgrades.AscensionLevel - _retroactiveAscensionDiamondsAwarded;
            _diamonds += owed;
            _retroactiveAscensionDiamondsAwarded = _rpgUpgrades.AscensionLevel;
        }
        DiamondsBalanceDisplay = IsDevInfiniteMoneyActive ? "💎 ∞" : $"💎 {_diamonds:N0}";

        EnsureBankTimerStarted();
        RefreshBankUi();
        RefreshMonumentUi();
        RefreshRefineryUi();
        InitializeRealEstateAndWheel(prof);
        InitializeVentures(prof);
        InitializePhilanthropy(prof);
        InitializeEmblemsAndMuseum(prof);
        InitializeSinkHall(prof);
        InitializeSocialInbox(prof);
        StopAutoSpinOnHypeZoom = prof.StopAutoSpinOnHypeZoom ?? true;
        LoadPopupMinVariantTier(prof.PopupMinVariantTier);
        RefreshHiLoStreakUpgradeUi();

        RefreshRpgUpgradesUi();
        RefreshTitleShop();
        RefreshProfileTrophies();
        SyncFriendsFolder();
        _ = SyncFriendsCloudAsync(forcePublish: true);
        RefreshFriendsLeaderboard();
        _friendsAutoSyncTimer.Start();
        _socialInboxTimer.Start();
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
        _friends.ToList(),
        _rpgUpgrades,
        _friendsSyncFolderPath,
        Math.Round(_bankBalanceUsd, 2),
        Math.Round(_bankPrincipalUsd, 2),
        ProfileAllTimePulls.ToList(),
        _collectionBookRecords.Values.ToList(),
        _recentCasePullHistory.OrderByDescending(i => i.RolledAtUtc).Take(30).ToList(),
        _hiLoMaxStreakBonus,
        _monumentFortuneLevel,
        _monumentAnomalyLevel,
        _monumentMidasLevel,
        _monumentEternityLevel,
        _diamonds,
        _retroactiveAscensionDiamondsAwarded,
        _freshStartCount,
        _monumentRebirthCount,
        ProfileAllTimeCrafts.ToList(),
        _refineryDiamondsSynthesized,
        _refineryOverclockLevel,
        ExportOwnedProperties(),
        _lastWheelSpinUtc,
        ExportOwnedVentures(),
        Math.Round(_totalDonatedUsd, 2),
        _philanthropyDiamondsAwarded,
        _equippedEmblemId,
        _ownedEmblemIds.ToList(),
        _ownedMuseumExhibits.ToList(),
        ExportProcessedSocialIds(),
        StopAutoSpinOnHypeZoom,
        ExportSinkHallLevels(),
        SelectedPopupMinVariant?.MinTier ?? 0);

    private void EnsureBankTimerStarted()
    {
        if (_bankInterestTimer is not null)
            return;
        _bankInterestTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _bankInterestTimer.Tick += (_, _) =>
        {
            if (_bankBalanceUsd <= 0.001)
            {
                _bankSecondsRemaining = 180;
                BankCountdownDisplay = "Deposit funds to start 3:00 interest timer";
                return;
            }

            _bankSecondsRemaining--;
            if (_bankSecondsRemaining <= 0)
            {
                _bankSecondsRemaining = 180;
                double effectiveBankRatePercent = _rpgUpgrades.BankInterestRatePercent + MonumentBankRateBonus + _rpgUpgrades.VaultRateBonus;
                double rate = effectiveBankRatePercent / 100.0;
                double earned = Math.Round(_bankBalanceUsd * rate, 2);
                if (earned > 0)
                {
                    _bankBalanceUsd = Math.Round(_bankBalanceUsd + earned, 2);
                    BankStatusText = $"🏦 Interest paid! +${earned:N2} ({effectiveBankRatePercent:0.#}% rate) → Bank: ${_bankBalanceUsd:N2}";
                    SaveCaseSimState();
                }
            }
            RefreshBankUi();
        };
        _bankInterestTimer.Start();
    }

    private void RefreshBankUi()
    {
        BankBalanceDisplay = ProfileTitleDefinition.FormatCompactUsd(_bankBalanceUsd);
        BankWithdrawableDisplay = $"Available interest: {ProfileTitleDefinition.FormatCompactUsd(Math.Max(0, _bankBalanceUsd - _bankPrincipalUsd))}";
        double effectiveBankCap = Math.Round(_rpgUpgrades.MaxBankDepositUsd * MonumentBankCapMultiplier * _rpgUpgrades.VaultCapMultiplier, 0);
        double effectiveBankRate = _rpgUpgrades.BankInterestRatePercent + MonumentBankRateBonus + _rpgUpgrades.VaultRateBonus;
        BankCapDisplay = $"Max Deposit: {ProfileTitleDefinition.FormatCompactUsd(effectiveBankCap)}";
        BankInterestRateDisplay = $"Rate: {effectiveBankRate:0.#}% / 3 min";
        int mins = _bankSecondsRemaining / 60;
        int secs = _bankSecondsRemaining % 60;
        BankCountdownDisplay = _bankBalanceUsd > 0.001
            ? $"Next interest in {mins:00}:{secs:00}"
            : "Deposit funds to earn interest";
    }

    [RelayCommand]
    private void DepositBank(string? preset)
    {
        double maxCap = Math.Round(_rpgUpgrades.MaxBankDepositUsd * MonumentBankCapMultiplier * _rpgUpgrades.VaultCapMultiplier, 0);
        double headroom = Math.Max(0, Math.Round(maxCap - _bankPrincipalUsd, 2));
        if (headroom < 1.0)
        {
            BankStatusText = $"Bank deposit cap reached (${maxCap:N0}). Ascend to raise your cap by +$100,000!";
            return;
        }

        double amount = preset switch
        {
            "Max" => Math.Min(_walletBalanceUsd, headroom),
            _ when !string.IsNullOrWhiteSpace(preset) && double.TryParse(preset, out double pv) => pv,
            _ => double.TryParse(BankAmountInput, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double cv) ? cv : 0
        };

        amount = Math.Round(Math.Min(amount, headroom), 2);
        if (amount < 1.0)
        {
            BankStatusText = "Enter a valid deposit amount ($1.00 minimum).";
            return;
        }
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < amount)
        {
            BankStatusText = $"Insufficient Wallet Balance (Have ${_walletBalanceUsd:N2}).";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - amount), 2);

        _bankBalanceUsd = Math.Round(_bankBalanceUsd + amount, 2);
        _bankPrincipalUsd = Math.Round(_bankPrincipalUsd + amount, 2);
        BankStatusText = $"Deposited ${amount:N2} into Vault Bank! Earning {_rpgUpgrades.BankInterestRatePercent:0}% every 3 minutes.";
        _caseAudio.PlayUnlock();
        RefreshBankUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void WithdrawBank(string? preset)
    {
        double availableInterest = Math.Max(0, Math.Round(_bankBalanceUsd - _bankPrincipalUsd, 2));
        if (availableInterest < 0.01)
        {
            BankStatusText = "No interest is available to withdraw yet. Deposited funds stay locked in the Vault Bank.";
            return;
        }

        double amount = preset switch
        {
            "Half" => Math.Round(availableInterest * 0.5, 2),
            "All" => availableInterest,
            _ => double.TryParse(BankAmountInput, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double cv) ? cv : 0
        };

        amount = Math.Round(Math.Min(amount, availableInterest), 2);
        if (amount < 0.01)
        {
            BankStatusText = $"Enter an amount up to your available interest (${availableInterest:N2}). Deposits cannot be withdrawn.";
            return;
        }

        _bankBalanceUsd = Math.Round(Math.Max(0, _bankBalanceUsd - amount), 2);
        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(_walletBalanceUsd + amount, 2);

        BankStatusText = $"Withdrew ${amount:N2} interest to your Wallet. Deposited funds remain locked.";
        _caseAudio.PlaySlotWin();
        RefreshBankUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    private static double ComputeUpgradeCost(double baseCost, int currentLevel, int ascensionLevel) =>
        Math.Round(baseCost * Math.Pow(2.35, currentLevel) * (1.0 + ascensionLevel * 0.45), 0);

    private void RefreshRpgUpgradesUi()
    {
        int asc = _rpgUpgrades.AscensionLevel;
        RpgUpgradeItems.Clear();
        RpgUpgradeItems.Add(new RpgUpgradeItemVm(
            "luck", "🍀 Lucky Clover Charm", "+12% Permanent Base Case Luck per level",
            _rpgUpgrades.LuckLevel, RpgUpgradeState.MaxUpgradeLevel,
            ComputeUpgradeCost(1500, _rpgUpgrades.LuckLevel, asc),
            $"Current: +{_rpgUpgrades.LuckLevel * 12}% Luck", "#4ADE80"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm(
            "haggler", "💰 Master Haggler", "+8% Sell Value on all unboxed items per level",
            _rpgUpgrades.HagglerLevel, RpgUpgradeState.MaxUpgradeLevel,
            ComputeUpgradeCost(2000, _rpgUpgrades.HagglerLevel, asc),
            $"Current: +{_rpgUpgrades.HagglerLevel * 8}% Haggler +{_rpgUpgrades.AscensionLevel * 10}% Ascension", "#FFD700"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm(
            "discount", "🏷 Bulk Discount Card", "-5% Case Opening Cost per level (up to -25%)",
            _rpgUpgrades.DiscountLevel, RpgUpgradeState.MaxUpgradeLevel,
            ComputeUpgradeCost(3000, _rpgUpgrades.DiscountLevel, asc),
            $"Current: -{_rpgUpgrades.DiscountLevel * 5}% Case Cost", "#38BDF8"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm(
            "variant", "🌈 Variant Magnet", "+15% Rare & Multi-Variant Chance per level",
            _rpgUpgrades.VariantMagnetLevel, RpgUpgradeState.MaxUpgradeLevel,
            ComputeUpgradeCost(4000, _rpgUpgrades.VariantMagnetLevel, asc),
            $"Current: +{_rpgUpgrades.VariantMagnetLevel * 15}% Variant Power", "#F472B6"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm(
            "highroller", "🎰 High-Roller Edge", "+10% Minigame Payouts (Plinko/CoinFlip/Roulette) per level",
            _rpgUpgrades.HighRollerLevel, RpgUpgradeState.MaxUpgradeLevel,
            ComputeUpgradeCost(2500, _rpgUpgrades.HighRollerLevel, asc),
            $"Current: +{_rpgUpgrades.HighRollerLevel * 10}% Payouts", "#A855F7"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm(
            "crash_hilo", "🚀 Crash & Hi-Lo Mastery", "+12% Rocket Crash & Higher/Lower payouts per level",
            _rpgUpgrades.CrashHiLoLevel, RpgUpgradeState.MaxUpgradeLevel,
            ComputeUpgradeCost(3500, _rpgUpgrades.CrashHiLoLevel, asc),
            $"Current: +{_rpgUpgrades.CrashHiLoLevel * 12}% Crash/Hi-Lo", "#F97316"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm(
            "crypto_scratch", "📈 Crypto & Scratch Edge", "+12% Scratch Card & Crypto sell profits per level",
            _rpgUpgrades.CryptoScratchLevel, RpgUpgradeState.MaxUpgradeLevel,
            ComputeUpgradeCost(3500, _rpgUpgrades.CryptoScratchLevel, asc),
            $"Current: +{_rpgUpgrades.CryptoScratchLevel * 12}% Crypto/Scratch", "#2DD4BF"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm(
            "dice_pool", "🎲 Dice, Pool & Singularity", "+15% Dice/Singularity payouts & +4% Loot Pool weight per level",
            _rpgUpgrades.DicePoolLevel, RpgUpgradeState.MaxUpgradeLevel,
            ComputeUpgradeCost(4500, _rpgUpgrades.DicePoolLevel, asc),
            $"Current: +{_rpgUpgrades.DicePoolLevel * 15}% Dice/Void · +{_rpgUpgrades.DicePoolLevel * 4}% Pool", "#FB7185"));

        RpgUpgradeItems.Add(new RpgUpgradeItemVm("modifier_forge", "Modifier Forge Ward", "Reduce Modifier Case item-loss chance by 2% per level", _rpgUpgrades.ModifierForgeLevel, RpgUpgradeState.MaxUpgradeLevel, ComputeUpgradeCost(6500, _rpgUpgrades.ModifierForgeLevel, asc), $"Current: -{_rpgUpgrades.ModifierForgeLevel * 2}% forge loss chance", "#FB923C"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm("collection_book", "Curator Insight", "+0.05% luck per completed Collection Book row per level", _rpgUpgrades.CollectionBookLevel, RpgUpgradeState.MaxUpgradeLevel, ComputeUpgradeCost(7000, _rpgUpgrades.CollectionBookLevel, asc), $"Current: +{_rpgUpgrades.CollectionBookLevel * 0.05:0.00}% per row", "#38BDF8"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm("event_power", "Event Resonance", "Increase timed-event boosts (maximum 10×)", _rpgUpgrades.EventPowerLevel, RpgUpgradeState.MaxUpgradeLevel, ComputeUpgradeCost(8000, _rpgUpgrades.EventPowerLevel, asc), $"Current: +{_rpgUpgrades.EventPowerLevel * 5}% event potency", "#FACC15"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm("singularity", "Singularity Core", "+10% Singularity and dice payouts per level", _rpgUpgrades.SingularityLevel, RpgUpgradeState.MaxUpgradeLevel, ComputeUpgradeCost(9000, _rpgUpgrades.SingularityLevel, asc), $"Current: +{_rpgUpgrades.SingularityLevel * 10}% singularity payout", "#E879F9"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm("blackjack_poker", "🃏 Card Shark (BJ & Poker)", "+4% Blackjack & 3-Card Poker profits per level (Max 5 → +20%)", _rpgUpgrades.BlackjackPokerLevel, RpgUpgradeState.MaxUpgradeLevel, ComputeUpgradeCost(5500, _rpgUpgrades.BlackjackPokerLevel, asc), $"Current: +{_rpgUpgrades.BlackjackPokerLevel * 4}% BJ & 3-Card Poker profits", "#38BDF8"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm("estate_mogul", "🏠 Estate Mogul", "+10% Real Estate appreciation rate per level (Max 5 → +50%)", _rpgUpgrades.EstateMogulLevel, RpgUpgradeState.MaxUpgradeLevel, ComputeUpgradeCost(8500, _rpgUpgrades.EstateMogulLevel, asc), $"Current: +{_rpgUpgrades.EstateMogulLevel * 10}% estate growth", "#4ADE80"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm("vault_architect", "🏦 Vault Architect", "+15% Bank Cap & +0.5% Bank Interest Rate per level", _rpgUpgrades.VaultArchitectLevel, RpgUpgradeState.MaxUpgradeLevel, ComputeUpgradeCost(9500, _rpgUpgrades.VaultArchitectLevel, asc), $"Current: +{_rpgUpgrades.VaultArchitectLevel * 15}% Cap · +{_rpgUpgrades.VaultArchitectLevel * 0.5:0.0}% Rate", "#2DD4BF"));
        RpgUpgradeItems.Add(new RpgUpgradeItemVm("venture_tycoon", "🚀 Venture Tycoon", "+12% Galactic Ventures cash dividends per level", _rpgUpgrades.VentureTycoonLevel, RpgUpgradeState.MaxUpgradeLevel, ComputeUpgradeCost(11000, _rpgUpgrades.VentureTycoonLevel, asc), $"Current: +{_rpgUpgrades.VentureTycoonLevel * 12}% venture dividends", "#A855F7"));

        OnPropertyChanged(nameof(CollectionBookLuckBonus));
        if (IsCollectionBookViewActive || SelectedMainTabIndex == CollectionBookTabIndex) RefreshCollectionBookItems();
        CanAscendNow = _rpgUpgrades.CanAscend;
        CanFreshStart = true;
        FreshStartCycleBadge = $"Fresh Start Cycle #{_freshStartCount + 1} · Ascensions {asc} / {RpgUpgradeState.MaxAscensionLevel} · 💎 {_diamonds:N0} Diamonds";
        AscensionStatusBadge = $"Ascension Prestige {asc} / {RpgUpgradeState.MaxAscensionLevel}  (+{asc * 0.5:0.0}× Permanent Luck · Bank {_rpgUpgrades.BankInterestRatePercent:0}% / 3m)";
        AscensionButtonLabel = asc >= RpgUpgradeState.MaxAscensionLevel
            ? "MAX ASCENSION XXX REACHED 👑"
            : (CanAscendNow ? $"⚡ ASCEND TO PRESTIGE {asc + 1} (+0.5× Luck · +2% Bank · +$100K Cap)" : "ASCEND (Max all 16 upgrades to Lv 5 first)");
        RefreshBankUi();
        RefreshActiveBuffsSummary();
        UpdateCaseSpinButtonLabel();
    }

    private void RefreshActiveBuffsSummary()
    {
        double memBoost = GetActiveLuckMultiplier();
        double charmBonus = _rpgUpgrades.LuckLevel * 0.12;
        double ascBonus = _rpgUpgrades.AscensionLevel * 0.50;
        double totalLuck = Math.Round(memBoost + charmBonus + ascBonus + CollectionBookLuckBonus, 2);

        BuffTotalLuckText = $"{totalLuck:0.00}×";
        var parts = new List<string> { "Base 1.00×" };
        if (CollectionBookLuckBonus > 0) parts.Add($"Collection +{CollectionBookLuckBonus:0.00}×");
        if (charmBonus > 0) parts.Add($"Charm +{charmBonus:0.00}×");
        if (ascBonus > 0) parts.Add($"Ascension +{ascBonus:0.00}×");
        if (memBoost > 1.0) parts.Add($"Memory +{memBoost - 1.0:0.00}×");
        BuffTotalLuckBreakdown = string.Join(" · ", parts);

        double rpgVarMult = _rpgUpgrades.VariantLuckMultiplier;
        double titleVarMult = GetTitleVariantOddsMultiplier();
        double combinedVarMult = Math.Round(rpgVarMult * titleVarMult, 2);
        BuffVariantPowerText = $"{combinedVarMult:0.00}× (+{Math.Round((titleVarMult - 1.0) * 100):0}% Titles)";

        double sellMult = _rpgUpgrades.SellValueMultiplier * (1.0 + _rpgUpgrades.AscensionLevel * 0.10);
        BuffSellValueText = $"{sellMult:0.00}× (+{Math.Round((sellMult - 1.0) * 100):0}%)";

        int discPct = _rpgUpgrades.DiscountLevel * 5;
        double ascCostMult = Math.Pow(1.3, _rpgUpgrades.AscensionLevel);
        BuffCaseDiscountText = ascCostMult > 1.01
            ? $"{ascCostMult * _rpgUpgrades.CaseCostMultiplier:0.00}× (-{discPct}% · ×{ascCostMult:0.00} Asc)"
            : (discPct > 0 ? $"-{discPct}% Cost" : "0% Off");

        double payMult = _rpgUpgrades.MinigamePayoutMultiplier * GetLiveEventMultiplier("Minigame Luck");
        BuffMinigamePayoutText = $"{payMult:0.00}× (+{Math.Round((payMult - 1.0) * 100):0}%)";
    }

    [RelayCommand]
    private void BuyRpgUpgrade(RpgUpgradeItemVm? upg)
    {
        if (upg is null || upg.IsMaxed) return;
        if (!TryPurchaseRpgUpgrade(upg))
        {
            RpgUpgradeStatusText = $"Need ${upg.NextCostUsd:N0} in Wallet for {upg.Name} (Have ${_walletBalanceUsd:N2}).";
            return;
        }

        RpgUpgradeStatusText = $"Upgraded {upg.Name} to Lv {upg.Level + 1}!";
        _caseAudio.PlayPlinkoPeg();
        RefreshRpgUpgradesUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    /// <summary>Pays for and applies one level of an upgrade. Returns false (and changes nothing) if the wallet can't cover it.</summary>
    private bool TryPurchaseRpgUpgrade(RpgUpgradeItemVm upg)
    {
        if (upg.IsMaxed) return false;
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < upg.NextCostUsd)
            return false;

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(_walletBalanceUsd - upg.NextCostUsd, 2);

        _rpgUpgrades = upg.Id switch
        {
            "luck" => _rpgUpgrades with { LuckLevel = _rpgUpgrades.LuckLevel + 1 },
            "haggler" => _rpgUpgrades with { HagglerLevel = _rpgUpgrades.HagglerLevel + 1 },
            "discount" => _rpgUpgrades with { DiscountLevel = _rpgUpgrades.DiscountLevel + 1 },
            "variant" => _rpgUpgrades with { VariantMagnetLevel = _rpgUpgrades.VariantMagnetLevel + 1 },
            "highroller" => _rpgUpgrades with { HighRollerLevel = _rpgUpgrades.HighRollerLevel + 1 },
            "crash_hilo" => _rpgUpgrades with { CrashHiLoLevel = _rpgUpgrades.CrashHiLoLevel + 1 },
            "crypto_scratch" => _rpgUpgrades with { CryptoScratchLevel = _rpgUpgrades.CryptoScratchLevel + 1 },
            "dice_pool" => _rpgUpgrades with { DicePoolLevel = _rpgUpgrades.DicePoolLevel + 1 },
            "modifier_forge" => _rpgUpgrades with { ModifierForgeLevel = _rpgUpgrades.ModifierForgeLevel + 1 },
            "collection_book" => _rpgUpgrades with { CollectionBookLevel = _rpgUpgrades.CollectionBookLevel + 1 },
            "event_power" => _rpgUpgrades with { EventPowerLevel = _rpgUpgrades.EventPowerLevel + 1 },
            "singularity" => _rpgUpgrades with { SingularityLevel = _rpgUpgrades.SingularityLevel + 1 },
            "blackjack_poker" => _rpgUpgrades with { BlackjackPokerLevel = _rpgUpgrades.BlackjackPokerLevel + 1 },
            "estate_mogul" => _rpgUpgrades with { EstateMogulLevel = _rpgUpgrades.EstateMogulLevel + 1 },
            "vault_architect" => _rpgUpgrades with { VaultArchitectLevel = _rpgUpgrades.VaultArchitectLevel + 1 },
            "venture_tycoon" => _rpgUpgrades with { VentureTycoonLevel = _rpgUpgrades.VentureTycoonLevel + 1 },
            _ => _rpgUpgrades
        };
        return true;
    }

    /// <summary>Buys upgrades cheapest-first until the wallet can't afford another level (or everything is maxed).</summary>
    [RelayCommand]
    private void BuyAllRpgUpgrades()
    {
        int bought = 0;
        double spent = 0;
        for (int guard = 0; guard < 400; guard++)
        {
            var next = RpgUpgradeItems
                .Where(u => !u.IsMaxed && (IsDevInfiniteMoneyActive || _walletBalanceUsd + 0.001 >= u.NextCostUsd))
                .OrderBy(u => u.NextCostUsd)
                .FirstOrDefault();
            if (next is null) break;

            double cost = next.NextCostUsd;
            if (!TryPurchaseRpgUpgrade(next)) break;
            bought++;
            if (!IsDevInfiniteMoneyActive) spent += cost;
            RefreshRpgUpgradesUi(); // refreshes the next-level prices before choosing the next purchase
        }

        if (bought == 0)
        {
            var cheapest = RpgUpgradeItems.Where(u => !u.IsMaxed).OrderBy(u => u.NextCostUsd).FirstOrDefault();
            RpgUpgradeStatusText = cheapest is null
                ? "Every upgrade is already maxed!"
                : $"Can't afford any upgrade yet - cheapest is {cheapest.Name} at ${cheapest.NextCostUsd:N0} (Have ${_walletBalanceUsd:N2}).";
            return;
        }

        RpgUpgradeStatusText = $"🛒 Bought {bought} upgrade level{(bought == 1 ? "" : "s")} for {ProfileTitleDefinition.FormatCompactUsd(spent)}!";
        _caseAudio.PlaySlotWin();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void PerformAscensionReset()
    {
        if (IsModifierCaseSpinning) return;
        if (!_rpgUpgrades.CanAscend)
        {
            RpgUpgradeStatusText = "Max all 12 RPG upgrades to Level 5 before Ascending!";
            return;
        }

        int nextAsc = _rpgUpgrades.AscensionLevel + 1;
        var ascTitle = CaseSimulatorService.GetAscensionTitle(nextAsc);
        double invVal = CaseInventory.Sum(i => i.ValueUsd);

        AscensionModalHeadline = $"⚡  ASCEND TO PRESTIGE {nextAsc}  ⚡";
        AscensionModalSummary =
            $"Ascending unlocks '{ascTitle.Title}' and grants +{nextAsc * 0.5:0.0}× PERMANENT Luck (case prices scale ×1.3 per Ascension).\n\n" +
            $"⚠️  Your Wallet (${_walletBalanceUsd:N2}) and RPG Upgrades will reset to $0.00 / Lv 0.\n" +
            $"🪙  To Ascend, you MUST flip the Prestige Coin (50/50): HEADS keeps your entire Inventory ({CaseInventory.Count} items · ${invVal:N2}), TAILS wipes everything!";
        AscensionModalResultText = string.Empty;
        AscensionModalFlipping = false;
        AscensionModalDone = false;
        IsAscensionModalOpen = true;
    }

    [RelayCommand]
    private async Task AscendWithInventoryCoinflipAsync()
    {
        if (!_rpgUpgrades.CanAscend || AscensionModalFlipping || AscensionModalDone || IsModifierCaseSpinning)
            return;

        AscensionModalFlipping = true;
        AscensionModalResultText = "🪙 Flipping Prestige Coin for your Inventory...";
        _caseAudio.PlayUnlock();
        await Task.Delay(1100);

        bool keptInventory = _caseRng.Next(2) == 0;
        ExecuteAscension(keepInventory: keptInventory);
        AscensionModalFlipping = false;
        AscensionModalDone = true;

        int asc = _rpgUpgrades.AscensionLevel;
        if (keptInventory)
        {
            AscensionModalResultText = $"🎉 HEADS! YOU KEPT YOUR ENTIRE INVENTORY ({CaseInventory.Count} items)!\nAscension Prestige {asc} active (+{asc * 0.5:0.0}× Permanent Luck)!";
            _caseAudio.PlaySlotWin();
        }
        else
        {
            AscensionModalResultText = $"💀 TAILS! Your Inventory & Wallet were wiped clean.\nAscension Prestige {asc} active (+{asc * 0.5:0.0}× Permanent Luck) — rebuild stronger!";
        }
    }

    [RelayCommand]
    private void AscendResetAll()
    {
        if (!_rpgUpgrades.CanAscend || AscensionModalFlipping || AscensionModalDone || IsModifierCaseSpinning)
            return;

        ExecuteAscension(keepInventory: false);
        AscensionModalDone = true;
        int asc = _rpgUpgrades.AscensionLevel;
        AscensionModalResultText = $"⚡ Ascended to Prestige {asc} (+{asc * 0.5:0.0}× Permanent Luck)! Wallet, Upgrades & Inventory reset.";
        _caseAudio.PlaySlotWin();
    }

    [RelayCommand]
    private void CloseAscensionModal()
    {
        if (AscensionModalFlipping)
            return;
        IsAscensionModalOpen = false;
        AscensionModalDone = false;
    }

    private void ExecuteAscension(bool keepInventory)
    {
        if (IsModifierCaseSpinning) return;
        int nextAsc = _rpgUpgrades.AscensionLevel + 1;
        _rpgUpgrades = new RpgUpgradeState(0, 0, 0, 0, 0, nextAsc);
        _diamonds++;
        _retroactiveAscensionDiamondsAwarded = nextAsc;
        var ascTitle = CaseSimulatorService.GetAscensionTitle(nextAsc);
        _ownedTitleIds.Add(ascTitle.Id);
        _equippedTitleId = ascTitle.Id;

        // Always reset Wallet to $0.00 on Ascension
        _walletBalanceUsd = 0.0;

        // Reset Inventory unless the user won the 50/50 Keep-Inventory Coinflip
        if (!keepInventory)
        {
            CaseInventory.Clear();
            _lastSpinItems.Clear();
            RefreshLastSpinSellState();
        }

        RpgUpgradeStatusText = keepInventory
            ? $"⚡ ASCENSION PRESTIGE {nextAsc} COMPLETE (+1 💎 Diamond · KEPT INVENTORY via Coinflip)! +{nextAsc * 0.5:0.0}× Luck & '{ascTitle.Title}'!"
            : $"⚡ ASCENSION PRESTIGE {nextAsc} COMPLETE (+1 💎 Diamond)! Wallet & Inventory reset · +{nextAsc * 0.5:0.0}× Luck & '{ascTitle.Title}'!";

        RefreshCaseKpis();
        RebuildFilteredInventory();
        RefreshRpgUpgradesUi();
        RefreshTitleShop();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void PerformFreshStart()
    {
        if (IsModifierCaseSpinning || IsCaseSpinning || IsLootPoolSpinning || IsUpgraderRolling || IsJackpotEventOpen || AscensionModalFlipping)
            return;

        int currentAsc = _rpgUpgrades.AscensionLevel;
        bool qualifiesForRewards = currentAsc >= RpgUpgradeState.MaxAscensionLevel;
        const int freshStartDiamondReward = 5;

        string rewardNotice = qualifiesForRewards
            ? $"REWARD (Ascension {RpgUpgradeState.MaxAscensionLevel} reached!): +💎 {freshStartDiamondReward} Bonus Diamonds & +1 Fresh Start Cycle credit!"
            : $"NO REWARDS (Ascension {currentAsc}/{RpgUpgradeState.MaxAscensionLevel}): Reach Ascension {RpgUpgradeState.MaxAscensionLevel} before Fresh Starting to earn +💎 {freshStartDiamondReward} Diamonds & Fresh Start Cycle credit.";

        string warning =
            "FRESH START wipes EVERYTHING you own:\n\n" +
            "  • Wallet, bank, inventory, upgrades & ascensions\n" +
            "  • Diamonds, Collection Book, emblems & museum\n" +
            "  • Monument, refinery, estates, ventures, Sink Hall & donations\n" +
            "  • Crafts, crypto and stats\n\n" +
            "It ONLY keeps your Titles and your All-Time Best Pulls.\n\n" +
            rewardNotice + "\n\nStart fresh?";
        var owner = System.Windows.Application.Current?.MainWindow;
        var answer = owner is null
            ? System.Windows.MessageBox.Show(warning, "Fresh Start", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning, System.Windows.MessageBoxResult.No)
            : System.Windows.MessageBox.Show(owner, warning, "Fresh Start", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning, System.Windows.MessageBoxResult.No);
        if (answer != System.Windows.MessageBoxResult.Yes)
            return;

        StopAutoSpin();
        var keptBestPulls = ProfileAllTimePulls.ToList();   // titles (_ownedTitleIds / _equippedTitleId) are left untouched below

        // ---- wipe everything that is owned or earned
        if (qualifiesForRewards)
            _freshStartCount++;
        _casesOpenedCount = 0;
        _caseGoldsHitCount = 0;
        _caseTotalSpentUsd = 0;
        _caseSoldProceedsUsd = 0;
        _rpgUpgrades = new RpgUpgradeState();
        _walletBalanceUsd = CaseSimulatorService.DefaultStartingWalletUsd;
        _bankBalanceUsd = 0;
        _bankPrincipalUsd = 0;
        _hiLoMaxStreakBonus = 0;
        _monumentFortuneLevel = 0;
        _monumentAnomalyLevel = 0;
        _monumentMidasLevel = 0;
        _monumentEternityLevel = 0;
        _monumentRebirthCount = 0;
        _diamonds = qualifiesForRewards ? freshStartDiamondReward : 0;
        _retroactiveAscensionDiamondsAwarded = 0;
        _refineryDiamondsSynthesized = 0;
        _refineryOverclockLevel = 0;
        _wheelBoostExpiresUtc = DateTimeOffset.MinValue;

        CaseInventory.Clear();
        _lastSpinItems.Clear();
        _recentCasePullHistory.Clear();
        RebuildRecentPulls();
        ProfileAllTimeCrafts.Clear();
        foreach (var coin in CryptoCoins)
        {
            coin.OwnedUnits = 0;
            coin.AvgBuyPrice = 0;
        }

        _collectionBookRecords.Clear();
        _collectionBookRowsByItemKey.Clear();
        _collectionBookRowProgress.Clear();
        CollectionBookCompletedRows = 0;

        // ---- re-run each feature's loader with a blank profile (identity, friends, titles & best pulls carried over)
        var blank = BuildCurrentProfileState() with
        {
            RpgUpgrades = _rpgUpgrades,
            BankBalanceUsd = 0,
            BankPrincipalUsd = 0,
            AllTimeBestPulls = keptBestPulls,
            CollectionBookEntries = [],
            Last30CasePulls = [],
            AllTimeBestCrafts = [],
            OwnedProperties = [],
            OwnedVentures = [],
            TotalDonatedUsd = 0,
            PhilanthropyDiamondsAwarded = 0,
            EquippedEmblemId = null,
            OwnedEmblemIds = [],
            OwnedMuseumExhibitIds = [],
            SinkHallLevels = []
        };
        InitializeRealEstateAndWheel(blank);
        InitializeVentures(blank);
        InitializePhilanthropy(blank);
        InitializeEmblemsAndMuseum(blank);
        InitializeSinkHall(blank);

        DiamondsBalanceDisplay = IsDevInfiniteMoneyActive ? "💎 ∞" : $"💎 {_diamonds:N0}";
        RpgUpgradeStatusText = qualifiesForRewards
            ? $"🔄 FRESH START CYCLE #{_freshStartCount + 1} BEGUN (+💎 {freshStartDiamondReward} Bonus Diamonds)! Titles & All-Time Best Pulls were kept."
            : "🔄 EARLY FRESH START COMPLETE (No rewards — reach Ascension 30 next time for +💎 5 Diamonds & Cycle credit). Titles & All-Time Best Pulls were kept.";
        _caseAudio.PlaySlotWin();
        RefreshCaseKpis();
        RefreshBankUi();
        RefreshMonumentUi();
        RefreshRefineryUi();
        RefreshHiLoStreakUpgradeUi();
        RefreshLastSpinSellState();
        RebuildFilteredInventory();
        RefreshSocialSelectableInventory();
        RefreshCollectionBookItems();
        RefreshRpgUpgradesUi();
        RefreshTitleShop();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void SelectFriendsSyncFolder()
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Choose Shared Folder (OneDrive / Dropbox / LAN) for Auto-Updating Friends"
        };
        if (dlg.ShowDialog() != true || string.IsNullOrWhiteSpace(dlg.FolderName))
            return;

        _friendsSyncFolderPath = dlg.FolderName;
        FriendsSyncFolderDisplay = _friendsSyncFolderPath;
        SyncFriendsFolder();
        SaveCaseSimState();
        FriendsStatusText = $"Auto-Sync folder linked! Friends sharing this folder will update automatically every 25s.";
    }

    private void SyncFriendsFolder()
    {
        if (string.IsNullOrWhiteSpace(_friendsSyncFolderPath) || string.IsNullOrWhiteSpace(_myFriendCode))
            return;

        try
        {
            System.IO.Directory.CreateDirectory(_friendsSyncFolderPath);
            var self = BuildSelfFriendEntry();
            var selfFile = System.IO.Path.Combine(_friendsSyncFolderPath, $"{_myFriendCode}.json");
            var opts = new System.Text.Json.JsonSerializerOptions { WriteIndented = false, PropertyNameCaseInsensitive = true };
            System.IO.File.WriteAllText(selfFile, System.Text.Json.JsonSerializer.Serialize(self, opts));

            bool changed = false;
            foreach (var file in System.IO.Directory.GetFiles(_friendsSyncFolderPath, "EXILE-*.json"))
            {
                try
                {
                    var entry = System.Text.Json.JsonSerializer.Deserialize<FriendProfileEntry>(System.IO.File.ReadAllText(file), opts);
                    if (entry is null || string.IsNullOrWhiteSpace(entry.FriendCode)) continue;
                    if (entry.FriendCode.Equals(_myFriendCode, StringComparison.OrdinalIgnoreCase)) continue;

                    int idx = _friends.FindIndex(f => f.FriendCode.Equals(entry.FriendCode, StringComparison.OrdinalIgnoreCase));
                    if (idx >= 0)
                    {
                        if (entry.UpdatedAtUtc > _friends[idx].UpdatedAtUtc || Math.Abs(entry.NetWorthUsd - _friends[idx].NetWorthUsd) > 0.01)
                        {
                            _friends[idx] = entry;
                            changed = true;
                        }
                    }
                    else
                    {
                        _friends.Add(entry);
                        changed = true;
                    }
                }
                catch { }
            }

            if (changed)
                RefreshFriendsLeaderboard();
        }
        catch { }
    }

    private FriendProfileEntry BuildSelfFriendEntry()
    {
        double invVal = Math.Round(CaseInventory.Sum(i => i.ValueUsd), 2);
        double estatesVal = Math.Round(GetTotalRealEstateValueUsd(), 2);
        // Leaderboard Net Worth = Sum of Real Estate Portfolio + Vault Bank Balance!
        double netWorth = Math.Round(_bankBalanceUsd + estatesVal, 2);
        double totalEarned = Math.Round(Math.Max(netWorth + _walletBalanceUsd + invVal, _caseSoldProceedsUsd + netWorth), 2);
        int resets = _freshStartCount + _monumentRebirthCount;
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
            DateTimeOffset.UtcNow,
            totalEarned,
            resets,
            _rpgUpgrades.AscensionLevel,
            _equippedEmblemId);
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
            "Total Earned" => entries.OrderByDescending(x => Math.Max(x.Entry.TotalMoneyEarnedUsd, x.Entry.NetWorthUsd)),
            "Ascensions" => entries.OrderByDescending(x => x.Entry.AscensionLevel).ThenByDescending(x => x.Entry.NetWorthUsd),
            "Resets" => entries.OrderByDescending(x => x.Entry.ResetsCount).ThenByDescending(x => x.Entry.NetWorthUsd),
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
            double earnedVal = Math.Max(e.TotalMoneyEarnedUsd, e.NetWorthUsd);
            string? embUri = CaseSimulatorService.AllEmblems
                .FirstOrDefault(em => em.Id.Equals(e.EquippedEmblemId, StringComparison.OrdinalIgnoreCase))?.ImageUri;
            FriendsLeaderboard.Add(new LeaderboardRowVm(
                rankStr,
                isSelf ? $"{e.DisplayName} (You)" : e.DisplayName,
                e.EquippedTitle,
                e.EquippedTitleColorHex,
                e.AvatarBadge,
                e.AvatarAccentHex,
                e.FriendCode,
                isSelf,
                ProfileTitleDefinition.FormatCompactUsd(e.NetWorthUsd),
                ProfileTitleDefinition.FormatCompactUsd(e.WalletBalanceUsd),
                $"{e.CasesOpenedCount:N0} cases",
                $"★ {e.GoldsHitCount}",
                ProfileTitleDefinition.FormatCompactUsd(earnedVal),
                $"{e.ResetsCount:N0}",
                $"Asc {e.AscensionLevel}",
                embUri));
            rank++;
        }
    }

    private static readonly System.Net.Http.HttpClient CloudFriendsHttp = new() { Timeout = TimeSpan.FromSeconds(6) };
    private static readonly System.Text.Json.JsonSerializerOptions CloudFriendsJsonOpts = new() { PropertyNameCaseInsensitive = true };
    private DateTimeOffset _lastCloudPublishUtc = DateTimeOffset.MinValue;
    private bool _isCloudSyncingFriends;

    private static string BuildCloudFriendTopic(string friendCode)
    {
        var clean = new string(friendCode.Trim().ToUpperInvariant().Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray());
        return $"poe2comp-v1-{clean}";
    }

    private async Task PublishSelfToCloudAsync(bool force = false)
    {
        if (string.IsNullOrWhiteSpace(_myFriendCode)) return;
        if (!force && (DateTimeOffset.UtcNow - _lastCloudPublishUtc).TotalSeconds < 5) return;

        try
        {
            var self = BuildSelfFriendEntry();
            var json = System.Text.Json.JsonSerializer.Serialize(self, CloudFriendsJsonOpts);
            using var content = new System.Net.Http.StringContent(json, System.Text.Encoding.UTF8, "application/json");
            var resp = await CloudFriendsHttp.PostAsync($"https://ntfy.sh/{BuildCloudFriendTopic(_myFriendCode)}", content);
            if (resp.IsSuccessStatusCode)
                _lastCloudPublishUtc = DateTimeOffset.UtcNow;
        }
        catch { }
    }

    private static async Task<FriendProfileEntry?> FetchFriendFromCloudAsync(string friendCode)
    {
        try
        {
            var url = $"https://ntfy.sh/{BuildCloudFriendTopic(friendCode)}/json?poll=1&since=12h";
            var text = await CloudFriendsHttp.GetStringAsync(url);
            if (string.IsNullOrWhiteSpace(text)) return null;

            FriendProfileEntry? latest = null;
            foreach (var rawLine in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                try
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(rawLine);
                    if (doc.RootElement.TryGetProperty("event", out var ev) && ev.GetString() == "message"
                        && doc.RootElement.TryGetProperty("message", out var msg))
                    {
                        var payload = msg.GetString();
                        if (string.IsNullOrWhiteSpace(payload)) continue;
                        var parsed = System.Text.Json.JsonSerializer.Deserialize<FriendProfileEntry>(payload, CloudFriendsJsonOpts);
                        if (parsed is not null && !string.IsNullOrWhiteSpace(parsed.FriendCode))
                        {
                            if (latest is null || parsed.UpdatedAtUtc >= latest.UpdatedAtUtc)
                                latest = parsed;
                        }
                    }
                }
                catch { }
            }
            return latest;
        }
        catch
        {
            return null;
        }
    }

    private async Task SyncFriendsCloudAsync(bool forcePublish = false)
    {
        if (_isCloudSyncingFriends || string.IsNullOrWhiteSpace(_myFriendCode)) return;
        _isCloudSyncingFriends = true;
        try
        {
            await PublishSelfToCloudAsync(forcePublish);
            var snapshotCodes = _friends
                .Select(f => f.FriendCode)
                .Where(c => !string.IsNullOrWhiteSpace(c) && !c.Equals(_myFriendCode, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            bool anyChanged = false;
            var fetchTasks = snapshotCodes.Select(async code => (Code: code, Remote: await FetchFriendFromCloudAsync(code))).ToArray();
            var fetched = await Task.WhenAll(fetchTasks);
            foreach (var (code, remote) in fetched)
            {
                if (remote is null) continue;

                int idx = _friends.FindIndex(f => f.FriendCode.Equals(code, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    var cur = _friends[idx];
                    if (remote.UpdatedAtUtc > cur.UpdatedAtUtc
                        || Math.Abs(remote.NetWorthUsd - cur.NetWorthUsd) > 0.01
                        || !string.Equals(remote.DisplayName, cur.DisplayName, StringComparison.Ordinal)
                        || !string.Equals(remote.EquippedTitle, cur.EquippedTitle, StringComparison.Ordinal)
                        || !string.Equals(remote.EquippedEmblemId, cur.EquippedEmblemId, StringComparison.Ordinal))
                    {
                        _friends[idx] = remote;
                        anyChanged = true;
                    }
                }
            }

            if (anyChanged)
            {
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    RefreshFriendsLeaderboard();
                    SaveCaseSimState();
                });
            }
        }
        finally
        {
            _isCloudSyncingFriends = false;
        }
    }

    [RelayCommand]
    private void CopyMyFriendShareCode()
    {
        try
        {
            System.Windows.Clipboard.SetText(_myFriendCode);
            _ = PublishSelfToCloudAsync(force: true);
            FriendsStatusText = $"Copied your live Friend Code ({_myFriendCode}) & synced to cloud! Send it to friends — your stats auto-update every 5s and PvP trades/battles refresh every 3s!";
        }
        catch (Exception ex)
        {
            FriendsStatusText = $"Could not copy friend code: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task AddOrUpdateFriend()
    {
        var raw = (AddFriendCodeInput ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            FriendsStatusText = "Enter a Friend Code (e.g. EXILE-4F9A) to add a live auto-updating friend!";
            return;
        }

        // Support legacy POE2F1: snapshot codes as well as short live Friend Codes (EXILE-XXXX)
        if (CaseSimulatorService.TryDecodeFriendShareCode(raw, out var decoded) && decoded is not null)
        {
            if (decoded.FriendCode.Equals(_myFriendCode, StringComparison.OrdinalIgnoreCase))
            {
                FriendsStatusText = "That's your own Friend Code — you're already on your Leaderboard!";
                return;
            }
            UpsertFriendEntry(decoded);
            AddFriendCodeInput = string.Empty;
            FriendsStatusText = $"Added '{decoded.DisplayName}' ({decoded.FriendCode}) — will auto-update live every 25s!";
            RefreshFriendsLeaderboard();
            SaveCaseSimState();
            _ = SyncFriendsCloudAsync();
            return;
        }

        var normalizedCode = raw.ToUpperInvariant();
        if (!normalizedCode.StartsWith("EXILE-", StringComparison.OrdinalIgnoreCase) || normalizedCode.Length < 8)
        {
            FriendsStatusText = "Invalid Friend Code. Ask your friend for their Friend Code (e.g. EXILE-4F9A) from the Profile tab.";
            return;
        }

        if (normalizedCode.Equals(_myFriendCode, StringComparison.OrdinalIgnoreCase))
        {
            FriendsStatusText = "That's your own Friend Code — you're already on your Leaderboard!";
            return;
        }

        FriendsStatusText = $"Looking up live profile for {normalizedCode}...";
        var liveFriend = await FetchFriendFromCloudAsync(normalizedCode);
        if (liveFriend is not null)
        {
            UpsertFriendEntry(liveFriend);
            FriendsStatusText = $"✓ Added live friend '{liveFriend.DisplayName}' ({normalizedCode})! Auto-updates automatically every 25s.";
        }
        else
        {
            UpsertFriendEntry(new FriendProfileEntry(
                normalizedCode,
                normalizedCode,
                "⏳ Waiting for live sync...",
                "#94A3B8",
                "⚔",
                "#38BDF8",
                0,
                0,
                0,
                0,
                0,
                DateTimeOffset.MinValue));
            FriendsStatusText = $"Added {normalizedCode}! Their live stats will populate & auto-update automatically as soon as they open the app.";
        }

        AddFriendCodeInput = string.Empty;
        RefreshFriendsLeaderboard();
        SaveCaseSimState();
    }

    private void UpsertFriendEntry(FriendProfileEntry entry)
    {
        int existingIdx = _friends.FindIndex(f => f.FriendCode.Equals(entry.FriendCode, StringComparison.OrdinalIgnoreCase));
        if (existingIdx >= 0)
            _friends[existingIdx] = entry;
        else
            _friends.Add(entry);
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
            .Take(20);
        foreach (var item in top)
            ProfileTopTrophies.Add(item);

        ProfileInventoryItems.Clear();
        foreach (var item in CaseInventory.OrderByDescending(i => i.ValueUsd).Take(30))
            ProfileInventoryItems.Add(item);

        double invTotal = CaseInventory.Sum(i => i.ValueUsd);
        ProfileInventorySummaryText = CaseInventory.Count > 30
            ? $"Showing top 30 of {CaseInventory.Count:N0} items · Total Inventory Value: {ProfileTitleDefinition.FormatCompactUsd(invTotal)}"
            : $"{CaseInventory.Count:N0} items · Total Inventory Value: {ProfileTitleDefinition.FormatCompactUsd(invTotal)}";
    }

    [RelayCommand]
    private void ResetAllTimeBestPulls()
    {
        ProfileAllTimePulls.Clear();
        ProfileShopStatus = "Cleared All-Time Most Valuable Pulls! Fresh records will track from your next pulls.";
        SaveCaseSimState();
    }

    private void RefreshTitleShop()
    {
        PrestigeTitleShopItems.Clear();

        var allTitles = new List<ProfileTitleDefinition>(CaseSimulatorService.AllPrestigeTitles);
        for (int a = 1; a <= _rpgUpgrades.AscensionLevel; a++)
            allTitles.Add(CaseSimulatorService.GetAscensionTitle(a));

        var equippedDef = allTitles.FirstOrDefault(t => t.Id.Equals(_equippedTitleId, StringComparison.OrdinalIgnoreCase))
            ?? allTitles[0];
        EquippedTitleDisplay = equippedDef.Title;
        EquippedTitleColorHex = equippedDef.ColorHex;
        EquippedTitleBannerImageUri = equippedDef.BannerImageUri ?? string.Empty;
        HasEquippedTitleBanner = equippedDef.HasBannerImage;
        EquippedTitleTierRank = ProfileTitleItemVm.GetTierRank(equippedDef.Id, equippedDef.PriceUsd, equippedDef.DiamondPrice);
        EquippedTitleTierLabel = ProfileTitleItemVm.GetTierLabel(EquippedTitleTierRank);
        IsDiamondTitleEquipped = equippedDef.IsDiamondOnly;
        EquippedTitleFlairId = equippedDef.Id;
        EquippedTitleFlairPriceUsd = equippedDef.PriceUsd;
        EquippedTitleFlairDiamondPrice = equippedDef.DiamondPrice;
        IsTranscendentTitleEquipped = equippedDef.IsDiamondOnly || equippedDef.PriceUsd >= 500_000_000
            || (equippedDef.Id.StartsWith("asc_", StringComparison.OrdinalIgnoreCase) && int.TryParse(equippedDef.Id[4..], out int ascN) && ascN >= 11);
        IsMetaBreakTitleEquipped = equippedDef.IsDiamondOnly || equippedDef.PriceUsd >= 250_000_000
            || equippedDef.Id.Equals("metabreaker", StringComparison.OrdinalIgnoreCase)
            || (equippedDef.Id.StartsWith("asc_", StringComparison.OrdinalIgnoreCase) && int.TryParse(equippedDef.Id[4..], out int ascM) && ascM >= 10);
        IsPrestigeTitleEquipped = equippedDef.IsDiamondOnly || equippedDef.PriceUsd >= 1_000_000 || equippedDef.Id.StartsWith("asc_", StringComparison.OrdinalIgnoreCase);

        foreach (var t in allTitles)
        {
            bool owned = _ownedTitleIds.Contains(t.Id);
            bool equipped = t.Id.Equals(_equippedTitleId, StringComparison.OrdinalIgnoreCase);
            string label = equipped ? "Equipped ✓" : owned ? "Equip" : $"Buy ({t.PriceDisplay})";
            PrestigeTitleShopItems.Add(new ProfileTitleItemVm(t, owned, equipped, label));
        }

        ApplyTitleFilters();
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

        if (item.Def.IsDiamondOnly)
        {
            if (!IsDevInfiniteMoneyActive && _diamonds < item.Def.DiamondPrice)
            {
                ProfileShopStatus = $"Need 💎 {item.Def.DiamondPrice:N0} Diamonds to buy '{item.Title}' (Have 💎 {_diamonds:N0}).";
                return;
            }
            if (!IsDevInfiniteMoneyActive)
                _diamonds -= item.Def.DiamondPrice;
        }
        else
        {
            if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < item.Def.PriceUsd)
            {
                ProfileShopStatus = $"Need {item.Def.PriceDisplay} in Wallet to buy '{item.Title}' (Have ${_walletBalanceUsd:N2}).";
                return;
            }
            if (!IsDevInfiniteMoneyActive)
                _walletBalanceUsd = Math.Round(_walletBalanceUsd - item.Def.PriceUsd, 2);
        }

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
