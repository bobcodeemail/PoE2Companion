using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.App.Services;
using PoE2Companion.Core.Models;
using PoE2Companion.Core.Services;

namespace PoE2Companion.App.ViewModels;

public sealed record CasePreviewSkinVm(
    string Weapon,
    string SkinName,
    string RarityLabel,
    string RarityColorHex,
    string BasePriceDisplay,
    string? ImageUrl)
{
    public bool HasImage => !string.IsNullOrWhiteSpace(ImageUrl);
}

public sealed record VariantCatalogItemVm(string Badge, string MultText, string OddsText, string ColorHex);

public sealed record PopupVariantThresholdOption(string Label, int MinTier, bool IncludeGoldNormal = false)
{
    public override string ToString() => Label;
}

public sealed partial class CoinFlipCoinVm : ObservableObject
{
    public int CoinNumber { get; init; }
    [ObservableProperty] private double _scaleX = 1.0;
    [ObservableProperty] private double _offsetY;
    [ObservableProperty] private string _faceText = "DIVINE";
    [ObservableProperty] private string _faceColorHex = "#FFD700";
    [ObservableProperty] private string _resultBadge = string.Empty;

    internal string TargetSide { get; set; } = "Heads";
    internal int TargetHalfTurns { get; set; } = 12;
    internal int LastHalfTurn { get; set; } = -1;
    internal double DelaySeconds { get; set; }
    internal bool Completed { get; set; }
}

public sealed class CaseReelCardVm : ObservableObject
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Brush> FrozenBrushCache = new(StringComparer.OrdinalIgnoreCase);

    private static Brush GetFrozenBrush(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return FrozenBrushCache.GetOrAdd("#64748B", _ => CreateFrozen(fallback));
        return FrozenBrushCache.GetOrAdd(hex, static h =>
        {
            try
            {
                var c = (Color)ColorConverter.ConvertFromString(h);
                return CreateFrozen(c);
            }
            catch
            {
                return CreateFrozen(Color.FromRgb(100, 116, 139));
            }
        });
    }

    private static Brush CreateFrozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private CaseReelCard _card;
    public CaseReelCardVm(CaseReelCard card) => _card = card;
    public CaseReelCard Card
    {
        get => _card;
        set
        {
            var prev = _card;
            if (!SetProperty(ref _card, value)) return;

            if (!string.Equals(prev.Weapon, value.Weapon, StringComparison.Ordinal)) OnPropertyChanged(nameof(Weapon));
            if (!string.Equals(prev.SkinName, value.SkinName, StringComparison.Ordinal)) OnPropertyChanged(nameof(SkinName));
            if (!string.Equals(prev.RarityColorHex, value.RarityColorHex, StringComparison.Ordinal))
            {
                OnPropertyChanged(nameof(RarityColorHex));
                OnPropertyChanged(nameof(RarityBrush));
            }
            if (!string.Equals(prev.ImageUrl, value.ImageUrl, StringComparison.OrdinalIgnoreCase)) OnPropertyChanged(nameof(ImageUrl));
            if (prev.HasImage != value.HasImage) OnPropertyChanged(nameof(HasImage));
            if (prev.NeedsFallbackEmblem != value.NeedsFallbackEmblem) OnPropertyChanged(nameof(NeedsFallbackEmblem));
            if (!string.Equals(prev.FallbackEmblem, value.FallbackEmblem, StringComparison.Ordinal)) OnPropertyChanged(nameof(FallbackEmblem));
            if (prev.IsGoldMysteryTile != value.IsGoldMysteryTile) OnPropertyChanged(nameof(IsGoldMysteryTile));
            if (!string.Equals(prev.CardBorderHex, value.CardBorderHex, StringComparison.Ordinal))
            {
                OnPropertyChanged(nameof(CardBorderHex));
                OnPropertyChanged(nameof(CardBorderBrush));
            }
            if (!string.Equals(prev.CardBackgroundHex, value.CardBackgroundHex, StringComparison.Ordinal))
            {
                OnPropertyChanged(nameof(CardBackgroundHex));
                OnPropertyChanged(nameof(CardBackgroundBrush));
            }
            if (prev.IsBlackIce != value.IsBlackIce) OnPropertyChanged(nameof(IsBlackIce));
            if (prev.IsMagma != value.IsMagma) OnPropertyChanged(nameof(IsMagma));
            if (prev.IsFrostburn != value.IsFrostburn) OnPropertyChanged(nameof(IsFrostburn));
            if (prev.IsFractured != value.IsFractured) OnPropertyChanged(nameof(IsFractured));
            if (prev.IsDesecrated != value.IsDesecrated) OnPropertyChanged(nameof(IsDesecrated));
            if (prev.IsEnlightened != value.IsEnlightened) OnPropertyChanged(nameof(IsEnlightened));
            if (prev.IsVoid != value.IsVoid) OnPropertyChanged(nameof(IsVoid));
            if (prev.IsDark != value.IsDark) OnPropertyChanged(nameof(IsDark));
            if (prev.IsGlitch != value.IsGlitch) OnPropertyChanged(nameof(IsGlitch));
            if (prev.IsOmnipotent != value.IsOmnipotent) OnPropertyChanged(nameof(IsOmnipotent));
            if (!string.Equals(prev.VariantSigil, value.VariantSigil, StringComparison.Ordinal)) OnPropertyChanged(nameof(VariantSigil));
            if (prev.HasSpecialVariant != value.HasSpecialVariant) OnPropertyChanged(nameof(HasSpecialVariant));
            if (!string.Equals(prev.VariantBadge, value.VariantBadge, StringComparison.Ordinal)) OnPropertyChanged(nameof(VariantBadge));
            if (prev.IsStatTrak != value.IsStatTrak) OnPropertyChanged(nameof(IsStatTrak));
            if (prev.IsHolographic != value.IsHolographic) OnPropertyChanged(nameof(IsHolographic));
            if (prev.IsPearlescent != value.IsPearlescent) OnPropertyChanged(nameof(IsPearlescent));
            if (prev.IsWinner != value.IsWinner) OnPropertyChanged(nameof(IsWinner));
        }
    }
    public string Weapon => Card.Weapon;
    public string SkinName => Card.SkinName;
    public string RarityColorHex => Card.RarityColorHex;
    public Brush RarityBrush => GetFrozenBrush(Card.RarityColorHex, Color.FromRgb(100, 116, 139));
    public string? ImageUrl => Card.ImageUrl;
    public bool HasImage => Card.HasImage;
    public bool NeedsFallbackEmblem => Card.NeedsFallbackEmblem;
    public string FallbackEmblem => Card.FallbackEmblem;
    public bool IsGoldMysteryTile => Card.IsGoldMysteryTile;
    public string CardBorderHex => Card.CardBorderHex;
    public Brush CardBorderBrush => GetFrozenBrush(Card.CardBorderHex, Color.FromRgb(100, 116, 139));
    public string CardBackgroundHex => Card.CardBackgroundHex;
    public Brush CardBackgroundBrush => GetFrozenBrush(Card.CardBackgroundHex, Color.FromRgb(17, 24, 39));
    public bool IsBlackIce => Card.IsBlackIce;
    public bool IsMagma => Card.IsMagma;
    public bool IsFrostburn => Card.IsFrostburn;
    public bool IsFractured => Card.IsFractured;
    public bool IsDesecrated => Card.IsDesecrated;
    public bool IsEnlightened => Card.IsEnlightened;
    public bool IsVoid => Card.IsVoid;
    public bool IsDark => Card.IsDark;
    public bool IsGlitch => Card.IsGlitch;
    public bool IsOmnipotent => Card.IsOmnipotent;
    public string VariantSigil => Card.VariantSigil;
    public bool HasSpecialVariant => Card.HasSpecialVariant;
    public string VariantBadge => Card.VariantBadge;
    public bool IsStatTrak => Card.IsStatTrak;
    public bool IsHolographic => Card.IsHolographic;
    public bool IsPearlescent => Card.IsPearlescent;
    public bool IsWinner => Card.IsWinner;
}

public sealed partial class CaseReelTrackVm : ObservableObject
{
    public int TrackNumber { get; init; }
    public ObservableCollection<CaseReelCardVm> Cards { get; } = [];
    [ObservableProperty] private IReadOnlyList<CaseReelCard>? _rawCards;
    [ObservableProperty] private bool _isSpinCompleted;
    [ObservableProperty] private string _winnerSummary = string.Empty;
    [ObservableProperty] private string _winnerValueText = string.Empty;

    internal void SetCards(IReadOnlyList<CaseReelCard> cards)
    {
        RawCards = cards;
    }

    [ObservableProperty] private double _offsetX;
    [ObservableProperty] private string _statusBadge = "READY";
    [ObservableProperty] private string _statusColorHex = "#334155";
    internal CaseSpinResult? ActiveSpin { get; set; }
    internal double StartOffsetX { get; set; }
    internal double TargetOffsetX { get; set; }
    internal double DurationSeconds { get; set; }
    internal bool IsCompleted { get; set; }
    internal int LastTickCardIndex { get; set; } = -1;
}
public sealed partial class MainViewModel
{
    private const double CaseCardGap = 6.0;
    private const int MaxStoredInventoryItems = 10000;

    private readonly CaseSimulatorService _caseSimService = new();
    private readonly CaseAudioService _caseAudio = new();
    private readonly Random _caseRng = new();
    private readonly Stopwatch _caseSpinStopwatch = new();
    private bool _isCaseRenderHooked;
    private double _lastCaseShimmerUpdate;
    private readonly List<CaseRolledItem> _currentSpinWinners = [];
    private readonly List<CaseRolledItem> _lastSpinItems = [];
    private bool _isCurrentSpinFreeBonus;
    private double _jackpotSpinValueUsd;
    private System.Windows.Threading.DispatcherTimer? _autoSpinTimer;

    private int _casesOpenedCount;
    private int _caseGoldsHitCount;
    private double _caseTotalSpentUsd;
    private double _caseSoldProceedsUsd;
    private double _walletBalanceUsd = CaseSimulatorService.DefaultStartingWalletUsd;
    private readonly List<CaseRolledItem> _recentCasePullHistory = [];

    public double CaseReelViewportHalfWidth { get; set; } = 420.0;
    public double CaseWindowHeight { get; set; } = 780.0;

    public event EventHandler<CaseRevealEventArgs>? GoldItemUnboxedRequested;
    public event EventHandler<BigWinEventArgs>? BigWinCelebrationRequested;

    internal void TriggerBigWinCelebration(string gameName, double multiplier, double payoutUsd, string accentHex = "#FACC15", string? detail = null)
    {
        if (!EnableCelebrationAnimations || multiplier < 5.0)
            return;

        CaseItemVariant soundVar = multiplier >= 100.0 ? CaseItemVariant.Galaxy
            : multiplier >= 50.0 ? CaseItemVariant.Mythic
            : multiplier >= 25.0 ? CaseItemVariant.Omnipotent
            : multiplier >= 10.0 ? CaseItemVariant.MetaBreak
            : CaseItemVariant.Normal;
        _caseAudio.PlayReveal(CaseItemRarity.ExceedinglyRare, soundVar);
        BigWinCelebrationRequested?.Invoke(this, new BigWinEventArgs(gameName, multiplier, payoutUsd, accentHex, detail ?? $"{multiplier:0.##}× Mega Multiplier Hit!"));
    }

    public IReadOnlyList<int> AvailableSpinCounts { get; } = [1, 2, 3, 4, 5, 6, 8, 10];
    public IReadOnlyList<int> AvailableCoinFlipCounts { get; } = [1, 2, 3, 4, 5];

    public IReadOnlyList<PopupVariantThresholdOption> PopupVariantThresholdOptions { get; } =
    [
        new("Any Special / Gold", 0, IncludeGoldNormal: true),
        new("Glitter+", 2),
        new("Shiny+", 3),
        new("Foil+", 4),
        new("Pearlescent+", 5),
        new("Black Ice+", 6),
        new("Magma+", 7),
        new("Holographic+", 8),
        new("Frostburn+", 9),
        new("Fractured+", 10),
        new("Desecrated+", 11),
        new("Enlightened+", 12),
        new("MetaBreak / Void+", 13),
        new("Dark+", 14),
        new("Glitch+", 15),
        new("Omnipotent+", 16),
        new("Mythic+", 17),
        new("Primordial+", 18),
        new("One Above All+", 19),
        new("ImagineDying+", 20),
        new("Galaxy Only", 21)
    ];

    [ObservableProperty] private PopupVariantThresholdOption _selectedPopupMinVariant = new("Any Special / Gold", 0, IncludeGoldNormal: true);
    private bool _suppressPopupMinVariantSave;

    partial void OnSelectedPopupMinVariantChanged(PopupVariantThresholdOption value)
    {
        if (!_suppressPopupMinVariantSave)
            SaveCaseSimState();
    }

    internal void LoadPopupMinVariantTier(int? savedTier)
    {
        _suppressPopupMinVariantSave = true;
        try
        {
            int tier = savedTier ?? 0;
            SelectedPopupMinVariant = PopupVariantThresholdOptions.FirstOrDefault(o => o.MinTier == tier)
                ?? PopupVariantThresholdOptions[0];
        }
        finally
        {
            _suppressPopupMinVariantSave = false;
        }
    }

    internal bool MeetsPopupThreshold(CaseRolledItem item)
    {
        var opt = SelectedPopupMinVariant ?? PopupVariantThresholdOptions[0];
        if (opt.IncludeGoldNormal)
            return item.Item.Rarity == CaseItemRarity.ExceedinglyRare || item.HasSpecialVariant;
        return CaseItemVariantPresentation.Tier(item.PrimaryVariant) >= opt.MinTier;
    }

    public ObservableCollection<CaseDefinition> AvailableCases { get; } = [];
    public ObservableCollection<CaseReelTrackVm> CaseReelTracks { get; } = [];
    public ObservableCollection<CaseRolledItem> CaseInventory { get; } = [];
    public ObservableCollection<CaseRolledItem> RecentCasePulls { get; } = [];
    public ObservableCollection<CaseRolledItem> FilteredCaseInventory { get; } = [];
    public ObservableCollection<CasePreviewSkinVm> SelectedCaseContents { get; } = [];
    public IReadOnlyList<VariantCatalogItemVm> PossibleVariants { get; } =
        CaseSimulatorService.VariantCatalogDisplay
            .Select(v => new VariantCatalogItemVm(v.Badge, v.MultText, v.OddsText, v.ColorHex))
            .ToList();
    public ObservableCollection<CoinFlipCoinVm> CoinFlipCoins { get; } = [];

    public IReadOnlyList<string> InventoryRarityFilters { get; } =
        ["All Rarities", "★ Rare Special", "Covert", "Classified", "Restricted", "Mil-Spec"];

    public IReadOnlyList<string> InventorySortModes { get; } =
        ["Newest First", "Highest Value", "Lowest Float"];

    // Minigames Sub-Menu Selection ("CaseSim", "Inventory", "CoinFlip")
    [ObservableProperty] private string _selectedMinigameView = "CaseSim";
    [ObservableProperty] private bool _isCaseSimViewActive = true;
    [ObservableProperty] private bool _isInventoryViewActive;
    [ObservableProperty] private bool _isCoinFlipViewActive;

    // Persistent Wallet & KPIs
    [ObservableProperty] private string _walletBalanceDisplay = "$500.00";
    [ObservableProperty] private string _caseOpenedKpi = "Opened: 0";
    [ObservableProperty] private string _caseSpentKpi = "Spent: $0.00";
    [ObservableProperty] private string _caseValueKpi = "Inventory: $0.00";
    [ObservableProperty] private string _caseProfitKpi = "Net: $0.00";
    [ObservableProperty] private string _caseGoldsKpi = "★ Golds: 0";
    [ObservableProperty] private string _inventoryCountBadge = "Inventory (0)";
    [ObservableProperty] private string _inventorySummaryText = "0 items · Total Value: $0.00";

    // Inventory Search / Filter / Sort
    [ObservableProperty] private string _inventorySearchText = string.Empty;
    [ObservableProperty] private string _selectedInventoryRarityFilter = "All Rarities";
    [ObservableProperty] private string _selectedInventorySortMode = "Newest First";

    // Case Sim State
    [ObservableProperty] private CaseDefinition? _selectedCase;
    [ObservableProperty] private int _selectedSpinCount = 1;
    [ObservableProperty] private bool _isCaseSpinning;
    [ObservableProperty] private bool _caseQuickSpin;
    [ObservableProperty] private bool _caseSoundEnabled = true;
    [ObservableProperty] private bool _isAutoSpinActive;
    [ObservableProperty] private string _autoSpinButtonLabel = "Auto Spin: OFF";
    [ObservableProperty] private bool _stopAutoSpinOnHypeZoom = true;
    [ObservableProperty] private bool _isMultiColumnReels;
    private bool _hypeZoomActiveThisSpin;
    // True while a reveal pop-up (Continue / Sell) is on screen and auto-spin must wait for the player.
    private bool _autoSpinPausedForPopup;
    public ObservableCollection<CaseReelTrackVm> CaseReelTracksLeft { get; } = [];
    public ObservableCollection<CaseReelTrackVm> CaseReelTracksRight { get; } = [];
    partial void OnStopAutoSpinOnHypeZoomChanged(bool value) => SaveCaseSimState();
    [ObservableProperty] private bool _caseShowPopups = true;
    [ObservableProperty] private bool _caseAutoSell;
    [ObservableProperty] private double _caseTrackHeight = 128.0;
    [ObservableProperty] private double _caseCardHeight = 112.0;
    [ObservableProperty] private double _caseCardWidth = 132.0;
    [ObservableProperty] private double _caseCardImageHeight = 62.0;
    [ObservableProperty] private double _caseCardTopOffset = 7.0;
    [ObservableProperty] private int _caseReelColumns = 1;
    [ObservableProperty] private string _caseOpenButtonLabel = "Spin 1× ($3.34)";
    [ObservableProperty] private double _variantShimmerOpacity = 0.28;
    [ObservableProperty] private double _variantShimmerSweepOffset = -0.9;

    // Temporary Dev Mode (Password: okok)
    [ObservableProperty] private string _devModePasswordInput = string.Empty;
    [ObservableProperty] private bool _isDevInfiniteMoneyActive;
    [ObservableProperty] private string _devModeStatusText = "Enter dev password to enable temporary infinite wallet (resets on restart).";

    partial void OnCaseSoundEnabledChanged(bool value) => _caseAudio.IsEnabled = value;
    [ObservableProperty] private string _caseLastPullHeadline = "Pick a case and click Open Case or Multi-Spin 5×!";
    [ObservableProperty] private string _caseLastPullSubline = "Authentic CS:GO odds: 79.92% Blue · 15.98% Purple · 3.20% Pink · 0.64% Red · 0.26% Gold ★";
    [ObservableProperty] private string _caseLastPullColorHex = "#4B69FF";
    [ObservableProperty] private string? _caseLastPullImageUrl;
    [ObservableProperty] private bool _hasCaseLastPullImage;

    // Sell All in Spin (popup + Best Pull banner)
    [ObservableProperty] private bool _hasLastSpinItemsToSell;
    [ObservableProperty] private string _sellLastSpinButtonLabel = "Sell All in Spin";

    // Approaching Gold / MetaBreak reel dim + zoom hype effect (ONLY when Winner is Gold or MetaBreak!)
    [ObservableProperty] private double _reelHypeDimOpacity;
    [ObservableProperty] private double _reelHypeZoomScale = 1.0;
    [ObservableProperty] private string _reelHypeGlowHex = "#FFD700";

    // 1/1000 Rare End-of-Spin Mystery Jackpot Event (Double or Nothing OR Free 20x Spin!)
    [ObservableProperty] private bool _isJackpotEventOpen;
    [ObservableProperty] private bool _isOmniverseVaultEventOpen;
    [ObservableProperty] private string _omniverseVaultEventSummary = string.Empty;
    [ObservableProperty] private string _omniverseVaultSpinButtonLabel = "🌌 SPIN OMNIVERSE VAULT (15% Wallet)";
    [ObservableProperty] private string _jackpotEventHeadline = "⚡  1-IN-1,000 MYSTERY JACKPOT EVENT!  ⚡";
    [ObservableProperty] private string _jackpotEventSummary = string.Empty;
    [ObservableProperty] private string _jackpotEventResultText = string.Empty;
    [ObservableProperty] private bool _jackpotEventResolved;

    // Vault Coin Flip Minigame State (Up to 5 simultaneous VSync 3D-spin coins!)
    [ObservableProperty] private string _coinFlipWagerText = "25";
    [ObservableProperty] private int _selectedCoinFlipCount = 1;
    [ObservableProperty] private string _coinFlipResultHeadline = "Call Heads (Divine) or Tails (Chaos) — 2× Payout per winning coin!";
    [ObservableProperty] private string _coinFlipResultColorHex = "#64748B";
    [ObservableProperty] private string _coinFlipStreakText = "Streak: 0 · Payout: 2.0×";
    [ObservableProperty] private string _coinFlipHeadsButtonLabel = "Call Heads — Divine (2.0×)";
    [ObservableProperty] private string _coinFlipTailsButtonLabel = "Call Tails — Chaos (2.0×)";
    [ObservableProperty] private bool _hasCoinFlipFire;
    [ObservableProperty] private double _coinFlipFireOpacity;
    [ObservableProperty] private double _coinFlipFireScale = 1.0;
    [ObservableProperty] private string _coinFlipFirePrimaryHex = "#FF8C00";
    [ObservableProperty] private string _coinFlipFireCoreHex = "#FFD700";
    [ObservableProperty] private bool _isCoinFlipping;
    private int _coinFlipStreak;
    private readonly Stopwatch _coinFlipStopwatch = new();
    private bool _isCoinFlipRenderHooked;
    private double _coinFlipPendingWagerPerCoin;
    private string _coinFlipPendingCall = "Heads";

    partial void OnSelectedCoinFlipCountChanged(int value)
    {
        if (!IsCoinFlipping)
            RebuildIdleCoinFlipCoins();
    }

    private void RebuildIdleCoinFlipCoins()
    {
        int n = Math.Clamp(SelectedCoinFlipCount, 1, 5);
        CoinFlipCoins.Clear();
        for (int i = 0; i < n; i++)
            CoinFlipCoins.Add(new CoinFlipCoinVm { CoinNumber = i + 1 });
    }

    private void InitializeCaseSimulator()
    {
        AvailableCases.Clear();
        foreach (var c in CaseSimulatorService.AllCases)
            AvailableCases.Add(c);
        RebuildIdleCoinFlipCoins();

        // Restore persisted wallet, stats & full inventory across restarts and auto-updates
        var saved = CaseSimulatorService.LoadPersistentState();
        bool needsSeasonReset = saved.EconomyResetVersion < CaseSimulatorService.CurrentEconomyResetVersion;

        if (needsSeasonReset)
        {
            // One-time Season 2 Economy & Titles Reset (preserves DisplayName, Bio, Custom Avatar & Friends!)
            _casesOpenedCount = 0;
            _caseGoldsHitCount = 0;
            _caseTotalSpentUsd = 0;
            _caseSoldProceedsUsd = 0;
            _walletBalanceUsd = CaseSimulatorService.DefaultStartingWalletUsd;
            CaseInventory.Clear();

            var preservedProfile = saved.Profile is not null
                ? saved.Profile with { EquippedTitleId = "exile", OwnedTitleIds = ["exile"] }
                : UserProfileState.Default();

            CaseLastPullHeadline = "Season 2 Reset: Wallet reset to $500.00 & Titles reset! Good luck!";
            CaseLastPullSubline = "Rarer pulls, Multi-Variant stacking (e.g. Shiny + Foil!), Memory Luck Boost & Friends Leaderboards are live!";
            CaseLastPullColorHex = "#FFD700";

            RefreshCaseKpis();
            RebuildRecentPulls();
            InitializeProfileAndExtraMinigames(preservedProfile);
            SelectedCase = AvailableCases.FirstOrDefault();
            SaveCaseSimState();
            return;
        }

        _casesOpenedCount = saved.CasesOpenedCount;
        _caseGoldsHitCount = saved.GoldsHitCount;
        _caseTotalSpentUsd = saved.TotalSpentUsd;
        _caseSoldProceedsUsd = saved.SoldProceedsUsd;
        _walletBalanceUsd = Math.Round(saved.WalletBalanceUsd ?? CaseSimulatorService.DefaultStartingWalletUsd, 2);

        CaseInventory.Clear();
        foreach (var item in saved.Inventory.Take(MaxStoredInventoryItems))
        {
            // Always resolve latest verified image URL so fixes (e.g. Doppler Ruby) apply to saved items too
            var resolvedUrl = CaseSkinImageCatalog.ResolveImageUrl(item.Item.Weapon, item.Item.SkinName) ?? item.ImageUrl;
            CaseInventory.Add(item with { ImageUrl = resolvedUrl });
        }

        if (CaseInventory.Count > 0)
        {
            var latest = CaseInventory[0];
            CaseLastPullHeadline = $"Last Pull: {latest.DisplayTitle}  —  {latest.ValueDisplay}";
            CaseLastPullSubline = $"{latest.RarityLabel} · {latest.WearName} (Float {latest.FloatValue:0.0000}) · {latest.CaseName}";
            CaseLastPullColorHex = latest.RarityColorHex;
            CaseLastPullImageUrl = latest.ImageUrl;
            HasCaseLastPullImage = latest.HasImage;
        }

        RefreshCaseKpis();
        RebuildRecentPulls();
        InitializeProfileAndExtraMinigames(saved.Profile);

        var restoredCase = !string.IsNullOrWhiteSpace(saved.LastSelectedCaseId)
            ? AvailableCases.FirstOrDefault(c => c.Id.Equals(saved.LastSelectedCaseId, StringComparison.OrdinalIgnoreCase))
            : null;
        SelectedCase = restoredCase ?? AvailableCases.FirstOrDefault();
    }

    [RelayCommand]
    private void SelectMinigameView(string? viewName)
    {
        try
        {
            SelectMinigameViewCore(viewName);
        }
        catch (Exception ex)
        {
            // Never let one broken minigame take the whole app down; the details land in crash.log.
            PoE2Companion.App.Services.CrashLog.Write($"SelectMinigameView('{viewName}')", ex);
            if (!string.Equals(viewName, "CaseSim", StringComparison.OrdinalIgnoreCase))
            {
                try { SelectMinigameViewCore("CaseSim"); } catch { }
            }
        }
    }

    [ObservableProperty] private bool _isCategoryCasesActive = true;
    [ObservableProperty] private bool _isCategoryGamesActive;
    [ObservableProperty] private bool _isCategoryUpgradesActive;
    [ObservableProperty] private bool _isCategorySinksActive;
    private string _lastCasesView = "CaseSim";
    private string _lastGamesView = "Plinko";
    private string _lastUpgradesView = "Upgrades";
    private string _lastSinksView = "SinkHall";

    [RelayCommand]
    private void SelectMinigameCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return;
        string targetView = category switch
        {
            "Cases" => _lastCasesView,
            "Games" => _lastGamesView,
            "Upgrades" => _lastUpgradesView,
            "Sinks" => _lastSinksView,
            _ => "CaseSim"
        };
        SelectMinigameView(targetView);
    }

    private void SyncCategoryForView(string viewName)
    {
        bool isCases = viewName.Equals("CaseSim", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("ModifierCase", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("Upgrader", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("LootPool", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("CollectionBook", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("Inventory", StringComparison.OrdinalIgnoreCase);

        bool isUpgrades = viewName.Equals("Upgrades", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("Market", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("DiamondMarket", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("Leaderboard", StringComparison.OrdinalIgnoreCase);

        bool isSinks = viewName.Equals("SinkHall", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("Monument", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("Refinery", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("RealEstate", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("Ventures", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("Philanthropy", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("Museum", StringComparison.OrdinalIgnoreCase)
            || viewName.Equals("Singularity", StringComparison.OrdinalIgnoreCase);

        bool isGames = !isCases && !isUpgrades && !isSinks;

        IsCategoryCasesActive = isCases;
        IsCategoryGamesActive = isGames;
        IsCategoryUpgradesActive = isUpgrades;
        IsCategorySinksActive = isSinks;

        if (isCases) _lastCasesView = viewName;
        else if (isUpgrades) _lastUpgradesView = viewName;
        else if (isSinks) _lastSinksView = viewName;
        else _lastGamesView = viewName;
    }

    private void SelectMinigameViewCore(string? viewName)
    {
        if (string.IsNullOrWhiteSpace(viewName)) return;
        SyncCategoryForView(viewName);
        SelectedMinigameView = viewName;
        IsCaseSimViewActive = viewName.Equals("CaseSim", StringComparison.OrdinalIgnoreCase);
        IsInventoryViewActive = viewName.Equals("Inventory", StringComparison.OrdinalIgnoreCase);
        IsCoinFlipViewActive = viewName.Equals("CoinFlip", StringComparison.OrdinalIgnoreCase);
        IsRouletteViewActive = viewName.Equals("Roulette", StringComparison.OrdinalIgnoreCase);
        IsCrashViewActive = viewName.Equals("Crash", StringComparison.OrdinalIgnoreCase);
        IsCryptoViewActive = viewName.Equals("Crypto", StringComparison.OrdinalIgnoreCase);
        IsScratchViewActive = viewName.Equals("Scratch", StringComparison.OrdinalIgnoreCase);
        IsHiLoViewActive = viewName.Equals("HiLo", StringComparison.OrdinalIgnoreCase);
        IsSingularityViewActive = viewName.Equals("Singularity", StringComparison.OrdinalIgnoreCase);
        IsLootPoolViewActive = viewName.Equals("LootPool", StringComparison.OrdinalIgnoreCase);
        IsModifierCaseViewActive = viewName.Equals("ModifierCase", StringComparison.OrdinalIgnoreCase);
        IsCollectionBookViewActive = viewName.Equals("CollectionBook", StringComparison.OrdinalIgnoreCase);
        IsMarketViewActive = viewName.Equals("Market", StringComparison.OrdinalIgnoreCase);
        IsDiamondMarketViewActive = viewName.Equals("DiamondMarket", StringComparison.OrdinalIgnoreCase);
        IsMonumentViewActive = viewName.Equals("Monument", StringComparison.OrdinalIgnoreCase);
        IsRefineryViewActive = viewName.Equals("Refinery", StringComparison.OrdinalIgnoreCase);
        IsRealEstateViewActive = viewName.Equals("RealEstate", StringComparison.OrdinalIgnoreCase);
        IsSpinWheelViewActive = viewName.Equals("SpinWheel", StringComparison.OrdinalIgnoreCase);
        IsUpgradesViewActive = viewName.Equals("Upgrades", StringComparison.OrdinalIgnoreCase);
        IsLeaderboardViewActive = viewName.Equals("Leaderboard", StringComparison.OrdinalIgnoreCase);
        IsMinesViewActive = viewName.Equals("Mines", StringComparison.OrdinalIgnoreCase);
        IsTowerViewActive = viewName.Equals("Tower", StringComparison.OrdinalIgnoreCase);
        IsVenturesViewActive = viewName.Equals("Ventures", StringComparison.OrdinalIgnoreCase);
        IsLimboViewActive = viewName.Equals("Limbo", StringComparison.OrdinalIgnoreCase);
        IsKenoViewActive = viewName.Equals("Keno", StringComparison.OrdinalIgnoreCase);
        IsPhilanthropyViewActive = viewName.Equals("Philanthropy", StringComparison.OrdinalIgnoreCase);
        IsBaccaratViewActive = viewName.Equals("Baccarat", StringComparison.OrdinalIgnoreCase);
        IsCardWarViewActive = viewName.Equals("CardWar", StringComparison.OrdinalIgnoreCase);
        IsMuseumViewActive = viewName.Equals("Museum", StringComparison.OrdinalIgnoreCase);
        IsOverUnderViewActive = viewName.Equals("OverUnder", StringComparison.OrdinalIgnoreCase);
        IsMysteryBoxViewActive = viewName.Equals("MysteryBox", StringComparison.OrdinalIgnoreCase);
        IsSinkHallViewActive = viewName.Equals("SinkHall", StringComparison.OrdinalIgnoreCase);
        if (IsSinkHallViewActive) RefreshSinkHallUi();
        if (IsCollectionBookViewActive) RefreshCollectionBookItems();
        if (IsMarketViewActive) EnsureMarketInitialized();
        if (IsDiamondMarketViewActive) EnsureDiamondMarketInitialized();
        if (IsMonumentViewActive) RefreshMonumentUi();
        if (IsRefineryViewActive) RefreshRefineryUi();
        if (IsRealEstateViewActive) RefreshRealEstateUi();
        if (IsSpinWheelViewActive) RefreshWheelCooldownUi();
        if (IsUpgradesViewActive) RefreshRpgUpgradesUi();
        if (IsVenturesViewActive) RefreshVenturesUi();
        if (IsMinesViewActive) EnsureMinesBoardInitialized();
        if (IsTowerViewActive) EnsureTowerBoardInitialized();
        if (IsKenoViewActive) EnsureKenoBoardInitialized();
        if (IsPhilanthropyViewActive) RefreshPhilanthropyUi();
        if (IsMuseumViewActive) RefreshMuseumUi();
        if (IsLeaderboardViewActive)
        {
            RefreshFriendsLeaderboard();
            RefreshSocialSelectableInventory();
            _ = SyncFriendsCloudAsync();
            _ = PollSocialInboxAsync();
        }
        IsDiceViewActive = viewName.Equals("Dice", StringComparison.OrdinalIgnoreCase);
        IsPlinkoViewActive = viewName.Equals("Plinko", StringComparison.OrdinalIgnoreCase);
        if (IsCryptoViewActive) EnsureCryptoMarketInitialized();
        if (IsScratchViewActive) EnsureScratchBoardInitialized();
        if (IsLootPoolViewActive) RefreshLootPoolSelectableInventory();
        if (IsModifierCaseViewActive) RefreshModifierCaseItems();
        else if (!IsModifierCaseSpinning) ModifierCaseAvailableItems.Clear();
        IsBlackjackViewActive = viewName.Equals("Blackjack", StringComparison.OrdinalIgnoreCase);
        IsThreeCardPokerViewActive = viewName.Equals("ThreeCardPoker", StringComparison.OrdinalIgnoreCase);
        IsSlotsViewActive = viewName.Equals("Slots", StringComparison.OrdinalIgnoreCase);
        IsUpgraderViewActive = viewName.Equals("Upgrader", StringComparison.OrdinalIgnoreCase);
        IsMemoryViewActive = viewName.Equals("Memory", StringComparison.OrdinalIgnoreCase);

        if (!IsCaseSimViewActive)
            StopAutoSpin();

        // Lazy-load heavy item grids ONLY when their view is active, and clear hidden ones to keep RAM tiny!
        if (IsInventoryViewActive)
            RebuildFilteredInventory();
        else
            FilteredCaseInventory.Clear();

        if (IsUpgraderViewActive)
        {
            RebuildFilteredUpgraderItems();
        }
        else
        {
            FilteredUpgraderItems.Clear();
        }
    }

    private void RebuildRecentPulls()
    {
        if (_recentCasePullHistory.Count == 0)
            _recentCasePullHistory.AddRange(CaseInventory.OrderByDescending(i => i.RolledAtUtc).Take(30));
        RecentCasePulls.Clear();
        foreach (var item in _recentCasePullHistory.OrderByDescending(i => i.ValueUsd).Take(30))
            RecentCasePulls.Add(item);
    }

    partial void OnInventorySearchTextChanged(string value) => RebuildFilteredInventory();
    partial void OnSelectedInventoryRarityFilterChanged(string value) => RebuildFilteredInventory();
    partial void OnSelectedInventorySortModeChanged(string value) => RebuildFilteredInventory();

    private void RebuildFilteredInventory()
    {
        RebuildRecentPulls();

        if (!IsInventoryViewActive)
        {
            if (IsUpgraderViewActive) RebuildFilteredUpgraderItems();
            return;
        }

        IEnumerable<CaseRolledItem> query = CaseInventory;

        if (!string.IsNullOrWhiteSpace(InventorySearchText))
        {
            var q = InventorySearchText.Trim();
            query = query.Where(i =>
                i.DisplayTitle.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.CaseName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.WearName.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(SelectedInventoryRarityFilter) && SelectedInventoryRarityFilter != "All Rarities")
        {
            query = query.Where(i => i.RarityLabel.Equals(SelectedInventoryRarityFilter, StringComparison.OrdinalIgnoreCase));
        }

        query = SelectedInventorySortMode switch
        {
            "Highest Value" => query.OrderByDescending(i => i.ValueUsd),
            "Lowest Float" => query.OrderBy(i => i.FloatValue),
            _ => query
        };

        var list = query.ToList();
        double totalMatchVal = list.Sum(i => i.ValueUsd);

        // Cap rendered WPF cards to 60 at a time so large inventories stay instant and low-RAM
        FilteredCaseInventory.Clear();
        foreach (var item in list.Take(60))
            FilteredCaseInventory.Add(item);

        InventorySummaryText = list.Count > 60
            ? $"Showing top 60 of {list.Count:N0} matching items (use Search/Filter to narrow) · Total Value: ${totalMatchVal:N2}"
            : $"Showing {list.Count:N0} of {CaseInventory.Count:N0} items · Value: ${totalMatchVal:N2}";
    }

    partial void OnSelectedCaseChanged(CaseDefinition? value)
    {
        if (value is null) return;
        UpdateCaseSpinButtonLabel();
        RebuildSelectedCaseContents(value);
        CaseImageCache.PrewarmUrls(value.Items.Select(i => CaseSkinImageCatalog.ResolveImageUrl(i.Weapon, i.SkinName)));

        if (!IsCaseSpinning)
        {
            var preview = _caseSimService.GenerateSpin(value, _caseRng, 32, 16);
            var track = new CaseReelTrackVm
            {
                TrackNumber = 1,
                OffsetX = 0,
                StatusBadge = "READY",
                StatusColorHex = "#64748B",
            };

            track.SetCards(preview.ReelCards);
            CaseReelTracks.Clear();
            CaseReelTracks.Add(track);
            RecalculateTrackScale();
            RebuildReelColumnCollections();
        }

        SaveCaseSimState();
    }

    partial void OnSelectedSpinCountChanged(int value)
    {
        UpdateCaseSpinButtonLabel();
    }

    private void UpdateCaseSpinButtonLabel()
    {
        if (SelectedCase is null) return;
        int count = Math.Clamp(SelectedSpinCount, 1, 10);
        if (SelectedCase.IsDiamondCase)
        {
            CaseOpenButtonLabel = IsDevInfiniteMoneyActive
                ? $"Spin {count}× (DEV ∞)"
                : $"Spin {count}× (💎 {SelectedCase.DiamondOpenCost * count:N0})";
            return;
        }
        if (SelectedCase.OpenCostUsd <= 0)
        {
            CaseOpenButtonLabel = $"Spin {count}× (FREE)";
            return;
        }
        double unitCost = GetEffectiveCaseCost(SelectedCase.OpenCostUsd);
        double total = Math.Round(unitCost * count, 2);
        CaseOpenButtonLabel = IsDevInfiniteMoneyActive
            ? $"Spin {count}× (DEV ∞)"
            : $"Spin {count}× ({ProfileTitleDefinition.FormatCompactUsd(total)})";
    }

    [RelayCommand]
    private void SpinOmniverseVaultFromEvent()
    {
        if (!IsOmniverseVaultEventOpen || IsCaseSpinning) return;
        IsOmniverseVaultEventOpen = false;
        StartMultiTrackSpin(1, isFreeBonus: false, overrideCase: CaseSimulatorService.OmniverseVaultCase);
    }

    [RelayCommand]
    private void DismissOmniverseVaultEvent()
    {
        IsOmniverseVaultEventOpen = false;
    }

    public void UpdateCaseWindowMetrics(double windowHeight)
    {
        if (windowHeight > 200)
        {
            CaseWindowHeight = windowHeight;
            RecalculateTrackScale();
        }
    }

    private void RecalculateTrackScale()
    {
        int count = Math.Max(1, CaseReelTracks.Count);
        CaseReelColumns = count >= 6 ? 2 : 1;
        IsMultiColumnReels = CaseReelColumns == 2;
        int rows = CaseReelColumns == 2 ? (int)Math.Ceiling(count / 2.0) : count;
        double availableHeight = Math.Max(260.0, CaseWindowHeight - 365.0);
        double headerAndMargin = rows >= 4 ? 22.0 : 27.0;
        // Keep healthy minimum height (86px) so icons stay crisp and NEVER squash into thin rectangles
        double trackH = Math.Clamp((availableHeight / rows) - headerAndMargin, 86.0, 128.0);
        double cardH = Math.Max(74.0, trackH - 12.0);
        double cardW = Math.Clamp(cardH * 1.18, 96.0, 132.0);
        double imgH = Math.Max(38.0, cardH - 36.0);
        double topOff = Math.Max(3.0, (trackH - cardH) / 2.0);

        CaseTrackHeight = Math.Round(trackH, 1);
        CaseCardHeight = Math.Round(cardH, 1);
        CaseCardWidth = Math.Round(cardW, 1);
        CaseCardImageHeight = Math.Round(imgH, 1);
        CaseCardTopOffset = Math.Round(topOff, 1);
    }

    /// <summary>
    /// Splits the live reel tracks into a left box and a right box (5 + 5 for a 10x spin).
    /// Collections are only touched when their contents actually change so recycled tracks keep their visuals.
    /// </summary>
    private void RebuildReelColumnCollections()
    {
        int total = CaseReelTracks.Count;
        int leftCount = CaseReelColumns == 2 ? (int)Math.Ceiling(total / 2.0) : total;
        SyncTrackCollection(CaseReelTracksLeft, CaseReelTracks.Take(leftCount).ToList());
        SyncTrackCollection(CaseReelTracksRight, CaseReelTracks.Skip(leftCount).ToList());
    }

    private static void SyncTrackCollection(ObservableCollection<CaseReelTrackVm> target, IReadOnlyList<CaseReelTrackVm> desired)
    {
        bool same = target.Count == desired.Count;
        for (int i = 0; same && i < desired.Count; i++)
            same = ReferenceEquals(target[i], desired[i]);
        if (same) return;
        target.Clear();
        foreach (var t in desired) target.Add(t);
    }

    private void RebuildSelectedCaseContents(CaseDefinition caseDef)
    {
        SelectedCaseContents.Clear();
        foreach (var item in caseDef.Items.OrderByDescending(i => i.Rarity).ThenByDescending(i => i.BaseFieldTestedValueUsd))
        {
            string rarityLabel = item.Rarity switch
            {
                CaseItemRarity.ExceedinglyRare => "★ Gold (0.26%)",
                CaseItemRarity.Covert => "Covert (0.64%)",
                CaseItemRarity.Classified => "Classified (3.20%)",
                CaseItemRarity.Restricted => "Restricted (15.98%)",
                _ => "Mil-Spec (79.92%)"
            };
            SelectedCaseContents.Add(new CasePreviewSkinVm(
                item.Weapon,
                item.SkinName,
                rarityLabel,
                CaseSimulatorService.GetRarityColorHex(item.Rarity),
                $"~${item.BaseFieldTestedValueUsd:N2}",
                CaseSkinImageCatalog.ResolveImageUrl(item.Weapon, item.SkinName)));
        }
    }

    [RelayCommand]
    private void OpenCase() => StartMultiTrackSpin(Math.Clamp(SelectedSpinCount, 1, 10));

    public void StopAutoSpin()
    {
        _autoSpinPausedForPopup = false;
        if (IsAutoSpinActive)
        {
            IsAutoSpinActive = false;
            AutoSpinButtonLabel = "Auto Spin: OFF";
        }
        _autoSpinTimer?.Stop();
    }

    [RelayCommand]
    private void ToggleAutoSpin()
    {
        if (IsAutoSpinActive)
        {
            StopAutoSpin();
            return;
        }

        _autoSpinPausedForPopup = false;
        IsAutoSpinActive = true;
        AutoSpinButtonLabel = "Stop Auto Spin ■";
        if (!IsCaseSpinning)
            StartMultiTrackSpin(Math.Clamp(SelectedSpinCount, 1, 10));
    }

    /// <summary>Called by the window when the reveal pop-up is closed via Continue, Sell or a backdrop click.</summary>
    public void NotifyRevealPopupClosed()
    {
        if (!_autoSpinPausedForPopup) return;
        _autoSpinPausedForPopup = false;
        if (IsAutoSpinActive && !IsCaseSpinning && !IsJackpotEventOpen && !IsOmniverseVaultEventOpen)
            ScheduleNextAutoSpin(false);
    }

    private void ScheduleNextAutoSpin(bool showedPopup)
    {
        if (!IsAutoSpinActive)
            return;

        _autoSpinTimer ??= new System.Windows.Threading.DispatcherTimer();
        _autoSpinTimer.Stop();
        _autoSpinTimer.Interval = TimeSpan.FromMilliseconds(showedPopup ? 1650 : (CaseQuickSpin ? 240 : 420));
        _autoSpinTimer.Tick -= OnAutoSpinTimerTick;
        _autoSpinTimer.Tick += OnAutoSpinTimerTick;
        _autoSpinTimer.Start();
    }

    private void OnAutoSpinTimerTick(object? sender, EventArgs e)
    {
        _autoSpinTimer?.Stop();
        if (!IsAutoSpinActive || IsCaseSpinning)
            return;
        StartMultiTrackSpin(Math.Clamp(SelectedSpinCount, 1, 10));
    }

    [RelayCommand]
    private void PreviewGoldDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.ExceedinglyRare, CaseItemVariant.Normal);

    [RelayCommand]
    private void PreviewGlitterDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.Classified, CaseItemVariant.Glitter);

    [RelayCommand]
    private void PreviewShinyDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.Covert, CaseItemVariant.Shiny);

    [RelayCommand]
    private void PreviewFoilDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.Covert, CaseItemVariant.Foil);

    [RelayCommand]
    private void PreviewPearlescentDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.ExceedinglyRare, CaseItemVariant.Pearlescent);

    [RelayCommand]
    private void PreviewBlackIceDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.ExceedinglyRare, CaseItemVariant.BlackIce);

    [RelayCommand]
    private void PreviewHoloDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.ExceedinglyRare, CaseItemVariant.Holographic);

    [RelayCommand]
    private void PreviewMetaBreakDropAnimation() => TriggerPreviewCelebration(CaseItemRarity.ExceedinglyRare, CaseItemVariant.MetaBreak);

    private void TriggerPreviewCelebration(CaseItemRarity rarity, CaseItemVariant variant)
    {
        var poeCase = AvailableCases.FirstOrDefault(c => c.Id == "poe2_reliquary") ?? AvailableCases.FirstOrDefault();
        var itemDef = poeCase?.Items.FirstOrDefault(i => i.Rarity == rarity)
            ?? new CaseItemDefinition("★ Reliquary", "Mirror of Kalandra (Foil)", CaseItemRarity.ExceedinglyRare, 1650, 0.00, 0.05);

        double mult = CaseSimulatorService.GetVariantMultiplier(variant);
        var previewItem = new CaseRolledItem(
            itemDef,
            poeCase?.Name ?? "PoE 2 Mirror Reliquary",
            IsStatTrak: true,
            FloatValue: 0.0042,
            WearName: "Factory New",
            WearShort: "FN",
            ValueUsd: Math.Round(itemDef.BaseFieldTestedValueUsd * 2.35 * 1.85 * mult, 2),
            RolledAtUtc: DateTimeOffset.UtcNow,
            ImageUrl: CaseSkinImageCatalog.ResolveImageUrl(itemDef.Weapon, itemDef.SkinName),
            Variant: variant);

        _caseAudio.PlayReveal(previewItem.Item.Rarity, previewItem.PrimaryVariant);
        GoldItemUnboxedRequested?.Invoke(this, new CaseRevealEventArgs(previewItem, 1, previewItem.ValueUsd));
    }

    [RelayCommand]
    private void ToggleDevMode()
    {
        if (IsDevInfiniteMoneyActive)
        {
            IsDevInfiniteMoneyActive = false;
            DevModeStatusText = "Dev Mode disabled. Restored your saved wallet balance.";
            RefreshCaseKpis();
            UpdateCaseSpinButtonLabel();
            return;
        }

        if (string.Equals(DevModePasswordInput.Trim(), "12345", StringComparison.Ordinal))
        {
            IsDevInfiniteMoneyActive = true;
            DevModePasswordInput = string.Empty;
            DevModeStatusText = "Dev Mode ACTIVE — Temporary Infinite Wallet enabled (does not overwrite saved wallet).";
            RefreshCaseKpis();
            UpdateCaseSpinButtonLabel();
        }
        else
        {
            DevModeStatusText = "Incorrect dev password.";
        }
    }

    private void StartMultiTrackSpin(int trackCount, bool isFreeBonus = false, CaseDefinition? overrideCase = null)
    {
        var activeCase = overrideCase ?? SelectedCase;
        if (IsCaseSpinning || activeCase is null)
            return;

        double preSpinWallet = _walletBalanceUsd;
        int diamondTotalCost = (!isFreeBonus && activeCase.IsDiamondCase) ? activeCase.DiamondOpenCost * trackCount : 0;
        if (diamondTotalCost > 0 && !IsDevInfiniteMoneyActive && _diamonds < diamondTotalCost)
        {
            if (IsAutoSpinActive)
            {
                IsAutoSpinActive = false;
                AutoSpinButtonLabel = "Auto Spin: OFF";
                _autoSpinTimer?.Stop();
            }
            CaseLastPullHeadline = $"Insufficient Diamonds (Need 💎 {diamondTotalCost:N0}, Have 💎 {_diamonds:N0})";
            CaseLastPullSubline = "Ascend, reset a maxed Eternal Monument (+2 💎), or use the Astral Refinery to earn more Diamonds!";
            CaseLastPullColorHex = "#38E8FF";
            return;
        }

        double unitCost = activeCase.IsDiamondCase
            ? 0.0
            : activeCase.IsWalletScaledCase
                ? Math.Round(Math.Max(0, preSpinWallet * activeCase.WalletPercentCost), 2)
                : GetEffectiveCaseCost(activeCase.OpenCostUsd);
        if (activeCase.IsWalletScaledCase && !isFreeBonus && !IsDevInfiniteMoneyActive && unitCost < 1.00)
        {
            if (IsAutoSpinActive)
            {
                IsAutoSpinActive = false;
                AutoSpinButtonLabel = "Auto Spin: OFF";
                _autoSpinTimer?.Stop();
            }
            CaseLastPullHeadline = "Need at least $6.67 in Wallet to spin the Omniverse Vault (15% of Wallet, min $1.00).";
            CaseLastPullSubline = "Sell items or open the FREE Minecraft Loot Chest to build your balance!";
            CaseLastPullColorHex = "#EB4B4B";
            return;
        }
        double totalCost = isFreeBonus ? 0.0 : Math.Round(unitCost * trackCount, 2);
        if (!isFreeBonus && !IsDevInfiniteMoneyActive && totalCost > 0 && _walletBalanceUsd + 0.001 < totalCost)
        {
            if (IsAutoSpinActive)
            {
                IsAutoSpinActive = false;
                AutoSpinButtonLabel = "Auto Spin: OFF";
                _autoSpinTimer?.Stop();
            }
            CaseLastPullHeadline = $"Insufficient Wallet Balance (Need {ProfileTitleDefinition.FormatCompactUsd(totalCost)}, Have {ProfileTitleDefinition.FormatCompactUsd(_walletBalanceUsd)})";
            CaseLastPullSubline = "Sell items in your Inventory, open the FREE Minecraft Loot Chest, or play the Memory Game!";
            CaseLastPullColorHex = "#EB4B4B";
            return;
        }

        if (diamondTotalCost > 0 && !IsDevInfiniteMoneyActive)
        {
            _diamonds -= diamondTotalCost;
            RefreshCaseKpis();
        }
        else if (!isFreeBonus && !IsDevInfiniteMoneyActive && totalCost > 0)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - totalCost), 2);
            _caseTotalSpentUsd = Math.Round(_caseTotalSpentUsd + totalCost, 2);
            RefreshCaseKpis();
        }

        _isCurrentSpinFreeBonus = isFreeBonus;
        _currentSpinWinners.Clear();
        _lastSpinItems.Clear();
        HasLastSpinItemsToSell = false;
        ReelHypeDimOpacity = 0.0;
        ReelHypeZoomScale = 1.0;
        _hypeZoomActiveThisSpin = false;

        // Pre-compute 2-column layout (5 left + 5 right for 10-spin, 10 left + 10 right for Free 20-spin!)
        CaseReelColumns = trackCount >= 6 ? 2 : 1;
        IsMultiColumnReels = CaseReelColumns == 2;
        int rows = CaseReelColumns == 2 ? (int)Math.Ceiling(trackCount / 2.0) : trackCount;
        double effectiveHalfWidth = CaseReelColumns == 2
            ? Math.Max(140.0, (CaseReelViewportHalfWidth / 2.0) - 24.0)
            : Math.Max(180.0, CaseReelViewportHalfWidth - 10.0);

        double availableHeight = Math.Max(260.0, CaseWindowHeight - 355.0);
        double headerAndMargin = rows >= 8 ? 10.0 : (rows >= 4 ? 14.0 : 16.0);
        double minTrackH = rows >= 8 ? 62.0 : 94.0;
        double trackH = Math.Clamp((availableHeight / rows) - headerAndMargin, minTrackH, 136.0);
        double cardH = Math.Max(52.0, trackH - 10.0);
        double cardW = Math.Clamp(cardH * 1.18, 80.0, 134.0);
        double trackHRound = Math.Round(trackH, 1);
        double cardHRound = Math.Round(cardH, 1);
        double cardWRound = Math.Round(cardW, 1);
        double cardImgHRound = Math.Round(Math.Max(24.0, cardH - 32.0), 1);
        double cardTopRound = Math.Round(Math.Max(2.0, (trackH - cardH) / 2.0), 1);
        if (Math.Abs(CaseTrackHeight - trackHRound) > 0.1) CaseTrackHeight = trackHRound;
        if (Math.Abs(CaseCardHeight - cardHRound) > 0.1) CaseCardHeight = cardHRound;
        if (Math.Abs(CaseCardWidth - cardWRound) > 0.1) CaseCardWidth = cardWRound;
        if (Math.Abs(CaseCardImageHeight - cardImgHRound) > 0.1) CaseCardImageHeight = cardImgHRound;
        if (Math.Abs(CaseCardTopOffset - cardTopRound) > 0.1) CaseCardTopOffset = cardTopRound;

        double stride = CaseCardWidth + CaseCardGap;
        double baseDuration = CaseQuickSpin ? 0.85 : 4.55;
        double staggerStep = CaseQuickSpin ? 0.08 : 0.22;

        // Dynamically calculate right-side tail cards with compact multi-spin length so 10× starts instantaneously with zero blank gap!
        int tailCards = Math.Max(8, (int)Math.Ceiling(effectiveHalfWidth / stride) + 3);
        int winIdx = trackCount >= 6
            ? (CaseQuickSpin ? 20 : 30)
            : (CaseQuickSpin ? 26 : 44);
        int reelLen = winIdx + tailCards;
        double luck = GetTotalLuckMultiplier();
        double titleVariantOdds = GetTitleVariantOddsMultiplier();

        // Recycle existing track containers instead of tearing down the whole WPF visual tree (eliminates start-of-spin lag!)
        while (CaseReelTracks.Count > trackCount)
            CaseReelTracks.RemoveAt(CaseReelTracks.Count - 1);

        for (int i = 0; i < trackCount; i++)
        {
            var spin = _caseSimService.GenerateSpin(activeCase, _caseRng, reelLen, winIdx, luck, titleVariantOdds);
            if (activeCase.IsWalletScaledCase && activeCase.MaxWinWalletMultiplier > 0)
            {
                double baseWallet = Math.Max(10.0, preSpinWallet);
                double maxCap = Math.Round(baseWallet * activeCase.MaxWinWalletMultiplier, 2);
                double rarityFactor = spin.Winner.Item.Rarity switch
                {
                    CaseItemRarity.ExceedinglyRare => 3.4 + (_caseRng.NextDouble() * 1.6), // up to 5.0× current Wallet!
                    CaseItemRarity.Covert => 1.1 + (_caseRng.NextDouble() * 1.1),
                    CaseItemRarity.Classified => 0.35 + (_caseRng.NextDouble() * 0.40),
                    CaseItemRarity.Restricted => 0.14 + (_caseRng.NextDouble() * 0.14),
                    _ => 0.04 + (_caseRng.NextDouble() * 0.06)
                };
                if (CaseItemVariantPresentation.Tier(spin.Winner.PrimaryVariant) >= 17)
                    rarityFactor = activeCase.MaxWinWalletMultiplier;
                double scaledValue = Math.Min(maxCap, Math.Round(baseWallet * rarityFactor, 2));
                var scaledWinner = spin.Winner with { ValueUsd = Math.Max(1.0, scaledValue) };
                spin = spin with { Winner = scaledWinner };
            }
            double winnerCenterX = spin.WinnerIndex * stride + (CaseCardWidth / 2.0) + (spin.SubCardOffsetFraction * CaseCardWidth);
            double targetX = effectiveHalfWidth - winnerCenterX;

            if (i < CaseReelTracks.Count)
            {
                var track = CaseReelTracks[i];
                track.ActiveSpin = spin;
                track.StartOffsetX = 0;
                track.TargetOffsetX = targetX;
                track.DurationSeconds = baseDuration + (i * staggerStep);
                track.OffsetX = 0;
                track.IsCompleted = false;
                track.IsSpinCompleted = false;
                track.WinnerSummary = string.Empty;
                track.WinnerValueText = string.Empty;
                track.LastTickCardIndex = -1;
                track.StatusBadge = string.Empty;
                track.StatusColorHex = "#334155";
                track.SetCards(spin.ReelCards);
            }
            else
            {
                var track = new CaseReelTrackVm
                {
                    TrackNumber = i + 1,
                    ActiveSpin = spin,
                    StartOffsetX = 0,
                    TargetOffsetX = targetX,
                    DurationSeconds = baseDuration + (i * staggerStep),
                    OffsetX = 0,
                    IsCompleted = false,
                    IsSpinCompleted = false,
                    WinnerSummary = string.Empty,
                    WinnerValueText = string.Empty,
                    LastTickCardIndex = -1,
                    StatusBadge = string.Empty,
                    StatusColorHex = "#334155",
                };
                track.SetCards(spin.ReelCards);
                CaseReelTracks.Add(track);
            }
        }

        RebuildReelColumnCollections();
        _caseAudio.PlayUnlock();
        IsCaseSpinning = true;
        CaseLastPullHeadline = trackCount > 1
            ? $"Multi-Spinning {trackCount}× {SelectedCase.Name}..."
            : $"Opening {SelectedCase.Name}...";
        CaseLastPullSubline = "Rolling rarity, StatTrak™ & float across all tracks...";
        CaseLastPullColorHex = "#8E8E96";
        CaseLastPullImageUrl = null;
        HasCaseLastPullImage = false;

        _caseSpinStopwatch.Restart();
        if (!_isCaseRenderHooked)
        {
            CompositionTarget.Rendering += OnCaseSpinRenderFrame;
            _isCaseRenderHooked = true;
        }
    }

    private void StopCaseSpinRenderLoop()
    {
        if (_isCaseRenderHooked)
        {
            CompositionTarget.Rendering -= OnCaseSpinRenderFrame;
            _isCaseRenderHooked = false;
        }
        _caseSpinStopwatch.Stop();
    }

    private void OnCaseSpinRenderFrame(object? sender, EventArgs e)
    {
        if (CaseReelTracks.Count == 0)
        {
            StopCaseSpinRenderLoop();
            IsCaseSpinning = false;
            return;
        }

        double elapsed = _caseSpinStopwatch.Elapsed.TotalSeconds;
        double stride = CaseCardWidth + CaseCardGap;
        bool allDone = true;
        bool tickedThisFrame = false;
        double maxHypeProgress = 0.0;
        bool hypeIsMetaBreak = false;

        foreach (var track in CaseReelTracks)
        {
            if (track.IsCompleted || track.ActiveSpin is null)
                continue;

            double t = Math.Clamp(elapsed / track.DurationSeconds, 0.0, 1.0);
            double eased = 1.0 - Math.Pow(1.0 - t, 4.2);
            track.OffsetX = track.StartOffsetX + (track.TargetOffsetX - track.StartOffsetX) * eased;

            // Approaching Gold / MetaBreak / Post-MetaBreak suspense dim + zoom (starts earlier at t>=0.38 so it has room to breathe!)
            var winningItem = track.ActiveSpin.Winner;
            bool isHypeDrop = winningItem.Item.Rarity == CaseItemRarity.ExceedinglyRare
                || winningItem.IsMetaBreak
                || CaseItemVariantPresentation.Tier(winningItem.PrimaryVariant) >= CaseItemVariantPresentation.Tier(CaseItemVariant.MetaBreak);
            if (EnableCelebrationAnimations && t >= 0.38 && isHypeDrop)
            {
                double rawP = Math.Clamp((t - 0.38) / 0.56, 0.0, 1.0);
                double smoothP = rawP * rawP * (3.0 - 2.0 * rawP);
                if (smoothP > maxHypeProgress)
                {
                    maxHypeProgress = smoothP;
                    hypeIsMetaBreak = winningItem.IsMetaBreak || CaseItemVariantPresentation.Tier(winningItem.PrimaryVariant) >= CaseItemVariantPresentation.Tier(CaseItemVariant.MetaBreak);
                }
                if (!_hypeZoomActiveThisSpin)
                {
                    _hypeZoomActiveThisSpin = true;
                    if (StopAutoSpinOnHypeZoom && IsAutoSpinActive && !CaseShowPopups)
                        StopAutoSpin();
                }
            }

            // Trigger authentic CS:GO card-crossing tick sound as cards pass the golden center needle
            int currentCardIdx = (int)Math.Floor((CaseReelViewportHalfWidth - track.OffsetX) / stride);
            if (currentCardIdx != track.LastTickCardIndex)
            {
                track.LastTickCardIndex = currentCardIdx;
                if (!tickedThisFrame && t < 0.99)
                {
                    _caseAudio.PlayReelTick();
                    tickedThisFrame = true;
                }
            }

            if (t >= 1.0)
            {
                track.IsCompleted = true;
                var winner = track.ActiveSpin.Winner;
                track.StatusBadge = $"{winner.DisplayTitle}  ({winner.ValueDisplay})";
                track.StatusColorHex = winner.VariantAccentHex;
                track.WinnerSummary = winner.DisplayTitle;
                track.WinnerValueText = winner.ValueDisplay;
                track.IsSpinCompleted = true;

                _currentSpinWinners.Add(winner);
                CompleteCaseRoll(winner, updateHeadline: CaseReelTracks.Count == 1, deferUiRefresh: CaseReelTracks.Count > 1);
            }
            else
            {
                allDone = false;
            }
        }

        // Apply hype zoom & dim during the spin and HOLD IT after landing until the next spin starts!
        if (maxHypeProgress > 0.001)
        {
            ReelHypeGlowHex = hypeIsMetaBreak ? "#FF1E56" : "#FFD700";
            double targetDim = Math.Round(maxHypeProgress * (hypeIsMetaBreak ? 0.78 : 0.68), 3);
            double maxZoom = hypeIsMetaBreak ? 1.20 : 1.14;
            double targetZoom = Math.Round(1.0 + (maxZoom - 1.0) * maxHypeProgress, 4);
            if (targetDim > ReelHypeDimOpacity) ReelHypeDimOpacity = targetDim;
            if (targetZoom > ReelHypeZoomScale) ReelHypeZoomScale = targetZoom;
        }
        else if (!_hypeZoomActiveThisSpin && (ReelHypeDimOpacity > 0.0 || ReelHypeZoomScale > 1.0001))
        {
            ReelHypeDimOpacity = 0.0;
            ReelHypeZoomScale = 1.0;
        }

        if (allDone)
        {
            StopCaseSpinRenderLoop();
            IsCaseSpinning = false;
            // The suspense zoom + darken ends as soon as the spin finishes (the reveal pop-up appears at the same moment).
            ReelHypeDimOpacity = 0.0;
            ReelHypeZoomScale = 1.0;

            _lastSpinItems.Clear();
            _lastSpinItems.AddRange(_currentSpinWinners);

            bool hasGoldOrMetaBreak = _currentSpinWinners.Any(w =>
                w.Item.Rarity == CaseItemRarity.ExceedinglyRare || w.IsMetaBreak);
            bool protectRareDrops = CaseShowPopups && hasGoldOrMetaBreak;

            if (CaseAutoSell && _lastSpinItems.Count > 0)
            {
                double autoProceeds = 0;
                int autoCount = 0;
                foreach (var wonItem in _currentSpinWinners)
                {
                    bool isProtectedDrop = wonItem.Item.Rarity == CaseItemRarity.ExceedinglyRare || wonItem.IsMetaBreak;
                    if (protectRareDrops && isProtectedDrop)
                        continue;
                    if (CaseInventory.Remove(wonItem))
                    {
                        _lastSpinItems.Remove(wonItem);
                        autoProceeds += GetEffectiveSellValue(wonItem.ValueUsd);
                        autoCount++;
                    }
                }
                autoProceeds = Math.Round(autoProceeds, 2);
                if (autoCount > 0)
                {
                    _walletBalanceUsd = Math.Round(_walletBalanceUsd + autoProceeds, 2);
                    _caseSoldProceedsUsd = Math.Round(_caseSoldProceedsUsd + autoProceeds, 2);
                    CaseLastPullSubline = $"Auto-Sold {autoCount} item(s) for +${autoProceeds:N2} → Wallet: ${_walletBalanceUsd:N2}";
                    RefreshCaseKpis();
                }
            }
            RefreshLastSpinSellState();

            var best = _currentSpinWinners.OrderByDescending(w => w.ValueUsd).FirstOrDefault();
            double batchTotal = _currentSpinWinners.Sum(w => w.ValueUsd);
            if (_currentSpinWinners.Count > 1 && best is not null)
            {
                string tag = _currentSpinWinners.Any(w => w.IsHolographic) ? "🌈 HOLO HIT! "
                    : _currentSpinWinners.Any(w => w.Item.Rarity == CaseItemRarity.ExceedinglyRare) ? "★ GOLD HIT! "
                    : _currentSpinWinners.Any(w => w.IsShiny) ? "✨ SHINY HIT! "
                    : string.Empty;
                string freePrefix = _isCurrentSpinFreeBonus ? "🎁 FREE 20× " : string.Empty;
                CaseLastPullHeadline = $"{freePrefix}{tag}{_currentSpinWinners.Count}× Best Pull: {best.DisplayTitle} ({best.ValueDisplay})";
                CaseLastPullSubline = $"{_currentSpinWinners.Count}-Case Total: ${batchTotal:N2} · Best: {best.RarityLabel} · {best.WearName} ({best.FloatValue:0.0000})";
                CaseLastPullColorHex = best.VariantAccentHex;
                CaseLastPullImageUrl = best.ImageUrl;
                HasCaseLastPullImage = best.HasImage;
            }

            // Check if any item in this spin meets the user's chosen minimum variant threshold for celebration pop-ups
            var qualifyingDrops = _currentSpinWinners.Where(MeetsPopupThreshold).ToList();
            bool hasQualifyingPopupDrop = qualifyingDrops.Count > 0;
            var showcaseItem = hasQualifyingPopupDrop
                ? (protectRareDrops
                    ? qualifyingDrops.FirstOrDefault(w => w.Item.Rarity == CaseItemRarity.ExceedinglyRare || w.IsMetaBreak || CaseItemVariantPresentation.Tier(w.PrimaryVariant) >= 13)
                    : null)
                  ?? qualifyingDrops.OrderByDescending(w => CaseItemVariantPresentation.Tier(w.PrimaryVariant)).ThenByDescending(w => w.ValueUsd).FirstOrDefault()
                : null;
            bool showedPopup = false;
            if (hasQualifyingPopupDrop && showcaseItem is not null)
            {
                _caseAudio.PlayReveal(showcaseItem.Item.Rarity, showcaseItem.PrimaryVariant);
                if (EnableCelebrationAnimations && CaseShowPopups)
                {
                    showedPopup = true;
                    GoldItemUnboxedRequested?.Invoke(this, new CaseRevealEventArgs(showcaseItem, _currentSpinWinners.Count, batchTotal));
                }
            }
            else if (best is not null)
            {
                _caseAudio.PlayReveal(best.Item.Rarity, best.PrimaryVariant);
            }

            // 1-in-1,000 Rare Mystery Jackpot Event: Double-or-Nothing OR Free 20x Spin!
            bool triggeredJackpotEvent = false;
            if (!_isCurrentSpinFreeBonus && _currentSpinWinners.Count > 0 && _caseRng.Next(1000) == 0 && CaseShowPopups)
            {
                triggeredJackpotEvent = true;
                _jackpotSpinValueUsd = Math.Round(batchTotal, 2);
                JackpotEventResolved = false;
                JackpotEventResultText = string.Empty;
                JackpotEventHeadline = "⚡  1-IN-1,000 MYSTERY JACKPOT EVENT!  ⚡";
                JackpotEventSummary = $"Unbelievable 0.1% roll! Risk your ${_jackpotSpinValueUsd:N2} spin haul in a 50/50 Double-or-Nothing, OR claim an instant FREE 20× Spin of {SelectedCase?.Name ?? "this crate"}!";
                IsJackpotEventOpen = true;
                if (IsAutoSpinActive)
                {
                    IsAutoSpinActive = false;
                    AutoSpinButtonLabel = "Auto Spin: OFF";
                    _autoSpinTimer?.Stop();
                }
            }

            // 1-in-10,000 Ultra-Rare OMNIVERSE ALL-IN-ONE VAULT Event!
            if (!triggeredJackpotEvent && !_isCurrentSpinFreeBonus && _currentSpinWinners.Count > 0 && _caseRng.Next(10_000) == 0)
            {
                triggeredJackpotEvent = true;
                double omniCost = Math.Round(Math.Max(0, _walletBalanceUsd * 0.15), 2);
                double omniMax = Math.Round(Math.Max(10, _walletBalanceUsd * 5.0), 2);
                OmniverseVaultEventSummary = $"You hit the 1-in-10,000 anomaly! The Omniverse All-In-One Vault contains EVERY item from EVERY case in the game. Spin for 15% of your Wallet ({ProfileTitleDefinition.FormatCompactUsd(omniCost)}) for a chance to win up to 5× your Wallet ({ProfileTitleDefinition.FormatCompactUsd(omniMax)})!";
                OmniverseVaultSpinButtonLabel = $"🌌 SPIN OMNIVERSE VAULT ({ProfileTitleDefinition.FormatCompactUsd(omniCost)})";
                IsOmniverseVaultEventOpen = true;
                if (IsAutoSpinActive)
                {
                    IsAutoSpinActive = false;
                    AutoSpinButtonLabel = "Auto Spin: OFF";
                    _autoSpinTimer?.Stop();
                }
            }

            if (CaseReelTracks.Count > 1)
            {
                RebuildRecentPulls();
                RefreshProfileAllTimePullsBatch(_currentSpinWinners);
                RefreshCaseKpis();
            }

            RebuildFilteredInventory();
            SaveCaseSimState();

            if (IsAutoSpinActive && !triggeredJackpotEvent)
            {
                if (showedPopup)
                    _autoSpinPausedForPopup = true; // resumes in NotifyRevealPopupClosed() after Continue / Sell
                else
                    ScheduleNextAutoSpin(false);
            }
        }
    }

    private void RefreshProfileAllTimePullsBatch(IEnumerable<CaseRolledItem> additions)
    {
        var lifetimePulls = ProfileAllTimePulls
            .Concat(additions)
            .GroupBy(i => (i.RolledAtUtc, i.CaseName, i.Item.Weapon, i.Item.SkinName, i.Variant, i.FloatValue))
            .Select(group => group.First())
            .OrderByDescending(i => i.ValueUsd)
            .Take(12)
            .ToList();
        ProfileAllTimePulls.Clear();
        foreach (var item in lifetimePulls)
            ProfileAllTimePulls.Add(item);
    }

    private void CompleteCaseRoll(CaseRolledItem rolled, bool updateHeadline = true, bool deferUiRefresh = false)
    {
        _casesOpenedCount++;
        if (rolled.Item.Rarity == CaseItemRarity.ExceedinglyRare)
            _caseGoldsHitCount++;

        RecordCollectionBookPull(rolled);
        CaseInventory.Insert(0, rolled);
        _recentCasePullHistory.Add(rolled);
        if (_recentCasePullHistory.Count > 30)
        {
            var oldest = _recentCasePullHistory.OrderBy(i => i.RolledAtUtc).Take(_recentCasePullHistory.Count - 30).ToArray();
            foreach (var item in oldest) _recentCasePullHistory.Remove(item);
        }
        while (CaseInventory.Count > MaxStoredInventoryItems)
        {
            int removable = CaseInventory.Count - 1;
            while (removable >= 0 && IsModifierCaseItemLocked(CaseInventory[removable])) removable--;
            if (removable < 0) break;
            CaseInventory.RemoveAt(removable);
        }

        if (!deferUiRefresh)
        {
            RebuildRecentPulls();
            RefreshProfileAllTimePullsBatch([rolled]);
        }

        if (updateHeadline)
        {
            string prefix = rolled.Item.Rarity == CaseItemRarity.ExceedinglyRare ? "★ GOLD UNBOXED! " : "Unboxed: ";
            CaseLastPullHeadline = $"{prefix}{rolled.DisplayTitle}  —  {rolled.ValueDisplay}";
            CaseLastPullSubline = $"{rolled.RarityLabel} · {rolled.WearName} (Float {rolled.FloatValue:0.0000}) · {rolled.CaseName}";
            CaseLastPullColorHex = rolled.RarityColorHex;
            CaseLastPullImageUrl = rolled.ImageUrl;
            HasCaseLastPullImage = rolled.HasImage;
        }

        if (!deferUiRefresh)
            RefreshCaseKpis();
    }

    [RelayCommand]
    private void SellCaseItem(CaseRolledItem? item)
    {
        if (item is null || IsCaseSpinning || IsModifierCaseItemLocked(item))
            return;

        if (!CaseInventory.Remove(item))
            return;

        double sellVal = GetEffectiveSellValue(item.ValueUsd);
        _walletBalanceUsd = Math.Round(_walletBalanceUsd + sellVal, 2);
        _caseSoldProceedsUsd = Math.Round(_caseSoldProceedsUsd + sellVal, 2);
        CaseLastPullSubline = $"Sold {item.DisplayTitle} for +${sellVal:N2} → Wallet: ${_walletBalanceUsd:N2}";
        _lastSpinItems.Remove(item);
        RefreshLastSpinSellState();
        RefreshCaseKpis();
        RebuildFilteredInventory();
        SaveCaseSimState();
    }

    private void RefreshLastSpinSellState()
    {
        var remaining = _lastSpinItems.Where(i => CaseInventory.Contains(i)).ToList();
        if (remaining.Count == 0)
        {
            HasLastSpinItemsToSell = false;
            SellLastSpinButtonLabel = "Sell All in Spin";
            return;
        }

        double total = remaining.Sum(i => GetEffectiveSellValue(i.ValueUsd));
        HasLastSpinItemsToSell = true;
        SellLastSpinButtonLabel = remaining.Count > 1
            ? $"Sell All {remaining.Count} in Spin (${total:N2})"
            : $"Sell Pull (${total:N2})";
    }

    [RelayCommand]
    private void SellLastSpinItems()
    {
        if (IsCaseSpinning || _lastSpinItems.Count == 0)
            return;

        var toSell = _lastSpinItems.Where(i => CaseInventory.Contains(i) && !IsModifierCaseItemLocked(i)).ToList();
        if (toSell.Count == 0)
        {
            RefreshLastSpinSellState();
            return;
        }

        double proceeds = 0;
        foreach (var item in toSell)
        {
            if (CaseInventory.Remove(item))
                proceeds += GetEffectiveSellValue(item.ValueUsd);
        }

        _lastSpinItems.Clear();
        proceeds = Math.Round(proceeds, 2);
        _walletBalanceUsd = Math.Round(_walletBalanceUsd + proceeds, 2);
        _caseSoldProceedsUsd = Math.Round(_caseSoldProceedsUsd + proceeds, 2);
        CaseLastPullSubline = $"Sold all {toSell.Count} item(s) from spin for +${proceeds:N2} → Wallet: ${_walletBalanceUsd:N2}";
        RefreshLastSpinSellState();
        RefreshCaseKpis();
        RebuildFilteredInventory();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void JackpotDoubleOrNothing()
    {
        if (!IsJackpotEventOpen || JackpotEventResolved)
            return;

        bool won = _caseRng.Next(2) == 0;
        JackpotEventResolved = true;
        if (won)
        {
            double bonus = Math.Round(_jackpotSpinValueUsd, 2);
            _walletBalanceUsd = Math.Round(_walletBalanceUsd + bonus, 2);
            JackpotEventResultText = $"🎉 DOUBLE WON! +${bonus:N2} credited straight to your Wallet — AND you keep every item from the spin!";
            _caseAudio.PlaySlotWin();
        }
        else
        {
            int removed = 0;
            foreach (var item in _lastSpinItems.ToList())
            {
                if (!IsModifierCaseItemLocked(item) && CaseInventory.Remove(item))
                    removed++;
            }
            _lastSpinItems.Clear();
            RefreshLastSpinSellState();
            JackpotEventResultText = $"💀 NOTHING! Tails landed — {removed} item(s) from the spin vanished into the void.";
        }

        RefreshCaseKpis();
        RebuildFilteredInventory();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void JackpotClaimFree20Spin()
    {
        if (!IsJackpotEventOpen)
            return;

        IsJackpotEventOpen = false;
        JackpotEventResolved = false;
        if (!IsCaseSpinning && SelectedCase is not null)
            StartMultiTrackSpin(20, isFreeBonus: true);
    }

    [RelayCommand]
    private void CloseJackpotEvent()
    {
        IsJackpotEventOpen = false;
        JackpotEventResolved = false;
    }

    [RelayCommand]
    private void SellLowTierCaseItems()
    {
        if (IsCaseSpinning)
            return;

        var toSell = CaseInventory
            .Where(i => !IsModifierCaseItemLocked(i) && (i.Item.Rarity is CaseItemRarity.MilSpec or CaseItemRarity.Restricted))
            .ToList();

        if (toSell.Count == 0)
        {
            CaseLastPullSubline = "No Mil-Spec (Blue) or Restricted (Purple) items left to sell.";
            return;
        }

        double gained = 0;
        foreach (var item in toSell)
        {
            gained += GetEffectiveSellValue(item.ValueUsd);
            CaseInventory.Remove(item);
        }

        _walletBalanceUsd = Math.Round(_walletBalanceUsd + gained, 2);
        _caseSoldProceedsUsd = Math.Round(_caseSoldProceedsUsd + gained, 2);
        CaseLastPullSubline = $"Sold {toSell.Count} Blue/Purple items for +${gained:N2} → Wallet: ${_walletBalanceUsd:N2}";
        RefreshCaseKpis();
        RebuildFilteredInventory();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void SellAllCaseItems()
    {
        if (IsCaseSpinning || CaseInventory.Count == 0)
            return;

        var toSell = CaseInventory.Where(i => !IsModifierCaseItemLocked(i)).ToList();
        double gained = toSell.Sum(i => GetEffectiveSellValue(i.ValueUsd));
        int count = toSell.Count;
        foreach (var item in toSell)
            CaseInventory.Remove(item);

        if (count == 0) return;

        _walletBalanceUsd = Math.Round(_walletBalanceUsd + gained, 2);
        _caseSoldProceedsUsd = Math.Round(_caseSoldProceedsUsd + gained, 2);
        CaseLastPullSubline = $"Sold all {count} items for +${gained:N2} → Wallet: ${_walletBalanceUsd:N2}";
        RefreshCaseKpis();
        RebuildFilteredInventory();
        SaveCaseSimState();
    }

    private string ComputePercentWager(string? preset, int divisor = 1)
    {
        if (string.IsNullOrWhiteSpace(preset)) return "10";
        int div = Math.Max(1, divisor);
        double pct = preset switch
        {
            "10%" => 0.10,
            "25%" => 0.25,
            "35%" => 0.35,
            "50%" or "Half" => 0.50,
            "75%" => 0.75,
            "AllIn" or "100%" => 1.00,
            _ => -1
        };
        if (pct < 0) return preset;
        double amt = Math.Floor(((_walletBalanceUsd * pct) / div) * 100.0) / 100.0;
        return Math.Max(0.01, amt).ToString("0.##");
    }

    [RelayCommand]
    private void SetCoinFlipWagerPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset)) return;
        int count = Math.Clamp(SelectedCoinFlipCount, 1, 5);
        CoinFlipWagerText = ComputePercentWager(preset, count);
    }

    [RelayCommand]
    private void SetPlinkoWagerPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset)) return;
        int balls = Math.Clamp(SelectedPlinkoBallCount, 1, 10);
        PlinkoWagerText = ComputePercentWager(preset, balls);
    }

    [RelayCommand]
    private void SetBlackjackWagerPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset)) return;
        BlackjackWagerText = ComputePercentWager(preset);
    }

    [RelayCommand]
    private void SetSlotsWagerPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset)) return;
        SlotsWagerText = ComputePercentWager(preset);
    }

    [RelayCommand]
    private void SetScratchWagerPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset)) return;
        ScratchCustomAmountText = ComputePercentWager(preset);
    }

    [RelayCommand]
    private void PlayCoinFlip(string? callSide)
    {
        if (IsCoinFlipping || string.IsNullOrWhiteSpace(callSide)) return;
        if (!double.TryParse(CoinFlipWagerText, out double wagerPerCoin) || wagerPerCoin <= 0)
        {
            CoinFlipResultHeadline = "Enter a valid wager amount per coin above $0.";
            CoinFlipResultColorHex = "#EB4B4B";
            return;
        }

        int count = Math.Clamp(SelectedCoinFlipCount, 1, 5);
        wagerPerCoin = Math.Round(wagerPerCoin, 2);
        double totalWager = Math.Round(wagerPerCoin * count, 2);

        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < totalWager)
        {
            CoinFlipResultHeadline = $"Not enough in Wallet for {count}× ${wagerPerCoin:N2} (Need ${totalWager:N2}, Have ${_walletBalanceUsd:N2}).";
            CoinFlipResultColorHex = "#EB4B4B";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - totalWager), 2);
            RefreshCaseKpis();
        }

        _coinFlipPendingWagerPerCoin = wagerPerCoin;
        _coinFlipPendingCall = callSide;

        CoinFlipCoins.Clear();
        for (int i = 0; i < count; i++)
        {
            bool coinWon = _caseRng.NextDouble() < 0.42;
            string landed = coinWon ? callSide : (callSide.Equals("Heads", StringComparison.OrdinalIgnoreCase) ? "Tails" : "Heads");
            CoinFlipCoins.Add(new CoinFlipCoinVm
            {
                CoinNumber = i + 1,
                TargetSide = landed,
                TargetHalfTurns = landed == "Heads" ? 12 : 13,
                LastHalfTurn = -1,
                DelaySeconds = i * 0.12,
                Completed = false,
                ResultBadge = "..."
            });
        }

        IsCoinFlipping = true;
        CoinFlipResultHeadline = $"Flipping {count}× ${wagerPerCoin:N2} (${totalWager:N2} total) on {callSide}...";
        CoinFlipResultColorHex = "#94A3B8";
        _caseAudio.PlayUnlock();

        _coinFlipStopwatch.Restart();
        if (!_isCoinFlipRenderHooked)
        {
            CompositionTarget.Rendering += OnCoinFlipRenderFrame;
            _isCoinFlipRenderHooked = true;
        }
    }

    private void OnCoinFlipRenderFrame(object? sender, EventArgs e)
    {
        const double duration = 1.35;
        double elapsed = _coinFlipStopwatch.Elapsed.TotalSeconds;
        bool allDone = true;
        bool ticked = false;

        foreach (var coin in CoinFlipCoins)
        {
            if (coin.Completed) continue;
            double localElapsed = elapsed - coin.DelaySeconds;
            if (localElapsed < 0)
            {
                allDone = false;
                continue;
            }

            double t = Math.Clamp(localElapsed / duration, 0.0, 1.0);
            double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
            double angle = eased * coin.TargetHalfTurns * Math.PI;
            double cos = Math.Cos(angle);

            coin.ScaleX = Math.Abs(cos) < 0.08 ? 0.08 : Math.Abs(cos);
            coin.OffsetY = -Math.Sin(Math.PI * t) * 44.0;

            int halfTurn = (int)Math.Floor(eased * coin.TargetHalfTurns);
            if (halfTurn != coin.LastHalfTurn)
            {
                coin.LastHalfTurn = halfTurn;
                bool showingHeads = (halfTurn % 2) == 0;
                coin.FaceText = showingHeads ? "DIVINE" : "CHAOS";
                coin.FaceColorHex = showingHeads ? "#FFD700" : "#A855F7";
                if (!ticked && t < 0.96)
                {
                    _caseAudio.PlayReelTick();
                    ticked = true;
                }
            }

            if (t >= 1.0)
            {
                coin.Completed = true;
                coin.ScaleX = 1.0;
                coin.OffsetY = 0;
                bool landedHeads = coin.TargetSide == "Heads";
                coin.FaceText = landedHeads ? "DIVINE" : "CHAOS";
                coin.FaceColorHex = landedHeads ? "#FFD700" : "#A855F7";
                bool won = coin.TargetSide.Equals(_coinFlipPendingCall, StringComparison.OrdinalIgnoreCase);
                coin.ResultBadge = won ? "WIN ✓" : "BUST";
            }
            else
            {
                allDone = false;
            }
        }

        if (allDone)
        {
            StopCoinFlipRenderLoop();
            IsCoinFlipping = false;

            int wins = CoinFlipCoins.Count(c => c.TargetSide.Equals(_coinFlipPendingCall, StringComparison.OrdinalIgnoreCase));
            int total = CoinFlipCoins.Count;
            double totalStaked = Math.Round(_coinFlipPendingWagerPerCoin * total, 2);

            // Base 2.0x + 0.1x per consecutive win in current streak; capped at 5.0x for multi-coin flips (> 1 coin)!
            double rawMultiplier = Math.Round(2.0 + Math.Max(0, _coinFlipStreak) * 0.1, 1);
            double activeMultiplier = total > 1 ? Math.Min(5.0, rawMultiplier) : rawMultiplier;

            // Multi-coin flip requires hitting a strict majority (e.g. 2/2, 2/3, 3/4, 3/5) — otherwise you lose ALL your money!
            int neededWins = total > 1 ? (total / 2) + 1 : 1;
            bool wonFlip = wins >= neededWins;
            double payout = wonFlip
                ? Math.Round(totalStaked * activeMultiplier * GetMinigamePayoutMultiplier(), 2)
                : 0.0;

            if (payout > 0 && !IsDevInfiniteMoneyActive)
                _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);

            double net = Math.Round(payout - totalStaked, 2);
            if (wonFlip)
            {
                _coinFlipStreak = _coinFlipStreak >= 0 ? _coinFlipStreak + 1 : 1;
                CoinFlipResultHeadline = total > 1
                    ? $"MAJORITY WIN ({activeMultiplier:0.0}×)! {wins}/{total} (needed {neededWins}) landed {_coinFlipPendingCall} — Payout ${payout:N2} (Net +${net:N2})!"
                    : $"WIN ({activeMultiplier:0.0}×)! {wins}/{total} landed {_coinFlipPendingCall} — Payout ${payout:N2} (Net +${net:N2})!";
                CoinFlipResultColorHex = "#4ADE80";
                _caseAudio.PlaySlotWin();
            }
            else
            {
                _coinFlipStreak = _coinFlipStreak <= 0 ? _coinFlipStreak - 1 : -1;
                CoinFlipResultHeadline = total > 1
                    ? $"BUST! Only {wins}/{total} landed {_coinFlipPendingCall} (needed {neededWins}/{total}) — lost entire ${totalStaked:N2}! Streak extinguished!"
                    : $"BUST! Landed opposite of {_coinFlipPendingCall} — lost ${totalStaked:N2}. Streak extinguished!";
                CoinFlipResultColorHex = "#F87171";
                _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
            }

            UpdateCoinFlipStreakVisuals();
            RefreshCaseKpis();
            SaveCaseSimState();
        }
    }

    private void UpdateCoinFlipStreakVisuals()
    {
        int winStreak = Math.Max(0, _coinFlipStreak);
        double rawNext = Math.Round(2.0 + winStreak * 0.1, 1);
        double nextMult = SelectedCoinFlipCount > 1 ? Math.Min(5.0, rawNext) : rawNext;
        CoinFlipHeadsButtonLabel = $"Call Heads — Divine ({nextMult:0.0}×)";
        CoinFlipTailsButtonLabel = $"Call Tails — Chaos ({nextMult:0.0}×)";

        if (winStreak > 0)
        {
            HasCoinFlipFire = true;
            CoinFlipFireOpacity = Math.Round(Math.Min(1.0, 0.42 + winStreak * 0.11), 2);
            CoinFlipFireScale = Math.Round(Math.Min(1.65, 1.06 + winStreak * 0.10), 2);

            if (winStreak >= 7)
            {
                CoinFlipFirePrimaryHex = "#00E5FF";
                CoinFlipFireCoreHex = "#FFFFFF";
                CoinFlipStreakText = $"🔵🔥 PLASMA STREAK: {winStreak} · Next Win: {nextMult:0.0}×";
            }
            else if (winStreak >= 5)
            {
                CoinFlipFirePrimaryHex = "#FF1E56";
                CoinFlipFireCoreHex = "#FFE600";
                CoinFlipStreakText = $"🔥🔥🔥 INFERNO STREAK: {winStreak} · Next Win: {nextMult:0.0}×";
            }
            else if (winStreak >= 3)
            {
                CoinFlipFirePrimaryHex = "#FF3B00";
                CoinFlipFireCoreHex = "#FFAE00";
                CoinFlipStreakText = $"🔥🔥 BLAZING STREAK: {winStreak} · Next Win: {nextMult:0.0}×";
            }
            else
            {
                CoinFlipFirePrimaryHex = "#FF8C00";
                CoinFlipFireCoreHex = "#FFD700";
                CoinFlipStreakText = $"🔥 Win Streak: {winStreak} · Next Win: {nextMult:0.0}×";
            }
        }
        else
        {
            HasCoinFlipFire = false;
            CoinFlipFireOpacity = 0.0;
            CoinFlipFireScale = 1.0;
            CoinFlipStreakText = _coinFlipStreak < 0
                ? $"Loss Streak: {Math.Abs(_coinFlipStreak)} · Payout: 2.0×"
                : "Streak: 0 · Payout: 2.0×";
        }
    }

    [RelayCommand]
    private void DoubleOrNothingWallet()
    {
        if (IsCaseSpinning || IsDevInfiniteMoneyActive)
            return;

        if (_walletBalanceUsd < 1.0)
        {
            CaseLastPullHeadline = "Wallet too low for Double or Nothing ($1.00 minimum).";
            CaseLastPullColorHex = "#EB4B4B";
            return;
        }

        double staked = Math.Round(_walletBalanceUsd, 2);
        bool won = _caseRng.NextDouble() < 0.30;
        if (won)
        {
            _walletBalanceUsd = Math.Round(staked * 2.0, 2);
            CaseLastPullHeadline = $"🔥 DOUBLE OR NOTHING WON! Wallet doubled from ${staked:N2} → ${_walletBalanceUsd:N2}!";
            CaseLastPullSubline = "Fortune favored the bold!";
            CaseLastPullColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else
        {
            _walletBalanceUsd = 0.0;
            CaseLastPullHeadline = $"💀 DOUBLE OR NOTHING LOST! ${staked:N2} wiped from your Wallet.";
            CaseLastPullSubline = "Sell items or open the FREE Minecraft Loot Chest to rebuild!";
            CaseLastPullColorHex = "#EB4B4B";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        RefreshCaseKpis();
        SaveCaseSimState();
    }

    private void StopCoinFlipRenderLoop()
    {
        if (_isCoinFlipRenderHooked)
        {
            CompositionTarget.Rendering -= OnCoinFlipRenderFrame;
            _isCoinFlipRenderHooked = false;
        }
        _coinFlipStopwatch.Stop();
    }

    [RelayCommand]
    private void ResetCaseSimStats()
    {
        if (IsCaseSpinning)
            return;

        _casesOpenedCount = 0;
        _caseGoldsHitCount = 0;
        _caseTotalSpentUsd = 0;
        _caseSoldProceedsUsd = 0;
        _walletBalanceUsd = CaseSimulatorService.DefaultStartingWalletUsd;
        CaseInventory.Clear();
        CaseLastPullHeadline = "Wallet reset to $500.00 & inventory cleared. Ready to spin!";
        CaseLastPullSubline = "Authentic CS:GO odds: 79.92% Blue · 15.98% Purple · 3.20% Pink · 0.64% Red · 0.26% Gold ★";
        CaseLastPullColorHex = "#4B69FF";
        CaseLastPullImageUrl = null;
        HasCaseLastPullImage = false;
        RefreshCaseKpis();
        RebuildFilteredInventory();
        SaveCaseSimState();
    }

    private void RefreshCaseKpis()
    {
        double invVal = CaseInventory.Sum(i => i.ValueUsd);
        double net = (invVal + _walletBalanceUsd) - CaseSimulatorService.DefaultStartingWalletUsd;

        WalletBalanceDisplay = IsDevInfiniteMoneyActive ? "∞ (DEV)" : ProfileTitleDefinition.FormatCompactUsd(_walletBalanceUsd);
        DiamondsBalanceDisplay = IsDevInfiniteMoneyActive ? "💎 ∞" : $"💎 {_diamonds:N0}";
        CaseOpenedKpi = $"Opened: {_casesOpenedCount:N0}";
        CaseSpentKpi = $"Spent: {ProfileTitleDefinition.FormatCompactUsd(_caseTotalSpentUsd)}";
        CaseValueKpi = $"Inventory: {ProfileTitleDefinition.FormatCompactUsd(invVal)}";
        CaseProfitKpi = net >= 0 ? $"Net: +{ProfileTitleDefinition.FormatCompactUsd(net)}" : $"Net: -{ProfileTitleDefinition.FormatCompactUsd(Math.Abs(net))}";
        CaseGoldsKpi = $"★ Golds: {_caseGoldsHitCount}";
        InventoryCountBadge = $"Inventory ({CaseInventory.Count:N0})";
        RefreshMarketRerollLabel();
        RefreshHiLoStreakUpgradeUi();
    }

    private readonly object _asyncSaveLock = new();
    private CaseSimPersistentState? _queuedSaveState;
    private bool _isBackgroundSaveRunning;

    private void SaveCaseSimState()
    {
        var state = new CaseSimPersistentState(
            _casesOpenedCount,
            _caseGoldsHitCount,
            _caseTotalSpentUsd,
            _caseSoldProceedsUsd,
            SelectedCase?.Id,
            CaseInventory.Take(MaxStoredInventoryItems).ToList(),
            _walletBalanceUsd,
            BuildCurrentProfileState(),
            CaseSimulatorService.CurrentEconomyResetVersion);

        bool shouldStartWorker = false;
        lock (_asyncSaveLock)
        {
            _queuedSaveState = state;
            if (!_isBackgroundSaveRunning)
            {
                _isBackgroundSaveRunning = true;
                shouldStartWorker = true;
            }
        }

        if (shouldStartWorker)
        {
            _ = Task.Run(() =>
            {
                while (true)
                {
                    CaseSimPersistentState? next;
                    lock (_asyncSaveLock)
                    {
                        next = _queuedSaveState;
                        _queuedSaveState = null;
                        if (next is null)
                        {
                            _isBackgroundSaveRunning = false;
                            return;
                        }
                    }

                    try { CaseSimulatorService.SavePersistentState(next); } catch { }
                }
            });
        }

        RefreshProfileTrophies();
        _ = PublishSelfToCloudAsync();
        if (IsLeaderboardViewActive)
            RefreshFriendsLeaderboard();
    }

    internal void FlushPendingSaveSynchronously()
    {
        CaseSimPersistentState? pending;
        lock (_asyncSaveLock)
        {
            pending = _queuedSaveState;
            _queuedSaveState = null;
        }
        if (pending is not null)
        {
            try { CaseSimulatorService.SavePersistentState(pending); } catch { }
        }
    }
}

public sealed record CaseRevealEventArgs(
    CaseRolledItem Item,
    int SpinCount = 1,
    double TotalSpinValueUsd = 0);

public sealed record BigWinEventArgs(
    string GameName,
    double Multiplier,
    double PayoutUsd,
    string AccentHex,
    string Detail);
