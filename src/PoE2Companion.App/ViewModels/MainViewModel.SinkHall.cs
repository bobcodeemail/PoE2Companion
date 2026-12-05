using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.ViewModels;

public sealed record SinkDefinition(
    string Id,
    string Name,
    string Emoji,
    string Description,
    double BaseCostUsd,
    double CostGrowth,
    int MaxLevel,
    string AccentHex);

public sealed partial class SinkHallItemVm : ObservableObject
{
    public SinkDefinition Def { get; }
    public int Level { get; }
    public string LevelText { get; }
    public string EffectText { get; }
    public string ButtonLabel { get; }
    public bool CanBuy { get; }

    public SinkHallItemVm(SinkDefinition def, int level, string effectText)
    {
        Def = def;
        Level = level;
        bool maxed = level >= def.MaxLevel;
        LevelText = maxed ? $"Level {level} / {def.MaxLevel} (MAX)" : $"Level {level} / {def.MaxLevel}";
        EffectText = effectText;
        CanBuy = !maxed;
        ButtonLabel = maxed
            ? "MAXED ✓"
            : $"Upgrade ({ProfileTitleDefinition.FormatCompactUsd(MainViewModel.SinkCost(def, level))})";
    }
}

public sealed partial class MainViewModel
{
    // =========================================================================
    // SINK HALL — five repeatable, exponentially priced money sinks
    // =========================================================================
    private const string SinkLuckForge = "luck_forge";
    private const string SinkAppraiser = "appraiser";
    private const string SinkSyndicate = "syndicate";
    private const string SinkCatalyst = "catalyst";
    private const string SinkLicence = "licence";

    private static readonly SinkDefinition[] AllSinks =
    [
        new(SinkLuckForge, "Lucky Charm Forge", "🍀", "Each level permanently adds +3% Case Luck.", 20_000_000, 2.4, 25, "#4ADE80"),
        new(SinkAppraiser, "Vault Appraiser Guild", "🔍", "Each level permanently adds +6% Item Sell Value.", 40_000_000, 2.5, 25, "#FACC15"),
        new(SinkSyndicate, "High-Stakes Syndicate", "🎰", "Each level permanently adds +4% Minigame Payouts.", 80_000_000, 2.6, 25, "#F87171"),
        new(SinkCatalyst, "Variant Catalyst Lab", "🧪", "Each level permanently adds +4% Variant Odds (Shiny, Foil, Glitter and more).", 150_000_000, 2.8, 20, "#38E8FF"),
        new(SinkLicence, "Wholesale Case Licence", "🏷", "Each level permanently cuts Case Costs by 2% (max 30%).", 300_000_000, 3.0, 15, "#C084FC"),
    ];

    private readonly Dictionary<string, int> _sinkLevels = new(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty] private bool _isSinkHallViewActive;
    [ObservableProperty] private string _sinkHallProgressBadge = "Sink Hall: 0 upgrades";
    [ObservableProperty] private string _sinkHallStatusHeadline = "Pour your fortune into five permanent upgrades. Every level costs more than the last!";
    [ObservableProperty] private string _sinkHallStatusColorHex = "#FACC15";

    public ObservableCollection<SinkHallItemVm> SinkHallItems { get; } = [];

    private int SinkLevel(string id) => _sinkLevels.TryGetValue(id, out var level) ? level : 0;

    public double SinkHallLuckBonus => SinkLevel(SinkLuckForge) * 0.03;
    public double SinkHallSellMultiplier => 1.0 + SinkLevel(SinkAppraiser) * 0.06;
    public double SinkHallPayoutMultiplier => 1.0 + SinkLevel(SinkSyndicate) * 0.04;
    public double SinkHallVariantBonus => SinkLevel(SinkCatalyst) * 0.04;
    public double SinkHallCaseCostMultiplier => Math.Max(0.5, 1.0 - SinkLevel(SinkLicence) * 0.02);

    internal static double SinkCost(SinkDefinition def, int currentLevel) =>
        Math.Round(def.BaseCostUsd * Math.Pow(def.CostGrowth, currentLevel), 2);

    private string SinkEffectText(SinkDefinition def, int level) => def.Id switch
    {
        SinkLuckForge => $"Current: +{level * 3}% Case Luck",
        SinkAppraiser => $"Current: +{level * 6}% Sell Value",
        SinkSyndicate => $"Current: +{level * 4}% Minigame Payouts",
        SinkCatalyst => $"Current: +{level * 4}% Variant Odds",
        SinkLicence => $"Current: -{level * 2}% Case Cost",
        _ => string.Empty
    };

    private void InitializeSinkHall(UserProfileState prof)
    {
        _sinkLevels.Clear();
        if (prof.SinkHallLevels is not null)
        {
            foreach (var entry in prof.SinkHallLevels)
            {
                var parts = entry.Split(':');
                if (parts.Length != 2 || !int.TryParse(parts[1], out var level)) continue;
                var def = AllSinks.FirstOrDefault(s => s.Id.Equals(parts[0], StringComparison.OrdinalIgnoreCase));
                if (def is null) continue;
                _sinkLevels[def.Id] = Math.Clamp(level, 0, def.MaxLevel);
            }
        }
        RefreshSinkHallUi();
    }

    private List<string> ExportSinkHallLevels() =>
        _sinkLevels.Where(kv => kv.Value > 0).Select(kv => $"{kv.Key}:{kv.Value}").ToList();

    private void RefreshSinkHallUi()
    {
        SinkHallItems.Clear();
        foreach (var def in AllSinks)
        {
            int level = SinkLevel(def.Id);
            SinkHallItems.Add(new SinkHallItemVm(def, level, SinkEffectText(def, level)));
        }
        int total = _sinkLevels.Values.Sum();
        int max = AllSinks.Sum(s => s.MaxLevel);
        SinkHallProgressBadge = $"🏦 Sink Hall: {total} / {max} levels";
    }

    [RelayCommand]
    private void BuySinkUpgrade(SinkHallItemVm? vm)
    {
        if (vm is null) return;
        var def = vm.Def;
        int level = SinkLevel(def.Id);
        if (level >= def.MaxLevel) return;

        double cost = SinkCost(def, level);
        if (!IsDevInfiniteMoneyActive && _walletBalanceUsd + 0.001 < cost)
        {
            SinkHallStatusHeadline = $"Need {ProfileTitleDefinition.FormatCompactUsd(cost)} to upgrade '{def.Name}'!";
            SinkHallStatusColorHex = "#F87171";
            return;
        }

        if (!IsDevInfiniteMoneyActive)
            _walletBalanceUsd = Math.Round(Math.Max(0, _walletBalanceUsd - cost), 2);

        _sinkLevels[def.Id] = level + 1;
        SinkHallStatusHeadline = $"{def.Emoji} {def.Name} upgraded to level {level + 1} for {ProfileTitleDefinition.FormatCompactUsd(cost)}!";
        SinkHallStatusColorHex = "#4ADE80";
        _caseAudio.PlaySlotWin();
        RefreshSinkHallUi();
        RefreshRpgUpgradesUi();
        RefreshCaseKpis();
        SaveCaseSimState();
    }
}
