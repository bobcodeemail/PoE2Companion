using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.App.Themes;
using PoE2Companion.Core.Models;
using PoE2Companion.Core.Services;
using PoE2Companion.Data;
using PoE2Companion.Windows;

namespace PoE2Companion.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly LocalDatabase _db;
    private readonly PoE2ItemParser _itemParser = new();
    private readonly RegexBuilderService _regexBuilder = new();
    private readonly ClientLogWatcherService _logWatcher = new();
    private readonly SpeedrunTimerService _speedrunTimer = new();
    private readonly GggTradeClient _tradeClient = new();
    private readonly PoeNinjaClient _ninjaClient = new();
    private readonly GitHubAutoUpdaterService _updater = new();
    private GitHubReleaseInfo? _availableRelease;
    private readonly WellOfSoulsMatcherService _wellOfSoulsMatcher = new();
    private readonly Poe2DbModifiersClient _poe2DbClient = new();
    private readonly CraftingOutcomePreviewService _craftingService = new();
    private readonly RitualRewardEvaluatorService _ritualEvaluator = new();
    private Poe2DbItemClassDataset? _activeCraftingDataset;
    private CraftingPreviewReport? _lastCraftingReport;
    private ParsedItem? _craftingImportedItem;
    private HashSet<string> _craftingExistingFamilies = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _craftingExistingTags = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _craftingLoadCts;

    // Crafting Simulator state fields
    private Poe2DbItemClassDataset? _activeSimDataset;
    private CancellationTokenSource? _simLoadCts;
    private readonly Stack<List<SimulatedItemMod>> _simUndoStack = new();
    private List<EconomyRate> _allEconomyRates = [];
    private readonly RitualOpenCvMatcherService _ritualCvMatcher = new();
    private readonly GameWindowTracker _gameTracker = new();
    private readonly GlobalHotkeyService _hotkeyService;
    private readonly GameInputService _inputService = new();
    private readonly ScreenCaptureAndOcrService _ocrService = new();
    private readonly DispatcherTimer _uiTickTimer;
    private readonly Services.KevinMacLeodMusicService _musicService = new();

    public event EventHandler<PriceCheckPopupEventArgs>? ShowPriceCheckOverlayRequested;
    public event EventHandler<WellOfSoulsScanReport>? ShowWellOfSoulsOverlayRequested;
    public event EventHandler<RitualOverlayEventArgs>? ShowRitualOverlayRequested;
    public event EventHandler? ClearRitualOverlayRequested;
    public event EventHandler? ToggleMainOverlayRequested;
    public event EventHandler<bool>? SnowAnimationStateChanged;

    public MainViewModel()
    {
        _db = new LocalDatabase();
        Settings = _db.LoadSettings();
        League = Settings.League;
        ClientLogPath = Settings.ClientLogPath ?? ClientLogWatcherService.TryDetectDefaultClientLogPath() ?? string.Empty;
        EnableGlobalHotkeys = Settings.EnableGlobalHotkeys;
        EnableHudOverlay = Settings.EnableHudOverlay;
        AutoHideHudWhenUnfocused = Settings.AutoHideHudWhenUnfocused;
        PriceCheckHotkey = Settings.PriceCheckHotkey;
        HudToggleHotkey = Settings.HudToggleHotkey;
        OcrScanHotkey = Settings.OcrScanHotkey;
        WellOfSoulsHotkey = Settings.WellOfSoulsHotkey;
        RitualScanHotkey = Settings.RitualScanHotkey;
        OverlayToggleHotkey = string.IsNullOrWhiteSpace(Settings.OverlayToggleHotkey) ? "Shift+Space" : Settings.OverlayToggleHotkey;
        OverlayOpacity = Math.Clamp(Settings.OverlayOpacity <= 0 || Math.Abs(Settings.OverlayOpacity - 0.94) < 0.001 ? 1.0 : Settings.OverlayOpacity, 0.55, 1.0);
        AlwaysOnTopOverlay = Settings.AlwaysOnTopOverlay;
        EnableCelebrationAnimations = Settings.EnableCelebrationAnimations;
        PerformanceMode = Settings.PerformanceMode;
        GitHubRepo = string.IsNullOrWhiteSpace(Settings.GitHubRepo) ? "bobcodeemail/PoE2Companion" : Settings.GitHubRepo;
        GitHubToken = Settings.GitHubToken ?? string.Empty;
        AutoCheckUpdates = Settings.AutoCheckUpdates;
        AutoInstallUpdates = Settings.AutoInstallUpdates;
        CurrentVersionDisplay = $"v{GitHubAutoUpdaterService.GetCurrentAppVersion()}";

        foreach (var theme in ThemeManager.AvailableThemes)
            AvailableThemes.Add(theme);
        _selectedTheme = ThemeManager.ResolveTheme(Settings.Theme);
        ThemeManager.ApplyTheme(_selectedTheme.Name);
        _isSnowAnimationEnabled = Settings.EnableSnowOverlay;
        _selectedWeatherEffect = _isSnowAnimationEnabled ? "Snow ❄" : "Off";
        _snowToggleLabel = _isSnowAnimationEnabled ? "Hide weather ✕" : "Weather ❄";
        _audioVolume = Math.Clamp(Settings.AudioVolume <= 0 ? 0.85 : Settings.AudioVolume, 0.0, 1.0);
        _audioVolumePercentText = $"{Math.Round(_audioVolume * 100):0}%";
        _caseAudio.Volume = _audioVolume;
        _musicService.Volume = _audioVolume;
        _musicService.TrackChanged += (_, title) =>
        {
            CurrentMusicTrackDisplay = title;
            if (_selectedMusicTrackIndex != _musicService.CurrentTrackIndex)
            {
                _suppressMusicSelectCallback = true;
                SelectedMusicTrackIndex = _musicService.CurrentTrackIndex;
                _suppressMusicSelectCallback = false;
            }
        };
        CurrentMusicTrackDisplay = _musicService.CurrentTrackTitle;
        AvailableMusicTracks = Services.KevinMacLeodMusicService.Playlist.Select(t => t.Title).ToList();

        DatabasePathDisplay = _db.DatabasePath;
        WellOfSoulsCatalogPath = _wellOfSoulsMatcher.CatalogPath;
        RitualTemplatesDirectory = _ritualCvMatcher.TemplatesDirectory;

        AvailableLeagues.Add(League);
        EconomyLeagues.Add(League);
        _selectedEconomyLeague = League;

        foreach (var bone in WellOfSoulsMatcherService.AllDesecrationItems)
            DesecrationItems.Add(bone);
        SelectedDesecrationItem = DesecrationItems.First(b => b.Id == "preserved_jawbone");

        foreach (var omen in Enum.GetValues<DesecrationOmenMode>())
            AvailableOmens.Add(omen);

        foreach (var cat in Poe2DbModifiersClient.DefaultCategories)
            CraftingCategories.Add(cat);
        RebuildCraftingCategoryGroups();
        foreach (var method in CraftingOutcomePreviewService.AllMethods)
            CraftingMethods.Add(method);
        foreach (var omen in CraftingOutcomePreviewService.AllOmens)
            CraftingOmens.Add(omen);

        _selectedCraftingCategory = CraftingCategories.FirstOrDefault(c => c.Slug == "Bows") ?? CraftingCategories[0];
        _selectedCraftingMethod = CraftingMethods[0];
        _selectedCraftingOmen = CraftingOmens[0];

        _selectedSimCategory = _selectedCraftingCategory;
        _selectedSimMethod = CraftingMethods[0];
        _selectedSimOmen = CraftingOmens[0];

        _speedrunTimer.LoadPersonalBests(_db.LoadSpeedrunPersonalBests());

        foreach (var preset in _db.GetRegexPresets())
            RegexPresets.Add(preset);
        foreach (var macro in _db.GetChatMacros())
            ChatMacros.Add(macro);
        foreach (var hist in _db.GetRecentPriceChecks())
            PriceHistory.Add(hist);

        RefreshRitualTemplateCount();

        _hotkeyService = new GlobalHotkeyService(() => _gameTracker.CurrentState.IsGameRunningAndFocused);
        _hotkeyService.HotkeyTriggered += OnHotkeyTriggered;
        _gameTracker.StateChanged += OnGameStateChanged;
        _logWatcher.ZoneChanged += OnZoneChanged;

        _uiTickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _uiTickTimer.Tick += (_, _) => SpeedrunElapsedDisplay = FormatTime(_speedrunTimer.Elapsed);
        _uiTickTimer.Start();

        StartBackgroundServices();
        RebuildRegexPreview();
        RecomputeWellOfSoulsPool();
        InitializeAtziriTemple();
        InitializeCaseSimulator();
        _ = LoadCraftingDatasetAsync(SelectedCraftingCategory, forceRefresh: false);
        _ = LoadSimDatasetAsync(SelectedSimCategory, forceRefresh: false);
    }

    public string DatabasePathDisplay { get; }
    public string WellOfSoulsCatalogPath { get; }
    public string RitualTemplatesDirectory { get; }

    [ObservableProperty] private AppSettings _settings;
    [ObservableProperty] private AppThemeOption _selectedTheme = ThemeManager.AvailableThemes[0];
    [ObservableProperty] private bool _isSnowAnimationEnabled;
    [ObservableProperty] private string _selectedWeatherEffect = "Snow ❄";
    [ObservableProperty] private string _snowToggleLabel = "Weather ❄";
    public IReadOnlyList<string> AvailableWeatherEffects { get; } =
    [
        "Off",
        "Snow ❄",
        "Rain 🌧",
        "Christmas 🎄",
        "Sakura Petals 🌸",
        "Gold Embers ✨"
    ];
    private string _lastNonOffWeather = "Snow ❄";
    [ObservableProperty] private double _audioVolume = 0.85;
    [ObservableProperty] private string _audioVolumePercentText = "85%";
    [ObservableProperty] private bool _isMusicPlaying;
    [ObservableProperty] private bool _isMusicLoopEnabled;
    [ObservableProperty] private string _musicToggleLabel = "🎵 Music: OFF";
    [ObservableProperty] private string _currentMusicTrackDisplay = "Monkeys Spinning Monkeys";
    [ObservableProperty] private int _selectedMusicTrackIndex;
    public IReadOnlyList<string> AvailableMusicTracks { get; private set; } = [];
    private bool _suppressMusicSelectCallback;

    partial void OnSelectedMusicTrackIndexChanged(int value)
    {
        if (_suppressMusicSelectCallback || value < 0 || value >= Services.KevinMacLeodMusicService.Playlist.Count)
            return;
        _musicService.SelectTrack(value, autoPlayIfPlaying: true);
        IsMusicPlaying = _musicService.IsPlaying;
        MusicToggleLabel = IsMusicPlaying ? "🔊 Music: ON" : "🎵 Music: OFF";
    }

    [RelayCommand]
    private void ToggleMusic()
    {
        _musicService.Toggle();
        IsMusicPlaying = _musicService.IsPlaying;
        MusicToggleLabel = IsMusicPlaying ? "🎵 Music: ON" : "🎵 Music: OFF";
        CurrentMusicTrackDisplay = _musicService.CurrentTrackTitle;
    }

    [RelayCommand]
    private void NextMusicTrack()
    {
        _musicService.NextTrack();
        CurrentMusicTrackDisplay = _musicService.CurrentTrackTitle;
    }

    [RelayCommand]
    private void ToggleMusicLoop()
    {
        IsMusicLoopEnabled = !IsMusicLoopEnabled;
        _musicService.IsLoopingCurrentTrack = IsMusicLoopEnabled;
    }

    partial void OnAudioVolumeChanged(double value)
    {
        double clamped = Math.Clamp(value, 0.0, 1.0);
        AudioVolumePercentText = $"{Math.Round(clamped * 100):0}%";
        _caseAudio.Volume = clamped;
        _musicService.Volume = clamped;
        if (Settings is not null && Math.Abs(Settings.AudioVolume - clamped) > 0.005)
        {
            Settings = Settings with { AudioVolume = clamped };
            _db.SaveSettings(Settings);
        }
    }
    [ObservableProperty] private string _league = "Standard";
    [ObservableProperty] private string _clientLogPath = string.Empty;
    [ObservableProperty] private bool _enableGlobalHotkeys = true;
    [ObservableProperty] private bool _enableHudOverlay = true;
    [ObservableProperty] private bool _autoHideHudWhenUnfocused = true;
    [ObservableProperty] private string _priceCheckHotkey = "Ctrl+D";
    [ObservableProperty] private string _hudToggleHotkey = "Ctrl+Shift+H";
    [ObservableProperty] private string _ocrScanHotkey = "Alt+W";
    [ObservableProperty] private string _wellOfSoulsHotkey = "Alt+U";
    [ObservableProperty] private string _ritualScanHotkey = "Alt+R";
    [ObservableProperty] private string _overlayToggleHotkey = "Shift+Space";
    [ObservableProperty] private int _selectedMainTabIndex;

    // Indices of the top-level tabs in MainWindow.xaml (POE, Economy, Price Check, Crafting, Atziri Temple,
    // Well of Souls, Ritual, Regex, Speedrun, Minigames, Profile, Collection Book, Settings, Customize).
    // These used to be hard-coded as 1 and 3, which no longer matched the real tab order.
    private const int MinigamesTabIndex = 9;
    private const int CollectionBookTabIndex = 11;

    partial void OnSelectedMainTabIndexChanged(int value)
    {
        // Stop Case Sim Auto-Spin immediately if the user switches away from the Minigames tab!
        if (value != MinigamesTabIndex)
            StopAutoSpin();
        if (value == CollectionBookTabIndex)
            RefreshCollectionBookItems();
    }

    [ObservableProperty] private double _overlayOpacity = 1.0;
    [ObservableProperty] private bool _alwaysOnTopOverlay = true;
    [ObservableProperty] private bool _enableCelebrationAnimations = true;
    [ObservableProperty] private string _overlayOpacityPercentText = "100%";

    partial void OnAlwaysOnTopOverlayChanged(bool value)
    {
        if (Settings is not null && Settings.AlwaysOnTopOverlay != value)
        {
            Settings = Settings with { AlwaysOnTopOverlay = value };
            _db.SaveSettings(Settings);
        }
    }

    // Performance mode: reel icons keep the plain look instead of the animated per-variant effects.
    [ObservableProperty] private bool _performanceMode;

    partial void OnPerformanceModeChanged(bool value)
    {
        if (Settings is not null && Settings.PerformanceMode != value)
        {
            Settings = Settings with { PerformanceMode = value };
            _db.SaveSettings(Settings);
        }
    }

    partial void OnEnableCelebrationAnimationsChanged(bool value)
    {
        if (Settings is not null && Settings.EnableCelebrationAnimations != value)
        {
            Settings = Settings with { EnableCelebrationAnimations = value };
            _db.SaveSettings(Settings);
        }
    }

    // GitHub Auto-Updater state
    [ObservableProperty] private string _currentVersionDisplay = "v1.0.0";
    [ObservableProperty] private string _gitHubRepo = "bobcodeemail/PoE2Companion";
    [ObservableProperty] private string _gitHubToken = string.Empty;
    [ObservableProperty] private bool _autoCheckUpdates = true;
    [ObservableProperty] private bool _autoInstallUpdates;
    [ObservableProperty] private bool _isUpdateAvailable;
    [ObservableProperty] private bool _isDownloadingUpdate;
    [ObservableProperty] private double _updateDownloadProgress;
    [ObservableProperty] private string _updateButtonLabel = "Install Update";
    [ObservableProperty] private string _updateStatusText = "Not checked yet.";

    partial void OnOverlayOpacityChanged(double value)
    {
        double clamped = Math.Clamp(value, 0.55, 1.0);
        OverlayOpacityPercentText = $"{Math.Round(clamped * 100):0}%";
        if (Settings is not null && Math.Abs(Settings.OverlayOpacity - clamped) > 0.005)
        {
            Settings = Settings with { OverlayOpacity = clamped };
            _db.SaveSettings(Settings);
        }
    }

    [ObservableProperty] private string _gameStatusText = "Waiting for Path of Exile 2...";
    [ObservableProperty] private bool _isGameFocused;
    [ObservableProperty] private string _currentZone = "Unknown";
    [ObservableProperty] private string _divineRateSummary = "1 Divine ≈ 100 Exalted (offline fallback)";
    [ObservableProperty] private double _divineToConvert = 1.0;
    [ObservableProperty] private double _divineExaltedRate = 100.0;
    [ObservableProperty] private string _convertedExaltedText = "100.0 Exalted";
    [ObservableProperty] private string _selectedEconomyLeague = "Standard";
    [ObservableProperty] private string _economySearchFilter = string.Empty;
    [ObservableProperty] private string _economyStatusText = "Loading poe.ninja rates...";

    // Economy Graph & Any-Currency Cross-Rate Converter state
    [ObservableProperty] private EconomyRate? _selectedEconomyCurrency;
    [ObservableProperty] private EconomyRate? _selectedTargetCurrency;
    [ObservableProperty] private string _economyConvertAmountText = "1";
    [ObservableProperty] private string _economyConvertedHeadline = "Select a currency to convert";
    [ObservableProperty] private bool _economyGraphInDivine;
    [ObservableProperty] private string _economyGraphUnitLabel = "Showing 7-Day Price in Exalted (Click to switch to Divine)";
    [ObservableProperty] private string _economyGraphTitle = "7-Day Price Trend";
    [ObservableProperty] private string _economyGraphChangeBadge = "0.0%";
    [ObservableProperty] private bool _economyGraphIsPositive = true;
    [ObservableProperty] private string _economyGraphMaxLabel = "—";
    [ObservableProperty] private string _economyGraphMidLabel = "—";
    [ObservableProperty] private string _economyGraphMinLabel = "—";
    [ObservableProperty] private PointCollection _economyGraphLinePoints = [];
    [ObservableProperty] private PointCollection _economyGraphAreaPoints = [];
    [ObservableProperty] private string _economyCrossRateHeader = "Value in Other Currencies";

    // Price check state
    [ObservableProperty] private string _itemInputText = string.Empty;
    [ObservableProperty] private ParsedItem? _parsedItem;
    [ObservableProperty] private string _parsedItemMetaLine = "Paste a PoE 2 item (Ctrl+C or Ctrl+Alt+C) or press Ctrl+D while hovering in-game.";
    [ObservableProperty] private string _priceCheckSummary = "Ready.";
    [ObservableProperty] private string _lastTradeUrl = string.Empty;
    [ObservableProperty] private bool _isSearchingTrade;
    [ObservableProperty] private bool _priceCheckMatchExactBase = true;
    [ObservableProperty] private bool _priceCheckUseIlvl;
    [ObservableProperty] private string _priceCheckMinIlvlText = string.Empty;
    [ObservableProperty] private bool _priceCheckUseDps;
    [ObservableProperty] private string _priceCheckMinDpsText = string.Empty;
    [ObservableProperty] private bool _priceCheckHasWeaponDps;
    [ObservableProperty] private bool _priceCheckCorruptedOnly;
    [ObservableProperty] private string _priceCheckActiveFilterSummary = "Scan or paste an item to toggle individual modifiers & min rolls.";

    // Regex builder state
    [ObservableProperty] private string _regexIncludeInput = "movement speed, maximum life";
    [ObservableProperty] private string _regexExcludeInput = "reflect, no regen";
    [ObservableProperty] private string _regexMinQuantInput = "80";
    [ObservableProperty] private string _regexMinRarityInput = string.Empty;
    [ObservableProperty] private string _regexMinPackSizeInput = string.Empty;
    [ObservableProperty] private string _generatedRegex = string.Empty;
    [ObservableProperty] private string _regexLengthStatus = "0 / 250 chars";
    [ObservableProperty] private string _newPresetName = string.Empty;
    [ObservableProperty] private string _newPresetCategory = "Waystones";

    // Speedrun state
    [ObservableProperty] private string _speedrunElapsedDisplay = "00:00:00.0";
    [ObservableProperty] private string _speedrunStatusText = "Ready (local splits only)";

    // Well of Souls OCR & Desecration Pool state
    [ObservableProperty] private DesecrationItemOption _selectedDesecrationItem = WellOfSoulsMatcherService.AllDesecrationItems[1];
    [ObservableProperty] private int _wellOfSoulsItemLevel = 82;
    [ObservableProperty] private DesecrationOmenMode _selectedWellOfSoulsOmen = DesecrationOmenMode.None;
    [ObservableProperty] private bool _useAbyssalEchoesReroll;
    [ObservableProperty] private string _wellOfSoulsPoolSummary = string.Empty;
    [ObservableProperty] private string _wellOfSoulsPoolWarning = string.Empty;
    [ObservableProperty] private double _wosLeftRatio = 0.22;
    [ObservableProperty] private double _wosTopRatio = 0.22;
    [ObservableProperty] private double _wosWidthRatio = 0.56;
    [ObservableProperty] private double _wosHeightRatio = 0.52;
    [ObservableProperty] private string _wellOfSoulsStatus = "Select Desecration Bone + Item Level + Omen, then press Alt+U (or click Scan).";
    [ObservableProperty] private string _wellOfSoulsRawOcr = string.Empty;

    // Ritual OpenCV state
    [ObservableProperty] private double _ritualLeftRatio = 0.08;
    [ObservableProperty] private double _ritualTopRatio = 0.14;
    [ObservableProperty] private double _ritualWidthRatio = 0.54;
    [ObservableProperty] private double _ritualHeightRatio = 0.72;
    [ObservableProperty] private double _ritualConfidenceThreshold = 0.72;
    [ObservableProperty] private string _ritualStatus = "Drop PNG item icons into Templates\\Ritual or capture them in-game, then press Alt+R.";
    [ObservableProperty] private string _ritualTemplateCountText = "0 PNG templates loaded";
    [ObservableProperty] private string _newRitualTemplateName = "Divine Orb";

    // Crafting Preview (poe2db.tw/us/Modifiers) state
    [ObservableProperty] private Poe2DbItemCategory _selectedCraftingCategory = Poe2DbModifiersClient.DefaultCategories.First(c => c.Slug == "Bows");
    [ObservableProperty] private bool _isCraftingPickerExpanded = true;
    [ObservableProperty] private string _craftingPickerToggleLabel = "▲ Hide Item Picker";
    [ObservableProperty] private string _craftingBaseSearchText = string.Empty;
    [ObservableProperty] private Poe2DbBaseItemType? _selectedCraftingBaseType;
    [ObservableProperty] private string _craftingBaseDetailsSummary = string.Empty;
    [ObservableProperty] private string _craftingBaseImplicitText = string.Empty;
    [ObservableProperty] private bool _hasCraftingBaseDetails;
    [ObservableProperty] private int _craftingItemLevel = 82;
    [ObservableProperty] private CraftingMethodOption _selectedCraftingMethod = CraftingOutcomePreviewService.AllMethods[0];
    [ObservableProperty] private CraftingOmenOption _selectedCraftingOmen = CraftingOutcomePreviewService.AllOmens[0];
    [ObservableProperty] private bool _craftingUseAbyssalEchoes;
    [ObservableProperty] private bool _craftingExcludeExistingFamilies = true;
    [ObservableProperty] private string _craftingSearchFilter = string.Empty;
    [ObservableProperty] private string _craftingImportedItemSummary = "Pick any item base below or click 'Paste Item & Preview' to auto-detect class, iLvl & blocked mod families.";
    [ObservableProperty] private string _craftingPoolSummary = "Loading poe2db.tw modifier pools...";
    [ObservableProperty] private string _craftingPoolWarning = string.Empty;
    [ObservableProperty] private string _craftingSimulationOutput = "Click 'Simulate Craft' to test a weighted roll against live poe2db.tw weights.";
    [ObservableProperty] private string _craftingDataSourceStatus = "Source: https://poe2db.tw/us/Modifiers (cached locally)";
    [ObservableProperty] private bool _isLoadingCraftingData;

    // Crafting Simulator tab state (select prefixes/suffixes -> see remaining outcomes per currency)
    [ObservableProperty] private Poe2DbItemCategory _selectedSimCategory = Poe2DbModifiersClient.DefaultCategories.First(c => c.Slug == "Bows");
    [ObservableProperty] private bool _isSimPickerExpanded;
    [ObservableProperty] private string _simPickerToggleLabel = "▼ Change Base (Bows)";
    [ObservableProperty] private string _simBaseSearchText = string.Empty;
    [ObservableProperty] private Poe2DbBaseItemType? _selectedSimBaseType;
    [ObservableProperty] private string _simBaseDetailsSummary = string.Empty;
    [ObservableProperty] private string _simBaseImplicitText = string.Empty;
    [ObservableProperty] private bool _hasSimBaseDetails;
    [ObservableProperty] private int _simItemLevel = 82;
    [ObservableProperty] private CraftingMethodOption _selectedSimMethod = CraftingOutcomePreviewService.AllMethods[0];
    [ObservableProperty] private CraftingOmenOption _selectedSimOmen = CraftingOutcomePreviewService.AllOmens[0];
    [ObservableProperty] private string _simSearchFilter = string.Empty;
    [ObservableProperty] private string _simPrefixHeader = "Selected Prefixes (0 / 3)";
    [ObservableProperty] private string _simSuffixHeader = "Selected Suffixes (0 / 3)";
    [ObservableProperty] private string _simSlotSummary = "Normal · Prefixes 0/3 (3 open) · Suffixes 0/3 (3 open)";
    [ObservableProperty] private string _simActiveTagsSummary = "Active Item Tags: none (select any Prefix or Suffix below to enable Homogenising tag matching)";
    [ObservableProperty] private string _simActionLog = "Click '+' on any Prefix or Suffix below to add it to your item, or click Exalt / Chaos / Desecrate to simulate step-by-step.";
    [ObservableProperty] private string _simWarning = string.Empty;
    [ObservableProperty] private string _simDataSourceStatus = "Loading poe2db.tw crafting data...";
    [ObservableProperty] private bool _hasPendingDesecrateOffer;
    [ObservableProperty] private string _simSlotsKpi = "0P / 0S";
    [ObservableProperty] private string _simWeightKpi = "—";
    [ObservableProperty] private string _simPoolsKpi = "0 Pools";
    [ObservableProperty] private string _simFilterHitKpi = string.Empty;
    [ObservableProperty] private bool _hasSimFilterHit;

    // OCR sandbox state
    [ObservableProperty] private string _ocrOutputText = "Press 'Scan Around Cursor' or Alt+W in-game to test offline Windows WinRT OCR.";

    public ObservableCollection<AppThemeOption> AvailableThemes { get; } = [];
    public ObservableCollection<string> AvailableLeagues { get; } = [];
    public ObservableCollection<string> EconomyLeagues { get; } = [];
    public ObservableCollection<EconomyRate> EconomyRates { get; } = [];
    public ObservableCollection<EconomyRate> AllEconomyCurrencies { get; } = [];
    public ObservableCollection<CurrencyCrossRate> SelectedCurrencyCrossRates { get; } = [];
    public ObservableCollection<EconomyChartDot> EconomyGraphDots { get; } = [];
    public ObservableCollection<TradeListing> TradeListings { get; } = [];
    public ObservableCollection<ParsedMod> ParsedItemMods { get; } = [];
    public ObservableCollection<PriceCheckModFilterItem> PriceCheckModFilters { get; } = [];
    public ObservableCollection<PriceCheckHistoryItem> PriceHistory { get; } = [];
    public ObservableCollection<RegexPreset> RegexPresets { get; } = [];
    public ObservableCollection<ChatMacro> ChatMacros { get; } = [];
    public ObservableCollection<ZoneChangeEvent> RecentZones { get; } = [];
    public ObservableCollection<SpeedrunSplit> SpeedrunSplits { get; } = [];
    public ObservableCollection<DesecrationItemOption> DesecrationItems { get; } = [];
    public ObservableCollection<DesecrationOmenMode> AvailableOmens { get; } = [];
    public ObservableCollection<WellOfSoulsRollableMod> WellOfSoulsRollableMods { get; } = [];
    public ObservableCollection<WellOfSoulsChoiceMatch> WellOfSoulsChoices { get; } = [];
    public ObservableCollection<RitualRewardValuation> RitualRewards { get; } = [];
    public ObservableCollection<Poe2DbItemCategory> CraftingCategories { get; } = [];
    public ObservableCollection<Poe2DbCategoryGroup> CraftingCategoryGroups { get; } = [];
    public ObservableCollection<Poe2DbCategoryGroup> FilteredCraftingCategoryGroups { get; } = [];
    public ObservableCollection<Poe2DbCategoryGroup> FilteredSimCategoryGroups { get; } = [];
    public ObservableCollection<Poe2DbBaseItemType> CraftingBaseTypes { get; } = [];
    public ObservableCollection<Poe2DbBaseItemType> SimBaseTypes { get; } = [];
    public ObservableCollection<CraftingMethodOption> CraftingMethods { get; } = [];
    public ObservableCollection<CraftingOmenOption> CraftingOmens { get; } = [];
    public ObservableCollection<CraftingOutcomeRow> CraftingOutcomeRows { get; } = [];
    public ObservableCollection<CraftingCurrencySection> CraftingCurrencySections { get; } = [];

    // Crafting Simulator collections
    public ObservableCollection<SimulatedItemMod> SimSelectedPrefixes { get; } = [];
    public ObservableCollection<SimulatedItemMod> SimSelectedSuffixes { get; } = [];
    public ObservableCollection<CraftingCurrencySection> SimRemainingSections { get; } = [];
    public ObservableCollection<CraftingOutcomeRow> SimPendingDesecrateChoices { get; } = [];

    partial void OnIsSimPickerExpandedChanged(bool value)
    {
        SimPickerToggleLabel = value
            ? "▲ Hide Base Picker"
            : $"▼ Change Base ({SelectedSimCategory?.DisplayName ?? "Select"})";
    }

    partial void OnSelectedSimCategoryChanged(Poe2DbItemCategory value)
    {
        if (value is not null)
        {
            if (!IsSimPickerExpanded)
                SimPickerToggleLabel = $"▼ Change Base ({value.DisplayName})";
            ClearSimModsInternal(resetLog: false);
            _ = LoadSimDatasetAsync(value, forceRefresh: false);
        }
    }

    partial void OnSimItemLevelChanged(int value) => RecomputeCraftingSimulator();
    partial void OnSelectedSimMethodChanged(CraftingMethodOption value) => RecomputeCraftingSimulator();
    partial void OnSelectedSimOmenChanged(CraftingOmenOption value) => RecomputeCraftingSimulator();
    partial void OnSimSearchFilterChanged(string value) => RecomputeCraftingSimulator();

    partial void OnIsCraftingPickerExpandedChanged(bool value)
    {
        CraftingPickerToggleLabel = value
            ? "▲ Hide Item Picker"
            : $"▼ Change Item ({SelectedCraftingCategory?.DisplayName ?? "Select"})";
    }

    partial void OnSelectedCraftingCategoryChanged(Poe2DbItemCategory value)
    {
        if (value is not null)
        {
            if (!IsCraftingPickerExpanded)
                CraftingPickerToggleLabel = $"▼ Change Item ({value.DisplayName})";
            _ = LoadCraftingDatasetAsync(value, forceRefresh: false);
        }
    }

    partial void OnCraftingItemLevelChanged(int value) => RecomputeCraftingPreview();
    partial void OnSelectedCraftingBaseTypeChanged(Poe2DbBaseItemType? value) => UpdateCraftingBaseDetails();
    partial void OnSelectedSimBaseTypeChanged(Poe2DbBaseItemType? value) => UpdateSimBaseDetails();
    partial void OnSelectedCraftingMethodChanged(CraftingMethodOption value) => RecomputeCraftingPreview();
    partial void OnSelectedCraftingOmenChanged(CraftingOmenOption value) => RecomputeCraftingPreview();
    partial void OnCraftingUseAbyssalEchoesChanged(bool value) => RecomputeCraftingPreview();
    partial void OnCraftingExcludeExistingFamiliesChanged(bool value) => RecomputeCraftingPreview();
    partial void OnCraftingSearchFilterChanged(string value) => RecomputeCraftingPreview();

    partial void OnSelectedThemeChanged(AppThemeOption value)
    {
        if (value is null)
            return;

        ThemeManager.ApplyTheme(value.Name);
        if (value.HasSnowAnimation)
        {
            IsSnowAnimationEnabled = true;
            SnowToggleLabel = "Hide snow ✕";
        }
        SnowAnimationStateChanged?.Invoke(this, IsSnowAnimationEnabled);
        if (!string.Equals(Settings.Theme, value.Name, StringComparison.OrdinalIgnoreCase))
        {
            Settings = Settings with { Theme = value.Name };
            _db.SaveSettings(Settings);
        }
    }

    partial void OnSelectedDesecrationItemChanged(DesecrationItemOption value) => RecomputeWellOfSoulsPool();
    partial void OnWellOfSoulsItemLevelChanged(int value) => RecomputeWellOfSoulsPool();
    partial void OnSelectedWellOfSoulsOmenChanged(DesecrationOmenMode value) => RecomputeWellOfSoulsPool();
    partial void OnUseAbyssalEchoesRerollChanged(bool value) => RecomputeWellOfSoulsPool();

    partial void OnDivineToConvertChanged(double value) => UpdateConverterText();
    partial void OnDivineExaltedRateChanged(double value) => UpdateConverterText();
    partial void OnLeagueChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value) && !string.Equals(SelectedEconomyLeague, value, StringComparison.OrdinalIgnoreCase))
            SelectedEconomyLeague = value;
    }

    partial void OnSelectedEconomyLeagueChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            _ = RefreshEconomyAsync();
    }

    partial void OnEconomySearchFilterChanged(string value) => ApplyEconomyFilter();
    partial void OnSelectedEconomyCurrencyChanged(EconomyRate? value) => RebuildSelectedCurrencyAnalytics();
    partial void OnSelectedTargetCurrencyChanged(EconomyRate? value) => UpdateCurrencyPairHeadline();
    partial void OnEconomyConvertAmountTextChanged(string value) => RebuildSelectedCurrencyAnalytics();
    partial void OnEconomyGraphInDivineChanged(bool value) => RebuildSelectedCurrencyAnalytics();
    partial void OnCraftingBaseSearchTextChanged(string value) => ApplyCraftingBaseSearchFilter();
    partial void OnSimBaseSearchTextChanged(string value) => ApplySimBaseSearchFilter();
    partial void OnRegexIncludeInputChanged(string value) => RebuildRegexPreview();
    partial void OnRegexExcludeInputChanged(string value) => RebuildRegexPreview();
    partial void OnRegexMinQuantInputChanged(string value) => RebuildRegexPreview();
    partial void OnRegexMinRarityInputChanged(string value) => RebuildRegexPreview();
    partial void OnRegexMinPackSizeInputChanged(string value) => RebuildRegexPreview();

    private void UpdateConverterText() =>
        ConvertedExaltedText = $"{DivineToConvert * DivineExaltedRate:0.##} Exalted";

    private void StartBackgroundServices()
    {
        _gameTracker.Start();

        if (!string.IsNullOrWhiteSpace(ClientLogPath) && File.Exists(ClientLogPath))
            _logWatcher.Start(ClientLogPath, seekToEnd: true);

        RebindHotkeys();
        if (EnableGlobalHotkeys)
            _hotkeyService.Start();

        _ = LoadLeaguesAsync();
        _ = RefreshEconomyAsync();
        _ = _tradeClient.EnsureStatsLoadedAsync();
        if (AutoCheckUpdates)
            _ = CheckForUpdatesAsync();
    }

    private async Task LoadLeaguesAsync()
    {
        var gggLeaguesTask = _tradeClient.GetLeaguesAsync();
        var ninjaLeaguesTask = _ninjaClient.FetchEconomyLeaguesAsync();
        await Task.WhenAll(gggLeaguesTask, ninjaLeaguesTask);

        var gggLeagues = gggLeaguesTask.Result;
        var ninjaLeagues = ninjaLeaguesTask.Result;

        await Application.Current.Dispatcher.InvokeAsync(() =>
        {
            var previous = League;
            AvailableLeagues.Clear();
            foreach (var l in gggLeagues)
                AvailableLeagues.Add(l);
            foreach (var l in ninjaLeagues)
            {
                if (!AvailableLeagues.Contains(l, StringComparer.OrdinalIgnoreCase))
                    AvailableLeagues.Add(l);
            }

            // Auto-select the latest active challenge league (preferring newest non-Standard/HC/SSF league)
            var latestChallengeLeague = AvailableLeagues.FirstOrDefault(l =>
                !l.Contains("Standard", StringComparison.OrdinalIgnoreCase) &&
                !l.Contains("Hardcore", StringComparison.OrdinalIgnoreCase) &&
                !l.Contains("SSF", StringComparison.OrdinalIgnoreCase))
                ?? AvailableLeagues.FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(latestChallengeLeague) &&
                (string.IsNullOrWhiteSpace(previous) ||
                 previous.Equals("Standard", StringComparison.OrdinalIgnoreCase) ||
                 !AvailableLeagues.Contains(previous, StringComparer.OrdinalIgnoreCase)))
            {
                League = latestChallengeLeague;
            }

            var prevEco = SelectedEconomyLeague;
            EconomyLeagues.Clear();
            foreach (var l in ninjaLeagues)
                EconomyLeagues.Add(l);
            foreach (var l in gggLeagues)
            {
                if (!EconomyLeagues.Contains(l, StringComparer.OrdinalIgnoreCase))
                    EconomyLeagues.Add(l);
            }

            var matchedEco = EconomyLeagues.FirstOrDefault(l => l.Equals(prevEco, StringComparison.OrdinalIgnoreCase))
                ?? EconomyLeagues.FirstOrDefault(l => l.Equals(League, StringComparison.OrdinalIgnoreCase))
                ?? EconomyLeagues.FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(matchedEco))
                SelectedEconomyLeague = matchedEco;
        });
    }

    private void RebindHotkeys()
    {
        var list = new List<(string, string, bool)>
        {
            ("toggle_overlay", OverlayToggleHotkey, false),
            ("price_check", PriceCheckHotkey, true),
            ("ocr_scan", OcrScanHotkey, false),
            ("well_of_souls", WellOfSoulsHotkey, false),
            ("ritual_scan", RitualScanHotkey, false)
        };

        foreach (var m in ChatMacros.Where(m => m.Enabled && !string.IsNullOrWhiteSpace(m.HotkeyGesture)))
            list.Add(($"macro:{m.Id}", m.HotkeyGesture, true));

        _hotkeyService.SetBindings(list);
    }

    private void OnGameStateChanged(object? sender, GameWindowState state)
    {
        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            IsGameFocused = state.IsGameRunningAndFocused;
            GameStatusText = state.IsGameRunningAndFocused
                ? $"PoE 2 Focused ({state.Width}x{state.Height})"
                : "PoE 2 not focused";

            if (state.IsGameRunningAndFocused && string.IsNullOrWhiteSpace(ClientLogPath) && state.ExecutablePath is not null)
            {
                var candidate = Path.Combine(Path.GetDirectoryName(state.ExecutablePath) ?? string.Empty, "logs", "Client.txt");
                if (File.Exists(candidate))
                {
                    ClientLogPath = candidate;
                    _logWatcher.Start(candidate, seekToEnd: true);
                }
            }
        });
    }

    private void OnZoneChanged(object? sender, ZoneChangeEvent evt)
    {
        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            CurrentZone = evt.AreaLevel is { } lvl ? $"{evt.AreaName} (Lvl {lvl})" : evt.AreaName;
            RecentZones.Insert(0, evt);
            while (RecentZones.Count > 50)
                RecentZones.RemoveAt(RecentZones.Count - 1);

            if (_speedrunTimer.IsRunning && !_speedrunTimer.IsPaused)
            {
                var split = _speedrunTimer.RecordZoneSplit(evt.AreaName);
                if (split is not null)
                {
                    SpeedrunSplits.Add(split);
                    _db.SaveSpeedrunPersonalBests(_speedrunTimer.GetPersonalBests());
                }
            }
        });
    }

    private void OnHotkeyTriggered(object? sender, string actionId)
    {
        if (actionId == "toggle_overlay")
            Application.Current?.Dispatcher.InvokeAsync(() => ToggleMainOverlayRequested?.Invoke(this, EventArgs.Empty));
        else if (actionId == "price_check")
            _ = TriggerInGamePriceCheckAsync();
        else if (actionId == "ocr_scan")
            _ = ScanAroundCursorAsync();
        else if (actionId == "well_of_souls")
            _ = ScanWellOfSoulsAsync(showOverlay: true);
        else if (actionId == "ritual_scan")
            _ = ScanRitualGridAsync(showOverlay: true);
        else if (actionId.StartsWith("macro:", StringComparison.Ordinal))
        {
            var id = actionId["macro:".Length..];
            var macro = ChatMacros.FirstOrDefault(m => m.Id == id);
            if (macro is not null)
                _ = _inputService.SendChatCommandAsync(macro.CommandText);
        }
    }

    private async Task TriggerInGamePriceCheckAsync()
    {
        var (text, changed) = await _inputService.CopyHoveredItemTextAsync();
        if (string.IsNullOrWhiteSpace(text))
            return;

        await Application.Current.Dispatcher.InvokeAsync(async () =>
        {
            ItemInputText = text;
            if (!changed && !_itemParser.LooksLikePoE2Item(text))
            {
                PriceCheckSummary = "PoE 2 did not copy an item to clipboard. Ensure cursor is hovering an item (and if PoE 2 runs as Admin, run PoE2Companion as Admin too).";
                return;
            }
            await ParseAndPriceCheckAsync(showOverlay: true);
        });
    }

    partial void OnSelectedWeatherEffectChanged(string value)
    {
        bool active = !string.Equals(value, "Off", StringComparison.OrdinalIgnoreCase);
        if (active)
            _lastNonOffWeather = value;
        IsSnowAnimationEnabled = active;
        SnowToggleLabel = active ? "Hide weather ✕" : "Weather ❄";
        SnowAnimationStateChanged?.Invoke(this, active);
        if (Settings.EnableSnowOverlay != active)
        {
            Settings = Settings with { EnableSnowOverlay = active };
            _db.SaveSettings(Settings);
        }
    }

    [RelayCommand]
    private void ToggleSnowAnimation()
    {
        if (IsSnowAnimationEnabled)
            SelectedWeatherEffect = "Off";
        else
            SelectedWeatherEffect = _lastNonOffWeather;
    }

    [RelayCommand]
    private async Task RefreshEconomyAsync()
    {
        var targetLeague = string.IsNullOrWhiteSpace(SelectedEconomyLeague) ? League : SelectedEconomyLeague;
        EconomyStatusText = $"Fetching poe.ninja rates for {targetLeague}...";

        var rates = await _ninjaClient.FetchCurrencyRatesAsync(targetLeague);
        _allEconomyRates = rates.ToList();

        var prevSelectedName = SelectedEconomyCurrency?.Name;
        var prevTargetName = SelectedTargetCurrency?.Name;

        AllEconomyCurrencies.Clear();
        foreach (var r in _allEconomyRates)
            AllEconomyCurrencies.Add(r);

        ApplyEconomyFilter();

        var divine = rates.FirstOrDefault(r => r.Name.Equals("Divine Orb", StringComparison.OrdinalIgnoreCase))
            ?? rates.FirstOrDefault(r => r.Name.Contains("Divine", StringComparison.OrdinalIgnoreCase));
        if (divine is not null && divine.ExaltedValue > 0)
        {
            DivineExaltedRate = divine.ExaltedValue;
            DivineRateSummary = $"1 Divine ≈ {divine.ExaltedValue:0.#} Exalted ({targetLeague})";
        }

        SelectedEconomyCurrency = _allEconomyRates.FirstOrDefault(r => r.Name.Equals(prevSelectedName, StringComparison.OrdinalIgnoreCase))
            ?? divine
            ?? _allEconomyRates.FirstOrDefault();

        SelectedTargetCurrency = _allEconomyRates.FirstOrDefault(r => r.Name.Equals(prevTargetName, StringComparison.OrdinalIgnoreCase))
            ?? _allEconomyRates.FirstOrDefault(r => r.Name.Equals("Exalted Orb", StringComparison.OrdinalIgnoreCase))
            ?? _allEconomyRates.FirstOrDefault(r => r.Name != SelectedEconomyCurrency?.Name);

        RebuildSelectedCurrencyAnalytics();
        EconomyStatusText = $"{_allEconomyRates.Count} currencies loaded from poe.ninja ({targetLeague})";
    }

    [RelayCommand]
    private void ToggleEconomyGraphUnit() => EconomyGraphInDivine = !EconomyGraphInDivine;

    [RelayCommand]
    private void SwapEconomyCurrencies()
    {
        if (SelectedEconomyCurrency is null || SelectedTargetCurrency is null)
            return;

        var oldFrom = SelectedEconomyCurrency;
        var oldTo = SelectedTargetCurrency;
        SelectedEconomyCurrency = oldTo;
        SelectedTargetCurrency = oldFrom;
    }

    private double ParseEconomyConvertAmount() =>
        double.TryParse(EconomyConvertAmountText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var amt) && amt > 0
            ? amt
            : 1.0;

    private void UpdateCurrencyPairHeadline()
    {
        if (SelectedEconomyCurrency is null || SelectedTargetCurrency is null)
        {
            EconomyConvertedHeadline = "Pick two currencies to convert.";
            return;
        }

        double amt = ParseEconomyConvertAmount();
        double fromVal = SelectedEconomyCurrency.DivineValue > 0 ? SelectedEconomyCurrency.DivineValue : SelectedEconomyCurrency.ExaltedValue;
        double toVal = SelectedEconomyCurrency.DivineValue > 0 ? SelectedTargetCurrency.DivineValue : SelectedTargetCurrency.ExaltedValue;
        if (fromVal <= 0 || toVal <= 0)
        {
            EconomyConvertedHeadline = "Rate unavailable for selected pair.";
            return;
        }

        double converted = (fromVal / toVal) * amt;
        string fmt = converted >= 1000 ? $"{converted:N0}" : converted >= 10 ? $"{converted:0.##}" : $"{converted:0.####}";
        EconomyConvertedHeadline = $"{amt:0.##} {SelectedEconomyCurrency.Name} = {fmt} {SelectedTargetCurrency.Name}";
    }

    private void RebuildSelectedCurrencyAnalytics()
    {
        UpdateCurrencyPairHeadline();

        if (SelectedEconomyCurrency is null)
        {
            SelectedCurrencyCrossRates.Clear();
            EconomyGraphLinePoints = [];
            EconomyGraphAreaPoints = [];
            EconomyGraphDots.Clear();
            return;
        }

        double amt = ParseEconomyConvertAmount();
        var cross = PoeNinjaClient.ComputeCrossRates(SelectedEconomyCurrency, _allEconomyRates, amt);
        SelectedCurrencyCrossRates.Clear();
        foreach (var c in cross)
            SelectedCurrencyCrossRates.Add(c);

        EconomyCrossRateHeader = $"{amt:0.##}x {SelectedEconomyCurrency.Name} Cost in Other Currencies";

        // Build 7-day price graph geometry (logical canvas 340x130)
        bool useDiv = EconomyGraphInDivine;
        string unit = useDiv ? "div" : "ex";
        EconomyGraphUnitLabel = useDiv ? "Unit: Divine (Switch to Exalted)" : "Unit: Exalted (Switch to Divine)";
        EconomyGraphTitle = $"{SelectedEconomyCurrency.Name} — 7-Day Trend ({unit})";

        double pctChange = SelectedEconomyCurrency.Change24hPercent ?? 0;
        EconomyGraphIsPositive = pctChange >= 0;
        EconomyGraphChangeBadge = pctChange >= 0 ? $"+{pctChange:0.#}%" : $"{pctChange:0.#}%";

        var series = PoeNinjaClient.ReconstructSevenDayPrices(SelectedEconomyCurrency, inDivine: useDiv);
        if (series.Count < 2)
        {
            EconomyGraphLinePoints = [];
            EconomyGraphAreaPoints = [];
            EconomyGraphDots.Clear();
            EconomyGraphMaxLabel = EconomyGraphMidLabel = EconomyGraphMinLabel = "—";
            return;
        }

        double minVal = series.Min();
        double maxVal = series.Max();
        double span = maxVal - minVal;
        if (span < 0.0001)
        {
            minVal = Math.Max(0, minVal * 0.92);
            maxVal = maxVal * 1.08 + 0.01;
            span = maxVal - minVal;
        }

        string FormatAxis(double v) => v >= 1000 ? $"{v:N0}" : v >= 10 ? $"{v:0.#}" : $"{v:0.###}";
        EconomyGraphMaxLabel = $"{FormatAxis(maxVal)} {unit}";
        EconomyGraphMidLabel = $"{FormatAxis((maxVal + minVal) / 2.0)} {unit}";
        EconomyGraphMinLabel = $"{FormatAxis(minVal)} {unit}";

        const double leftPad = 8;
        const double rightPad = 8;
        const double topPad = 10;
        const double bottomPad = 12;
        const double canvasW = 340;
        const double canvasH = 130;
        double plotW = canvasW - leftPad - rightPad;
        double plotH = canvasH - topPad - bottomPad;

        var linePts = new PointCollection();
        var areaPts = new PointCollection { new Point(leftPad, topPad + plotH) };
        EconomyGraphDots.Clear();

        for (int i = 0; i < series.Count; i++)
        {
            double x = leftPad + (plotW * i / (series.Count - 1));
            double normY = (series[i] - minVal) / span;
            double y = topPad + plotH - (normY * plotH);

            var pt = new Point(x, y);
            linePts.Add(pt);
            areaPts.Add(pt);

            int daysAgo = series.Count - 1 - i;
            string dayLabel = daysAgo == 0 ? "Today" : $"{daysAgo}d ago";
            EconomyGraphDots.Add(new EconomyChartDot(x - 3.5, y - 3.5, $"{dayLabel}: {FormatAxis(series[i])} {unit}"));
        }

        areaPts.Add(new Point(leftPad + plotW, topPad + plotH));
        EconomyGraphLinePoints = linePts;
        EconomyGraphAreaPoints = areaPts;
    }

    private void ApplyEconomyFilter()
    {
        EconomyRates.Clear();
        var term = EconomySearchFilter?.Trim();
        var query = string.IsNullOrWhiteSpace(term)
            ? _allEconomyRates
            : _allEconomyRates.Where(r => r.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                                       || r.Category.Contains(term, StringComparison.OrdinalIgnoreCase));

        foreach (var r in query)
            EconomyRates.Add(r);
    }

    [RelayCommand]
    private async Task ParseItemOnlyAsync()
    {
        await PopulateParsedItemAndFiltersAsync();
    }

    private async Task PopulateParsedItemAndFiltersAsync()
    {
        ParsedItem = _itemParser.Parse(ItemInputText);
        ParsedItemMods.Clear();
        PriceCheckModFilters.Clear();

        if (ParsedItem is null)
        {
            ParsedItemMetaLine = "Unrecognized item text — make sure you copied a PoE 2 item with Ctrl+C (contains 'Rarity:' and '--------').";
            PriceCheckSummary = "Parse failed.";
            PriceCheckActiveFilterSummary = "No item parsed.";
            PriceCheckHasWeaponDps = false;
            return;
        }

        await _tradeClient.EnsureStatsLoadedAsync();

        foreach (var m in ParsedItem.Mods)
            ParsedItemMods.Add(m);

        bool isRareOrMagic = ParsedItem.Rarity is ItemRarity.Rare or ItemRarity.Magic;
        bool isGear = isRareOrMagic
            && !ParsedItem.ItemClass.Contains("Currency", StringComparison.OrdinalIgnoreCase)
            && !ParsedItem.ItemClass.Contains("Waystone", StringComparison.OrdinalIgnoreCase)
            && !ParsedItem.ItemClass.Contains("Gem", StringComparison.OrdinalIgnoreCase);

        // Broaden Rare/Magic gear to item category by default (1-click toggleable back to Exact Base)
        PriceCheckMatchExactBase = !isGear || string.IsNullOrWhiteSpace(GggTradeClient.MapItemClassToTradeCategory(ParsedItem.ItemClass));

        PriceCheckUseIlvl = isGear && ParsedItem.ItemLevel is >= 75;
        PriceCheckMinIlvlText = ParsedItem.ItemLevel is { } il ? Math.Max(1, il - 2).ToString() : string.Empty;

        PriceCheckHasWeaponDps = ParsedItem.WeaponDps is { TotalDps: > 0 };
        PriceCheckUseDps = false;
        PriceCheckMinDpsText = ParsedItem.WeaponDps is { TotalDps: > 0 } dps
            ? Math.Floor(dps.TotalDps * 0.85).ToString("0")
            : string.Empty;

        PriceCheckCorruptedOnly = ParsedItem.IsCorrupted;

        foreach (var mod in ParsedItem.Mods)
        {
            var resolved = _tradeClient.ResolveModToTradeStat(mod);
            var obsVal = GggTradeClient.ComputeComparableValue(mod);
            bool defaultCheck = isGear
                && resolved is not null
                && mod.Kind is ModKind.Explicit or ModKind.Fractured or ModKind.Desecrated;

            var filterItem = new PriceCheckModFilterItem(
                mod,
                resolved?.Id,
                resolved?.Text,
                obsVal,
                defaultCheck);

            if (obsVal.HasValue)
                filterItem.ApplyTolerance(0.85);

            filterItem.PropertyChanged += (_, _) => UpdatePriceCheckFilterSummary();
            PriceCheckModFilters.Add(filterItem);
        }

        var ilvlPart = ParsedItem.ItemLevel is { } il2 ? $"iLvl {il2}" : "iLvl N/A";
        var clsPart = string.IsNullOrWhiteSpace(ParsedItem.ItemClass) ? "Unknown Class" : ParsedItem.ItemClass;
        ParsedItemMetaLine = $"{ParsedItem.Rarity} · {clsPart} · Base: {ParsedItem.BaseType} · {ilvlPart} · {ParsedItem.Mods.Count} mods";
        UpdatePriceCheckFilterSummary();
        PriceCheckSummary = $"Parsed successfully. Uncheck modifiers or adjust Min rolls, then click Search Market ({League}).";
    }

    private void UpdatePriceCheckFilterSummary()
    {
        if (ParsedItem is null)
        {
            PriceCheckActiveFilterSummary = "No item parsed.";
            return;
        }

        int matched = PriceCheckModFilters.Count(f => f.IsMatched);
        int enabled = PriceCheckModFilters.Count(f => f.IsEnabled && f.IsMatched);
        var scope = PriceCheckMatchExactBase
            ? $"Exact Base ({ParsedItem.BaseType})"
            : $"All {ParsedItem.ItemClass}";
        var ilvlTag = PriceCheckUseIlvl && int.TryParse(PriceCheckMinIlvlText, out var il) ? $" · iLvl >= {il}" : string.Empty;
        var dpsTag = PriceCheckUseDps && double.TryParse(PriceCheckMinDpsText, out var dps) ? $" · DPS >= {dps:0}" : string.Empty;
        PriceCheckActiveFilterSummary = $"{enabled}/{matched} matched mods active · {scope}{ilvlTag}{dpsTag}";
    }

    partial void OnPriceCheckMatchExactBaseChanged(bool value) => UpdatePriceCheckFilterSummary();
    partial void OnPriceCheckUseIlvlChanged(bool value) => UpdatePriceCheckFilterSummary();
    partial void OnPriceCheckMinIlvlTextChanged(string value) => UpdatePriceCheckFilterSummary();
    partial void OnPriceCheckUseDpsChanged(bool value) => UpdatePriceCheckFilterSummary();
    partial void OnPriceCheckMinDpsTextChanged(string value) => UpdatePriceCheckFilterSummary();

    private PriceCheckSearchOptions BuildCurrentPriceCheckOptions()
    {
        var specs = PriceCheckModFilters
            .Select(f => f.ToSpec())
            .Where(s => s is not null)
            .Select(s => s!)
            .ToList();

        int? minIlvl = int.TryParse(PriceCheckMinIlvlText, out var il) && il > 0 ? il : null;
        double? minDps = double.TryParse(PriceCheckMinDpsText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var dps) && dps > 0 ? dps : null;
        bool? corrupted = PriceCheckCorruptedOnly ? true : null;

        return new PriceCheckSearchOptions(
            MatchExactBaseType: PriceCheckMatchExactBase,
            UseItemLevelFilter: PriceCheckUseIlvl,
            MinItemLevel: minIlvl,
            UseWeaponDpsFilter: PriceCheckUseDps,
            MinWeaponDps: minDps,
            CorruptedFilter: corrupted,
            StatFilters: specs);
    }

    [RelayCommand]
    private async Task PasteClipboardAndSearchAsync()
    {
        if (Clipboard.ContainsText())
            ItemInputText = Clipboard.GetText();
        await ParseAndPriceCheckAsync(showOverlay: false);
    }

    [RelayCommand]
    private Task ParseAndSearchFromUiAsync() => ParseAndPriceCheckAsync(showOverlay: false);

    [RelayCommand]
    private async Task SearchWithCurrentFiltersAsync()
    {
        if (ParsedItem is null)
        {
            await ParseAndPriceCheckAsync(showOverlay: false);
            return;
        }

        await ExecuteTradeSearchAsync(showOverlay: false);
    }

    [RelayCommand]
    private async Task ExcludePriceCheckModAsync(PriceCheckModFilterItem? mod)
    {
        if (mod is null)
            return;

        mod.IsEnabled = false;
        UpdatePriceCheckFilterSummary();
        if (ParsedItem is not null)
            await ExecuteTradeSearchAsync(showOverlay: false);
    }

    [RelayCommand]
    private void ApplyPriceCheckTolerance(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset))
            return;

        foreach (var f in PriceCheckModFilters)
        {
            switch (preset)
            {
                case "100":
                    f.ApplyTolerance(1.0);
                    break;
                case "85":
                    f.ApplyTolerance(0.85);
                    break;
                case "70":
                    f.ApplyTolerance(0.70);
                    break;
                case "any":
                    f.ApplyTolerance(null);
                    break;
                case "all":
                    if (f.IsMatched) f.IsEnabled = true;
                    break;
                case "none":
                    f.IsEnabled = false;
                    break;
            }
        }

        UpdatePriceCheckFilterSummary();
    }

    private async Task ParseAndPriceCheckAsync(bool showOverlay)
    {
        await PopulateParsedItemAndFiltersAsync();
        if (ParsedItem is null)
            return;

        await ExecuteTradeSearchAsync(showOverlay);
    }

    private async Task ExecuteTradeSearchAsync(bool showOverlay)
    {
        if (ParsedItem is null)
            return;

        var options = BuildCurrentPriceCheckOptions();
        UpdatePriceCheckFilterSummary();

        IsSearchingTrade = true;
        PriceCheckSummary = $"Querying GGG Trade2 API ({League}) with {options.StatFilters.Count} mod filter(s)...";
        TradeListings.Clear();

        try
        {
            var result = await _tradeClient.SearchItemAsync(ParsedItem, League, options, maxListings: 10);
            LastTradeUrl = result.TradeUrl;

            foreach (var listing in result.Listings)
                TradeListings.Add(listing);

            if (result.ErrorMessage is not null)
            {
                PriceCheckSummary = result.ErrorMessage;
            }
            else if (result.TotalMatches == 0 && options.StatFilters.Count > 0)
            {
                PriceCheckSummary = $"0 matches with {options.StatFilters.Count} active mod filters ({League}) — uncheck a mod or click 'Broad (70%)' / 'Any Roll' and Search Market!";
            }
            else
            {
                PriceCheckSummary = $"{result.TotalMatches} online matches ({League}) · Suggested: {result.SuggestedRangeText ?? "N/A"}";
            }

            if (result.ErrorMessage is null)
            {
                _db.AddPriceCheckHistory(
                    ParsedItem.DisplayTitle,
                    ParsedItem.BaseType,
                    ParsedItem.Rarity.ToString(),
                    result.SuggestedRangeText ?? "N/A",
                    result.TradeUrl);

                PriceHistory.Clear();
                foreach (var h in _db.GetRecentPriceChecks())
                    PriceHistory.Add(h);
            }

            if (showOverlay)
            {
                var (cx, cy) = OverlayWindowHelper.GetCursorScreenPosition();
                ShowPriceCheckOverlayRequested?.Invoke(this, new PriceCheckPopupEventArgs(ParsedItem, result, cx, cy));
            }
        }
        finally
        {
            IsSearchingTrade = false;
        }
    }

    [RelayCommand]
    private void OpenLastTradeUrl()
    {
        if (!string.IsNullOrWhiteSpace(LastTradeUrl))
            Process.Start(new ProcessStartInfo(LastTradeUrl) { UseShellExecute = true });
    }

    [RelayCommand]
    private void LoadSampleItem()
    {
        ItemInputText = """
            Item Class: Bows
            Rarity: Rare
            Viper Song
            Dualstring Bow
            --------
            Quality: +20% (augmented)
            Physical Damage: 85-162 (augmented)
            Elemental Damage: 24-48 (fire), 12-78 (lightning)
            Critical Hit Chance: 6.50%
            Attacks per Second: 1.45 (augmented)
            --------
            Requirements:
            Level: 65
            Dex: 145
            --------
            Sockets: S S
            --------
            Item Level: 81
            --------
            Bow Attacks fire an additional Arrow (implicit)
            --------
            142% increased Physical Damage
            Adds 18 to 31 Physical Damage
            +28% to Fire Resistance (fractured)
            +2 to Level of all Projectile Skills
            """;
        _ = PopulateParsedItemAndFiltersAsync();
    }

    // --- Well of Souls OCR & Rollable Pool ---
    private WellOfSoulsQueryContext BuildWellOfSoulsContext() => new(
        DesecrationItem: SelectedDesecrationItem,
        ItemLevel: Math.Clamp(WellOfSoulsItemLevel, 1, 100),
        Omen: SelectedWellOfSoulsOmen,
        UseAbyssalEchoesReroll: UseAbyssalEchoesReroll);

    private void RecomputeWellOfSoulsPool()
    {
        if (SelectedDesecrationItem is null)
            return;

        var eval = _wellOfSoulsMatcher.EvaluateRollablePool(BuildWellOfSoulsContext());
        WellOfSoulsRollableMods.Clear();
        foreach (var item in eval.RollableMods)
            WellOfSoulsRollableMods.Add(item);

        WellOfSoulsPoolWarning = eval.ValidationWarning ?? string.Empty;
        WellOfSoulsPoolSummary = eval.IsValidCombination
            ? $"{eval.RollableMods.Count} rollable mods · Total Weight: {eval.TotalPoolWeight:N0} (Prefixes: {eval.PrefixPoolWeight:N0} · Suffixes: {eval.SuffixPoolWeight:N0}) · Floor: iLvl {SelectedDesecrationItem.MinModLevelFloor}+"
            : $"0 rollable mods · {eval.ValidationWarning}";
    }

    [RelayCommand]
    private void ApplyParsedItemToWellOfSouls()
    {
        if (ParsedItem is null)
        {
            WellOfSoulsStatus = "No item parsed yet — copy an item in Price Check first.";
            return;
        }

        var suggested = WellOfSoulsMatcherService.SuggestBoneForItem(ParsedItem);
        var match = DesecrationItems.FirstOrDefault(d => d.Id == suggested.Id);
        if (match is not null)
            SelectedDesecrationItem = match;

        if (ParsedItem.ItemLevel is > 0)
            WellOfSoulsItemLevel = ParsedItem.ItemLevel.Value;

        WellOfSoulsStatus = $"Synced from {ParsedItem.DisplayTitle}: {SelectedDesecrationItem.DisplayName}, iLvl {WellOfSoulsItemLevel}.";
    }

    [RelayCommand]
    private Task ScanWellOfSoulsFromUiAsync() => ScanWellOfSoulsAsync(showOverlay: true);

    private async Task ScanWellOfSoulsAsync(bool showOverlay)
    {
        var context = BuildWellOfSoulsContext();
        var (rx, ry, rw, rh) = ComputeRegionFromRatios(WosLeftRatio, WosTopRatio, WosWidthRatio, WosHeightRatio);
        var ocrBoxes = await _ocrService.CaptureRegionAndReadTextAsync(rx, ry, rw, rh, upscaleFactor: 2.0);
        var report = _wellOfSoulsMatcher.AnalyzeOcrResult(ocrBoxes, context, rx, ry);

        await Application.Current.Dispatcher.InvokeAsync(() =>
        {
            WellOfSoulsChoices.Clear();
            foreach (var c in report.Choices)
                WellOfSoulsChoices.Add(c);

            WellOfSoulsRawOcr = ocrBoxes.Count == 0
                ? $"(No OCR lines found in {rw}x{rh} at {rx},{ry})"
                : string.Join(Environment.NewLine, ocrBoxes.Select(b => $"[{b.X:0},{b.Y:0}] {b.Text}"));

            WellOfSoulsStatus = report.Choices.Count == 0
                ? $"Scanned {rw}x{rh} region ({ocrBoxes.Count} lines) — no Well of Souls choices detected."
                : $"Matched {report.Choices.Count} choice(s) (Pool Weight {report.ActivePoolTotalWeight:N0}) at {report.ScannedAtUtc.LocalDateTime:HH:mm:ss}.";

            if (showOverlay)
                ShowWellOfSoulsOverlayRequested?.Invoke(this, report);
        });
    }

    [RelayCommand]
    private void OpenWellOfSoulsCatalog()
    {
        if (File.Exists(WellOfSoulsCatalogPath))
            Process.Start(new ProcessStartInfo(WellOfSoulsCatalogPath) { UseShellExecute = true });
    }

    [RelayCommand]
    private void ReloadWellOfSoulsCatalog()
    {
        _wellOfSoulsMatcher.LoadOrSeedCatalog();
        RecomputeWellOfSoulsPool();
        WellOfSoulsStatus = $"Reloaded {_wellOfSoulsMatcher.Catalog.Count} Well of Souls modifiers from JSON.";
    }

    // --- Ritual OpenCV ---
    [RelayCommand]
    private Task ScanRitualFromUiAsync() => ScanRitualGridAsync(showOverlay: true);

    private async Task ScanRitualGridAsync(bool showOverlay)
    {
        var (rx, ry, rw, rh) = ComputeRegionFromRatios(RitualLeftRatio, RitualTopRatio, RitualWidthRatio, RitualHeightRatio);

        var (matches, templatesChecked) = await Task.Run(() =>
        {
            var png = _ocrService.CaptureRegionPngBytes(rx, ry, rw, rh);
            return _ritualCvMatcher.ScanPngBytes(png, Math.Clamp(RitualConfidenceThreshold, 0.4, 0.99), multiScale: true);
        });

        var report = _ritualEvaluator.Evaluate(matches, EconomyRates.ToList(), templatesChecked, rx, ry);

        await Application.Current.Dispatcher.InvokeAsync(() =>
        {
            RitualRewards.Clear();
            foreach (var r in report.Rewards)
                RitualRewards.Add(r);

            RefreshRitualTemplateCount();

            RitualStatus = templatesChecked == 0
                ? $"No PNG icon templates found in {RitualTemplatesDirectory}. Capture or add PNG icons first."
                : $"Scanned {templatesChecked} templates in {rw}x{rh} — found {report.Rewards.Count} reward match(es).";

            if (showOverlay && report.Rewards.Count > 0)
                ShowRitualOverlayRequested?.Invoke(this, new RitualOverlayEventArgs(report, rx, ry, rw, rh));
        });
    }

    [RelayCommand]
    private void ClearRitualOverlay() => ClearRitualOverlayRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void OpenRitualTemplatesFolder()
    {
        Directory.CreateDirectory(RitualTemplatesDirectory);
        Process.Start(new ProcessStartInfo(RitualTemplatesDirectory) { UseShellExecute = true });
    }

    [RelayCommand]
    private async Task CaptureRitualTemplateWithDelayAsync()
    {
        var name = string.IsNullOrWhiteSpace(NewRitualTemplateName) ? "New Item" : NewRitualTemplateName.Trim();
        RitualStatus = $"Hover over '{name}' icon in PoE 2... capturing 56x56 PNG in 2.5 seconds!";
        await Task.Delay(2500);

        var savedPath = _ocrService.SaveCursorTemplatePng(RitualTemplatesDirectory, name, boxSize: 56);
        RefreshRitualTemplateCount();
        RitualStatus = $"Saved template: {Path.GetFileName(savedPath)}";
    }

    private void RefreshRitualTemplateCount()
    {
        int count = _ritualCvMatcher.ListTemplateFiles().Count;
        RitualTemplateCountText = $"{count} PNG template(s) loaded";
    }

    private (int X, int Y, int W, int H) ComputeRegionFromRatios(double leftR, double topR, double widthR, double heightR)
    {
        var state = _gameTracker.CurrentState;
        int baseX = state.IsGameRunningAndFocused && state.Width > 200 ? state.Left : 0;
        int baseY = state.IsGameRunningAndFocused && state.Height > 200 ? state.Top : 0;
        int baseW = state.IsGameRunningAndFocused && state.Width > 200 ? state.Width : (int)SystemParameters.PrimaryScreenWidth;
        int baseH = state.IsGameRunningAndFocused && state.Height > 200 ? state.Height : (int)SystemParameters.PrimaryScreenHeight;

        int x = baseX + (int)Math.Round(baseW * Math.Clamp(leftR, 0, 0.95));
        int y = baseY + (int)Math.Round(baseH * Math.Clamp(topR, 0, 0.95));
        int w = Math.Max(100, (int)Math.Round(baseW * Math.Clamp(widthR, 0.05, 1.0)));
        int h = Math.Max(100, (int)Math.Round(baseH * Math.Clamp(heightR, 0.05, 1.0)));
        return (x, y, w, h);
    }

    // --- Crafting Outcome Preview (poe2db.tw/us/Modifiers) ---
    private async Task LoadCraftingDatasetAsync(Poe2DbItemCategory category, bool forceRefresh)
    {
        _craftingLoadCts?.Cancel();
        var cts = new CancellationTokenSource();
        _craftingLoadCts = cts;

        IsLoadingCraftingData = true;
        CraftingDataSourceStatus = forceRefresh
            ? $"Refreshing {category.DisplayName} from poe2db.tw..."
            : $"Loading {category.DisplayName} (poe2db.tw / local cache)...";

        try
        {
            var dataset = await _poe2DbClient.GetItemClassModifiersAsync(category, forceRefresh, cts.Token);
            if (cts.IsCancellationRequested)
                return;

            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                _activeCraftingDataset = dataset;
                PopulateBaseTypesList(CraftingBaseTypes, dataset, _craftingImportedItem?.BaseType, out var selectedBase);
                SelectedCraftingBaseType = selectedBase;
                RefreshImportedItemBlocking();
                CraftingDataSourceStatus = $"Loaded {dataset.Modifiers.Count} mods · {dataset.BaseItems?.Count ?? 0} bases ({dataset.DisplayName} · {dataset.FetchedAtUtc.ToLocalTime():HH:mm})";
                RecomputeCraftingPreview();
            });
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer category selection
        }
        catch (Exception ex)
        {
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                CraftingDataSourceStatus = $"Failed to fetch {category.DisplayName} from poe2db.tw: {ex.Message}";
                CraftingPoolWarning = $"Could not load {category.Url}. Check internet connectivity or click Refresh.";
            });
        }
        finally
        {
            if (_craftingLoadCts == cts)
                IsLoadingCraftingData = false;
        }
    }

    private static void PopulateBaseTypesList(
        ObservableCollection<Poe2DbBaseItemType> target,
        Poe2DbItemClassDataset dataset,
        string? preferredBaseName,
        out Poe2DbBaseItemType selected)
    {
        target.Clear();
        var anyBase = new Poe2DbBaseItemType(
            Name: $"Any {dataset.DisplayName} Base",
            Slug: dataset.Slug,
            IconUrl: null,
            RequiredLevel: 0,
            PropertiesSummary: string.Empty,
            RequirementsText: string.Empty,
            ImplicitMod: string.Empty);
        target.Add(anyBase);

        if (dataset.BaseItems is { Count: > 0 })
        {
            foreach (var b in dataset.BaseItems)
                target.Add(b);
        }

        selected = (!string.IsNullOrWhiteSpace(preferredBaseName)
            ? target.FirstOrDefault(b => b.Name.Equals(preferredBaseName, StringComparison.OrdinalIgnoreCase))
            : null) ?? anyBase;
    }

    private void UpdateCraftingBaseDetails()
    {
        var b = SelectedCraftingBaseType;
        if (b is null || (!b.HasProperties && !b.HasImplicit && string.IsNullOrWhiteSpace(b.RequirementsText)))
        {
            HasCraftingBaseDetails = false;
            CraftingBaseDetailsSummary = string.Empty;
            CraftingBaseImplicitText = string.Empty;
            return;
        }

        var parts = new List<string>();
        if (b.HasProperties) parts.Add(b.PropertiesSummary);
        if (!string.IsNullOrWhiteSpace(b.RequirementsText)) parts.Add(b.RequirementsText);

        CraftingBaseDetailsSummary = $"{b.Name}: {string.Join("  |  ", parts)}";
        CraftingBaseImplicitText = b.HasImplicit ? $"Implicit: {b.ImplicitMod}" : string.Empty;
        HasCraftingBaseDetails = true;
    }

    private void UpdateSimBaseDetails()
    {
        var b = SelectedSimBaseType;
        if (b is null || (!b.HasProperties && !b.HasImplicit && string.IsNullOrWhiteSpace(b.RequirementsText)))
        {
            HasSimBaseDetails = false;
            SimBaseDetailsSummary = string.Empty;
            SimBaseImplicitText = string.Empty;
            return;
        }

        var parts = new List<string>();
        if (b.HasProperties) parts.Add(b.PropertiesSummary);
        if (!string.IsNullOrWhiteSpace(b.RequirementsText)) parts.Add(b.RequirementsText);

        SimBaseDetailsSummary = $"{b.Name}: {string.Join("  |  ", parts)}";
        SimBaseImplicitText = b.HasImplicit ? $"Implicit: {b.ImplicitMod}" : string.Empty;
        HasSimBaseDetails = true;
    }

    private void RefreshImportedItemBlocking()
    {
        if (_craftingImportedItem is null || _activeCraftingDataset is null)
            return;

        var (families, tags) = Poe2DbModifiersClient.DetectExistingModFamiliesAndTags(_craftingImportedItem, _activeCraftingDataset);
        _craftingExistingFamilies = families;
        _craftingExistingTags = tags;

        var tagPreview = tags.Count > 0 ? string.Join(", ", tags.Take(6)) : "none";
        CraftingImportedItemSummary = $"Item: {_craftingImportedItem.DisplayTitle} (iLvl {_craftingImportedItem.ItemLevel ?? CraftingItemLevel}) · Blocked Families: {families.Count} · Existing Tags: {tagPreview}";
    }

    private void RebuildCraftingCategoryGroups()
    {
        CraftingCategoryGroups.Clear();
        foreach (var grp in Poe2DbModifiersClient.BuildCategoryGroups(CraftingCategories))
            CraftingCategoryGroups.Add(grp);
        ApplyCraftingBaseSearchFilter();
        ApplySimBaseSearchFilter();
    }

    private void ApplyCraftingBaseSearchFilter()
    {
        FilteredCraftingCategoryGroups.Clear();
        foreach (var grp in Poe2DbModifiersClient.FilterCategoryGroups(CraftingCategoryGroups, CraftingBaseSearchText))
            FilteredCraftingCategoryGroups.Add(grp);
    }

    private void ApplySimBaseSearchFilter()
    {
        FilteredSimCategoryGroups.Clear();
        foreach (var grp in Poe2DbModifiersClient.FilterCategoryGroups(CraftingCategoryGroups, SimBaseSearchText))
            FilteredSimCategoryGroups.Add(grp);
    }

    [RelayCommand]
    private void ToggleCraftingPicker() => IsCraftingPickerExpanded = !IsCraftingPickerExpanded;

    [RelayCommand]
    private void SelectCraftingCategory(Poe2DbItemCategory? category)
    {
        if (category is null)
            return;

        SelectedCraftingCategory = category;
        IsCraftingPickerExpanded = false;
    }

    private void RecomputeCraftingPreview()
    {
        if (_activeCraftingDataset is null || SelectedCraftingMethod is null || SelectedCraftingOmen is null)
            return;

        var request = new CraftingPreviewRequest(
            ItemLevel: CraftingItemLevel,
            Method: SelectedCraftingMethod,
            Omen: SelectedCraftingOmen,
            UseAbyssalEchoesReroll: CraftingUseAbyssalEchoes,
            ExcludeExistingModFamilies: CraftingExcludeExistingFamilies,
            ExistingModFamilies: _craftingExistingFamilies,
            ExistingModTags: _craftingExistingTags,
            SearchFilter: CraftingSearchFilter);

        var report = _craftingService.Evaluate(_activeCraftingDataset, request);
        _lastCraftingReport = report;

        CraftingOutcomeRows.Clear();
        foreach (var row in report.Rows)
            CraftingOutcomeRows.Add(row);

        var board = _craftingService.EvaluateBoardByCurrency(_activeCraftingDataset, request);
        CraftingCurrencySections.Clear();
        foreach (var sec in board.Sections)
            CraftingCurrencySections.Add(sec);

        CraftingPoolWarning = board.ValidationWarning ?? string.Empty;

        if (!board.IsValidCombination)
        {
            CraftingPoolSummary = $"No modifiers match {_activeCraftingDataset.DisplayName} (iLvl {CraftingItemLevel}) for the current filter/omen.";
            return;
        }

        var filterSuffix = string.IsNullOrWhiteSpace(CraftingSearchFilter) || board.BaseTotalWeight <= 0
            ? string.Empty
            : $"  |  Filter Hit (Base 1-Roll): {board.FilterMatchBaseSingleRollChance * 100:0.00}%";

        CraftingPoolSummary = $"{_activeCraftingDataset.DisplayName} (iLvl {CraftingItemLevel}) · {board.TotalVisibleSections} Currency Pools · {board.TotalEligibleMods} Eligible Mods · Base Weight {board.BaseTotalWeight:N0} (P:{board.BasePrefixWeight:N0} / S:{board.BaseSuffixWeight:N0}) · Blocked: {board.BlockedFamiliesCount}{filterSuffix}";
    }

    [RelayCommand]
    private async Task RefreshCraftingDatasetAsync()
    {
        if (SelectedCraftingCategory is not null)
            await LoadCraftingDatasetAsync(SelectedCraftingCategory, forceRefresh: true);
    }

    [RelayCommand]
    private async Task SyncCategoriesFromPoe2DbAsync()
    {
        CraftingDataSourceStatus = "Discovering item classes from https://poe2db.tw/us/Modifiers ...";
        var all = await _poe2DbClient.FetchAvailableCategoriesAsync();
        await Application.Current.Dispatcher.InvokeAsync(() =>
        {
            var currentSlug = SelectedCraftingCategory?.Slug;
            CraftingCategories.Clear();
            foreach (var c in all)
                CraftingCategories.Add(c);
            RebuildCraftingCategoryGroups();

            SelectedCraftingCategory = CraftingCategories.FirstOrDefault(c => c.Slug.Equals(currentSlug, StringComparison.OrdinalIgnoreCase))
                ?? CraftingCategories[0];
            CraftingDataSourceStatus = $"Synced {CraftingCategories.Count} item classes from poe2db.tw/us/Modifiers.";
        });
    }

    [RelayCommand]
    private void PasteItemToCraftingPreview()
    {
        try
        {
            if (!Clipboard.ContainsText())
            {
                CraftingImportedItemSummary = "Clipboard does not contain text. Hover an item in PoE 2 and press Ctrl+C first.";
                return;
            }

            var raw = Clipboard.GetText();
            var parsed = _itemParser.Parse(raw);
            if (parsed is null)
            {
                CraftingImportedItemSummary = "Clipboard text was not recognized as a PoE 2 item (expected 'Rarity:' and '--------').";
                return;
            }

            ApplyParsedItemToCrafting(parsed);
        }
        catch (Exception ex)
        {
            CraftingImportedItemSummary = $"Clipboard read error: {ex.Message}";
        }
    }

    [RelayCommand]
    private void UseParsedItemInCraftingPreview()
    {
        if (ParsedItem is null)
        {
            CraftingImportedItemSummary = "No item parsed in Price Check tab yet. Paste an item or press Ctrl+D in-game first.";
            return;
        }

        ApplyParsedItemToCrafting(ParsedItem);
    }

    private void ApplyParsedItemToCrafting(ParsedItem item)
    {
        _craftingImportedItem = item;
        var suggested = Poe2DbModifiersClient.SuggestCategoryForItem(item, CraftingCategories);
        if (item.ItemLevel is { } ilvl)
            CraftingItemLevel = ilvl;

        if (!SelectedCraftingCategory.Slug.Equals(suggested.Slug, StringComparison.OrdinalIgnoreCase))
        {
            SelectedCraftingCategory = suggested;
        }
        else
        {
            var matched = CraftingBaseTypes.FirstOrDefault(b => b.Name.Equals(item.BaseType, StringComparison.OrdinalIgnoreCase));
            if (matched is not null)
                SelectedCraftingBaseType = matched;
            RefreshImportedItemBlocking();
            RecomputeCraftingPreview();
        }
        IsCraftingPickerExpanded = false;
    }

    [RelayCommand]
    private void ClearCraftingImportedItem()
    {
        _craftingImportedItem = null;
        _craftingExistingFamilies.Clear();
        _craftingExistingTags.Clear();
        CraftingImportedItemSummary = "Cleared imported item (showing full unblocked base pool).";
        RecomputeCraftingPreview();
    }

    [RelayCommand]
    private void SimulateCraft()
    {
        if (_lastCraftingReport is null)
            return;

        var sim = _craftingService.SimulateCraft(_lastCraftingReport);
        CraftingSimulationOutput = sim.Headline;
    }

    [RelayCommand]
    private void OpenSelectedPoe2DbPage()
    {
        var url = SelectedCraftingCategory?.Url ?? "https://poe2db.tw/us/Modifiers";
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    // --- Crafting Simulator (Select Prefixes & Suffixes -> Live Remaining Outcomes per Currency) ---
    private async Task LoadSimDatasetAsync(Poe2DbItemCategory category, bool forceRefresh)
    {
        _simLoadCts?.Cancel();
        var cts = new CancellationTokenSource();
        _simLoadCts = cts;

        SimDataSourceStatus = $"Loading {category.DisplayName} from poe2db.tw...";
        try
        {
            var dataset = await _poe2DbClient.GetItemClassModifiersAsync(category, forceRefresh, cts.Token);
            if (cts.IsCancellationRequested)
                return;

            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                _activeSimDataset = dataset;
                PopulateBaseTypesList(SimBaseTypes, dataset, null, out var selectedBase);
                SelectedSimBaseType = selectedBase;
                SimDataSourceStatus = $"poe2db.tw ({dataset.DisplayName} · {dataset.Modifiers.Count} mods · {dataset.BaseItems?.Count ?? 0} bases)";
                RecomputeCraftingSimulator();
            });
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                SimDataSourceStatus = $"Failed to load {category.DisplayName}: {ex.Message}";
                SimWarning = $"Could not load {category.Url}.";
            });
        }
    }

    private List<SimulatedItemMod> GetAllSimSelectedMods() =>
        SimSelectedPrefixes.Concat(SimSelectedSuffixes).ToList();

    private void PushSimUndoSnapshot()
    {
        _simUndoStack.Push(GetAllSimSelectedMods());
    }

    private void ClearSimModsInternal(bool resetLog)
    {
        _simUndoStack.Clear();
        SimSelectedPrefixes.Clear();
        SimSelectedSuffixes.Clear();
        SimPendingDesecrateChoices.Clear();
        HasPendingDesecrateOffer = false;
        if (resetLog)
            SimActionLog = "Item cleared to Normal base (0/3 Prefixes, 0/3 Suffixes). Click '+' on any mod below to begin.";
    }

    private void RecomputeCraftingSimulator()
    {
        if (_activeSimDataset is null || SelectedSimMethod is null || SelectedSimOmen is null)
            return;

        var selected = GetAllSimSelectedMods();
        var req = new CraftingSimulatorRequest(
            ItemLevel: SimItemLevel,
            OrbFloor: SelectedSimMethod,
            Omen: SelectedSimOmen,
            SelectedMods: selected,
            SearchFilter: SimSearchFilter);

        var report = _craftingService.EvaluateSimulatorBoard(_activeSimDataset, req);

        SimPrefixHeader = report.PrefixesFull
            ? $"Selected Prefixes ({report.PrefixCount} / {report.MaxPrefixes} · FULL)"
            : $"Selected Prefixes ({report.PrefixCount} / {report.MaxPrefixes})";
        SimSuffixHeader = report.SuffixesFull
            ? $"Selected Suffixes ({report.SuffixCount} / {report.MaxSuffixes} · FULL)"
            : $"Selected Suffixes ({report.SuffixCount} / {report.MaxSuffixes})";

        var filterSuffix = string.IsNullOrWhiteSpace(SimSearchFilter) || report.RemainingBaseWeight <= 0
            ? string.Empty
            : $"  |  Filtered Remaining Hit (Base 1-Roll): {report.FilterMatchRemainingBaseChance * 100:0.00}%";

        SimSlotSummary = $"{report.SlotStatusSummary}  ·  Remaining Base Weight: {report.RemainingBaseWeight:N0} (P:{report.RemainingBasePrefixWeight:N0} / S:{report.RemainingBaseSuffixWeight:N0}){filterSuffix}";
        SimSlotsKpi = $"{report.PrefixCount}/{report.MaxPrefixes} P · {report.SuffixCount}/{report.MaxSuffixes} S";
        SimWeightKpi = $"{report.RemainingBaseWeight:N0}";
        SimPoolsKpi = $"{report.RemainingSections.Count} Pools";
        HasSimFilterHit = !string.IsNullOrWhiteSpace(SimSearchFilter) && report.RemainingBaseWeight > 0;
        SimFilterHitKpi = HasSimFilterHit ? $"Filter Hit: {report.FilterMatchRemainingBaseChance * 100:0.00}%" : string.Empty;
        SimActiveTagsSummary = report.ActiveItemTags.Count == 0
            ? "Active Item Tags: none (add a Prefix or Suffix to enable Homogenising tag matching)"
            : $"Active Item Tags ({report.ActiveItemTags.Count}): {string.Join(", ", report.ActiveItemTags.OrderBy(t => t))}";
        SimWarning = report.ValidationWarning ?? string.Empty;

        SimRemainingSections.Clear();
        foreach (var sec in report.RemainingSections)
            SimRemainingSections.Add(sec);
    }

    [RelayCommand]
    private void ToggleSimPicker() => IsSimPickerExpanded = !IsSimPickerExpanded;

    [RelayCommand]
    private void SelectSimCategory(Poe2DbItemCategory? category)
    {
        if (category is null)
            return;
        SelectedSimCategory = category;
        IsSimPickerExpanded = false;
    }

    [RelayCommand]
    private void AddFamilyToSimItem(CraftingFamilyGroup? family)
    {
        if (family is null || family.Tiers.Count == 0)
            return;
        AddModifierToSimItem(family.Tiers[0].Mod, addedVia: family.IsDeterministic ? (family.Tiers[0].Mod.SourceCurrency ?? "Essence") : "Selected");
    }

    [RelayCommand]
    private void AddTierRowToSimItem(CraftingOutcomeRow? row)
    {
        if (row is null)
            return;
        AddModifierToSimItem(row.Mod, addedVia: row.Mod.SourceCurrency ?? "Selected");
    }

    private void AddModifierToSimItem(Poe2DbModifier mod, string addedVia)
    {
        bool isPrefix = mod.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase);
        bool isSuffix = mod.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase);

        if (!isPrefix && !isSuffix)
        {
            SimActionLog = $"Corrupted implicit preview: {mod.DisplayText} (does not occupy a Prefix/Suffix slot).";
            return;
        }

        // Prevent duplicate family
        var existing = GetAllSimSelectedMods();
        if (!string.IsNullOrWhiteSpace(mod.ModFamily)
            && existing.Any(m => m.Modifier.ModFamily.Equals(mod.ModFamily, StringComparison.OrdinalIgnoreCase)))
        {
            SimActionLog = $"'{mod.ModFamily}' family is already on this item.";
            return;
        }

        PushSimUndoSnapshot();

        // Perfect Essence removes 1 random existing mod before adding its guaranteed mod
        string removedNote = string.Empty;
        if (mod.Pool == Poe2DbModPool.PerfectEssence && mod.RemovesRandomMod && existing.Count > 0)
        {
            var toRemove = _craftingService.PickModToRemove(existing, CraftingOmenFilter.None);
            if (toRemove is not null)
            {
                SimSelectedPrefixes.Remove(toRemove);
                SimSelectedSuffixes.Remove(toRemove);
                removedNote = $" (removed '{toRemove.DisplayText}')";
            }
        }

        if (isPrefix && SimSelectedPrefixes.Count >= 3)
        {
            SimActionLog = "Cannot add Prefix — Prefixes are already 3/3 FULL. Remove or Annul a Prefix first.";
            return;
        }
        if (isSuffix && SimSelectedSuffixes.Count >= 3)
        {
            SimActionLog = "Cannot add Suffix — Suffixes are already 3/3 FULL. Remove or Annul a Suffix first.";
            return;
        }

        var itemMod = CraftingOutcomePreviewService.CreateSimulatedMod(mod, addedVia);
        if (isPrefix)
            SimSelectedPrefixes.Add(itemMod);
        else
            SimSelectedSuffixes.Add(itemMod);

        SimPendingDesecrateChoices.Clear();
        HasPendingDesecrateOffer = false;
        SimActionLog = $"Added [{itemMod.TierBadge} {itemMod.AffixKind}] {itemMod.DisplayText}{removedNote} — remaining outcomes & percentages recalculated.";
        RecomputeCraftingSimulator();
    }

    [RelayCommand]
    private void RemoveSimItemMod(SimulatedItemMod? mod)
    {
        if (mod is null)
            return;
        PushSimUndoSnapshot();
        SimSelectedPrefixes.Remove(mod);
        SimSelectedSuffixes.Remove(mod);
        SimActionLog = $"Removed [{mod.TierBadge} {mod.AffixKind}] {mod.DisplayText} — remaining outcomes recalculated.";
        RecomputeCraftingSimulator();
    }

    [RelayCommand]
    private void SimExalt() => ApplySimExalt(floor: 1, label: "Exalted Orb");

    [RelayCommand]
    private void SimGreaterExalt() => ApplySimExalt(floor: 35, label: "Greater Exalted Orb (35+)");

    [RelayCommand]
    private void SimPerfectExalt() => ApplySimExalt(floor: 50, label: "Perfect Exalted Orb (50+)");

    private void ApplySimExalt(int floor, string label)
    {
        if (_activeSimDataset is null)
            return;

        var req = new CraftingSimulatorRequest(SimItemLevel, SelectedSimMethod, SelectedSimOmen, GetAllSimSelectedMods());
        var rolled = _craftingService.RollWeightedBaseOutcome(_activeSimDataset, req, overrideMinModLevelFloor: floor);
        if (rolled is null)
        {
            SimActionLog = $"{label} failed — no open eligible Prefix/Suffix slots (check 3P/3S limits, iLvl, or active Omen).";
            return;
        }

        AddModifierToSimItem(rolled.Mod, addedVia: label);
        SimActionLog = $"{label} hit [{rolled.TierBadge} {rolled.Mod.AffixKind}] {rolled.Mod.DisplayText} (had {rolled.SingleRollPercent} chance).";
    }

    [RelayCommand]
    private void SimChaosOrb()
    {
        if (_activeSimDataset is null)
            return;

        var current = GetAllSimSelectedMods();
        if (current.Count == 0)
        {
            SimActionLog = "Chaos Orb requires at least 1 modifier on the item to replace.";
            return;
        }

        var removed = _craftingService.PickModToRemove(current, SelectedSimOmen.Filter);
        if (removed is null)
        {
            SimActionLog = $"No eligible {SelectedSimOmen.DisplayName} modifier on the item to remove with Chaos Orb.";
            return;
        }

        PushSimUndoSnapshot();
        SimSelectedPrefixes.Remove(removed);
        SimSelectedSuffixes.Remove(removed);

        var nextReq = new CraftingSimulatorRequest(SimItemLevel, SelectedSimMethod, SelectedSimOmen, GetAllSimSelectedMods());
        var added = _craftingService.RollWeightedBaseOutcome(_activeSimDataset, nextReq, overrideMinModLevelFloor: Math.Max(1, SelectedSimMethod.MinModLevelFloor));
        if (added is not null)
        {
            var simMod = CraftingOutcomePreviewService.CreateSimulatedMod(added.Mod, "Chaos Orb");
            if (simMod.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase))
                SimSelectedPrefixes.Add(simMod);
            else
                SimSelectedSuffixes.Add(simMod);

            SimActionLog = $"Chaos Orb removed '{removed.DisplayText}' -> rolled [{added.TierBadge} {added.Mod.AffixKind}] {added.Mod.DisplayText} ({added.SingleRollPercent}).";
        }
        else
        {
            SimActionLog = $"Chaos Orb removed '{removed.DisplayText}', but no valid replacement mod matched current filters.";
        }

        RecomputeCraftingSimulator();
    }

    [RelayCommand]
    private void SimAnnulOrb()
    {
        var current = GetAllSimSelectedMods();
        var removed = _craftingService.PickModToRemove(current, SelectedSimOmen.Filter);
        if (removed is null)
        {
            SimActionLog = "Annulment Orb: no matching modifier on item to remove.";
            return;
        }

        PushSimUndoSnapshot();
        SimSelectedPrefixes.Remove(removed);
        SimSelectedSuffixes.Remove(removed);
        SimActionLog = $"Orb of Annulment removed [{removed.TierBadge} {removed.AffixKind}] {removed.DisplayText}.";
        RecomputeCraftingSimulator();
    }

    [RelayCommand]
    private void SimDesecrateRoll()
    {
        if (_activeSimDataset is null)
            return;

        var req = new CraftingSimulatorRequest(SimItemLevel, SelectedSimMethod, SelectedSimOmen, GetAllSimSelectedMods());
        var choices = _craftingService.RollSimulatorDesecrateChoices(_activeSimDataset, req);
        SimPendingDesecrateChoices.Clear();
        foreach (var c in choices)
            SimPendingDesecrateChoices.Add(c);

        HasPendingDesecrateOffer = SimPendingDesecrateChoices.Count > 0;
        SimActionLog = HasPendingDesecrateOffer
            ? $"Well of Souls revealed {SimPendingDesecrateChoices.Count} choices — click 'Keep' on the modifier you want to add!"
            : "No eligible Desecrated modifiers left for this item / slot state / Omen.";
    }

    [RelayCommand]
    private void PickSimDesecrateChoice(CraftingOutcomeRow? choice)
    {
        if (choice is null)
            return;
        AddModifierToSimItem(choice.Mod, addedVia: $"Desecrated ({choice.Mod.PoolLabel})");
    }

    [RelayCommand]
    private void UndoSimStep()
    {
        if (_simUndoStack.Count == 0)
        {
            SimActionLog = "Nothing to undo.";
            return;
        }

        var prev = _simUndoStack.Pop();
        SimSelectedPrefixes.Clear();
        SimSelectedSuffixes.Clear();
        foreach (var m in prev)
        {
            if (m.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase))
                SimSelectedPrefixes.Add(m);
            else
                SimSelectedSuffixes.Add(m);
        }

        SimPendingDesecrateChoices.Clear();
        HasPendingDesecrateOffer = false;
        SimActionLog = "Undid last crafting step.";
        RecomputeCraftingSimulator();
    }

    [RelayCommand]
    private void ResetSimItem()
    {
        ClearSimModsInternal(resetLog: true);
        RecomputeCraftingSimulator();
    }

    [RelayCommand]
    private async Task RefreshSimDatasetAsync()
    {
        if (SelectedSimCategory is not null)
            await LoadSimDatasetAsync(SelectedSimCategory, forceRefresh: true);
    }

    [RelayCommand]
    private void OpenSelectedSimPoe2DbPage()
    {
        var url = SelectedSimBaseType is { RequiredLevel: > 0 } b ? b.Url : (SelectedSimCategory?.Url ?? "https://poe2db.tw/us/Modifiers");
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    [RelayCommand]
    private async Task UsePriceCheckItemInSimAsync()
    {
        if (ParsedItem is null)
        {
            SimActionLog = "No item parsed in Price Check yet — paste an item or press Ctrl+D in-game first.";
            return;
        }

        await ApplyParsedItemToSimAsync(ParsedItem);
    }

    [RelayCommand]
    private async Task PasteItemToSimulatorAsync()
    {
        try
        {
            if (!Clipboard.ContainsText())
            {
                SimActionLog = "Clipboard has no text — hover an item in PoE 2 and press Ctrl+C first.";
                return;
            }

            var parsed = _itemParser.Parse(Clipboard.GetText());
            if (parsed is null)
            {
                SimActionLog = "Clipboard text was not recognized as a PoE 2 item.";
                return;
            }

            await ApplyParsedItemToSimAsync(parsed);
        }
        catch (Exception ex)
        {
            SimActionLog = $"Import failed: {ex.Message}";
        }
    }

    private async Task ApplyParsedItemToSimAsync(ParsedItem parsed)
    {
        var cat = Poe2DbModifiersClient.SuggestCategoryForItem(parsed, CraftingCategories);
        if (parsed.ItemLevel is { } ilvl)
            SimItemLevel = ilvl;

        _selectedSimCategory = cat;
        OnPropertyChanged(nameof(SelectedSimCategory));
        IsSimPickerExpanded = false;
        SimPickerToggleLabel = $"▼ Change Class ({cat.DisplayName})";

        var dataset = await _poe2DbClient.GetItemClassModifiersAsync(cat, forceRefresh: false);
        _activeSimDataset = dataset;
        PopulateBaseTypesList(SimBaseTypes, dataset, parsed.BaseType, out var matchedBase);
        SelectedSimBaseType = matchedBase;

        ClearSimModsInternal(resetLog: false);
        var (families, _) = Poe2DbModifiersClient.DetectExistingModFamiliesAndTags(parsed, dataset);

        foreach (var fam in families)
        {
            var best = dataset.Modifiers
                .Where(m => m.Pool is Poe2DbModPool.Base or Poe2DbModPool.Desecrated)
                .Where(m => m.ModFamily.Equals(fam, StringComparison.OrdinalIgnoreCase))
                .Where(m => m.RequiredLevel <= SimItemLevel)
                .OrderBy(m => m.Tier)
                .FirstOrDefault();

            if (best is null)
                continue;

            var simMod = CraftingOutcomePreviewService.CreateSimulatedMod(best, "Imported");
            if (best.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase) && SimSelectedPrefixes.Count < 3)
                SimSelectedPrefixes.Add(simMod);
            else if (best.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase) && SimSelectedSuffixes.Count < 3)
                SimSelectedSuffixes.Add(simMod);
        }

        SimDataSourceStatus = $"poe2db.tw ({dataset.DisplayName} · {dataset.Modifiers.Count} mods · {dataset.BaseItems?.Count ?? 0} bases)";
        SimActionLog = $"Imported '{parsed.DisplayTitle}' (iLvl {SimItemLevel}) with {SimSelectedPrefixes.Count}P / {SimSelectedSuffixes.Count}S matched.";
        RecomputeCraftingSimulator();
    }

    // --- Regex Builder ---
    private void RebuildRegexPreview()
    {
        var includes = RegexIncludeInput.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var excludes = RegexExcludeInput.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        int? minQuant = int.TryParse(RegexMinQuantInput, out var q) ? q : null;
        int? minRarity = int.TryParse(RegexMinRarityInput, out var r) ? r : null;
        int? minPack = int.TryParse(RegexMinPackSizeInput, out var p) ? p : null;

        var res = _regexBuilder.Build(new RegexBuildRequest(includes, excludes, minQuant, minRarity, minPack));
        GeneratedRegex = res.Pattern;
        RegexLengthStatus = res.ExceedsPoE2Limit
            ? $"{res.Length} / {res.MaxRecommendedLength} chars (EXCEEDS PoE 2 LIMIT)"
            : $"{res.Length} / {res.MaxRecommendedLength} chars";
    }

    [RelayCommand]
    private void CopyGeneratedRegex()
    {
        if (!string.IsNullOrWhiteSpace(GeneratedRegex))
            Clipboard.SetText(GeneratedRegex);
    }

    [RelayCommand]
    private void SaveRegexPreset()
    {
        if (string.IsNullOrWhiteSpace(NewPresetName) || string.IsNullOrWhiteSpace(GeneratedRegex))
            return;

        var preset = new RegexPreset(
            Id: Guid.NewGuid().ToString("N")[..8],
            Name: NewPresetName.Trim(),
            Category: string.IsNullOrWhiteSpace(NewPresetCategory) ? "General" : NewPresetCategory.Trim(),
            Pattern: GeneratedRegex,
            UpdatedAtUtc: DateTimeOffset.UtcNow);

        _db.UpsertRegexPreset(preset);
        RegexPresets.Add(preset);
        NewPresetName = string.Empty;
    }

    [RelayCommand]
    private void CopyPresetPattern(RegexPreset? preset)
    {
        if (preset is not null)
            Clipboard.SetText(preset.Pattern);
    }

    [RelayCommand]
    private void DeletePreset(RegexPreset? preset)
    {
        if (preset is null)
            return;
        _db.DeleteRegexPreset(preset.Id);
        RegexPresets.Remove(preset);
    }

    // --- Speedrun ---
    [RelayCommand]
    private void StartSpeedrun()
    {
        SpeedrunSplits.Clear();
        _speedrunTimer.Start();
        SpeedrunStatusText = "Running — splits record automatically from Client.txt";
    }

    [RelayCommand]
    private void PauseResumeSpeedrun()
    {
        if (!_speedrunTimer.IsRunning)
            return;

        if (_speedrunTimer.IsPaused)
        {
            _speedrunTimer.Resume();
            SpeedrunStatusText = "Running";
        }
        else
        {
            _speedrunTimer.Pause();
            SpeedrunStatusText = "Paused";
        }
    }

    [RelayCommand]
    private void ResetSpeedrun()
    {
        _speedrunTimer.Reset();
        SpeedrunSplits.Clear();
        SpeedrunElapsedDisplay = "00:00:00.0";
        SpeedrunStatusText = "Reset";
    }

    [RelayCommand]
    private void ExportSpeedrunJson()
    {
        Clipboard.SetText(_speedrunTimer.ExportSplitsJson());
        SpeedrunStatusText = "Exported splits JSON to clipboard.";
    }

    // --- OCR Sandbox ---
    [RelayCommand]
    private async Task ScanAroundCursorAsync()
    {
        var (cx, cy) = OverlayWindowHelper.GetCursorScreenPosition();
        int width = 560;
        int height = 300;
        int x = Math.Max(0, cx - width / 2);
        int y = Math.Max(0, cy - height / 2);

        var lines = await _ocrService.CaptureRegionAndReadTextAsync(x, y, width, height);
        await Application.Current.Dispatcher.InvokeAsync(() =>
        {
            OcrOutputText = lines.Count == 0
                ? $"No text recognized in {width}x{height} region around ({cx}, {cy})."
                : string.Join(Environment.NewLine, lines.Select(l => $"[{l.X:0},{l.Y:0}] {l.Text}"));
        });
    }

    // --- GitHub Auto-Updater ---
    [RelayCommand]
    private async Task CheckForUpdatesAsync()
    {
        UpdateStatusText = $"Checking GitHub Releases ({GitHubRepo})...";
        var result = await _updater.CheckForUpdatesAsync(GitHubRepo, GitHubToken);

        await Application.Current.Dispatcher.InvokeAsync(() =>
        {
            _availableRelease = result.LatestRelease;
            IsUpdateAvailable = result.IsUpdateAvailable && result.LatestRelease is not null;
            UpdateStatusText = result.StatusMessage;
            UpdateButtonLabel = IsUpdateAvailable && result.LatestRelease is not null
                ? $"Install {result.LatestRelease.TagName}"
                : "Install Update";
        });

        if (AutoInstallUpdates && result.IsUpdateAvailable && result.LatestRelease is not null && !IsDownloadingUpdate)
        {
            await DownloadAndInstallUpdateAsync();
        }
    }

    [RelayCommand]
    private async Task DownloadAndInstallUpdateAsync()
    {
        if (IsDownloadingUpdate)
            return;

        if (_availableRelease is null)
        {
            await CheckForUpdatesAsync();
            if (_availableRelease is null || !IsUpdateAvailable)
                return;
        }

        IsDownloadingUpdate = true;
        UpdateDownloadProgress = 0;
        UpdateButtonLabel = "Downloading 0%...";
        UpdateStatusText = $"Downloading {_availableRelease.TagName} ({_availableRelease.AssetName ?? "PoE2Companion.exe"})...";

        try
        {
            var progress = new Progress<double>(p =>
            {
                int pct = (int)Math.Round(p * 100);
                UpdateDownloadProgress = pct;
                UpdateButtonLabel = $"Downloading {pct}%...";
                UpdateStatusText = $"Downloading {_availableRelease.TagName}... {pct}%";
            });

            var downloadedPath = await _updater.DownloadReleaseExecutableAsync(_availableRelease, GitHubToken, progress);
            UpdateDownloadProgress = 100;

            if (_updater.LaunchSelfUpdateAndRestart(downloadedPath, out var msg))
            {
                UpdateStatusText = msg;
                UpdateButtonLabel = "Restarting...";
                await Task.Delay(250);
                Application.Current?.Shutdown();
            }
            else
            {
                UpdateStatusText = msg;
                UpdateButtonLabel = $"Downloaded {_availableRelease.TagName}";
            }
        }
        catch (Exception ex)
        {
            UpdateStatusText = $"Update download failed: {ex.Message}";
            UpdateButtonLabel = _availableRelease is not null ? $"Retry {_availableRelease.TagName}" : "Install Update";
        }
        finally
        {
            IsDownloadingUpdate = false;
        }
    }

    [RelayCommand]
    private async Task RollbackPreviousPatchAsync()
    {
        if (IsDownloadingUpdate)
            return;

        UpdateStatusText = "Finding previous GitHub release to roll back to...";
        var prev = await _updater.GetPreviousReleaseAsync(GitHubRepo, GitHubToken);
        if (prev is null)
        {
            UpdateStatusText = "No previous release found on GitHub to roll back to.";
            return;
        }

        IsDownloadingUpdate = true;
        UpdateDownloadProgress = 0;
        UpdateStatusText = $"Rolling back to {prev.TagName} ({prev.AssetName ?? "PoE2Companion.exe"})...";

        try
        {
            var progress = new Progress<double>(p =>
            {
                int pct = (int)Math.Round(p * 100);
                UpdateDownloadProgress = pct;
                UpdateStatusText = $"Rolling back to {prev.TagName}... {pct}%";
            });

            var downloadedPath = await _updater.DownloadReleaseExecutableAsync(prev, GitHubToken, progress);
            UpdateDownloadProgress = 100;

            if (_updater.LaunchSelfUpdateAndRestart(downloadedPath, out var msg))
            {
                UpdateStatusText = msg;
                await Task.Delay(250);
                Application.Current?.Shutdown();
            }
            else
            {
                UpdateStatusText = msg;
            }
        }
        catch (Exception ex)
        {
            UpdateStatusText = $"Rollback failed: {ex.Message}";
        }
        finally
        {
            IsDownloadingUpdate = false;
        }
    }

    [RelayCommand]
    private void OpenLatestReleasePage()
    {
        var url = _availableRelease?.HtmlUrl;
        if (string.IsNullOrWhiteSpace(url))
            url = $"https://github.com/{GitHubRepo.Trim().Trim('/')}/releases";

        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    [RelayCommand]
    private void ToggleMainOverlay() => ToggleMainOverlayRequested?.Invoke(this, EventArgs.Empty);

    public void ReturnFocusToPoE2() => OverlayWindowHelper.FocusGameWindow(_gameTracker.LastKnownGameWindowHandle);

    public (int Left, int Top, int Width, int Height)? GetLastKnownPoE2Bounds() => _gameTracker.LastKnownGameBounds;

    [RelayCommand]
    private void SaveSettings()
    {
        Settings = new AppSettings(
            League: string.IsNullOrWhiteSpace(League) ? "Standard" : League.Trim(),
            ClientLogPath: string.IsNullOrWhiteSpace(ClientLogPath) ? null : ClientLogPath.Trim(),
            EnableGlobalHotkeys: EnableGlobalHotkeys,
            EnableHudOverlay: EnableHudOverlay,
            AutoHideHudWhenUnfocused: AutoHideHudWhenUnfocused,
            PriceCheckHotkey: PriceCheckHotkey.Trim(),
            RegexOverlayHotkey: Settings.RegexOverlayHotkey,
            HudToggleHotkey: HudToggleHotkey.Trim(),
            OcrScanHotkey: OcrScanHotkey.Trim(),
            WellOfSoulsHotkey: WellOfSoulsHotkey.Trim(),
            RitualScanHotkey: RitualScanHotkey.Trim(),
            Theme: SelectedTheme?.Name ?? "Velvet Sunset",
            OverlayToggleHotkey: string.IsNullOrWhiteSpace(OverlayToggleHotkey) ? "Shift+Space" : OverlayToggleHotkey.Trim(),
            OverlayOpacity: Math.Clamp(OverlayOpacity, 0.55, 1.0),
            AlwaysOnTopOverlay: AlwaysOnTopOverlay,
            GitHubRepo: string.IsNullOrWhiteSpace(GitHubRepo) ? "bobcodeemail/PoE2Companion" : GitHubRepo.Trim(),
            GitHubToken: string.IsNullOrWhiteSpace(GitHubToken) ? null : GitHubToken.Trim(),
            AutoCheckUpdates: AutoCheckUpdates,
            AutoInstallUpdates: AutoInstallUpdates,
            EnableSnowOverlay: IsSnowAnimationEnabled,
            AudioVolume: Math.Clamp(AudioVolume, 0.0, 1.0),
            EnableCelebrationAnimations: EnableCelebrationAnimations,
            PerformanceMode: PerformanceMode);

        _db.SaveSettings(Settings);

        if (!string.IsNullOrWhiteSpace(Settings.ClientLogPath) && File.Exists(Settings.ClientLogPath))
            _logWatcher.Start(Settings.ClientLogPath, seekToEnd: true);

        RebindHotkeys();
        if (EnableGlobalHotkeys)
            _hotkeyService.Start();
        else
            _hotkeyService.Stop();
    }

    private static string FormatTime(TimeSpan ts) =>
        $"{(int)ts.TotalHours:00}:{ts.Minutes:00}:{ts.Seconds:00}.{ts.Milliseconds / 100}";

    public void Dispose()
    {
        _craftingLoadCts?.Cancel();
        _craftingLoadCts?.Dispose();
        _simLoadCts?.Cancel();
        _simLoadCts?.Dispose();
        _uiTickTimer.Stop();
        StopAutoSpin();
        _cryptoTimer?.Stop();
        _luckBoostTimer.Stop();
        _liveEventTimer.Stop();
        _friendsAutoSyncTimer.Stop();
        _socialInboxTimer.Stop();
        FlushPendingSaveSynchronously();
        _bankInterestTimer?.Stop();
        _slotsTimer.Stop();
        StopCaseSpinRenderLoop();
        StopCoinFlipRenderLoop();
        StopRouletteRenderLoop();
        StopCrashRenderLoop();
        StopSingularityRenderLoop();
        StopLootPoolRenderLoop();
        StopModifierCaseSpin();
        StopDiceRenderLoop();
        StopPlinkoRenderLoop();
        StopUpgraderRenderLoop();
        _caseAudio.Dispose();
        _musicService.Dispose();
        _hotkeyService.Dispose();
        _gameTracker.Dispose();
        _logWatcher.Dispose();
    }
}

public sealed partial class PriceCheckModFilterItem : ObservableObject
{
    public PriceCheckModFilterItem(
        ParsedMod mod,
        string? statId,
        string? matchedStatText,
        double? observedValue,
        bool isEnabled)
    {
        Mod = mod;
        StatId = statId;
        MatchedStatText = matchedStatText;
        ObservedValue = observedValue;
        _isEnabled = isEnabled;
    }

    public ParsedMod Mod { get; }
    public string? StatId { get; }
    public string? MatchedStatText { get; }
    public double? ObservedValue { get; }

    public bool IsMatched => !string.IsNullOrWhiteSpace(StatId);
    public string KindLabel => $"[{Mod.Kind}]";
    public string RawText => Mod.RawText;
    public string MatchStatusLabel => IsMatched ? "Trade" : "Unmatched";
    public string ObservedHint => ObservedValue is { } v ? $"Roll: {v:0.##}" : "Flag";

    [ObservableProperty] private bool _isEnabled;
    [ObservableProperty] private string _minValueText = string.Empty;
    [ObservableProperty] private string _maxValueText = string.Empty;

    public void ApplyTolerance(double? factor)
    {
        if (!ObservedValue.HasValue || !factor.HasValue)
        {
            MinValueText = string.Empty;
            MaxValueText = string.Empty;
            return;
        }

        var v = ObservedValue.Value * factor.Value;
        MinValueText = Math.Abs(v) >= 10
            ? Math.Floor(v).ToString("0", System.Globalization.CultureInfo.InvariantCulture)
            : Math.Round(v, 1).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        MaxValueText = string.Empty;
    }

    public TradeStatFilterSpec? ToSpec()
    {
        if (!IsEnabled || !IsMatched)
            return null;

        double? min = double.TryParse(MinValueText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var mn) ? mn : null;
        double? max = double.TryParse(MaxValueText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var mx) ? mx : null;
        return new TradeStatFilterSpec(StatId!, min, max);
    }
}

public sealed record EconomyChartDot(double Left, double Top, string TooltipText);

public sealed record PriceCheckPopupEventArgs(
    ParsedItem Item,
    PriceCheckResult Result,
    int CursorX,
    int CursorY);

public sealed record RitualOverlayEventArgs(
    RitualScanReport Report,
    int RegionX,
    int RegionY,
    int RegionWidth,
    int RegionHeight);
