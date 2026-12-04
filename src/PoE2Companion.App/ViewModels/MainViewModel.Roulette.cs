using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.ViewModels;

public sealed record RoulettePocketVm(
    int Number,
    string ColorHex,
    double AngleDeg,
    double LabelX,
    double LabelY,
    string WedgePathData);

public sealed record RouletteHistoryPillVm(int Number, string ColorHex);

public sealed partial class MainViewModel
{
    private static readonly int[] EuropeanRouletteWheelOrder =
    [
        0, 32, 15, 19, 4, 21, 2, 25, 17, 34, 6, 27, 13, 36, 11, 30, 8, 23, 10,
        5, 24, 16, 33, 1, 20, 14, 31, 9, 22, 18, 29, 7, 28, 12, 35, 3, 26
    ];

    private static readonly HashSet<int> RouletteRedNumbers =
    [
        1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36
    ];

    [ObservableProperty] private bool _isRouletteViewActive;
    [ObservableProperty] private string _rouletteWagerText = "25";
    [ObservableProperty] private string _selectedRouletteBet = "Red";
    [ObservableProperty] private string _rouletteStraightNumberText = "7";
    [ObservableProperty] private bool _isRouletteSpinning;
    [ObservableProperty] private double _rouletteWheelAngle;
    [ObservableProperty] private double _rouletteBallX = 128.0;
    [ObservableProperty] private double _rouletteBallY = 18.0;
    [ObservableProperty] private string _rouletteResultHeadline = "Place your bet (Red/Black 2×, Dozen 3×, Green 0 / Straight 35×) and spin the wheel!";
    [ObservableProperty] private string _rouletteResultColorHex = "#64748B";
    [ObservableProperty] private string _rouletteLandedBadge = "READY";
    [ObservableProperty] private string _rouletteLandedColorHex = "#64748B";

    public IReadOnlyList<RoulettePocketVm> RoulettePockets { get; } = BuildRoulettePockets();
    public ObservableCollection<RouletteHistoryPillVm> RouletteHistory { get; } = [];

    private readonly Stopwatch _rouletteStopwatch = new();
    private bool _isRouletteRenderHooked;
    private double _rouletteWheelStartAngle;
    private double _rouletteWheelTargetAngle;
    private double _rouletteBallStartAngle;
    private double _rouletteBallTargetAngle;
    private int _rouletteLastTickStep = -1;
    private int _roulettePendingNumber;
    private double _roulettePendingWager;
    private string _roulettePendingBet = "Red";
    private int _roulettePendingStraight;

    private static IReadOnlyList<RoulettePocketVm> BuildRoulettePockets()
    {
        const double cx = 135.0;
        const double cy = 135.0;
        const double outerR = 124.0;
        const double innerR = 72.0;
        const double labelR = 104.0;
        double stepDeg = 360.0 / EuropeanRouletteWheelOrder.Length;
        var list = new List<RoulettePocketVm>(EuropeanRouletteWheelOrder.Length);

        for (int i = 0; i < EuropeanRouletteWheelOrder.Length; i++)
        {
            int num = EuropeanRouletteWheelOrder[i];
            string color = num == 0 ? "#16A34A" : (RouletteRedNumbers.Contains(num) ? "#DC2626" : "#18181B");
            double centerDeg = i * stepDeg;
            double startRad = (centerDeg - stepDeg / 2.0 - 90.0) * Math.PI / 180.0;
            double endRad = (centerDeg + stepDeg / 2.0 - 90.0) * Math.PI / 180.0;
            double midRad = (centerDeg - 90.0) * Math.PI / 180.0;

            double x1 = cx + outerR * Math.Cos(startRad);
            double y1 = cy + outerR * Math.Sin(startRad);
            double x2 = cx + outerR * Math.Cos(endRad);
            double y2 = cy + outerR * Math.Sin(endRad);
            double x3 = cx + innerR * Math.Cos(endRad);
            double y3 = cy + innerR * Math.Sin(endRad);
            double x4 = cx + innerR * Math.Cos(startRad);
            double y4 = cy + innerR * Math.Sin(startRad);

            string path = string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "M {0:0.##},{1:0.##} A {2:0.##},{2:0.##} 0 0 1 {3:0.##},{4:0.##} L {5:0.##},{6:0.##} A {7:0.##},{7:0.##} 0 0 0 {8:0.##},{9:0.##} Z",
                x1, y1, outerR, x2, y2, x3, y3, innerR, x4, y4);

            double lx = cx + labelR * Math.Cos(midRad) - 10.0;
            double ly = cy + labelR * Math.Sin(midRad) - 7.0;
            list.Add(new RoulettePocketVm(num, color, centerDeg, lx, ly, path));
        }

        return list;
    }

    [RelayCommand]
    private void SetRouletteWagerPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset)) return;
        if (preset == "Half")
            RouletteWagerText = Math.Max(1, Math.Round(_walletBalanceUsd / 2.0, 2)).ToString("0.##");
        else if (preset == "AllIn")
            RouletteWagerText = Math.Max(1, Math.Round(_walletBalanceUsd, 2)).ToString("0.##");
        else
            RouletteWagerText = preset;
    }

    [RelayCommand]
    private void SelectRouletteBetType(string? betType)
    {
        if (!string.IsNullOrWhiteSpace(betType))
            SelectedRouletteBet = betType;
    }

    [RelayCommand]
    private void SpinRoulette()
    {
        if (IsRouletteSpinning)
            return;

        if (!double.TryParse(RouletteWagerText, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double wager) || wager < 1.0)
        {
            RouletteResultHeadline = "Enter a valid wager ($1.00 minimum).";
            RouletteResultColorHex = "#EB4B4B";
            return;
        }

        wager = Math.Round(wager, 2);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < wager)
        {
            RouletteResultHeadline = $"Insufficient Wallet Balance (Need ${wager:N2}, Have ${_walletBalanceUsd:N2}).";
            RouletteResultColorHex = "#EB4B4B";
            return;
        }

        int straightNum = 7;
        if (SelectedRouletteBet == "Straight")
        {
            if (!int.TryParse(RouletteStraightNumberText, out straightNum) || straightNum < 0 || straightNum > 36)
            {
                RouletteResultHeadline = "Enter a valid straight number between 0 and 36.";
                RouletteResultColorHex = "#EB4B4B";
                return;
            }
        }

        if (!IsDevInfiniteMoneyActive)
        {
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - wager), 2);
            RefreshCaseKpis();
        }

        int pocketIndex = _caseRng.Next(EuropeanRouletteWheelOrder.Length);
        _roulettePendingNumber = EuropeanRouletteWheelOrder[pocketIndex];
        _roulettePendingWager = wager;
        _roulettePendingBet = SelectedRouletteBet;
        _roulettePendingStraight = straightNum;

        double stepDeg = 360.0 / EuropeanRouletteWheelOrder.Length;
        double pocketLocalDeg = pocketIndex * stepDeg;

        // Wheel spins clockwise 3–4 full turns; ball spins counter-clockwise 7–9 turns and lands EXACTLY in pocketIndex!
        _rouletteWheelStartAngle = RouletteWheelAngle % 360.0;
        double wheelDelta = (3 + _caseRng.NextDouble() * 1.4) * 360.0;
        _rouletteWheelTargetAngle = _rouletteWheelStartAngle + wheelDelta;

        double finalPocketWorldDeg = (_rouletteWheelTargetAngle + pocketLocalDeg) % 360.0;
        _rouletteBallStartAngle = finalPocketWorldDeg + (7 + _caseRng.Next(3)) * 360.0;
        _rouletteBallTargetAngle = finalPocketWorldDeg;
        _rouletteLastTickStep = -1;

        IsRouletteSpinning = true;
        RouletteLandedBadge = "SPINNING...";
        RouletteLandedColorHex = "#94A3B8";
        RouletteResultHeadline = $"Wheel spinning! Bet: ${wager:N2} on {(_roulettePendingBet == "Straight" ? $"#{straightNum} (35×)" : _roulettePendingBet)}...";
        RouletteResultColorHex = "#94A3B8";
        _caseAudio.PlayUnlock();

        _rouletteStopwatch.Restart();
        if (!_isRouletteRenderHooked)
        {
            CompositionTarget.Rendering += OnRouletteRenderFrame;
            _isRouletteRenderHooked = true;
        }
    }

    private void OnRouletteRenderFrame(object? sender, EventArgs e)
    {
        const double duration = 4.4;
        double elapsed = _rouletteStopwatch.Elapsed.TotalSeconds;
        double t = Math.Clamp(elapsed / duration, 0.0, 1.0);

        // Smooth cubic/quartic deceleration for wheel & counter-rotating ball
        double wheelEase = 1.0 - Math.Pow(1.0 - t, 3.2);
        double ballEase = 1.0 - Math.Pow(1.0 - t, 4.0);

        RouletteWheelAngle = _rouletteWheelStartAngle + (_rouletteWheelTargetAngle - _rouletteWheelStartAngle) * wheelEase;
        double ballDeg = _rouletteBallStartAngle + (_rouletteBallTargetAngle - _rouletteBallStartAngle) * ballEase;

        // Ball orbits outer rim (R=117) until t=0.62, then smoothly spirals inward into pocket ring (R=88) with subtle bounce
        double radius;
        if (t < 0.62)
        {
            radius = 117.0;
        }
        else
        {
            double dropP = (t - 0.62) / 0.38;
            double dropEase = 1.0 - Math.Pow(1.0 - dropP, 2.5);
            double bounce = Math.Abs(Math.Sin(dropP * Math.PI * 3.0)) * (1.0 - dropP) * 5.5;
            radius = 117.0 - (29.0 * dropEase) + bounce;
        }

        double rad = (ballDeg - 90.0) * Math.PI / 180.0;
        RouletteBallX = Math.Round(135.0 + radius * Math.Cos(rad) - 6.0, 1);
        RouletteBallY = Math.Round(135.0 + radius * Math.Sin(rad) - 6.0, 1);

        int tickStep = (int)Math.Floor(Math.Abs(ballDeg) / (360.0 / 37.0));
        if (tickStep != _rouletteLastTickStep && t < 0.96)
        {
            _rouletteLastTickStep = tickStep;
            _caseAudio.PlayReelTick();
        }

        if (t >= 1.0)
        {
            StopRouletteRenderLoop();
            IsRouletteSpinning = false;
            ResolveRouletteSpin();
        }
    }

    private void ResolveRouletteSpin()
    {
        int n = _roulettePendingNumber;
        bool isGreen = n == 0;
        bool isRed = RouletteRedNumbers.Contains(n);
        bool isBlack = !isGreen && !isRed;
        string colorName = isGreen ? "GREEN" : (isRed ? "RED" : "BLACK");
        string colorHex = isGreen ? "#16A34A" : (isRed ? "#DC2626" : "#27272A");

        RouletteLandedBadge = $"{n} {colorName}";
        RouletteLandedColorHex = colorHex;
        RouletteHistory.Insert(0, new RouletteHistoryPillVm(n, colorHex));
        while (RouletteHistory.Count > 14)
            RouletteHistory.RemoveAt(RouletteHistory.Count - 1);

        double baseMult = _roulettePendingBet switch
        {
            "Red" => isRed ? 2.0 : 0.0,
            "Black" => isBlack ? 2.0 : 0.0,
            "Green" => isGreen ? 35.0 : 0.0,
            "Even" => (!isGreen && n % 2 == 0) ? 2.0 : 0.0,
            "Odd" => (!isGreen && n % 2 == 1) ? 2.0 : 0.0,
            "1st12" => (n >= 1 && n <= 12) ? 3.0 : 0.0,
            "2nd12" => (n >= 13 && n <= 24) ? 3.0 : 0.0,
            "3rd12" => (n >= 25 && n <= 36) ? 3.0 : 0.0,
            "Straight" => n == _roulettePendingStraight ? 35.0 : 0.0,
            _ => 0.0
        };

        if (baseMult > 0)
        {
            double payout = Math.Round(_roulettePendingWager * baseMult * GetMinigamePayoutMultiplier(), 2);
            double net = Math.Round(payout - _roulettePendingWager, 2);
            if (!IsDevInfiniteMoneyActive)
                _walletBalanceUsd = Math.Round(_walletBalanceUsd + payout, 2);

            RouletteResultHeadline = $"🎉 LANDED {n} {colorName}! Won ${payout:N2} ({baseMult:0}× · Net +${net:N2})!";
            RouletteResultColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else
        {
            RouletteResultHeadline = $"Landed {n} {colorName}. Lost ${_roulettePendingWager:N2} on {_roulettePendingBet}.";
            RouletteResultColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        RefreshCaseKpis();
        SaveCaseSimState();
    }

    private void StopRouletteRenderLoop()
    {
        if (_isRouletteRenderHooked)
        {
            CompositionTarget.Rendering -= OnRouletteRenderFrame;
            _isRouletteRenderHooked = false;
        }
        _rouletteStopwatch.Stop();
    }
}
