using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.ViewModels;

public sealed record CrashHistoryPillVm(string Label, string ColorHex);

public sealed partial class CryptoCoinVm : ObservableObject
{
    public string Ticker { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public double Volatility { get; init; } = 0.06;
    public List<double> PriceHistory { get; } = [];

    [ObservableProperty] private double _currentPrice;
    [ObservableProperty] private string _priceDisplay = "$0.00";
    [ObservableProperty] private string _changeDisplay = "+0.0%";
    [ObservableProperty] private string _changeColorHex = "#4ADE80";
    [ObservableProperty] private double _ownedUnits;
    [ObservableProperty] private double _avgBuyPrice;
    [ObservableProperty] private string _holdingsDisplay = "0.00 units ($0.00)";
    [ObservableProperty] private string _pnlDisplay = "$0.00";
    [ObservableProperty] private string _pnlColorHex = "#94A3B8";
}

public sealed partial class ScratchTileVm : ObservableObject
{
    public int Index { get; init; }
    public string HiddenSymbol { get; set; } = "🪙";
    public string HiddenLabel { get; set; } = "1×";
    public double HiddenMultiplier { get; set; } = 1.0;
    public string HiddenColorHex { get; set; } = "#FFD700";

    [ObservableProperty] private bool _isScratched;
    [ObservableProperty] private string _displaySymbol = "✦";
    [ObservableProperty] private string _displayLabel = "SCRATCH";
    [ObservableProperty] private string _tileBgHex = "#2A2438";
    [ObservableProperty] private string _tileBorderHex = "#D4AF37";
    [ObservableProperty] private double _tileScale = 1.0;
}

public sealed partial class MainViewModel
{
    // =========================================================================
    // 1. CRASH MINIGAME (Smooth VSync Exponential Chart — Hold or Cash Out!)
    // =========================================================================
    [ObservableProperty] private bool _isCrashViewActive;
    [ObservableProperty] private string _crashWagerText = "25";
    [ObservableProperty] private bool _isCrashRunning;
    [ObservableProperty] private bool _crashCanCashOut;
    [ObservableProperty] private double _crashCurrentMultiplier = 1.0;
    [ObservableProperty] private string _crashMultiplierDisplay = "1.00×";
    [ObservableProperty] private string _crashMultiplierColorHex = "#4ADE80";
    [ObservableProperty] private string _crashCashOutButtonLabel = "💰 CASH OUT";
    [ObservableProperty] private string _crashStatusHeadline = "Place a wager and launch the multiplier — Cash Out before it crashes!";
    [ObservableProperty] private string _crashStatusColorHex = "#64748B";
    [ObservableProperty] private PointCollection _crashChartPoints = new([new Point(14, 196)]);
    [ObservableProperty] private double _crashDotX = 8.0;
    [ObservableProperty] private double _crashDotY = 190.0;

    public ObservableCollection<CrashHistoryPillVm> CrashHistory { get; } = [];

    private readonly Stopwatch _crashStopwatch = new();
    private bool _isCrashRenderHooked;
    private double _crashTargetPoint = 1.5;
    private double _crashActiveWager;
    private bool _crashCashedOut;
    private int _crashLastTickBucket;

    [RelayCommand]
    private void SetCrashWagerPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset)) return;
        if (preset == "Half")
            CrashWagerText = Math.Max(1, Math.Round(_walletBalanceUsd / 2.0, 2)).ToString("0.##");
        else if (preset == "AllIn")
            CrashWagerText = Math.Max(1, Math.Round(_walletBalanceUsd, 2)).ToString("0.##");
        else
            CrashWagerText = preset;
    }

    [RelayCommand]
    private void LaunchCrash()
    {
        if (IsCrashRunning)
            return;

        if (!double.TryParse(CrashWagerText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double wager) || wager < 1.0)
        {
            CrashStatusHeadline = "Enter a valid wager ($1.00 minimum).";
            CrashStatusColorHex = "#EB4B4B";
            return;
        }

        wager = Math.Round(wager, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            CrashStatusHeadline = $"Insufficient Wallet Balance (Need ${wager:N2}, Have ${_walletBalanceUsd:N2}).";
            CrashStatusColorHex = "#EB4B4B";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            RefreshCaseKpis();
        }

        // Heavy-tailed crash distribution with subtle house edge
        double u = Math.Max(0.0001, _caseRng.NextDouble());
        _crashTargetPoint = _caseRng.NextDouble() < 0.045
            ? 1.00
            : Math.Clamp(Math.Round(0.95 / u, 2), 1.02, 50.0);

        _crashActiveWager = wager;
        _crashCashedOut = false;
        _crashLastTickBucket = 0;
        CrashCurrentMultiplier = 1.00;
        CrashMultiplierDisplay = "1.00×";
        CrashMultiplierColorHex = "#4ADE80";
        CrashCashOutButtonLabel = $"💰 CASH OUT (${wager:N2})";
        CrashChartPoints = new PointCollection([new Point(14, 196)]);
        CrashDotX = 8.0;
        CrashDotY = 190.0;
        IsCrashRunning = true;
        CrashCanCashOut = true;
        CrashStatusHeadline = $"🚀 Launched with ${wager:N2}! Hold for higher multiplier or Cash Out anytime!";
        CrashStatusColorHex = "#38BDF8";
        _caseAudio.PlayUnlock();

        _crashStopwatch.Restart();
        if (!_isCrashRenderHooked)
        {
            CompositionTarget.Rendering += OnCrashRenderFrame;
            _isCrashRenderHooked = true;
        }
    }

    [RelayCommand]
    private void CashOutCrash()
    {
        if (!IsCrashRunning || _crashCashedOut)
            return;

        _crashCashedOut = true;
        CrashCanCashOut = false;
        double lockedMult = CrashCurrentMultiplier;
        double payout = Math.Round(_crashActiveWager * lockedMult * GetMinigamePayoutMultiplier() * _rpgUpgrades.CrashHiLoMultiplier, 2);
        double net = Math.Round(payout - _crashActiveWager, 2);

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);

        CrashStatusHeadline = $"💰 CASHED OUT at {lockedMult:0.00}×! Won ${payout:N2} (Net +${net:N2})!";
        CrashStatusColorHex = "#4ADE80";
        _caseAudio.PlaySlotWin();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    private void OnCrashRenderFrame(object? sender, EventArgs e)
    {
        double elapsed = _crashStopwatch.Elapsed.TotalSeconds;
        // Smooth exponential climb: 1.00x at t=0, ~2.0x at ~3.8s, ~5.0x at ~8.9s, ~15x at ~15s
        double mult = Math.Round(Math.Exp(0.182 * elapsed), 2);

        if (mult >= _crashTargetPoint)
        {
            mult = _crashTargetPoint;
            StopCrashRenderLoop();
            IsCrashRunning = false;
            CrashCanCashOut = false;
            CrashCurrentMultiplier = mult;
            CrashMultiplierDisplay = $"💥 {mult:0.00}×";
            CrashMultiplierColorHex = "#EF4444";

            string pillColor = mult >= 5.0 ? "#A855F7" : (mult >= 2.0 ? "#16A34A" : "#DC2626");
            CrashHistory.Insert(0, new CrashHistoryPillVm($"{mult:0.00}×", pillColor));
            while (CrashHistory.Count > 12)
                CrashHistory.RemoveAt(CrashHistory.Count - 1);

            if (!_crashCashedOut)
            {
                CrashStatusHeadline = $"💥 CRASHED at {mult:0.00}×! Lost ${_crashActiveWager:N2}.";
                CrashStatusColorHex = "#F87171";
                _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
                SaveCaseSimState();
            }
            return;
        }

        CrashCurrentMultiplier = mult;
        CrashMultiplierDisplay = $"{mult:0.00}×";
        CrashMultiplierColorHex = mult >= 5.0 ? "#F472B6" : (mult >= 2.0 ? "#FFD700" : "#4ADE80");

        if (!_crashCashedOut)
        {
            double livePayout = Math.Round(_crashActiveWager * mult * GetMinigamePayoutMultiplier(), 2);
            CrashCashOutButtonLabel = $"💰 CASH OUT (${livePayout:N2})";
        }

        // Rebuild smooth chart polyline (440x208 canvas)
        const double chartW = 420.0;
        const double chartH = 184.0;
        double maxT = Math.Max(6.0, elapsed * 1.12);
        double maxM = Math.Max(2.2, mult * 1.15);

        var pts = new PointCollection(36);
        int samples = 34;
        double lastX = 14.0, lastY = 196.0;
        for (int i = 0; i <= samples; i++)
        {
            double st = elapsed * (i / (double)samples);
            double sm = Math.Exp(0.182 * st);
            double px = 14.0 + (st / maxT) * chartW;
            double py = 196.0 - ((sm - 1.0) / (maxM - 1.0)) * chartH;
            py = Math.Clamp(py, 12.0, 196.0);
            pts.Add(new Point(px, py));
            lastX = px;
            lastY = py;
        }
        pts.Freeze();
        CrashChartPoints = pts;
        CrashDotX = Math.Round(lastX - 6.0, 1);
        CrashDotY = Math.Round(lastY - 6.0, 1);

        int bucket = (int)Math.Floor(mult * 4.0);
        if (bucket != _crashLastTickBucket)
        {
            _crashLastTickBucket = bucket;
            _caseAudio.PlayReelTick();
        }
    }

    private void StopCrashRenderLoop()
    {
        if (_isCrashRenderHooked)
        {
            CompositionTarget.Rendering -= OnCrashRenderFrame;
            _isCrashRenderHooked = false;
        }
        _crashStopwatch.Stop();
    }

    // =========================================================================
    // 2. LIVE CRYPTO MARKET MINIGAME (Volatile Coins — Buy, Hold & Watch!)
    // =========================================================================
    [ObservableProperty] private bool _isCryptoViewActive;
    [ObservableProperty] private CryptoCoinVm? _selectedCryptoCoin;
    [ObservableProperty] private PointCollection _cryptoChartPoints = new();
    [ObservableProperty] private string _cryptoChartStrokeHex = "#4ADE80";
    [ObservableProperty] private string _cryptoHeadline = "Live Market — Prices update every second! Buy dips, watch for pumps & sell before a rug-pull!";
    [ObservableProperty] private string _cryptoHeadlineColorHex = "#38BDF8";
    [ObservableProperty] private string _cryptoPortfolioSummary = "Total Crypto Holdings: $0.00";

    public ObservableCollection<CryptoCoinVm> CryptoCoins { get; } = [];
    private System.Windows.Threading.DispatcherTimer? _cryptoTimer;
    private bool _cryptoInitialized;

    private void EnsureCryptoMarketInitialized()
    {
        if (_cryptoInitialized)
            return;
        _cryptoInitialized = true;

        var defs = new (string Ticker, string Name, double StartPrice, double Vol)[]
        {
            ("$WRC", "WraeclastCoin", 120.00, 0.055),
            ("$MIR", "MirrorToken", 850.00, 0.075),
            ("$VDOG", "VaalDoge (Meme)", 4.20, 0.135),
            ("$CETH", "ChaosEther", 42.50, 0.085)
        };

        foreach (var d in defs)
        {
            var coin = new CryptoCoinVm { Ticker = d.Ticker, Name = d.Name, Volatility = d.Vol, CurrentPrice = d.StartPrice };
            double p = d.StartPrice;
            for (int i = 0; i < 32; i++)
            {
                p = Math.Max(0.10, Math.Round(p * (1.0 + (_caseRng.NextDouble() - 0.5) * d.Vol), 2));
                coin.PriceHistory.Add(p);
            }
            coin.CurrentPrice = p;
            coin.PriceDisplay = $"${p:N2}";
            CryptoCoins.Add(coin);
        }

        SelectedCryptoCoin = CryptoCoins[0];
        RefreshCryptoChart();

        _cryptoTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(850) };
        _cryptoTimer.Tick += (_, _) => TickCryptoMarket();
        _cryptoTimer.Start();
    }

    partial void OnSelectedCryptoCoinChanged(CryptoCoinVm? value) => RefreshCryptoChart();

    private void TickCryptoMarket()
    {
        // Only animate when user is watching Crypto OR actively holding coins
        bool hasHoldings = CryptoCoins.Any(c => c.OwnedUnits > 0.0001);
        if (!IsCryptoViewActive && !hasHoldings)
            return;

        double totalVal = 0;
        foreach (var coin in CryptoCoins)
        {
            double prev = coin.CurrentPrice;
            double shock = (_caseRng.NextDouble() - 0.5) * 2.0 * coin.Volatility;
            // Occasional dramatic pump (+15%..+38%) or flash crash (-15%..-34%)!
            double eventRoll = _caseRng.NextDouble();
            if (eventRoll < 0.045)
                shock += 0.16 + _caseRng.NextDouble() * 0.22;
            else if (eventRoll < 0.092)
                shock -= 0.15 + _caseRng.NextDouble() * 0.20;

            double next = Math.Max(0.08, Math.Round(prev * (1.0 + shock), 2));
            double pct = prev > 0 ? ((next - prev) / prev) * 100.0 : 0.0;

            coin.CurrentPrice = next;
            coin.PriceDisplay = $"${next:N2}";
            coin.ChangeDisplay = pct >= 0 ? $"+{pct:0.0}%" : $"{pct:0.0}%";
            coin.ChangeColorHex = pct >= 0 ? "#4ADE80" : "#F87171";

            coin.PriceHistory.Add(next);
            while (coin.PriceHistory.Count > 36)
                coin.PriceHistory.RemoveAt(0);

            double val = Math.Round(coin.OwnedUnits * next, 2);
            totalVal += val;
            coin.HoldingsDisplay = $"{coin.OwnedUnits:0.###} {coin.Ticker} (${val:N2})";
            if (coin.OwnedUnits > 0.0001)
            {
                double costBasis = coin.OwnedUnits * coin.AvgBuyPrice;
                double pnl = Math.Round(val - costBasis, 2);
                coin.PnlDisplay = pnl >= 0 ? $"+${pnl:N2}" : $"-${Math.Abs(pnl):N2}";
                coin.PnlColorHex = pnl >= 0 ? "#4ADE80" : "#F87171";
            }
            else
            {
                coin.PnlDisplay = "$0.00";
                coin.PnlColorHex = "#94A3B8";
            }
        }

        CryptoPortfolioSummary = $"Total Crypto Holdings: ${totalVal:N2}";
        if (IsCryptoViewActive)
            RefreshCryptoChart();
    }

    private void RefreshCryptoChart()
    {
        var coin = SelectedCryptoCoin;
        if (coin is null || coin.PriceHistory.Count < 2)
            return;

        double min = coin.PriceHistory.Min();
        double max = coin.PriceHistory.Max();
        double span = Math.Max(0.01, max - min);
        const double w = 440.0;
        const double h = 150.0;

        var pts = new PointCollection(coin.PriceHistory.Count);
        for (int i = 0; i < coin.PriceHistory.Count; i++)
        {
            double x = 10.0 + (i / (double)(coin.PriceHistory.Count - 1)) * w;
            double y = 165.0 - ((coin.PriceHistory[i] - min) / span) * h;
            pts.Add(new Point(x, y));
        }
        pts.Freeze();
        CryptoChartPoints = pts;
        CryptoChartStrokeHex = coin.PriceHistory[^1] >= coin.PriceHistory[0] ? "#4ADE80" : "#F87171";
    }

    [RelayCommand]
    private void BuyCrypto(string? amountSpec)
    {
        var coin = SelectedCryptoCoin;
        if (coin is null || coin.CurrentPrice <= 0) return;

        double spend = amountSpec switch
        {
            "25%" => Math.Round(_walletBalanceUsd * 0.25, 2),
            "Max" => Math.Round(_walletBalanceUsd, 2),
            _ => double.TryParse(amountSpec, out double v) ? v : 50.0
        };

        if (spend < 1.0)
        {
            CryptoHeadline = "Wallet too low to buy ($1.00 minimum).";
            CryptoHeadlineColorHex = "#F87171";
            return;
        }
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < spend)
        {
            CryptoHeadline = $"Need ${spend:N2} in Wallet to buy {coin.Ticker}.";
            CryptoHeadlineColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - spend), 2);

        double newUnits = spend / coin.CurrentPrice;
        double oldCost = coin.OwnedUnits * coin.AvgBuyPrice;
        coin.OwnedUnits += newUnits;
        coin.AvgBuyPrice = (oldCost + spend) / coin.OwnedUnits;

        CryptoHeadline = $"Bought {newUnits:0.###} {coin.Ticker} @ ${coin.CurrentPrice:N2} (${spend:N2})!";
        CryptoHeadlineColorHex = "#4ADE80";
        _caseAudio.PlayUnlock();
        RefreshCaseKpis();
        TickCryptoMarket();
        SaveCaseSimState();
    }

    [RelayCommand]
    private void SellCrypto(string? fractionSpec)
    {
        var coin = SelectedCryptoCoin;
        if (coin is null || coin.OwnedUnits <= 0.0001)
        {
            CryptoHeadline = $"You don't own any {coin?.Ticker ?? "coins"} to sell.";
            CryptoHeadlineColorHex = "#F87171";
            return;
        }

        double frac = fractionSpec switch
        {
            "25%" => 0.25,
            "50%" => 0.50,
            _ => 1.0
        };

        double unitsToSell = coin.OwnedUnits * frac;
        double proceeds = Math.Round(unitsToSell * coin.CurrentPrice, 2);
        double costBasis = unitsToSell * coin.AvgBuyPrice;
        double pnl = Math.Round(proceeds - costBasis, 2);

        coin.OwnedUnits = frac >= 0.999 ? 0.0 : Math.Max(0.0, coin.OwnedUnits - unitsToSell);
        if (coin.OwnedUnits <= 0.0001)
        {
            coin.OwnedUnits = 0;
            coin.AvgBuyPrice = 0;
        }

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(_walletBalanceUsd + proceeds, 2);

        CryptoHeadline = pnl >= 0
            ? $"Sold {unitsToSell:0.###} {coin.Ticker} for ${proceeds:N2} (Profit +${pnl:N2})!"
            : $"Sold {unitsToSell:0.###} {coin.Ticker} for ${proceeds:N2} (Loss -${Math.Abs(pnl):N2}).";
        CryptoHeadlineColorHex = pnl >= 0 ? "#4ADE80" : "#F87171";
        if (pnl >= 0) _caseAudio.PlaySlotWin();
        RefreshCaseKpis();
        TickCryptoMarket();
        SaveCaseSimState();
    }

    // =========================================================================
    // 3. ANIMATED SCRATCH CARD MINIGAME (3x3 Foil Scratch-Off!)
    // =========================================================================
    [ObservableProperty] private bool _isScratchViewActive;
    [ObservableProperty] private string _scratchCustomAmountText = "25";
    [ObservableProperty] private bool _hasActiveScratchCard;
    [ObservableProperty] private string _scratchResultHeadline = "Enter ANY custom wager for a foil Scratch Card — Match 3 symbols to win up to 50×!";
    [ObservableProperty] private string _scratchResultColorHex = "#64748B";

    public ObservableCollection<ScratchTileVm> ScratchTiles { get; } = [];
    private double _activeScratchCost;
    private bool _scratchCardResolved;

    [RelayCommand]
    private void SetScratchAmountPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset)) return;
        if (preset == "Half")
            ScratchCustomAmountText = Math.Max(1, Math.Round(_walletBalanceUsd / 2.0, 2)).ToString("0.##");
        else if (preset == "AllIn")
            ScratchCustomAmountText = Math.Max(1, Math.Round(_walletBalanceUsd, 2)).ToString("0.##");
        else
            ScratchCustomAmountText = preset;
    }

    private void EnsureScratchBoardInitialized()
    {
        if (ScratchTiles.Count == 9)
            return;
        ScratchTiles.Clear();
        for (int i = 0; i < 9; i++)
            ScratchTiles.Add(new ScratchTileVm { Index = i });
    }

    [RelayCommand]
    private void BuyScratchCard()
    {
        EnsureScratchBoardInitialized();
        if (!double.TryParse(ScratchCustomAmountText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double cost) || cost < 1.0)
        {
            ScratchResultHeadline = "Enter a valid custom Scratch Card amount ($1.00 minimum).";
            ScratchResultColorHex = "#EB4B4B";
            return;
        }
        cost = Math.Round(cost, 2);

        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < cost)
        {
            ScratchResultHeadline = $"Need ${cost:N2} in Wallet to buy this Scratch Card.";
            ScratchResultColorHex = "#EB4B4B";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - cost), 2);
            RefreshCaseKpis();
        }

        _activeScratchCost = cost;
        _scratchCardResolved = false;
        HasActiveScratchCard = true;

        var symbols = new (string Sym, string Label, double Mult, string Hex)[]
        {
            ("💎", "50×", 50.0, "#38E8FF"),
            ("👑", "15×", 15.0, "#FFD700"),
            ("🔥", "6×", 6.0, "#F97316"),
            ("⚡", "3×", 3.0, "#A855F7"),
            ("🍀", "2×", 2.0, "#4ADE80"),
            ("🪙", "1.2×", 1.2, "#FACC15"),
            ("💀", "0×", 0.0, "#64748B")
        };

        // Determine outcome cleanly (~34% win rate across tiers)
        double r = _caseRng.NextDouble();
        int winSymIdx = r < 0.008 ? 0
            : r < 0.032 ? 1
            : r < 0.085 ? 2
            : r < 0.175 ? 3
            : r < 0.275 ? 4
            : r < 0.355 ? 5
            : -1;

        var pool = new List<int>(9);
        if (winSymIdx >= 0)
        {
            pool.Add(winSymIdx);
            pool.Add(winSymIdx);
            pool.Add(winSymIdx);
            var counts = new Dictionary<int, int> { [winSymIdx] = 3 };
            while (pool.Count < 9)
            {
                int pick = _caseRng.Next(symbols.Length);
                if (pick == winSymIdx) continue;
                counts.TryGetValue(pick, out int c);
                if (c >= 2) continue;
                counts[pick] = c + 1;
                pool.Add(pick);
            }
        }
        else
        {
            var counts = new Dictionary<int, int>();
            while (pool.Count < 9)
            {
                int pick = _caseRng.Next(symbols.Length);
                counts.TryGetValue(pick, out int c);
                if (c >= 2) continue;
                counts[pick] = c + 1;
                pool.Add(pick);
            }
        }

        // Fisher-Yates shuffle
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = _caseRng.Next(i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }

        for (int i = 0; i < 9; i++)
        {
            var s = symbols[pool[i]];
            var t = ScratchTiles[i];
            t.HiddenSymbol = s.Sym;
            t.HiddenLabel = s.Label;
            t.HiddenMultiplier = s.Mult;
            t.HiddenColorHex = s.Hex;
            t.IsScratched = false;
            t.DisplaySymbol = "✦";
            t.DisplayLabel = "SCRATCH";
            t.TileBgHex = "#2A2438";
            t.TileBorderHex = "#D4AF37";
            t.TileScale = 1.0;
        }

        ScratchResultHeadline = $"✨ ${cost:N2} Foil Scratch Card ready! Click tiles to scratch off the foil (match 3 to win)!";
        ScratchResultColorHex = "#FFD700";
        _caseAudio.PlayUnlock();
    }

    [RelayCommand]
    private void ScratchTile(ScratchTileVm? tile)
    {
        if (tile is null || !HasActiveScratchCard || tile.IsScratched)
            return;

        RevealSingleScratchTile(tile);
        if (ScratchTiles.All(t => t.IsScratched))
            ResolveScratchCard();
    }

    [RelayCommand]
    private async Task ScratchAllTilesAsync()
    {
        if (!HasActiveScratchCard || _scratchCardResolved)
            return;

        foreach (var tile in ScratchTiles.Where(t => !t.IsScratched).ToList())
        {
            RevealSingleScratchTile(tile);
            await Task.Delay(75);
        }

        ResolveScratchCard();
    }

    private void RevealSingleScratchTile(ScratchTileVm tile)
    {
        tile.IsScratched = true;
        tile.DisplaySymbol = tile.HiddenSymbol;
        tile.DisplayLabel = tile.HiddenLabel;
        tile.TileBgHex = "#141824";
        tile.TileBorderHex = tile.HiddenColorHex;
        tile.TileScale = 1.06;
        _caseAudio.PlayReelTick();
    }

    private void ResolveScratchCard()
    {
        if (_scratchCardResolved)
            return;
        _scratchCardResolved = true;

        var winningGroup = ScratchTiles
            .Where(t => t.HiddenMultiplier > 0)
            .GroupBy(t => t.HiddenSymbol)
            .FirstOrDefault(g => g.Count() >= 3);

        if (winningGroup is not null)
        {
            var rep = winningGroup.First();
            double payout = Math.Round(_activeScratchCost * rep.HiddenMultiplier * GetMinigamePayoutMultiplier() * _rpgUpgrades.CryptoScratchMultiplier, 2);
            if (!IsDevInfiniteMoneyActive)
                _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);

            ScratchResultHeadline = $"🎉 MATCHED 3× {rep.HiddenSymbol} ({rep.HiddenLabel})! Won ${payout:N2}!";
            ScratchResultColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else
        {
            ScratchResultHeadline = $"No 3-of-a-kind match this card. Buy another to try again!";
            ScratchResultColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // =========================================================================
    // 4. HIGHER / LOWER CARD MINIGAME (Escalating Streak Multiplier — Guess Wrong = Lose All!)
    // =========================================================================
    [ObservableProperty] private bool _isHiLoViewActive;
    [ObservableProperty] private string _hiLoWagerText = "25";
    [ObservableProperty] private bool _isHiLoRoundActive;
    [ObservableProperty] private bool _hiLoCanCashOut;
    [ObservableProperty] private string _hiLoCurrentCardRank = "A";
    [ObservableProperty] private string _hiLoCurrentCardSuit = "♠";
    [ObservableProperty] private string _hiLoCurrentCardColorHex = "#E2E8F0";
    [ObservableProperty] private double _hiLoCurrentMultiplier = 1.0;
    [ObservableProperty] private string _hiLoMultiplierDisplay = "1.00×";
    [ObservableProperty] private string _hiLoCashOutLabel = "💰 CASH OUT";
    [ObservableProperty] private string _hiLoStreakBadge = "Streak: 0 / 3";
    [ObservableProperty] private string _hiLoMaxStreakLabel = "Max Streak: 3 (Upgrade for +1!)";
    [ObservableProperty] private string _hiLoStreakUpgradeLabel = "⬆ +1 Max Streak (45% Wallet: $0.00)";
    [ObservableProperty] private string _hiLoStatusHeadline = "Deal a card and guess Higher or Lower! Max streak starts at 3 — upgrade to go higher!";
    [ObservableProperty] private string _hiLoStatusColorHex = "#64748B";
    [ObservableProperty] private double _hiLoCardScale = 1.0;

    public ObservableCollection<string> HiLoCardHistory { get; } = [];

    private int _hiLoCurrentValue = 7;
    private double _hiLoActiveWager;
    private int _hiLoStreak;
    private int _hiLoMaxStreakBonus;
    public int HiLoMaxStreak => 3 + _hiLoMaxStreakBonus;

    private void RefreshHiLoStreakUpgradeUi()
    {
        double cost = Math.Round(Math.Max(0, _walletBalanceUsd * 0.45), 2);
        string costStr = cost >= 1e15 ? ProfileTitleDefinition.FormatCompactUsd(cost) : $"${cost:N2}";
        HiLoMaxStreakLabel = $"Max Streak Limit: {HiLoMaxStreak} (+{_hiLoMaxStreakBonus} upgraded · Uncapped)";
        HiLoStreakUpgradeLabel = $"⬆ +1 Max Streak (45% Wallet: {costStr})";
        HiLoStreakBadge = _hiLoStreak > 0
            ? $"🔥 Streak: {_hiLoStreak} / {HiLoMaxStreak}"
            : $"Streak: 0 / {HiLoMaxStreak}";
    }

    [RelayCommand]
    private void BuyHiLoStreakUpgrade()
    {
        double cost = Math.Round(Math.Max(0, _walletBalanceUsd * 0.45), 2);
        if (!IsDevInfiniteMoneyActive)
        {
            if (cost < 1.00 || _walletBalanceUsd + 0.001 < cost)
            {
                HiLoStatusHeadline = "Need at least $2.23 in Wallet to buy +1 Max Streak (minimum $1.00 upgrade cost).";
                HiLoStatusColorHex = "#F87171";
                return;
            }
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - cost), 2);
        }

        _hiLoMaxStreakBonus++;
        string costStr = cost >= 1e15 ? ProfileTitleDefinition.FormatCompactUsd(cost) : $"${cost:N2}";
        HiLoStatusHeadline = $"⬆ Max Streak upgraded to {HiLoMaxStreak}! (Paid {costStr} = 45% of Wallet · No cap!)";
        HiLoStatusColorHex = "#FACC15";
        _caseAudio.PlaySlotWin();
        RefreshHiLoStreakUpgradeUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    private static (string Rank, string Suit, string Hex) FormatPlayingCard(int val, int suitIdx)
    {
        string rank = val switch
        {
            1 => "A",
            11 => "J",
            12 => "Q",
            13 => "K",
            _ => val.ToString()
        };
        string[] suits = ["♠", "♥", "♦", "♣"];
        string suit = suits[suitIdx % 4];
        string hex = (suitIdx % 4 == 1 || suitIdx % 4 == 2) ? "#EF4444" : "#F8FAFC";
        return (rank, suit, hex);
    }

    [RelayCommand]
    private void SetHiLoWagerPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset)) return;
        if (preset == "Half")
            HiLoWagerText = Math.Max(1, Math.Round(_walletBalanceUsd / 2.0, 2)).ToString("0.##");
        else if (preset == "AllIn")
            HiLoWagerText = Math.Max(1, Math.Round(_walletBalanceUsd, 2)).ToString("0.##");
        else
            HiLoWagerText = preset;
    }

    [RelayCommand]
    private void StartHiLoRound()
    {
        if (IsHiLoRoundActive)
            return;

        if (!double.TryParse(HiLoWagerText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double wager) || wager < 1.0)
        {
            HiLoStatusHeadline = "Enter a valid wager ($1.00 minimum).";
            HiLoStatusColorHex = "#EB4B4B";
            return;
        }

        wager = Math.Round(wager, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            HiLoStatusHeadline = $"Insufficient Wallet Balance (Need ${wager:N2}, Have ${_walletBalanceUsd:N2}).";
            HiLoStatusColorHex = "#EB4B4B";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            RefreshCaseKpis();
        }

        _hiLoActiveWager = wager;
        _hiLoStreak = 0;
        _hiLoCurrentValue = _caseRng.Next(1, 14);
        var (rank, suit, hex) = FormatPlayingCard(_hiLoCurrentValue, _caseRng.Next(4));

        HiLoCurrentCardRank = rank;
        HiLoCurrentCardSuit = suit;
        HiLoCurrentCardColorHex = hex;
        HiLoCurrentMultiplier = 1.0;
        HiLoMultiplierDisplay = "1.00×";
        HiLoStreakBadge = $"Streak: 0 / {HiLoMaxStreak}";
        HiLoCashOutLabel = $"💰 CASH OUT (${wager:N2})";
        HiLoCardHistory.Clear();
        HiLoCardHistory.Add($"{rank}{suit}");
        IsHiLoRoundActive = true;
        HiLoCanCashOut = false;
        HiLoStatusHeadline = $"Dealt {rank}{suit} (A=1, K=13). Will the next card be HIGHER or LOWER?";
        HiLoStatusColorHex = "#38BDF8";
        _caseAudio.PlayUnlock();
    }

    [RelayCommand]
    private async Task GuessHiLoAsync(string? direction)
    {
        if (!IsHiLoRoundActive || string.IsNullOrWhiteSpace(direction))
            return;

        if (_hiLoStreak >= HiLoMaxStreak)
        {
            HiLoStatusHeadline = $"🔒 Streak Limit Reached ({_hiLoStreak}/{HiLoMaxStreak})! Cash Out now or buy +1 Max Streak (45% Wallet) to push higher!";
            HiLoStatusColorHex = "#FACC15";
            return;
        }

        bool guessedHigher = direction.Equals("Higher", StringComparison.OrdinalIgnoreCase);

        // Quick flip pop animation
        HiLoCardScale = 0.86;
        _caseAudio.PlayReelTick();
        await Task.Delay(95);

        int prevVal = _hiLoCurrentValue;
        int nextVal = _caseRng.Next(1, 14);
        var (rank, suit, hex) = FormatPlayingCard(nextVal, _caseRng.Next(4));

        _hiLoCurrentValue = nextVal;
        HiLoCurrentCardRank = rank;
        HiLoCurrentCardSuit = suit;
        HiLoCurrentCardColorHex = hex;
        HiLoCardScale = 1.08;
        HiLoCardHistory.Add($"{rank}{suit}");
        while (HiLoCardHistory.Count > 12)
            HiLoCardHistory.RemoveAt(0);

        await Task.Delay(90);
        HiLoCardScale = 1.0;

        if (nextVal == prevVal)
        {
            HiLoStatusHeadline = $"TIE ({rank}{suit})! Streak preserved at {_hiLoStreak} ({HiLoCurrentMultiplier:0.00}×) — guess again!";
            HiLoStatusColorHex = "#FACC15";
            return;
        }

        bool correct = guessedHigher ? (nextVal > prevVal) : (nextVal < prevVal);
        if (correct)
        {
            _hiLoStreak++;
            // Escalating multiplier each guess in a row (harder guesses scale even faster!)
            int favorable = guessedHigher ? (13 - prevVal) : (prevVal - 1);
            double stepFactor = Math.Clamp(12.2 / Math.Max(1, favorable), 1.22, 2.85);
            HiLoCurrentMultiplier = Math.Round(HiLoCurrentMultiplier * stepFactor, 2);
            HiLoMultiplierDisplay = $"{HiLoCurrentMultiplier:0.00}×";
            HiLoStreakBadge = $"🔥 Streak: {_hiLoStreak} / {HiLoMaxStreak}";
            double cashVal = Math.Round(_hiLoActiveWager * HiLoCurrentMultiplier * GetMinigamePayoutMultiplier(), 2);
            HiLoCashOutLabel = $"💰 CASH OUT (${cashVal:N2})";
            HiLoCanCashOut = true;
            HiLoStatusHeadline = _hiLoStreak >= HiLoMaxStreak
                ? $"🏆 MAX STREAK REACHED ({_hiLoStreak}/{HiLoMaxStreak})! Drew {rank}{suit} → {HiLoCurrentMultiplier:0.00}× (${cashVal:N2})! Cash Out or Upgrade Max Streak!"
                : $"✓ CORRECT! Drew {rank}{suit} → {HiLoCurrentMultiplier:0.00}× (${cashVal:N2})! Keep going or Cash Out!";
            HiLoStatusColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else
        {
            IsHiLoRoundActive = false;
            HiLoCanCashOut = false;
            HiLoStatusHeadline = $"💥 BUST! Drew {rank}{suit} — lost entire ${_hiLoActiveWager:N2} stake (Streak ended at {_hiLoStreak}).";
            HiLoStatusColorHex = "#F87171";
            HiLoCurrentMultiplier = 0.0;
            HiLoMultiplierDisplay = "0.00×";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
            SaveCaseSimState();
        }
    }

    [RelayCommand]
    private void CashOutHiLo()
    {
        if (!IsHiLoRoundActive || !HiLoCanCashOut)
            return;

        double payout = Math.Round(_hiLoActiveWager * HiLoCurrentMultiplier * GetMinigamePayoutMultiplier() * _rpgUpgrades.CrashHiLoMultiplier, 2);
        double net = Math.Round(payout - _hiLoActiveWager, 2);
        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);

        IsHiLoRoundActive = false;
        HiLoCanCashOut = false;
        HiLoStatusHeadline = $"💰 CASHED OUT at {HiLoCurrentMultiplier:0.00}× ({_hiLoStreak} in a row)! Won ${payout:N2} (Net +${net:N2})!";
        HiLoStatusColorHex = "#4ADE80";
        _caseAudio.PlaySlotWin();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    // =========================================================================
    // 5. ENDGAME MONEY-SINK MINIGAME: THE VAAL SINGULARITY (Extreme Risk / Massive Rewards!)
    // =========================================================================
    [ObservableProperty] private bool _isSingularityViewActive;
    [ObservableProperty] private string _selectedSingularityTier = "Tier I — Mirror Forge ($100,000 · Up to 25×)";
    [ObservableProperty] private bool _isSingularitySpinning;
    [ObservableProperty] private double _singularityOuterAngle;
    [ObservableProperty] private double _singularityInnerAngle;
    [ObservableProperty] private double _singularityCoreScale = 1.0;
    [ObservableProperty] private string _singularityCoreColorHex = "#A855F7";
    [ObservableProperty] private string _singularityCoreText = "VOID";
    [ObservableProperty] private string _singularityHeadline = "ENDGAME MONEY SINK — Sacrifice massive wealth into the Vaal Singularity for a shot at 10×–250× Supernova payouts!";
    [ObservableProperty] private string _singularityHeadlineColorHex = "#A855F7";
    [ObservableProperty] private string _singularityStatsBadge = "Total Sacrificed: $0.00 · Biggest Supernova: $0.00";

    public IReadOnlyList<string> SingularityTiers { get; } =
    [
        "Tier I — Mirror Forge ($100,000 · Up to 25×)",
        "Tier II — Void Crucible ($1,000,000 · Up to 50×)",
        "Tier III — Celestial Singularity ($25,000,000 · Up to 100×)",
        "Tier IV — Omnipotent Breach ($250,000,000 · Up to 250×)",
        "ALL-IN SINGULARITY (Entire Wallet · Up to 100×)"
    ];

    private readonly Stopwatch _singularityStopwatch = new();
    private bool _isSingularityRenderHooked;
    private double _singularityStaked;
    private double _singularityMaxMult;
    private double _singularityTotalBurned;
    private double _singularityBiggestWin;
    private int _singularityLastTick;

    [RelayCommand]
    private void TriggerVaalSingularity()
    {
        if (IsSingularitySpinning)
            return;

        (double cost, double maxMult) = SelectedSingularityTier switch
        {
            var s when s.StartsWith("Tier I") => (100_000.0, 25.0),
            var s when s.StartsWith("Tier II") => (1_000_000.0, 50.0),
            var s when s.StartsWith("Tier III") => (25_000_000.0, 100.0),
            var s when s.StartsWith("Tier IV") => (250_000_000.0, 250.0),
            _ => (Math.Round(_walletBalanceUsd, 2), 100.0)
        };

        if (cost < 10_000.0)
        {
            SingularityHeadline = "ALL-IN Singularity requires at least $10,000 in your Wallet!";
            SingularityHeadlineColorHex = "#EB4B4B";
            return;
        }

        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < cost)
        {
            SingularityHeadline = $"Insufficient Wallet Balance (Need ${cost:N2}, Have ${_walletBalanceUsd:N2}).";
            SingularityHeadlineColorHex = "#EB4B4B";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - cost), 2);
            RefreshCaseKpis();
        }

        _singularityStaked = cost;
        _singularityMaxMult = maxMult;
        _singularityTotalBurned += cost;
        _singularityLastTick = -1;
        IsSingularitySpinning = true;
        _caseAudio.PlayModifierCharge();
        SingularityCoreColorHex = "#F472B6";
        SingularityCoreText = "CHARGING";
        SingularityHeadline = $"⚡ Sacrificed ${cost:N2} into the Vaal Singularity... Stabilizing event horizon...";
        SingularityHeadlineColorHex = "#C084FC";

        _singularityStopwatch.Restart();
        if (!_isSingularityRenderHooked)
        {
            CompositionTarget.Rendering += OnSingularityRenderFrame;
            _isSingularityRenderHooked = true;
        }
    }

    private void OnSingularityRenderFrame(object? sender, EventArgs e)
    {
        const double duration = 2.85;
        double elapsed = _singularityStopwatch.Elapsed.TotalSeconds;
        double t = Math.Clamp(elapsed / duration, 0.0, 1.0);

        double accel = 1.0 + t * t * 14.0;
        SingularityOuterAngle = (SingularityOuterAngle + accel * 3.2) % 360.0;
        SingularityInnerAngle = (SingularityInnerAngle - accel * 5.2) % 360.0;
        SingularityCoreScale = 1.0 + Math.Sin(elapsed * (8.0 + t * 34.0)) * (0.09 + t * 0.23);

        int tick = (int)Math.Floor(elapsed * (4.0 + t * 8.0));
        if (tick != _singularityLastTick && t < 0.96)
        {
            _singularityLastTick = tick;
            _caseAudio.PlayReelTick();
        }

        if (t >= 1.0)
        {
            StopSingularityRenderLoop();
            IsSingularitySpinning = false;
            SingularityCoreScale = 1.0;
            ResolveSingularity();
        }
    }

    private void ResolveSingularity()
    {
        // Extreme high-risk endgame sink: ~77% total collapse (0x), ~12% minor salvage (0.25x), ~11% MASSIVE SUPERNOVA (4x up to maxMult!)
        double r = _caseRng.NextDouble();
        double mult;
        string label;
        if (r < 0.004)
        {
            mult = _singularityMaxMult;
            label = $"🌌 MYTHIC SUPERNOVA ({mult:0}×)!!";
            SingularityCoreColorHex = "#FFD700";
            SingularityCoreText = $"{mult:0}×";
        }
        else if (r < 0.018)
        {
            mult = Math.Round(_singularityMaxMult * 0.40, 0);
            label = $"🔥 HYPERNOVA ERUPTION ({mult:0}×)!";
            SingularityCoreColorHex = "#FF1E56";
            SingularityCoreText = $"{mult:0}×";
        }
        else if (r < 0.055)
        {
            mult = Math.Max(5.0, Math.Round(_singularityMaxMult * 0.18, 0));
            label = $"⚡ SOLAR FLARE ({mult:0}×)!";
            SingularityCoreColorHex = "#38E8FF";
            SingularityCoreText = $"{mult:0}×";
        }
        else if (r < 0.115)
        {
            mult = 3.0;
            label = "✨ VOID RESONANCE (3×)!";
            SingularityCoreColorHex = "#4ADE80";
            SingularityCoreText = "3×";
        }
        else if (r < 0.235)
        {
            mult = 0.25;
            label = "💨 PARTIAL SALVAGE (0.25×)";
            SingularityCoreColorHex = "#FACC15";
            SingularityCoreText = "0.25×";
        }
        else
        {
            mult = 0.0;
            label = "💀 SINGULARITY COLLAPSED — CONSUMED BY THE VOID";
            SingularityCoreColorHex = "#EF4444";
            SingularityCoreText = "VOID";
        }

        double payout = mult > 0 ? Math.Round(_singularityStaked * mult * (mult >= 1.0 ? GetMinigamePayoutMultiplier() * _rpgUpgrades.DiceSingularityMultiplier : 1.0), 2) : 0.0;
        if (mult >= 3.0) _caseAudio.PlaySingularityImpact();
        if (payout > 0 && !IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);

        if (payout > _singularityBiggestWin)
            _singularityBiggestWin = payout;

        SingularityStatsBadge = $"Total Sacrificed: ${_singularityTotalBurned:N2} · Biggest Supernova: ${_singularityBiggestWin:N2}";

        if (mult >= 1.0)
        {
            SingularityHeadline = $"{label} Won ${payout:N2} from ${_singularityStaked:N2}!";
            SingularityHeadlineColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else if (mult > 0)
        {
            SingularityHeadline = $"{label} — Recovered ${payout:N2} out of ${_singularityStaked:N2}.";
            SingularityHeadlineColorHex = "#FACC15";
        }
        else
        {
            SingularityHeadline = $"{label} — ${_singularityStaked:N2} vaporized forever.";
            SingularityHeadlineColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        RefreshCaseKpis();
        SaveCaseSimState();
    }

    private void StopSingularityRenderLoop()
    {
        if (_isSingularityRenderHooked)
        {
            CompositionTarget.Rendering -= OnSingularityRenderFrame;
            _isSingularityRenderHooked = false;
        }
        _singularityStopwatch.Stop();
    }
}
