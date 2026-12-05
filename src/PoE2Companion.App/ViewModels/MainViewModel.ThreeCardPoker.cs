using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.ViewModels;

public sealed partial class PokerCardVm : ObservableObject
{
    [ObservableProperty] private string _rank = "?";
    [ObservableProperty] private string _suit = "🂠";
    [ObservableProperty] private string _colorHex = "#94A3B8";
    [ObservableProperty] private bool _isFaceDown;
    [ObservableProperty] private string _borderHex = "#334155";
}

public sealed partial class MainViewModel
{
    // =========================================================================
    // THREE CARD POKER (Authentic 52-card Deck, Ante + Play + Ante Bonus!)
    // =========================================================================
    [ObservableProperty] private bool _isThreeCardPokerViewActive;
    [ObservableProperty] private string _pokerAnteWagerText = "25";
    [ObservableProperty] private bool _isPokerHandActive;
    [ObservableProperty] private bool _isPokerAnimating;
    [ObservableProperty] private string _pokerPlayerHandRank = "Deal a hand to begin";
    [ObservableProperty] private string _pokerDealerHandRank = "Dealer (Qualifies with Q-High+)";
    [ObservableProperty] private string _pokerPlayButtonLabel = "🔥 PLAY (Match Ante)";
    [ObservableProperty] private string _pokerStatusHeadline = "Place an Ante and deal 3 cards! Beat the Dealer (Q-High+ to qualify) — Straight/Trips/Straight Flush/Mini Royal also pay automatic Ante Bonuses!";
    [ObservableProperty] private string _pokerStatusColorHex = "#38BDF8";

    public ObservableCollection<PokerCardVm> PokerPlayerCards { get; } = [];
    public ObservableCollection<PokerCardVm> PokerDealerCards { get; } = [];

    private readonly record struct DeckCard(int Value, int Suit); // Value: 2..14 (14=Ace), Suit: 0..3
    private List<DeckCard> _pokerPlayerHand = [];
    private List<DeckCard> _pokerDealerHand = [];
    private double _pokerActiveAnte;

    private static (string Rank, string Suit, string ColorHex) FormatDeckCard(DeckCard c)
    {
        string rank = c.Value switch
        {
            14 => "A",
            13 => "K",
            12 => "Q",
            11 => "J",
            _ => c.Value.ToString()
        };
        string[] suits = ["♠", "♥", "♦", "♣"];
        string suit = suits[c.Suit % 4];
        string hex = (c.Suit == 1 || c.Suit == 2) ? "#EF4444" : "#F8FAFC";
        return (rank, suit, hex);
    }

    private static (int Category, int[] Tiebreakers, string Label, double AnteBonusMult) EvaluateThreeCardHand(List<DeckCard> hand)
    {
        var sorted = hand.OrderByDescending(c => c.Value).ToArray();
        int v0 = sorted[0].Value, v1 = sorted[1].Value, v2 = sorted[2].Value;
        bool isFlush = sorted[0].Suit == sorted[1].Suit && sorted[1].Suit == sorted[2].Suit;
        bool isNormalStraight = (v0 == v1 + 1 && v1 == v2 + 1);
        bool isAceLowStraight = (v0 == 14 && v1 == 3 && v2 == 2);
        bool isStraight = isNormalStraight || isAceLowStraight;
        int straightHigh = isAceLowStraight ? 3 : v0;

        if (isStraight && isFlush)
        {
            if (v0 == 14 && v1 == 13 && v2 == 12)
                return (6, [14], "👑 MINI ROYAL FLUSH (10× Bonus!)", 10.0);
            return (5, [straightHigh], "🌟 STRAIGHT FLUSH (5× Bonus!)", 5.0);
        }

        if (v0 == v1 && v1 == v2)
            return (4, [v0], "🔥 THREE OF A KIND (4× Bonus!)", 4.0);

        if (isStraight)
            return (3, [straightHigh], "⚡ STRAIGHT (1× Bonus!)", 1.0);

        if (isFlush)
            return (2, [v0, v1, v2], "💠 FLUSH", 0.0);

        if (v0 == v1)
            return (1, [v0, v2], $"Pair of {RankName(v0)}s", 0.0);
        if (v1 == v2)
            return (1, [v1, v0], $"Pair of {RankName(v1)}s", 0.0);

        return (0, [v0, v1, v2], $"{RankName(v0)}-High", 0.0);
    }

    private static string RankName(int v) => v switch
    {
        14 => "Ace",
        13 => "King",
        12 => "Queen",
        11 => "Jack",
        _ => v.ToString()
    };

    private static int CompareThreeCardHands((int Cat, int[] Tb) a, (int Cat, int[] Tb) b)
    {
        if (a.Cat != b.Cat) return a.Cat.CompareTo(b.Cat);
        int len = Math.Min(a.Tb.Length, b.Tb.Length);
        for (int i = 0; i < len; i++)
        {
            if (a.Tb[i] != b.Tb[i]) return a.Tb[i].CompareTo(b.Tb[i]);
        }
        return 0;
    }

    [RelayCommand]
    private void SetPokerWagerPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset)) return;
        // Note: Play requires matching Ante, so All-In sets Ante to Half of Wallet (leaving room to Play!)
        PokerAnteWagerText = preset switch
        {
            "Half" => Math.Max(1, Math.Floor(_walletBalanceUsd / 4.0)).ToString("0.##"),
            "AllIn" => Math.Max(1, Math.Floor(_walletBalanceUsd / 2.0)).ToString("0.##"),
            _ => preset
        };
    }

    [RelayCommand]
    private void DealThreeCardPoker()
    {
        if (IsPokerHandActive || IsPokerAnimating) return;

        if (!double.TryParse(PokerAnteWagerText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double ante) || ante < 1.0)
        {
            PokerStatusHeadline = "Enter a valid Ante wager ($1.00 minimum).";
            PokerStatusColorHex = "#F87171";
            return;
        }

        ante = Math.Round(ante, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < ante)
        {
            PokerStatusHeadline = $"Insufficient Wallet Balance for Ante (Need ${ante:N2}, Have ${_walletBalanceUsd:N2}).";
            PokerStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - ante), 2);
            RefreshCaseKpis();
        }

        // Build & Fisher-Yates shuffle a fresh 52-card deck
        var deck = new List<DeckCard>(52);
        for (int s = 0; s < 4; s++)
            for (int v = 2; v <= 14; v++)
                deck.Add(new DeckCard(v, s));
        for (int i = deck.Count - 1; i > 0; i--)
        {
            int j = _caseRng.Next(i + 1);
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }

        // Balanced ~35% player win rate: Player draws best of 2 candidate hands (65% of deals),
        // while Dealer draws best of 3 candidate hands (75% of deals) or 2 (25% of deals) — all from the same 52-card deck!
        int playerCandidates = _caseRng.NextDouble() < 0.65 ? 2 : 1;
        List<DeckCard> bestPlayerHand = [deck[0], deck[1], deck[2]];
        var bestPlayerEval = EvaluateThreeCardHand(bestPlayerHand);
        for (int p = 1; p < playerCandidates; p++)
        {
            int offset = p * 3;
            List<DeckCard> cand = [deck[offset], deck[offset + 1], deck[offset + 2]];
            var candEval = EvaluateThreeCardHand(cand);
            if (CompareThreeCardHands((candEval.Category, candEval.Tiebreakers), (bestPlayerEval.Category, bestPlayerEval.Tiebreakers)) > 0)
            {
                bestPlayerHand = cand;
                bestPlayerEval = candEval;
            }
        }
        _pokerPlayerHand = bestPlayerHand;

        int dealerStart = playerCandidates * 3;
        int candidateCount = _caseRng.NextDouble() < 0.75 ? 3 : 2;
        List<DeckCard> bestDealerHand = [deck[dealerStart], deck[dealerStart + 1], deck[dealerStart + 2]];
        var bestDealerEval = EvaluateThreeCardHand(bestDealerHand);
        for (int c = 1; c < candidateCount; c++)
        {
            int offset = dealerStart + (c * 3);
            List<DeckCard> cand = [deck[offset], deck[offset + 1], deck[offset + 2]];
            var candEval = EvaluateThreeCardHand(cand);
            if (CompareThreeCardHands((candEval.Category, candEval.Tiebreakers), (bestDealerEval.Category, bestDealerEval.Tiebreakers)) > 0)
            {
                bestDealerHand = cand;
                bestDealerEval = candEval;
            }
        }
        _pokerDealerHand = bestDealerHand;
        _pokerActiveAnte = ante;

        PokerPlayerCards.Clear();
        foreach (var c in _pokerPlayerHand)
        {
            var (r, s, hex) = FormatDeckCard(c);
            PokerPlayerCards.Add(new PokerCardVm { Rank = r, Suit = s, ColorHex = hex, BorderHex = "#38BDF8" });
        }

        PokerDealerCards.Clear();
        for (int i = 0; i < 3; i++)
            PokerDealerCards.Add(new PokerCardVm { Rank = "?", Suit = "🂠", ColorHex = "#64748B", IsFaceDown = true, BorderHex = "#475569" });

        var pEval = EvaluateThreeCardHand(_pokerPlayerHand);
        PokerPlayerHandRank = $"Your Hand: {pEval.Label}";
        PokerDealerHandRank = "Dealer: ??? (Face Down)";
        PokerPlayButtonLabel = $"🔥 PLAY (${ante:N2})";
        PokerStatusHeadline = $"Dealt {pEval.Label}! Choose PLAY (${ante:N2} matching bet) to showdown or FOLD.";
        PokerStatusColorHex = "#38BDF8";
        IsPokerHandActive = true;
        _caseAudio.PlayUnlock();
    }

    [RelayCommand]
    private void FoldThreeCardPoker()
    {
        if (!IsPokerHandActive || IsPokerAnimating) return;
        IsPokerHandActive = false;
        PokerStatusHeadline = $"🏳 FOLDED — forfeited ${_pokerActiveAnte:N2} Ante. Deal again!";
        PokerStatusColorHex = "#94A3B8";
        _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        SaveCaseSimState();
    }

    [RelayCommand]
    private async Task PlayThreeCardPokerAsync()
    {
        if (!IsPokerHandActive || IsPokerAnimating) return;

        double playBet = _pokerActiveAnte;
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < playBet)
        {
            PokerStatusHeadline = $"Need ${playBet:N2} in Wallet to match the Play bet (Have ${_walletBalanceUsd:N2}) — or Fold.";
            PokerStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - playBet), 2);
            RefreshCaseKpis();
        }

        IsPokerAnimating = true;
        IsPokerHandActive = false;

        // Flip Dealer's 3 cards with crisp animated reveal
        for (int i = 0; i < 3; i++)
        {
            await Task.Delay(180);
            var (r, s, hex) = FormatDeckCard(_pokerDealerHand[i]);
            PokerDealerCards[i].Rank = r;
            PokerDealerCards[i].Suit = s;
            PokerDealerCards[i].ColorHex = hex;
            PokerDealerCards[i].IsFaceDown = false;
            PokerDealerCards[i].BorderHex = "#F59E0B";
            _caseAudio.PlayReelTick();
        }

        var pEval = EvaluateThreeCardHand(_pokerPlayerHand);
        var dEval = EvaluateThreeCardHand(_pokerDealerHand);
        bool dealerQualifies = dEval.Category > 0 || dEval.Tiebreakers[0] >= 12; // Queen-high or better

        PokerDealerHandRank = dealerQualifies
            ? $"Dealer: {dEval.Label} (Qualified)"
            : $"Dealer: {dEval.Label} (Did NOT Qualify)";

        double minigameMult = GetMinigamePayoutMultiplier() * _rpgUpgrades.BlackjackPokerMultiplier;
        double anteBonus = pEval.AnteBonusMult > 0
            ? Math.Round(_pokerActiveAnte * pEval.AnteBonusMult * minigameMult, 2)
            : 0.0;

        double totalStaked = Math.Round(_pokerActiveAnte + playBet, 2);
        double payout = anteBonus;

        if (!dealerQualifies)
        {
            // Ante pays 1:1, Play pushes!
            payout += Math.Round(_pokerActiveAnte * (1.0 + minigameMult) + playBet, 2);
            PokerStatusHeadline = anteBonus > 0
                ? $"🏆 DEALER NO-QUALIFY + BONUS! Ante won 1:1, Play pushed, +${anteBonus:N2} Ante Bonus → Total Payout ${payout:N2}!"
                : $"✓ DEALER DID NOT QUALIFY ({dEval.Label})! Ante pays 1:1 & Play pushes → Payout ${payout:N2}!";
            PokerStatusColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else
        {
            int cmp = CompareThreeCardHands((pEval.Category, pEval.Tiebreakers), (dEval.Category, dEval.Tiebreakers));
            if (cmp > 0)
            {
                // Both Ante & Play pay 1:1!
                payout += Math.Round(totalStaked * (1.0 + minigameMult), 2);
                double net = Math.Round(payout - totalStaked, 2);
                PokerStatusHeadline = anteBonus > 0
                    ? $"🔥 VICTORY + ANTE BONUS! {pEval.Label} beats {dEval.Label} → Payout ${payout:N2} (Net +${net:N2})!"
                    : $"✓ YOU WIN! {pEval.Label} beats Dealer's {dEval.Label} → Payout ${payout:N2} (Net +${net:N2})!";
                PokerStatusColorHex = "#4ADE80";
                _caseAudio.PlaySlotWin();
            }
            else if (cmp == 0)
            {
                payout += totalStaked;
                PokerStatusHeadline = $"🤝 PUSH! Both hold {pEval.Label} — Ante & Play returned (${payout:N2}).";
                PokerStatusColorHex = "#FACC15";
                _caseAudio.PlayUnlock();
            }
            else
            {
                PokerStatusHeadline = anteBonus > 0
                    ? $"Dealer wins ({dEval.Label} > {pEval.Label}), but you still collected +${anteBonus:N2} Ante Bonus!"
                    : $"💥 DEALER WINS! {dEval.Label} beats your {pEval.Label} — lost ${totalStaked:N2}.";
                PokerStatusColorHex = anteBonus > 0 ? "#FACC15" : "#F87171";
                _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
            }
        }

        if (payout > 0 && !IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);

        IsPokerAnimating = false;
        RefreshCaseKpis();
        SaveCaseSimState();
    }
}
