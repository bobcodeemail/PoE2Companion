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

public sealed record CollectionBookSectionVm(string Header, IReadOnlyList<CollectionBookItemVm> Items);

public sealed partial class MainViewModel
{
    private readonly Dictionary<string, CollectionBookEntry> _collectionBookRecords = new(StringComparer.OrdinalIgnoreCase);
    private List<(CaseDefinition Case, CaseItemDefinition Item, string Game, string ItemKey)>? _collectionBookCatalog;

    [ObservableProperty] private bool _isCollectionBookViewActive;
    [ObservableProperty] private string _collectionBookSearchText = string.Empty;
    [ObservableProperty] private string _collectionBookSummary = "0 / 0 discovered";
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
        if (IsCollectionBookViewActive || SelectedMainTabIndex == 10) RefreshCollectionBookItems();
    }

    private void RefreshCollectionBookItems()
    {
        if (AvailableCases.Count == 0) return;
        _collectionBookCatalog ??= AvailableCases
            .SelectMany(c => c.Items.Select(item => (Case: c, Item: item, Game: ClassifyCollectionBookGame(c), ItemKey: GetCollectionBookKey(item))))
            .GroupBy(entry => $"{entry.Case.Id}|{entry.ItemKey}", StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        var games = _collectionBookCatalog.Select(e => e.Game).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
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

        var sections = entries
            .GroupBy(e => (e.Game, e.Case.Name, e.Item.Rarity))
            .OrderBy(g => g.Key.Game, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Key.Name, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(g => g.Key.Rarity)
            .Select(g => new CollectionBookSectionVm(
                $"{g.Key.Game}  ›  {g.Key.Name}  ›  {g.Key.Rarity}",
                g.Select(e => cardByItemKey[e.ItemKey])
                    .OrderByDescending(i => i.IsOwned)
                    .ThenBy(i => i.ItemName, StringComparer.OrdinalIgnoreCase)
                    .ToList()))
            .ToList();
        CollectionBookSections.Clear();
        foreach (var section in sections) CollectionBookSections.Add(section);

        var knownItemKeys = _collectionBookCatalog.Select(e => e.ItemKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int discovered = _collectionBookRecords.Keys.Count(knownItemKeys.Contains);
        CollectionBookSummary = $"{discovered:N0} / {knownItemKeys.Count:N0} discovered";
    }

    private static string ClassifyCollectionBookGame(CaseDefinition caseDefinition)
    {
        var source = $"{caseDefinition.Id} {caseDefinition.Name}";
        if (source.Contains("minecraft", StringComparison.OrdinalIgnoreCase)) return "Minecraft";
        if (source.Contains("fortnite", StringComparison.OrdinalIgnoreCase)) return "Fortnite";
        if (source.Contains("elden", StringComparison.OrdinalIgnoreCase)) return "Elden Ring";
        if (source.Contains("poe2", StringComparison.OrdinalIgnoreCase) || source.Contains("path of exile", StringComparison.OrdinalIgnoreCase) || source.Contains("reliquary", StringComparison.OrdinalIgnoreCase)) return "Path of Exile 2";
        if (source.Contains("watch", StringComparison.OrdinalIgnoreCase) || source.Contains("luxury", StringComparison.OrdinalIgnoreCase) || source.Contains("supercar", StringComparison.OrdinalIgnoreCase)) return "Luxury Items";
        return "Counter-Strike / CS2";
    }
}
