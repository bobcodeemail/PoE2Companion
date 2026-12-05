using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;
using PoE2Companion.Core.Services;

namespace PoE2Companion.App.ViewModels;

public sealed record ProfileEmblemItemVm(
    ProfileEmblemDefinition Def,
    bool IsOwned,
    bool IsEquipped,
    string ActionLabel)
{
    public string Id => Def.Id;
    public string Name => Def.Name;
    public string ImageUri => Def.ImageUri;
    public string ColorHex => Def.ColorHex;
    public string Description => Def.Description;
    public string PriceDisplay => Def.PriceDisplay;
}

public sealed record MuseumExhibitDefinition(
    string Id,
    string Name,
    string Emoji,
    string Description,
    double CostUsd,
    string AccentHex);

public sealed partial class MuseumExhibitVm : ObservableObject
{
    public MuseumExhibitDefinition Def { get; }
    [ObservableProperty] private bool _isOwned;
    [ObservableProperty] private string _buttonLabel;
    public bool CanBuy => !IsOwned;

    public MuseumExhibitVm(MuseumExhibitDefinition def, bool owned)
    {
        Def = def;
        _isOwned = owned;
        _buttonLabel = owned ? "ACQUIRED ✓" : $"Acquire ({ProfileTitleDefinition.FormatCompactUsd(def.CostUsd)})";
    }
}

public sealed partial class MainViewModel
{
    // =========================================================================
    // 1. PROFILE CUSTOMIZATION TAB (EMBLEMS + MW2 CALLING CARDS & TITLES)
    // =========================================================================
    [ObservableProperty] private bool _isCustomizeEmblemsSegmentActive = true;
    [ObservableProperty] private bool _isCustomizeTitlesSegmentActive;
    [ObservableProperty] private string _equippedEmblemImageUri = "pack://application:,,,/Assets/Emblems/emb_crosshair.png";
    [ObservableProperty] private bool _hasEquippedEmblem = true;
    [ObservableProperty] private string _equippedTitleBannerImageUri = string.Empty;
    [ObservableProperty] private bool _hasEquippedTitleBanner;
    [ObservableProperty] private string _emblemShopStatus = "Equip any owned MW2 Emblem to display it live next to your Calling Card!";

    public ObservableCollection<ProfileEmblemItemVm> EmblemShopItems { get; } = [];

    private string _equippedEmblemId = "emb_crosshair";
    private readonly HashSet<string> _ownedEmblemIds = new(StringComparer.OrdinalIgnoreCase) { "emb_crosshair" };

    [RelayCommand]
    private void SelectCustomizeSegment(string? segment)
    {
        if (string.IsNullOrWhiteSpace(segment)) return;
        IsCustomizeEmblemsSegmentActive = segment.Equals("Emblems", StringComparison.OrdinalIgnoreCase);
        IsCustomizeTitlesSegmentActive = segment.Equals("Titles", StringComparison.OrdinalIgnoreCase);
    }

    private void InitializeEmblemsAndMuseum(UserProfileState prof)
    {
        _ownedEmblemIds.Clear();
        _ownedEmblemIds.Add("emb_crosshair");
        if (prof.OwnedEmblemIds is not null)
        {
            foreach (var id in prof.OwnedEmblemIds)
                if (!string.IsNullOrWhiteSpace(id)) _ownedEmblemIds.Add(id);
        }
        _equippedEmblemId = !string.IsNullOrWhiteSpace(prof.EquippedEmblemId) && _ownedEmblemIds.Contains(prof.EquippedEmblemId)
            ? prof.EquippedEmblemId
            : "emb_crosshair";
        RefreshEmblemShop();

        _ownedMuseumExhibits.Clear();
        if (prof.OwnedMuseumExhibitIds is not null)
        {
            foreach (var id in prof.OwnedMuseumExhibitIds)
                if (!string.IsNullOrWhiteSpace(id)) _ownedMuseumExhibits.Add(id);
        }
        RefreshMuseumUi();
    }

    private void RefreshEmblemShop()
    {
        EmblemShopItems.Clear();
        var equipped = CaseSimulatorService.AllEmblems.FirstOrDefault(e => e.Id.Equals(_equippedEmblemId, StringComparison.OrdinalIgnoreCase))
            ?? CaseSimulatorService.AllEmblems[0];
        EquippedEmblemImageUri = equipped.ImageUri;
        HasEquippedEmblem = !string.IsNullOrWhiteSpace(equipped.ImageUri);
        RefreshFriendsLeaderboard();

        foreach (var e in CaseSimulatorService.AllEmblems)
        {
            bool owned = _ownedEmblemIds.Contains(e.Id);
            bool isEq = e.Id.Equals(_equippedEmblemId, StringComparison.OrdinalIgnoreCase);
            string label = isEq ? "Equipped ✓" : owned ? "Equip" : $"Buy ({e.PriceDisplay})";
            EmblemShopItems.Add(new ProfileEmblemItemVm(e, owned, isEq, label));
        }
    }

    [RelayCommand]
    private void BuyOrEquipEmblem(ProfileEmblemItemVm? item)
    {
        if (item is null) return;
        if (_ownedEmblemIds.Contains(item.Id))
        {
            _equippedEmblemId = item.Id;
            EmblemShopStatus = $"Equipped Emblem: {item.Name}!";
            RefreshEmblemShop();
            SaveCaseSimState();
            return;
        }

        if (item.Def.IsDiamondOnly)
        {
            if (!IsDevInfiniteMoneyActive && _diamonds < item.Def.DiamondPrice)
            {
                EmblemShopStatus = $"Need 💎 {item.Def.DiamondPrice:N0} Diamonds for '{item.Name}' (Have 💎 {_diamonds:N0}).";
                return;
            }
            if (!IsDevInfiniteMoneyActive) _diamonds -= item.Def.DiamondPrice;
        }
        else
        {
            if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < item.Def.PriceUsd)
            {
                EmblemShopStatus = $"Need {item.Def.PriceDisplay} in Wallet for '{item.Name}'.";
                return;
            }
            if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - item.Def.PriceUsd), 2);
        }

        _ownedEmblemIds.Add(item.Id);
        _equippedEmblemId = item.Id;
        EmblemShopStatus = $"Purchased & equipped Emblem '{item.Name}'!";
        _caseAudio.PlaySlotWin();
        RefreshEmblemShop();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // =========================================================================
    // 2. BACCARAT MINIGAME (Player 2× · Banker 1.95× · Tie 8×)
    // =========================================================================
    [ObservableProperty] private bool _isBaccaratViewActive;
    [ObservableProperty] private string _baccaratWagerText = "25";
    [ObservableProperty] private string _selectedBaccaratBet = "Player";
    [ObservableProperty] private bool _isBaccaratDealing;
    [ObservableProperty] private string _baccaratPlayerScoreText = "Player: 0";
    [ObservableProperty] private string _baccaratBankerScoreText = "Banker: 0";
    [ObservableProperty] private string _baccaratStatusHeadline = "Bet on Player (2×), Banker (1.95×), or Tie (8×)! Closest hand to 9 wins!";
    [ObservableProperty] private string _baccaratStatusColorHex = "#38BDF8";

    public ObservableCollection<PokerCardVm> BaccaratPlayerCards { get; } = [];
    public ObservableCollection<PokerCardVm> BaccaratBankerCards { get; } = [];

    [RelayCommand]
    private void SetBaccaratWagerPreset(string? preset)
    {
        if (!string.IsNullOrWhiteSpace(preset))
            BaccaratWagerText = ComputePercentWager(preset);
    }

    [RelayCommand]
    private void SelectBaccaratSide(string? side)
    {
        if (!string.IsNullOrWhiteSpace(side))
            SelectedBaccaratBet = side;
    }

    private static int BaccaratCardPoints(int val) => val >= 10 && val <= 13 ? 0 : (val == 14 ? 1 : val);

    [RelayCommand]
    private async Task DealBaccaratAsync()
    {
        if (IsBaccaratDealing) return;

        if (!double.TryParse(BaccaratWagerText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double wager) || wager < 1.0)
        {
            BaccaratStatusHeadline = "Enter a valid wager ($1.00 minimum).";
            BaccaratStatusColorHex = "#F87171";
            return;
        }

        wager = Math.Round(wager, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            BaccaratStatusHeadline = $"Insufficient Wallet Balance (Need {ProfileTitleDefinition.FormatCompactUsd(wager)}).";
            BaccaratStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            RefreshCaseKpis();
        }

        IsBaccaratDealing = true;
        BaccaratPlayerCards.Clear();
        BaccaratBankerCards.Clear();
        BaccaratStatusHeadline = $"Dealing Baccarat ({SelectedBaccaratBet} · {ProfileTitleDefinition.FormatCompactUsd(wager)})...";
        BaccaratStatusColorHex = "#FACC15";
        _caseAudio.PlayUnlock();

        DeckCard DrawCard() => new(_caseRng.Next(2, 15), _caseRng.Next(0, 4));
        var pCards = new List<DeckCard> { DrawCard(), DrawCard() };
        var bCards = new List<DeckCard> { DrawCard(), DrawCard() };

        foreach (var c in pCards)
        {
            await Task.Delay(140);
            var (r, s, hex) = FormatDeckCard(c);
            BaccaratPlayerCards.Add(new PokerCardVm { Rank = r, Suit = s, ColorHex = hex, BorderHex = "#38BDF8" });
            _caseAudio.PlayReelTick();
        }
        foreach (var c in bCards)
        {
            await Task.Delay(140);
            var (r, s, hex) = FormatDeckCard(c);
            BaccaratBankerCards.Add(new PokerCardVm { Rank = r, Suit = s, ColorHex = hex, BorderHex = "#F59E0B" });
            _caseAudio.PlayReelTick();
        }

        int pScore = pCards.Sum(c => BaccaratCardPoints(c.Value)) % 10;
        int bScore = bCards.Sum(c => BaccaratCardPoints(c.Value)) % 10;

        // Authentic natural 8/9 check & 3rd card rule
        if (pScore < 8 && bScore < 8)
        {
            if (pScore <= 5)
            {
                await Task.Delay(220);
                var p3 = DrawCard();
                pCards.Add(p3);
                var (r, s, hex) = FormatDeckCard(p3);
                BaccaratPlayerCards.Add(new PokerCardVm { Rank = r, Suit = s, ColorHex = hex, BorderHex = "#38BDF8" });
                pScore = pCards.Sum(c => BaccaratCardPoints(c.Value)) % 10;
                _caseAudio.PlayReelTick();
            }
            if (bScore <= 5)
            {
                await Task.Delay(220);
                var b3 = DrawCard();
                bCards.Add(b3);
                var (r, s, hex) = FormatDeckCard(b3);
                BaccaratBankerCards.Add(new PokerCardVm { Rank = r, Suit = s, ColorHex = hex, BorderHex = "#F59E0B" });
                bScore = bCards.Sum(c => BaccaratCardPoints(c.Value)) % 10;
                _caseAudio.PlayReelTick();
            }
        }

        BaccaratPlayerScoreText = $"Player: {pScore}";
        BaccaratBankerScoreText = $"Banker: {bScore}";

        string winner = pScore > bScore ? "Player" : (bScore > pScore ? "Banker" : "Tie");
        bool won = winner.Equals(SelectedBaccaratBet, StringComparison.OrdinalIgnoreCase);

        if (won)
        {
            double mult = winner switch { "Tie" => 8.0, "Banker" => 1.95, _ => 2.0 };
            double payout = Math.Round(wager * mult * GetMinigamePayoutMultiplier(), 2);
            if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);
            BaccaratStatusHeadline = $"🎴 {winner.ToUpperInvariant()} WINS ({pScore} vs {bScore})! Payout: {ProfileTitleDefinition.FormatCompactUsd(payout)}!";
            BaccaratStatusColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else if (winner == "Tie")
        {
            if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + wager, 2);
            BaccaratStatusHeadline = $"🤝 TIE ({pScore} vs {bScore})! Your {SelectedBaccaratBet} wager ({ProfileTitleDefinition.FormatCompactUsd(wager)}) was returned.";
            BaccaratStatusColorHex = "#FACC15";
        }
        else
        {
            BaccaratStatusHeadline = $"💥 {winner.ToUpperInvariant()} WINS ({pScore} vs {bScore}) — lost {ProfileTitleDefinition.FormatCompactUsd(wager)}.";
            BaccaratStatusColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        IsBaccaratDealing = false;
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // =========================================================================
    // 3. CASINO WAR MINIGAME (Instant High-Card Showdown + GO TO WAR on Ties!)
    // =========================================================================
    [ObservableProperty] private bool _isCardWarViewActive;
    [ObservableProperty] private string _cardWarWagerText = "25";
    [ObservableProperty] private bool _isCardWarTiePending;
    [ObservableProperty] private string _cardWarPlayerRank = "A";
    [ObservableProperty] private string _cardWarPlayerSuit = "♠";
    [ObservableProperty] private string _cardWarPlayerColorHex = "#F8FAFC";
    [ObservableProperty] private string _cardWarDealerRank = "K";
    [ObservableProperty] private string _cardWarDealerSuit = "♥";
    [ObservableProperty] private string _cardWarDealerColorHex = "#EF4444";
    [ObservableProperty] private string _cardWarStatusHeadline = "Instant Casino War! Draw a higher card than the Dealer to win 2× — Tie lets you GO TO WAR for 4×!";
    [ObservableProperty] private string _cardWarStatusColorHex = "#F59E0B";

    private double _cardWarActiveWager;

    [RelayCommand]
    private void SetCardWarWagerPreset(string? preset)
    {
        if (!string.IsNullOrWhiteSpace(preset))
            CardWarWagerText = ComputePercentWager(preset);
    }

    [RelayCommand]
    private async Task DealCardWarAsync()
    {
        if (IsCardWarTiePending) return;

        if (!double.TryParse(CardWarWagerText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double wager) || wager < 1.0)
        {
            CardWarStatusHeadline = "Enter a valid wager ($1.00 minimum).";
            CardWarStatusColorHex = "#F87171";
            return;
        }

        wager = Math.Round(wager, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            CardWarStatusHeadline = $"Insufficient Wallet Balance (Need {ProfileTitleDefinition.FormatCompactUsd(wager)}).";
            CardWarStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            RefreshCaseKpis();
        }

        _cardWarActiveWager = wager;
        _caseAudio.PlayReelTick();
        await Task.Delay(120);

        var pCard = new DeckCard(_caseRng.Next(2, 15), _caseRng.Next(0, 4));
        var dCard = new DeckCard(_caseRng.Next(2, 15), _caseRng.Next(0, 4));
        var (pr, ps, ph) = FormatDeckCard(pCard);
        var (dr, ds, dh) = FormatDeckCard(dCard);
        CardWarPlayerRank = pr; CardWarPlayerSuit = ps; CardWarPlayerColorHex = ph;
        CardWarDealerRank = dr; CardWarDealerSuit = ds; CardWarDealerColorHex = dh;

        if (pCard.Value > dCard.Value)
        {
            double payout = Math.Round(wager * 2.0 * GetMinigamePayoutMultiplier(), 2);
            if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);
            CardWarStatusHeadline = $"⚔ VICTORY! {pr}{ps} beats {dr}{ds} → Won {ProfileTitleDefinition.FormatCompactUsd(payout)}!";
            CardWarStatusColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else if (pCard.Value == dCard.Value)
        {
            IsCardWarTiePending = true;
            CardWarStatusHeadline = $"🔥 TIE ({pr}{ps} vs {dr}{ds})! Click GO TO WAR (Match {ProfileTitleDefinition.FormatCompactUsd(wager)} for 4×!) or SURRENDER (50% back)!";
            CardWarStatusColorHex = "#FACC15";
            _caseAudio.PlayUnlock();
        }
        else
        {
            CardWarStatusHeadline = $"💥 DEALER WINS ({dr}{ds} beats {pr}{ps}) — lost {ProfileTitleDefinition.FormatCompactUsd(wager)}.";
            CardWarStatusColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        RefreshCaseKpis();
        SaveCaseSimState();
    }

    [RelayCommand]
    private async Task GoToCardWarAsync()
    {
        if (!IsCardWarTiePending) return;
        double extra = _cardWarActiveWager;
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < extra)
        {
            CardWarStatusHeadline = $"Need {ProfileTitleDefinition.FormatCompactUsd(extra)} to Go To War — Surrender to reclaim 50%.";
            CardWarStatusColorHex = "#F87171";
            return;
        }
        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - extra), 2);

        IsCardWarTiePending = false;
        _caseAudio.PlayUnlock();
        await Task.Delay(200);

        var pCard = new DeckCard(_caseRng.Next(2, 15), _caseRng.Next(0, 4));
        var dCard = new DeckCard(_caseRng.Next(2, 15), _caseRng.Next(0, 4));
        var (pr, ps, ph) = FormatDeckCard(pCard);
        var (dr, ds, dh) = FormatDeckCard(dCard);
        CardWarPlayerRank = pr; CardWarPlayerSuit = ps; CardWarPlayerColorHex = ph;
        CardWarDealerRank = dr; CardWarDealerSuit = ds; CardWarDealerColorHex = dh;

        if (pCard.Value >= dCard.Value)
        {
            double payout = Math.Round(_cardWarActiveWager * 4.0 * GetMinigamePayoutMultiplier(), 2);
            if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);
            CardWarStatusHeadline = $"🔥👑 WAR WON! {pr}{ps} crushes {dr}{ds} → Massive 4× Payout: {ProfileTitleDefinition.FormatCompactUsd(payout)}!";
            CardWarStatusColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else
        {
            CardWarStatusHeadline = $"💥 WAR LOST ({dr}{ds} beats {pr}{ps}) — lost {ProfileTitleDefinition.FormatCompactUsd(_cardWarActiveWager * 2.0)}.";
            CardWarStatusColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        RefreshCaseKpis();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void SurrenderCardWar()
    {
        if (!IsCardWarTiePending) return;
        IsCardWarTiePending = false;
        double back = Math.Round(_cardWarActiveWager * 0.5, 2);
        if (!IsDevInfiniteMoneyActive) _walletBalanceUsd = Math.Round(_walletBalanceUsd + back, 2);
        CardWarStatusHeadline = $"🏳 Surrendered Tie — reclaimed {ProfileTitleDefinition.FormatCompactUsd(back)} (50%).";
        CardWarStatusColorHex = "#94A3B8";
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // =========================================================================
    // 4. THE SOVEREIGN MUSEUM (New Deep Money Sink — 8 Priceless Permanent Exhibits!)
    // =========================================================================
    private static readonly MuseumExhibitDefinition[] AllMuseumExhibits =
    [
        new("crown_jewels", "Imperial Crown Jewels", "👑", "Permanently grants +8% Sell Value & +5% Minigame Payouts.", 500_000_000, "#FACC15"),
        new("mona_lisa", "Gilded Masterpiece Vault", "🖼", "Permanently grants +8% Sell Value & +5% Minigame Payouts.", 5_000_000_000, "#38BDF8"),
        new("golden_pyramid", "Solid Gold Capstone", "🔺", "Permanently grants +8% Sell Value & +5% Minigame Payouts.", 50_000_000_000, "#F59E0B"),
        new("atlantis_core", "Heart of Atlantis", "🔱", "Permanently grants +8% Sell Value & +5% Minigame Payouts.", 500_000_000_000, "#2DD4BF"),
        new("moon_monolith", "Lunar Obsidian Monolith", "🌑", "Permanently grants +8% Sell Value & +5% Minigame Payouts.", 5_000_000_000_000, "#A855F7"),
        new("neutron_fragment", "Neutron Star Fragment", "💫", "Permanently grants +8% Sell Value & +5% Minigame Payouts.", 50_000_000_000_000, "#38E8FF"),
        new("dark_chalice", "Dark Matter Chalice", "🏆", "Permanently grants +8% Sell Value & +5% Minigame Payouts.", 500_000_000_000_000, "#FF7AF5"),
        new("reality_blueprint", "Blueprint of Reality", "🌌", "Ultimate exhibit! +8% Sell Value & +5% Minigame Payouts.", 10_000_000_000_000_000, "#FFFFFF")
    ];

    [ObservableProperty] private bool _isMuseumViewActive;
    [ObservableProperty] private string _museumProgressBadge = "Exhibits: 0 / 8 (+0% Sell · +0% Payouts)";
    [ObservableProperty] private string _museumStatusHeadline = "Acquire 8 priceless historical & cosmic artifacts! Each exhibit permanently adds +8% Sell Value & +5% Minigame Payouts!";
    [ObservableProperty] private string _museumStatusColorHex = "#FACC15";

    public ObservableCollection<MuseumExhibitVm> MuseumExhibits { get; } = [];
    private readonly HashSet<string> _ownedMuseumExhibits = new(StringComparer.OrdinalIgnoreCase);

    public double MuseumSellMultiplier => 1.0 + (_ownedMuseumExhibits.Count * 0.08);
    public double MuseumMinigameMultiplier => 1.0 + (_ownedMuseumExhibits.Count * 0.05);

    private void RefreshMuseumUi()
    {
        MuseumExhibits.Clear();
        foreach (var def in AllMuseumExhibits)
            MuseumExhibits.Add(new MuseumExhibitVm(def, _ownedMuseumExhibits.Contains(def.Id)));

        int owned = _ownedMuseumExhibits.Count;
        MuseumProgressBadge = $"🖼 Exhibits: {owned} / {AllMuseumExhibits.Length} (+{owned * 8}% Sell · +{owned * 5}% Payouts)";
    }

    [RelayCommand]
    private void BuyMuseumExhibit(MuseumExhibitVm? vm)
    {
        if (vm is null || vm.IsOwned) return;
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < vm.Def.CostUsd)
        {
            MuseumStatusHeadline = $"Need {ProfileTitleDefinition.FormatCompactUsd(vm.Def.CostUsd)} to acquire '{vm.Def.Name}'!";
            MuseumStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - vm.Def.CostUsd), 2);

        _ownedMuseumExhibits.Add(vm.Def.Id);
        MuseumStatusHeadline = $"🏛 ACQUIRED {vm.Def.Emoji} {vm.Def.Name} for {ProfileTitleDefinition.FormatCompactUsd(vm.Def.CostUsd)}! Permanent +8% Sell & +5% Payouts added!";
        MuseumStatusColorHex = "#4ADE80";
        _caseAudio.PlaySlotWin();
        RefreshMuseumUi();
        RefreshRpgUpgradesUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }
}
