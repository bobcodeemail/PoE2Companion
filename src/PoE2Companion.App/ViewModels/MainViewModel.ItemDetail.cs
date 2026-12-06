using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;
using PoE2Companion.Core.Services;

namespace PoE2Companion.App.ViewModels;

public sealed record ItemDetailRowVm(string Label, string Value);

public sealed partial class MainViewModel
{
    // =========================================================================
    // ITEM DETAIL POP-UP (click an item in the Collection Book or on a Best Pulls screen)
    // =========================================================================
    [ObservableProperty] private bool _isItemDetailOpen;
    [ObservableProperty] private string _itemDetailTitle = string.Empty;
    [ObservableProperty] private string _itemDetailSubtitle = string.Empty;
    [ObservableProperty] private string _itemDetailImageUrl = string.Empty;
    [ObservableProperty] private bool _itemDetailHasImage;
    [ObservableProperty] private string _itemDetailAccentHex = "#FACC15";
    [ObservableProperty] private string _itemDetailBadge = string.Empty;
    [ObservableProperty] private bool _itemDetailHasBadge;
    [ObservableProperty] private string _itemDetailFootnote = string.Empty;

    public ObservableCollection<ItemDetailRowVm> ItemDetailRows { get; } = [];

    private static string RarityDisplayName(CaseItemRarity rarity) => rarity switch
    {
        CaseItemRarity.ExceedinglyRare => "Exceedingly Rare",
        CaseItemRarity.Covert => "Covert",
        CaseItemRarity.Classified => "Classified",
        CaseItemRarity.Restricted => "Restricted",
        _ => "Mil-Spec"
    };

    [RelayCommand]
    private void ShowItemDetail(object? item)
    {
        switch (item)
        {
            case CaseRolledItem rolled:
                ShowRolledItemDetail(rolled);
                break;
            case CollectionBookItemVm book:
                ShowCollectionBookItemDetail(book);
                break;
            default:
                return;
        }
        IsItemDetailOpen = true;
    }

    [RelayCommand]
    private void CloseItemDetail() => IsItemDetailOpen = false;

    private void ShowRolledItemDetail(CaseRolledItem r)
    {
        ItemDetailRows.Clear();
        ItemDetailTitle = r.Item.FullName;
        ItemDetailSubtitle = $"{RarityDisplayName(r.Item.Rarity)}  ·  from {r.CaseName}";
        ItemDetailImageUrl = r.ImageUrl ?? string.Empty;
        ItemDetailHasImage = r.HasImage;
        ItemDetailAccentHex = r.VariantAccentHex;
        ItemDetailHasBadge = r.HasSpecialVariant;
        ItemDetailBadge = r.HasSpecialVariant ? r.VariantBadge : string.Empty;

        double baseValue = Math.Max(r.Item.BaseFieldTestedValueUsd, 0.01);
        ItemDetailRows.Add(new("Value", $"{ProfileTitleDefinition.FormatCompactUsd(r.ValueUsd)}  (${r.ValueUsd:N2})"));
        ItemDetailRows.Add(new("Sell value (with your bonuses)", ProfileTitleDefinition.FormatCompactUsd(GetEffectiveSellValue(r.ValueUsd))));
        ItemDetailRows.Add(new("Base value (Field-Tested)", ProfileTitleDefinition.FormatCompactUsd(r.Item.BaseFieldTestedValueUsd)));
        ItemDetailRows.Add(new("Value vs base", $"{r.ValueUsd / baseValue:N2}×"));
        ItemDetailRows.Add(new("Condition", $"{r.WearName} ({r.WearShort})"));
        ItemDetailRows.Add(new("Float", $"{r.FloatValue:0.000000}   (range {r.Item.MinFloat:0.00} – {r.Item.MaxFloat:0.00})"));
        ItemDetailRows.Add(new("StatTrak™", r.IsStatTrak ? "Yes" : "No"));

        var variants = r.AllVariants;
        ItemDetailRows.Add(new("Variants", variants.Count == 0
            ? "None (standard)"
            : string.Join("   ·   ", variants.Select(v => $"{CaseItemVariantPresentation.Badge(v)} ×{CaseSimulatorService.GetVariantMultiplier(v):0.##}"))));

        ItemDetailRows.Add(new("Pulled from", r.CaseName));
        ItemDetailRows.Add(new("Pulled on", r.RolledAtUtc.ToLocalTime().ToString("f")));
        if (r.ModifierForgeAttempts > 0)
            ItemDetailRows.Add(new("Modifier forge attempts", r.ModifierForgeAttempts.ToString("N0")));
        if (r.Item.IndependentDropChance is double chance)
            ItemDetailRows.Add(new("Independent drop chance", $"{chance:P4}"));
        if (_collectionBookRecords.TryGetValue(GetCollectionBookKey(r.Item), out var rec))
            ItemDetailRows.Add(new("Times found (Collection Book)", $"{rec.TimesFound:N0}×"));

        ItemDetailFootnote = "Click outside this card or press Close to dismiss.";
    }

    private void ShowCollectionBookItemDetail(CollectionBookItemVm c)
    {
        ItemDetailRows.Clear();
        ItemDetailTitle = c.ItemName;
        ItemDetailSubtitle = $"{c.RarityName}  ·  {(c.IsOwned ? "Discovered" : "Not discovered yet")}";
        ItemDetailImageUrl = c.ImageUrl ?? string.Empty;
        ItemDetailHasImage = c.HasImage;
        ItemDetailAccentHex = c.RarityColorHex;
        ItemDetailHasBadge = false;
        ItemDetailBadge = string.Empty;

        _collectionBookRecords.TryGetValue(c.ItemKey, out var rec);
        ItemDetailRows.Add(new("Status", c.IsOwned ? "✓ In your Collection Book" : "✗ Undiscovered — go find it!"));
        if (rec is not null)
        {
            ItemDetailRows.Add(new("Best pull", $"{ProfileTitleDefinition.FormatCompactUsd(rec.BestValueUsd)}  (${rec.BestValueUsd:N2})"));
            ItemDetailRows.Add(new("Times found", $"{rec.TimesFound:N0}×"));
            if (rec.FirstFoundUtc is DateTimeOffset first)
                ItemDetailRows.Add(new("First found", first.ToLocalTime().ToString("f")));
            if (rec.LastFoundUtc is DateTimeOffset last)
                ItemDetailRows.Add(new("Last found", last.ToLocalTime().ToString("f")));
        }

        var sources = _collectionBookCatalog?
            .Where(e => e.ItemKey.Equals(c.ItemKey, StringComparison.OrdinalIgnoreCase))
            .ToList() ?? [];
        if (sources.Count > 0)
        {
            var def = sources[0].Item;
            ItemDetailRows.Add(new("Base value (Field-Tested)", ProfileTitleDefinition.FormatCompactUsd(def.BaseFieldTestedValueUsd)));
            ItemDetailRows.Add(new("Float range", $"{def.MinFloat:0.00} – {def.MaxFloat:0.00}"));
            ItemDetailRows.Add(new("StatTrak™ possible", def.CanBeStatTrak ? "Yes" : "No"));
            if (def.IndependentDropChance is double chance)
                ItemDetailRows.Add(new("Independent drop chance", $"{chance:P4}"));
            ItemDetailRows.Add(new("Drops from", string.Join("\n", sources
                .Select(e => $"{e.Game}  ›  {e.Case.Name}")
                .Distinct(StringComparer.OrdinalIgnoreCase))));
        }

        ItemDetailFootnote = c.IsOwned
            ? "Click outside this card or press Close to dismiss."
            : "Open one of the cases above to discover this item.";
    }
}
