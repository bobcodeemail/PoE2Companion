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

public sealed partial class MainViewModel
{
    private readonly Dictionary<string, CollectionBookEntry> _collectionBookRecords = new(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty] private bool _isCollectionBookViewActive;
    [ObservableProperty] private string _collectionBookSearchText = string.Empty;
    [ObservableProperty] private string _collectionBookSummary = "0 / 0 discovered";

    public ObservableCollection<CollectionBookItemVm> CollectionBookItems { get; } = [];

    partial void OnCollectionBookSearchTextChanged(string value) => RefreshCollectionBookItems();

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
        if (IsCollectionBookViewActive) RefreshCollectionBookItems();
    }

    private void RefreshCollectionBookItems()
    {
        if (AvailableCases.Count == 0) return;
        var query = CollectionBookSearchText.Trim();
        var allItems = AvailableCases.SelectMany(c => c.Items).GroupBy(GetCollectionBookKey, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        var catalog = allItems
            .Where(item => string.IsNullOrWhiteSpace(query) || GetCollectionBookKey(item).Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(item =>
            {
                var key = GetCollectionBookKey(item);
                bool owned = _collectionBookRecords.TryGetValue(key, out var record);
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
                return new CollectionBookItemVm(key, key, item.Rarity.ToString(), rarityColor, image, !string.IsNullOrWhiteSpace(image), owned,
                    owned ? $"Best pull ${record!.BestValueUsd:N2}" : "???", owned ? $"Found {record!.TimesFound:N0}×" : "Undiscovered");
            })
            .OrderByDescending(i => i.IsOwned)
            .ThenBy(i => i.ItemName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        CollectionBookItems.Clear();
        foreach (var item in catalog) CollectionBookItems.Add(item);
        int discovered = allItems.Count(i => _collectionBookRecords.ContainsKey(GetCollectionBookKey(i)));
        CollectionBookSummary = $"{discovered:N0} / {allItems.Count:N0} discovered";
    }
}
