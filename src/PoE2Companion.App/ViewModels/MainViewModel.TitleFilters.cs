using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.ViewModels;

public sealed partial class MainViewModel
{
    // =========================================================================
    // TITLE SHOP FILTERS (Customise screen)
    // =========================================================================
    public IReadOnlyList<string> TitleOwnershipOptions { get; } = ["All", "Unpurchased", "Purchased", "Equipped"];
    public IReadOnlyList<string> TitleCurrencyOptions { get; } = ["Any currency", "💰 Money", "💎 Diamond", "Free"];
    public IReadOnlyList<string> TitleCategoryOptions { get; } =
        ["All categories", "Prestige", "Godly", "Winged Gods", "Diamond Exclusive", "MW2 Calling Cards", "Ascension"];
    public IReadOnlyList<string> TitleTierOptions { get; } =
        ["All tiers", "Starter", "Rare", "Epic", "Legendary", "Mythic", "Transcendent", "Apex"];
    public IReadOnlyList<string> TitleSortOptions { get; } =
        ["Default order", "Price: low → high", "Price: high → low", "Name A → Z", "Owned first", "Unowned first"];

    [ObservableProperty] private string _titleFilterOwnership = "All";
    [ObservableProperty] private string _titleFilterCurrency = "Any currency";
    [ObservableProperty] private string _titleFilterCategory = "All categories";
    [ObservableProperty] private string _titleFilterTier = "All tiers";
    [ObservableProperty] private string _titleSort = "Default order";
    [ObservableProperty] private string _titleSearchText = string.Empty;
    [ObservableProperty] private bool _titleOnlyAffordable;
    [ObservableProperty] private string _titleFilterSummary = string.Empty;

    public ObservableCollection<ProfileTitleItemVm> FilteredTitleShopItems { get; } = [];

    partial void OnTitleFilterOwnershipChanged(string value) => ApplyTitleFilters();
    partial void OnTitleFilterCurrencyChanged(string value) => ApplyTitleFilters();
    partial void OnTitleFilterCategoryChanged(string value) => ApplyTitleFilters();
    partial void OnTitleFilterTierChanged(string value) => ApplyTitleFilters();
    partial void OnTitleSortChanged(string value) => ApplyTitleFilters();
    partial void OnTitleSearchTextChanged(string value) => ApplyTitleFilters();
    partial void OnTitleOnlyAffordableChanged(bool value) => ApplyTitleFilters();

    private static string TitleCategoryOf(ProfileTitleDefinition def)
    {
        if (def.Id.StartsWith("asc_", StringComparison.OrdinalIgnoreCase)) return "Ascension";
        if (def.HasBannerImage || def.Id.StartsWith("mw2_", StringComparison.OrdinalIgnoreCase)) return "MW2 Calling Cards";
        if (def.Id.StartsWith("wing", StringComparison.OrdinalIgnoreCase)) return "Winged Gods";
        if (def.IsDiamondOnly) return "Diamond Exclusive";
        if (def.Id.StartsWith("god_", StringComparison.OrdinalIgnoreCase)) return "Godly";
        return "Prestige";
    }

    private bool CanAffordTitle(ProfileTitleItemVm t)
    {
        if (t.IsOwned) return false;
        if (IsDevInfiniteMoneyActive) return true;
        return t.Def.IsDiamondOnly
            ? _diamonds >= t.Def.DiamondPrice
            : _walletBalanceUsd + 0.001 >= t.Def.PriceUsd;
    }

    private bool _suspendTitleFilters;

    private void ApplyTitleFilters()
    {
        if (_suspendTitleFilters) return;
        IEnumerable<ProfileTitleItemVm> q = PrestigeTitleShopItems;

        q = TitleFilterOwnership switch
        {
            "Unpurchased" => q.Where(t => !t.IsOwned),
            "Purchased" => q.Where(t => t.IsOwned),
            "Equipped" => q.Where(t => t.IsEquipped),
            _ => q
        };

        q = TitleFilterCurrency switch
        {
            "💰 Money" => q.Where(t => !t.Def.IsDiamondOnly && t.Def.PriceUsd > 0),
            "💎 Diamond" => q.Where(t => t.Def.IsDiamondOnly),
            "Free" => q.Where(t => !t.Def.IsDiamondOnly && t.Def.PriceUsd <= 0),
            _ => q
        };

        if (TitleFilterCategory != "All categories")
            q = q.Where(t => TitleCategoryOf(t.Def) == TitleFilterCategory);

        if (TitleFilterTier != "All tiers")
            q = q.Where(t => t.TierLabel.Equals(TitleFilterTier, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(TitleSearchText))
        {
            string needle = TitleSearchText.Trim();
            q = q.Where(t => t.Title.Contains(needle, StringComparison.OrdinalIgnoreCase)
                             || t.Description.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }

        if (TitleOnlyAffordable)
            q = q.Where(CanAffordTitle);

        // Diamond titles have no dollar price, so sort them by their diamond cost (scaled above every money title).
        static double SortPrice(ProfileTitleItemVm t) => t.Def.IsDiamondOnly ? 1e60 + t.Def.DiamondPrice : t.Def.PriceUsd;

        q = TitleSort switch
        {
            "Price: low → high" => q.OrderBy(SortPrice),
            "Price: high → low" => q.OrderByDescending(SortPrice),
            "Name A → Z" => q.OrderBy(t => t.Title, StringComparer.OrdinalIgnoreCase),
            "Owned first" => q.OrderByDescending(t => t.IsOwned),
            "Unowned first" => q.OrderBy(t => t.IsOwned),
            _ => q
        };

        var result = q.ToList();
        FilteredTitleShopItems.Clear();
        foreach (var item in result) FilteredTitleShopItems.Add(item);

        int owned = PrestigeTitleShopItems.Count(t => t.IsOwned);
        TitleFilterSummary = $"Showing {result.Count} of {PrestigeTitleShopItems.Count} titles  ·  {owned} owned";
    }

    [RelayCommand]
    private void ResetTitleFilters()
    {
        _suspendTitleFilters = true;
        try
        {
            TitleFilterOwnership = "All";
            TitleFilterCurrency = "Any currency";
            TitleFilterCategory = "All categories";
            TitleFilterTier = "All tiers";
            TitleSort = "Default order";
            TitleSearchText = string.Empty;
            TitleOnlyAffordable = false;
        }
        finally
        {
            _suspendTitleFilters = false;
        }
        ApplyTitleFilters();
    }
}
