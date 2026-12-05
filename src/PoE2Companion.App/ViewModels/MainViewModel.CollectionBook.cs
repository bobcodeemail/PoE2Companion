using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PoE2Companion.Core.Models;
using PoE2Companion.Core.Services;

namespace PoE2Companion.App.ViewModels;

public sealed record CollectionBookItemVm(
    string ItemKey,
    string ItemName,
    string RarityName,
    string RarityColorHex,
    string? ImageUrl,
    bool HasImage,
    bool IsOwned,
    string BestValueText,
    string TimesFoundText);

public sealed record CollectionBookSectionVm(string Header, IReadOnlyList<CollectionBookItemVm> Items, bool IsComplete = false);

public sealed partial class MainViewModel
{
    private readonly Dictionary<string, CollectionBookEntry> _collectionBookRecords = new(StringComparer.OrdinalIgnoreCase);
    private List<(CaseDefinition Case, CaseItemDefinition Item, string Game, string ItemKey)>? _collectionBookCatalog;
    private readonly Dictionary<string, List<string>> _collectionBookRowsByItemKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (int Total, HashSet<string> Owned)> _collectionBookRowProgress = new(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty] private bool _isCollectionBookViewActive;
    [ObservableProperty] private string _collectionBookSearchText = string.Empty;
    [ObservableProperty] private string _collectionBookSummary = "0 / 0 discovered";
    public int CollectionBookCompletedRows { get; private set; }
    public double CollectionBookLuckBonus => CollectionBookCompletedRows * (0.0025 + _rpgUpgrades.CollectionBookLevel * 0.0005);
    [ObservableProperty] private string _selectedCollectionBookGame = "All Games";
    [ObservableProperty] private string _selectedCollectionBookCase = "All Cases";
    [ObservableProperty] private string _selectedCollectionBookRarity = "All Rarities";

    public ObservableCollection<CollectionBookItemVm> CollectionBookItems { get; } = [];
    public ObservableCollection<CollectionBookSectionVm> CollectionBookSections { get; } = [];
    public ObservableCollection<string> CollectionBookGameFilters { get; } = ["All Games"];
    public ObservableCollection<string> CollectionBookCaseFilters { get; } = ["All Cases"];
    public IReadOnlyList<string> CollectionBookRarityFilters { get; } = ["All Rarities", "MilSpec", "Restricted", "Classified", "Covert", "ExceedinglyRare"];

    partial void OnCollectionBookSearchTextChanged(string value) => RefreshCollectionBookItems();
    partial void OnSelectedCollectionBookGameChanged(string value) => RefreshCollectionBookItems();
    partial void OnSelectedCollectionBookCaseChanged(string value) => RefreshCollectionBookItems();
    partial void OnSelectedCollectionBookRarityChanged(string value) => RefreshCollectionBookItems();

    private static string GetCollectionBookKey(CaseItemDefinition item) => $"{item.Weapon.Trim()} | {item.SkinName.Trim()}";

    private void InitializeCollectionBook(UserProfileState profile)
    {
        _collectionBookRecords.Clear();
        foreach (var entry in profile.CollectionBookEntries ?? [])
        {
            if (!string.IsNullOrWhiteSpace(entry.ItemKey))
                _collectionBookRecords[entry.ItemKey] = entry;
        }

        foreach (var item in CaseInventory) RecordCollectionBookPull(item, countFound: false);
        foreach (var item in ProfileAllTimePulls) RecordCollectionBookPull(item, countFound: false);
        RefreshCollectionBookItems();
    }

    private void RecordCollectionBookPull(CaseRolledItem item, bool countFound = true)
    {
        var key = GetCollectionBookKey(item.Item);
        var now = item.RolledAtUtc;
        bool newlyDiscovered = !_collectionBookRecords.ContainsKey(key);
        if (_collectionBookRecords.TryGetValue(key, out var existing))
        {
            _collectionBookRecords[key] = existing with
            {
                BestValueUsd = Math.Max(existing.BestValueUsd, item.ValueUsd),
                TimesFound = existing.TimesFound + (countFound ? 1 : 0),
                FirstFoundUtc = existing.FirstFoundUtc is null || now < existing.FirstFoundUtc ? now : existing.FirstFoundUtc,
                LastFoundUtc = existing.LastFoundUtc is null || now > existing.LastFoundUtc ? now : existing.LastFoundUtc
            };
        }
        else
        {
            _collectionBookRecords[key] = new CollectionBookEntry(key, item.ValueUsd, 1, now, now);
        }
        if (newlyDiscovered) UpdateCollectionBookRowProgress(key);
        if (IsCollectionBookViewActive || SelectedMainTabIndex == CollectionBookTabIndex) RefreshCollectionBookItems();
    }

    private void RefreshCollectionBookItems()
    {
        if (AvailableCases.Count == 0) return;
        _collectionBookCatalog ??= AvailableCases
            .SelectMany(c => c.Items.Select(item => (Case: c, Item: item, Game: ClassifyCollectionBookGame(c), ItemKey: GetCollectionBookKey(item))))
            .GroupBy(entry => $"{entry.Case.Id}|{entry.ItemKey}", StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        if (_collectionBookRowsByItemKey.Count == 0) BuildCollectionBookRowIndex();        var games = _collectionBookCatalog.Select(e => e.Game).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        var cases = _collectionBookCatalog.Select(e => e.Case.Name).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (!CollectionBookGameFilters.Skip(1).SequenceEqual(games, StringComparer.OrdinalIgnoreCase))
        {
            CollectionBookGameFilters.Clear(); CollectionBookGameFilters.Add("All Games");
            foreach (var game in games) CollectionBookGameFilters.Add(game);
        }
        if (!CollectionBookCaseFilters.Skip(1).SequenceEqual(cases, StringComparer.OrdinalIgnoreCase))
        {
            CollectionBookCaseFilters.Clear(); CollectionBookCaseFilters.Add("All Cases");
            foreach (var name in cases) CollectionBookCaseFilters.Add(name);
        }
        if (!CollectionBookGameFilters.Contains(SelectedCollectionBookGame)) SelectedCollectionBookGame = "All Games";
        if (!CollectionBookCaseFilters.Contains(SelectedCollectionBookCase)) SelectedCollectionBookCase = "All Cases";

        var query = CollectionBookSearchText.Trim();
        var entries = _collectionBookCatalog
            .Where(e => SelectedCollectionBookGame == "All Games" || e.Game.Equals(SelectedCollectionBookGame, StringComparison.OrdinalIgnoreCase))
            .Where(e => SelectedCollectionBookCase == "All Cases" || e.Case.Name.Equals(SelectedCollectionBookCase, StringComparison.OrdinalIgnoreCase))
            .Where(e => SelectedCollectionBookRarity == "All Rarities" || e.Item.Rarity.ToString().Equals(SelectedCollectionBookRarity, StringComparison.OrdinalIgnoreCase))
            .Where(e => string.IsNullOrWhiteSpace(query) || e.ItemKey.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var cardByItemKey = new Dictionary<string, CollectionBookItemVm>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            if (cardByItemKey.ContainsKey(entry.ItemKey)) continue;
            var item = entry.Item;
            bool owned = _collectionBookRecords.TryGetValue(entry.ItemKey, out var record);
            // Avoid starting hundreds of image requests for undiscovered entries.
            var image = owned ? CaseSkinImageCatalog.ResolveImageUrl(item.Weapon, item.SkinName) : null;
            string rarityColor = item.Rarity switch
            {
                CaseItemRarity.ExceedinglyRare => "#FFD700",
                CaseItemRarity.Covert => "#EB4B4B",
                CaseItemRarity.Classified => "#D32CE6",
                CaseItemRarity.Restricted => "#8847FF",
                _ => "#4B69FF"
            };
            cardByItemKey[entry.ItemKey] = new CollectionBookItemVm(entry.ItemKey, entry.ItemKey, item.Rarity.ToString(), rarityColor,
                image, !string.IsNullOrWhiteSpace(image), owned, owned ? $"Best pull ${record!.BestValueUsd:N2}" : "???",
                owned ? $"Found {record!.TimesFound:N0}×" : "Undiscovered");
        }

        CollectionBookItems.Clear();
        foreach (var item in cardByItemKey.Values.OrderByDescending(i => i.IsOwned).ThenBy(i => i.ItemName, StringComparer.OrdinalIgnoreCase))
            CollectionBookItems.Add(item);

        CollectionBookCompletedRows = _collectionBookCatalog.GroupBy(e => (e.Game, e.Case.Name, e.Item.Rarity)).Count(g => g.All(e => _collectionBookRecords.ContainsKey(e.ItemKey)));
        var sections = entries
            .GroupBy(e => (e.Game, e.Case.Name, e.Item.Rarity))
            .OrderBy(g => g.Key.Game, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Key.Name, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(g => g.Key.Rarity)
            .Select(g =>
            {
                bool complete = _collectionBookCatalog
                    .Where(e => e.Game == g.Key.Game && e.Case.Name == g.Key.Name && e.Item.Rarity == g.Key.Rarity)
                    .All(e => _collectionBookRecords.ContainsKey(e.ItemKey));
                var items = g.Select(e => cardByItemKey[e.ItemKey])
                    .OrderByDescending(i => i.IsOwned)
                    .ThenBy(i => i.ItemName, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                double rowLuck = 0.25 + _rpgUpgrades.CollectionBookLevel * 0.05;
                string header = $"{g.Key.Game}  ›  {g.Key.Name}  ›  {g.Key.Rarity}" + (complete ? $"  ✓ ROW COMPLETE · +{rowLuck:0.00}% LUCK" : string.Empty);
                return new CollectionBookSectionVm(header, items, complete);
            })
            .ToList();
        CollectionBookSections.Clear();
        foreach (var section in sections) CollectionBookSections.Add(section);

        var knownItemKeys = _collectionBookCatalog.Select(e => e.ItemKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int discovered = _collectionBookRecords.Keys.Count(knownItemKeys.Contains);
        /* completed rows are computed from the full catalog so filters do not change rewards */
        OnPropertyChanged(nameof(CollectionBookCompletedRows));
        OnPropertyChanged(nameof(CollectionBookLuckBonus));
        CollectionBookSummary = $"{discovered:N0} / {knownItemKeys.Count:N0} discovered · {CollectionBookCompletedRows:N0} complete rows · +{CollectionBookLuckBonus:P2} permanent luck";
    }

    private void BuildCollectionBookRowIndex()
    {
        _collectionBookRowsByItemKey.Clear();
        _collectionBookRowProgress.Clear();
        CollectionBookCompletedRows = 0;
        foreach (var group in _collectionBookCatalog!.GroupBy(e => (e.Game, e.Case.Name, e.Item.Rarity)))
        {
            string rowId = $"{group.Key.Game}|{group.Key.Name}|{group.Key.Rarity}";
            var keys = group.Select(e => e.ItemKey).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var owned = keys.Where(_collectionBookRecords.ContainsKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
            _collectionBookRowProgress[rowId] = (keys.Count, owned);
            if (keys.Count > 0 && owned.Count == keys.Count) CollectionBookCompletedRows++;
            foreach (var key in keys)
            {
                if (!_collectionBookRowsByItemKey.TryGetValue(key, out var rows)) _collectionBookRowsByItemKey[key] = rows = [];
                rows.Add(rowId);
            }
        }
        OnPropertyChanged(nameof(CollectionBookCompletedRows));
        OnPropertyChanged(nameof(CollectionBookLuckBonus));
    }

    private void UpdateCollectionBookRowProgress(string itemKey)
    {
        if (!_collectionBookRowsByItemKey.TryGetValue(itemKey, out var rows)) return;
        foreach (var rowId in rows)
        {
            if (!_collectionBookRowProgress.TryGetValue(rowId, out var row)) continue;
            bool wasComplete = row.Total > 0 && row.Owned.Count == row.Total;
            row.Owned.Add(itemKey);
            bool isComplete = row.Total > 0 && row.Owned.Count == row.Total;
            if (!wasComplete && isComplete) CollectionBookCompletedRows++;
        }
        OnPropertyChanged(nameof(CollectionBookCompletedRows));
        OnPropertyChanged(nameof(CollectionBookLuckBonus));
    }
    private static string ClassifyCollectionBookGame(CaseDefinition caseDefinition)
    {
        var source = $"{caseDefinition.Id} {caseDefinition.Name}";
        if (source.Contains("zelda", StringComparison.OrdinalIgnoreCase)) return "The Legend of Zelda";
        if (source.Contains("halo", StringComparison.OrdinalIgnoreCase)) return "Halo";
        if (source.Contains("diablo", StringComparison.OrdinalIgnoreCase)) return "Diablo";
        if (source.Contains("mario", StringComparison.OrdinalIgnoreCase)) return "Super Mario";
        if (source.Contains("league of legends", StringComparison.OrdinalIgnoreCase) || source.Contains("lol_hextech", StringComparison.OrdinalIgnoreCase)) return "League of Legends";
        if (source.Contains("minecraft", StringComparison.OrdinalIgnoreCase)) return "Minecraft";
        if (source.Contains("osrs", StringComparison.OrdinalIgnoreCase) || source.Contains("runescape", StringComparison.OrdinalIgnoreCase)) return "Old School RuneScape";
        if (source.Contains("pc components", StringComparison.OrdinalIgnoreCase) || source.Contains("pc_master", StringComparison.OrdinalIgnoreCase)) return "PC Components";
        if (source.Contains("pokémon", StringComparison.OrdinalIgnoreCase) || source.Contains("pokemon", StringComparison.OrdinalIgnoreCase)) return "Pokémon";
        if (source.Contains("r6 siege", StringComparison.OrdinalIgnoreCase) || source.Contains("rainbow six", StringComparison.OrdinalIgnoreCase) || source.Contains("r6_alpha", StringComparison.OrdinalIgnoreCase)) return "Rainbow Six Siege";
        if (source.Contains("terraria", StringComparison.OrdinalIgnoreCase)) return "Terraria";
        if (source.Contains("valorant", StringComparison.OrdinalIgnoreCase)) return "Valorant";
        if (source.Contains("fortnite", StringComparison.OrdinalIgnoreCase)) return "Fortnite";
        if (source.Contains("elden", StringComparison.OrdinalIgnoreCase)) return "Elden Ring";
        if (source.Contains("poe2", StringComparison.OrdinalIgnoreCase) || source.Contains("path of exile", StringComparison.OrdinalIgnoreCase) || source.Contains("reliquary", StringComparison.OrdinalIgnoreCase)) return "Path of Exile 2";
        if (source.Contains("watch", StringComparison.OrdinalIgnoreCase) || source.Contains("luxury", StringComparison.OrdinalIgnoreCase) || source.Contains("supercar", StringComparison.OrdinalIgnoreCase)) return "Luxury Items";
        return "Counter-Strike / CS2";
    }
}
