using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// Fetches, parses, and locally caches live Path of Exile 2 modifier pools directly from https://poe2db.tw/us/Modifiers
/// (embedded `new ModsView({...})` JSON on each item-class page). Zero third-party auth or telemetry.
/// </summary>
public sealed partial class Poe2DbModifiersClient
{
    private const string BaseOrigin = "https://poe2db.tw";

    private static readonly JsonSerializerOptions CacheJsonOptions = new()
    {
        WriteIndented = false,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly (string Key, Poe2DbModPool Pool, string DefaultTitle)[] KnownCurrencySections =
    [
        ("normal", Poe2DbModPool.Base, "Base"),
        ("destruction", Poe2DbModPool.SpecialCurrency, "Thrud's Might"),
        ("rotmother", Poe2DbModPool.SpecialCurrency, "Rotmother's Ducat"),
        ("chronomancy", Poe2DbModPool.SpecialCurrency, "Uhtred's Sidereus"),
        ("marksman", Poe2DbModPool.SpecialCurrency, "Kolr's Hunt"),
        ("decay", Poe2DbModPool.SpecialCurrency, "Katla's Gloom"),
        ("soul", Poe2DbModPool.SpecialCurrency, "Medved's Tending"),
        ("berserking", Poe2DbModPool.SpecialCurrency, "Vorana's Carnage"),
        ("breach_otherworldly", Poe2DbModPool.SpecialCurrency, "Otherworldly"),
        ("breach_minion", Poe2DbModPool.SpecialCurrency, "Genesis Tree Minion"),
        ("breach_caster", Poe2DbModPool.SpecialCurrency, "Genesis Tree Caster"),
        ("liquid", Poe2DbModPool.SpecialCurrency, "Liquid Emotions"),
        ("desecrated", Poe2DbModPool.Desecrated, "Desecrated Modifiers"),
        ("essence", Poe2DbModPool.Essence, "Essence"),
        ("perfect_essence", Poe2DbModPool.PerfectEssence, "Perfect Essence / Alloy"),
        ("corrupted", Poe2DbModPool.Corrupted, "Corrupted (Vaal Orb)"),
        ("corruption_upgrade", Poe2DbModPool.Corrupted, "Orb of Sacrifice")
    ];

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex BrTagRegex();

    [GeneratedRegex(@"<span\s+class=[""']ndash[""'][^>]*>.*?</span>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex NdashSpanRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();

    [GeneratedRegex(@"href=[""'](?:/us/)?([A-Za-z0-9_\-]+)#ModifiersCalc[""']", RegexOptions.IgnoreCase)]
    private static partial Regex ModifiersIndexLinkRegex();

    [GeneratedRegex(@"<div class=""flex-grow-1 ms-2""><a[^>]+href=""([^""]+)""[^>]*>([^<]+)</a>", RegexOptions.IgnoreCase)]
    private static partial Regex BaseItemAnchorRegex();

    [GeneratedRegex(@"<img[^>]+src=""([^""]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex ImgSrcRegex();

    [GeneratedRegex(@"<div class=""property"">(.*?)</div>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex PropertyDivRegex();

    [GeneratedRegex(@"<div class=""requirements"">(.*?)</div>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex RequirementsDivRegex();

    [GeneratedRegex(@"<div class=""implicitMod"">(.*?)</div>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ImplicitDivRegex();

    [GeneratedRegex(@"Level\s+(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex ReqLevelRegex();

    private readonly HttpClient _http;
    private readonly string _cacheDir;
    private readonly TimeSpan _cacheTtl;

    public static IReadOnlyList<Poe2DbItemCategory> DefaultCategories { get; } =
    [
        // One Handed Weapons
        new("Claws", "Claws", "One Handed Weapons"),
        new("Daggers", "Daggers", "One Handed Weapons"),
        new("Wands", "Wands", "One Handed Weapons"),
        new("One_Hand_Swords", "One Hand Swords", "One Handed Weapons"),
        new("One_Hand_Axes", "One Hand Axes", "One Handed Weapons"),
        new("One_Hand_Maces", "One Hand Maces", "One Handed Weapons"),
        new("Sceptres", "Sceptres", "One Handed Weapons"),
        new("Spears", "Spears", "One Handed Weapons"),
        new("Flails", "Flails", "One Handed Weapons"),

        // Two Handed Weapons
        new("Bows", "Bows", "Two Handed Weapons"),
        new("Staves", "Staves", "Two Handed Weapons"),
        new("Two_Hand_Swords", "Two Hand Swords", "Two Handed Weapons"),
        new("Two_Hand_Axes", "Two Hand Axes", "Two Handed Weapons"),
        new("Two_Hand_Maces", "Two Hand Maces", "Two Handed Weapons"),
        new("Quarterstaves", "Quarterstaves", "Two Handed Weapons"),
        new("Crossbows", "Crossbows", "Two Handed Weapons"),
        new("Traps", "Traps", "Two Handed Weapons"),
        new("Talismans", "Talismans", "Two Handed Weapons"),

        // Jewellery
        new("Amulets", "Amulets", "Jewellery"),
        new("Rings", "Rings", "Jewellery"),

        // Belt
        new("Belts", "Belts", "Belt"),

        // Gloves
        new("Gloves_str", "Gloves(str)", "Gloves"),
        new("Gloves_dex", "Gloves(dex)", "Gloves"),
        new("Gloves_int", "Gloves(int)", "Gloves"),
        new("Gloves_str_dex", "Gloves(str_dex)", "Gloves"),
        new("Gloves_str_int", "Gloves(str_int)", "Gloves"),
        new("Gloves_dex_int", "Gloves(dex_int)", "Gloves"),

        // Boots
        new("Boots_str", "Boots(str)", "Boots"),
        new("Boots_dex", "Boots(dex)", "Boots"),
        new("Boots_int", "Boots(int)", "Boots"),
        new("Boots_str_dex", "Boots(str_dex)", "Boots"),
        new("Boots_str_int", "Boots(str_int)", "Boots"),
        new("Boots_dex_int", "Boots(dex_int)", "Boots"),

        // Body Armours
        new("Body_Armours_str", "Body Armours(str)", "Body Armours"),
        new("Body_Armours_dex", "Body Armours(dex)", "Body Armours"),
        new("Body_Armours_int", "Body Armours(int)", "Body Armours"),
        new("Body_Armours_str_dex", "Body Armours(str_dex)", "Body Armours"),
        new("Body_Armours_str_int", "Body Armours(str_int)", "Body Armours"),
        new("Body_Armours_dex_int", "Body Armours(dex_int)", "Body Armours"),
        new("Body_Armours_str_dex_int", "Body Armours(str_dex_int)", "Body Armours"),

        // Helmets
        new("Helmets_str", "Helmets(str)", "Helmets"),
        new("Helmets_dex", "Helmets(dex)", "Helmets"),
        new("Helmets_int", "Helmets(int)", "Helmets"),
        new("Helmets_str_dex", "Helmets(str_dex)", "Helmets"),
        new("Helmets_str_int", "Helmets(str_int)", "Helmets"),
        new("Helmets_dex_int", "Helmets(dex_int)", "Helmets"),

        // Off-hand
        new("Quivers", "Quivers", "Off-hand"),
        new("Shields_str", "Shields(str)", "Off-hand"),
        new("Shields_str_dex", "Shields(str_dex)", "Off-hand"),
        new("Shields_str_int", "Shields(str_int)", "Off-hand"),
        new("Bucklers", "Bucklers", "Off-hand"),
        new("Foci", "Foci", "Off-hand"),

        // Jewels
        new("Ruby", "Ruby", "Jewels"),
        new("Emerald", "Emerald", "Jewels"),
        new("Sapphire", "Sapphire", "Jewels"),
        new("Diamond", "Diamond", "Jewels"),
        new("Time-Lost_Ruby", "Time-Lost Ruby", "Jewels"),
        new("Time-Lost_Emerald", "Time-Lost Emerald", "Jewels"),
        new("Time-Lost_Sapphire", "Time-Lost Sapphire", "Jewels"),
        new("Time-Lost_Diamond", "Time-Lost Diamond", "Jewels"),

        // Flasks
        new("Life_Flasks", "Life Flasks", "Flasks"),
        new("Mana_Flasks", "Mana Flasks", "Flasks"),
        new("Charms", "Charms", "Flasks"),

        // Relics
        new("Urn_Relic", "Urn Relic", "Relics"),
        new("Amphora_Relic", "Amphora Relic", "Relics"),
        new("Vase_Relic", "Vase Relic", "Relics"),
        new("Seal_Relic", "Seal Relic", "Relics"),
        new("Coffer_Relic", "Coffer Relic", "Relics"),
        new("Tapestry_Relic", "Tapestry Relic", "Relics"),
        new("Incense_Relic", "Incense Relic", "Relics"),

        // Tablet
        new("Breach_Tablet", "Breach Tablet", "Tablet"),
        new("Expedition_Tablet", "Expedition Tablet", "Tablet"),
        new("Delirium_Tablet", "Delirium Tablet", "Tablet"),
        new("Ritual_Tablet", "Ritual Tablet", "Tablet"),
        new("Irradiated_Tablet", "Irradiated Tablet", "Tablet"),
        new("Overseer_Tablet", "Overseer Tablet", "Tablet"),
        new("Abyss_Tablet", "Abyss Tablet", "Tablet"),
        new("Temple_Tablet", "Temple Tablet", "Tablet"),

        // Waystones
        new("Waystones_low_tier", "Waystones(Low)", "Waystones"),
        new("Waystones_mid_tier", "Waystones(Mid)", "Waystones"),
        new("Waystones_top_tier", "Waystones(Top)", "Waystones")
    ];

    public static IReadOnlyList<Poe2DbCategoryGroup> BuildCategoryGroups(IReadOnlyList<Poe2DbItemCategory>? categories = null)
    {
        var list = categories is { Count: > 0 } ? categories : DefaultCategories;
        return list
            .GroupBy(c => c.Group)
            .Select(g => new Poe2DbCategoryGroup(g.Key, g.ToList()))
            .ToList();
    }

    public static IReadOnlyList<Poe2DbCategoryGroup> FilterCategoryGroups(
        IReadOnlyList<Poe2DbCategoryGroup> groups,
        string? searchText)
    {
        if (string.IsNullOrWhiteSpace(searchText))
            return groups;

        var term = searchText.Trim();
        var filtered = new List<Poe2DbCategoryGroup>();

        foreach (var g in groups)
        {
            if (g.GroupName.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                filtered.Add(g);
                continue;
            }

            var matchingItems = g.Items
                .Where(it => it.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase)
                          || it.Slug.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matchingItems.Count > 0)
                filtered.Add(new Poe2DbCategoryGroup(g.GroupName, matchingItems));
        }

        return filtered;
    }

    public string CacheDirectory => _cacheDir;

    public Poe2DbModifiersClient(HttpClient? httpClient = null, string? cacheDirectory = null, TimeSpan? cacheTtl = null)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("PoE2Companion/1.0 (Local Crafting Preview)");

        _cacheDir = string.IsNullOrWhiteSpace(cacheDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PoE2Companion", "poe2db_cache")
            : cacheDirectory;

        _cacheTtl = cacheTtl ?? TimeSpan.FromHours(24);
    }

    /// <summary>
    /// Fetches live modifier data for the requested item class from https://poe2db.tw/us/{Slug},
    /// using the local disk cache unless expired or forceRefresh is true.
    /// </summary>
    public async Task<Poe2DbItemClassDataset> GetItemClassModifiersAsync(
        Poe2DbItemCategory category,
        bool forceRefresh = false,
        CancellationToken ct = default)
    {
        var cachePath = Path.Combine(_cacheDir, $"{SanitizeFileName(category.Slug)}_v3.json");

        if (!forceRefresh && File.Exists(cachePath))
        {
            try
            {
                var cachedJson = await File.ReadAllTextAsync(cachePath, ct);
                var cached = JsonSerializer.Deserialize<Poe2DbItemClassDataset>(cachedJson, CacheJsonOptions);
                if (cached is { Modifiers.Count: > 0 } && (DateTimeOffset.UtcNow - cached.FetchedAtUtc) <= _cacheTtl)
                    return cached;
            }
            catch
            {
                // Ignore corrupt cache and refetch
            }
        }

        var url = $"{BaseOrigin}/us/{category.Slug}";
        using var resp = await _http.GetAsync(url, ct);
        resp.EnsureSuccessStatusCode();

        var html = await resp.Content.ReadAsStringAsync(ct);
        var dataset = ParseItemClassPageHtml(html, category);

        try
        {
            Directory.CreateDirectory(_cacheDir);
            var serialized = JsonSerializer.Serialize(dataset, CacheJsonOptions);
            await File.WriteAllTextAsync(cachePath, serialized, ct);
        }
        catch
        {
            // Cache write failure is non-fatal
        }

        return dataset;
    }

    /// <summary>
    /// Fetches https://poe2db.tw/us/Modifiers and discovers any additional item class slugs not in DefaultCategories.
    /// </summary>
    public async Task<IReadOnlyList<Poe2DbItemCategory>> FetchAvailableCategoriesAsync(CancellationToken ct = default)
    {
        var merged = DefaultCategories.ToList();
        var known = merged.Select(c => c.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var resp = await _http.GetAsync($"{BaseOrigin}/us/Modifiers", ct);
            if (!resp.IsSuccessStatusCode)
                return merged;

            var html = await resp.Content.ReadAsStringAsync(ct);
            foreach (Match m in ModifiersIndexLinkRegex().Matches(html))
            {
                var slug = m.Groups[1].Value.Trim();
                if (string.IsNullOrWhiteSpace(slug) || known.Contains(slug))
                    continue;

                known.Add(slug);
                var display = slug.Replace('_', ' ');
                merged.Add(new Poe2DbItemCategory(slug, display, "Other (poe2db)"));
            }
        }
        catch
        {
            // Keep default categories on network error
        }

        return merged;
    }

    /// <summary>
    /// Parses the embedded `new ModsView({...})` JSON inside a poe2db.tw item-class HTML page,
    /// preserving all separate currency sections (Base, Thrud's Might, Desecrated, Essence, Perfect Essence, Corrupted, etc.).
    /// </summary>
    public static Poe2DbItemClassDataset ParseItemClassPageHtml(string html, Poe2DbItemCategory category)
    {
        var json = ExtractModsViewJson(html);
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException($"Could not locate embedded `new ModsView(...)` modifier data on {category.Url}.");

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var configTitles = ReadConfigTitles(root);
        var rawMods = new List<Poe2DbModifier>();
        int seq = 0;

        foreach (var (key, pool, defaultTitle) in KnownCurrencySections)
        {
            var title = configTitles.TryGetValue(key, out var cfgTitle) && !string.IsNullOrWhiteSpace(cfgTitle)
                ? cfgTitle
                : defaultTitle;

            // Normalize poe2db's perfect_essence title for clarity
            if (key == "perfect_essence" && title.Equals("Perfect Essence", StringComparison.OrdinalIgnoreCase))
                title = "Perfect Essence / Alloy";
            else if (key == "desecrated" && title.Equals("Desecrated", StringComparison.OrdinalIgnoreCase))
                title = "Desecrated Modifiers";

            ParsePoolArray(root, key, pool, title, rawMods, ref seq);
        }

        var tiered = AssignTiers(rawMods);
        var baseItems = ParseBaseItemTypes(html);

        return new Poe2DbItemClassDataset(
            Slug: category.Slug,
            DisplayName: category.DisplayName,
            SourceUrl: category.Url,
            FetchedAtUtc: DateTimeOffset.UtcNow,
            Modifiers: tiered,
            BaseItems: baseItems);
    }

    /// <summary>
    /// Extracts all specific base item types (e.g. Dualstring Bow, Gemini Bow, Breach Ring)
    /// along with their base stats, level requirements, and implicit modifiers from the poe2db class HTML page.
    /// </summary>
    public static IReadOnlyList<Poe2DbBaseItemType> ParseBaseItemTypes(string html)
    {
        var results = new List<Poe2DbBaseItemType>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        const string cardSplit = "<div class=\"d-flex border-top rounded\">";
        var chunks = html.Split(cardSplit, StringSplitOptions.RemoveEmptyEntries);

        foreach (var chunk in chunks)
        {
            if (!chunk.Contains("Poe_Data_BaseItemTypes_hover", StringComparison.OrdinalIgnoreCase))
                continue;

            // Trim chunk at next column/section boundary while keeping the final inner </div> intact
            int endIdx = chunk.IndexOf("</div></div></div></div>", StringComparison.Ordinal);
            var card = endIdx > 0 ? chunk[..(endIdx + 6)] : chunk;

            var anchorMatch = BaseItemAnchorRegex().Match(card);
            if (!anchorMatch.Success)
                continue;

            var slug = anchorMatch.Groups[1].Value.Trim().TrimStart('/');
            if (slug.StartsWith("us/", StringComparison.OrdinalIgnoreCase))
                slug = slug[3..];
            var name = CleanHtml(anchorMatch.Groups[2].Value);
            if (string.IsNullOrWhiteSpace(name) || !seen.Add(name))
                continue;

            var imgMatch = ImgSrcRegex().Match(card);
            string? iconUrl = imgMatch.Success ? imgMatch.Groups[1].Value.Trim() : null;

            var props = PropertyDivRegex().Matches(card)
                .Select(m => CleanHtml(m.Groups[1].Value))
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToList();

            var reqMatch = RequirementsDivRegex().Match(card);
            var reqText = reqMatch.Success ? CleanHtml(reqMatch.Groups[1].Value) : string.Empty;
            int reqLvl = 0;
            if (!string.IsNullOrWhiteSpace(reqText))
            {
                var lvlMatch = ReqLevelRegex().Match(reqText);
                if (lvlMatch.Success)
                    int.TryParse(lvlMatch.Groups[1].Value, out reqLvl);
            }

            var implicits = ImplicitDivRegex().Matches(card)
                .Select(m => CleanHtml(m.Groups[1].Value))
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToList();

            results.Add(new Poe2DbBaseItemType(
                Name: name,
                Slug: slug,
                IconUrl: iconUrl,
                RequiredLevel: reqLvl,
                PropertiesSummary: string.Join(" · ", props),
                RequirementsText: reqText,
                ImplicitMod: string.Join(" / ", implicits)));
        }

        return results;
    }

    private static Dictionary<string, string> ReadConfigTitles(JsonElement root)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("config", out var cfg) || cfg.ValueKind != JsonValueKind.Object)
            return dict;

        foreach (var prop in cfg.EnumerateObject())
        {
            if (prop.Value.ValueKind == JsonValueKind.Object && prop.Value.TryGetProperty("title", out var titleEl))
            {
                var cleaned = CleanHtml(titleEl.GetString() ?? string.Empty);
                if (!string.IsNullOrWhiteSpace(cleaned))
                    dict[prop.Name] = cleaned;
            }
        }

        return dict;
    }

    /// <summary>
    /// Extracts the balanced JSON object passed to `new ModsView({...})` without breaking on `);` inside strings.
    /// </summary>
    public static string? ExtractModsViewJson(string html)
    {
        const string marker = "new ModsView(";
        int startMarker = html.IndexOf(marker, StringComparison.Ordinal);
        if (startMarker < 0)
            return null;

        int jsonStart = html.IndexOf('{', startMarker + marker.Length);
        if (jsonStart < 0)
            return null;

        int depth = 0;
        bool inString = false;
        bool escaped = false;

        for (int i = jsonStart; i < html.Length; i++)
        {
            char c = html[i];
            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (c == '\\')
                {
                    escaped = true;
                }
                else if (c == '"')
                {
                    inString = false;
                }
                continue;
            }

            if (c == '"')
            {
                inString = true;
            }
            else if (c == '{')
            {
                depth++;
            }
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                    return html[jsonStart..(i + 1)];
            }
        }

        return null;
    }

    /// <summary>
    /// Maps a copied/parsed PoE 2 item to its best matching poe2db.tw item-class page.
    /// </summary>
    public static Poe2DbItemCategory SuggestCategoryForItem(ParsedItem item, IReadOnlyList<Poe2DbItemCategory>? available = null)
    {
        var list = available is { Count: > 0 } ? available : DefaultCategories;
        var cls = item.ItemClass.Trim().ToLowerInvariant();
        var baseName = item.BaseType.Trim().ToLowerInvariant();

        string slug;

        if (cls.Contains("waystone") || baseName.Contains("waystone"))
        {
            int tier = item.WaystoneTier ?? 11;
            slug = tier <= 5 ? "Waystones_low_tier" : tier <= 10 ? "Waystones_mid_tier" : "Waystones_top_tier";
        }
        else if (cls.Contains("tablet") || baseName.Contains("tablet"))
        {
            if (baseName.Contains("breach")) slug = "Breach_Tablet";
            else if (baseName.Contains("expedition")) slug = "Expedition_Tablet";
            else if (baseName.Contains("delirium")) slug = "Delirium_Tablet";
            else if (baseName.Contains("ritual")) slug = "Ritual_Tablet";
            else if (baseName.Contains("irradiated")) slug = "Irradiated_Tablet";
            else if (baseName.Contains("overseer")) slug = "Overseer_Tablet";
            else if (baseName.Contains("abyss")) slug = "Abyss_Tablet";
            else slug = "Temple_Tablet";
        }
        else if (cls.Contains("relic") || baseName.Contains("relic"))
        {
            if (baseName.Contains("urn")) slug = "Urn_Relic";
            else if (baseName.Contains("amphora")) slug = "Amphora_Relic";
            else if (baseName.Contains("vase")) slug = "Vase_Relic";
            else if (baseName.Contains("seal")) slug = "Seal_Relic";
            else if (baseName.Contains("coffer")) slug = "Coffer_Relic";
            else if (baseName.Contains("tapestry")) slug = "Tapestry_Relic";
            else slug = "Incense_Relic";
        }
        else if (cls.Contains("charm") || baseName.Contains("charm")) slug = "Charms";
        else if (cls.Contains("life flask") || baseName.Contains("life flask")) slug = "Life_Flasks";
        else if (cls.Contains("mana flask") || baseName.Contains("mana flask")) slug = "Mana_Flasks";
        else if (cls.Contains("jewel") || baseName.Contains("ruby") || baseName.Contains("emerald") || baseName.Contains("sapphire") || baseName.Contains("diamond"))
        {
            bool timeLost = baseName.Contains("time-lost");
            if (baseName.Contains("ruby")) slug = timeLost ? "Time-Lost_Ruby" : "Ruby";
            else if (baseName.Contains("emerald")) slug = timeLost ? "Time-Lost_Emerald" : "Emerald";
            else if (baseName.Contains("sapphire")) slug = timeLost ? "Time-Lost_Sapphire" : "Sapphire";
            else slug = timeLost ? "Time-Lost_Diamond" : "Diamond";
        }
        else if (cls.Contains("ring")) slug = "Rings";
        else if (cls.Contains("amulet")) slug = "Amulets";
        else if (cls.Contains("belt")) slug = "Belts";
        else if (cls.Contains("quiver")) slug = "Quivers";
        else if (cls.Contains("focus") || cls.Contains("foci")) slug = "Foci";
        else if (cls.Contains("buckler")) slug = "Bucklers";
        else if (cls.Contains("crossbow")) slug = "Crossbows";
        else if (cls.Contains("bow")) slug = "Bows";
        else if (cls.Contains("quarterstaff") || cls.Contains("quarterstaves")) slug = "Quarterstaves";
        else if (cls.Contains("wand")) slug = "Wands";
        else if (cls.Contains("sceptre")) slug = "Sceptres";
        else if (cls.Contains("staff") || cls.Contains("staves")) slug = "Staves";
        else if (cls.Contains("spear")) slug = "Spears";
        else if (cls.Contains("dagger")) slug = "Daggers";
        else if (cls.Contains("claw")) slug = "Claws";
        else if (cls.Contains("flail")) slug = "Flails";
        else if (cls.Contains("trap")) slug = "Traps";
        else if (cls.Contains("talisman")) slug = "Talismans";
        else if (cls.Contains("two hand mace")) slug = "Two_Hand_Maces";
        else if (cls.Contains("one hand mace") || cls.Contains("mace")) slug = "One_Hand_Maces";
        else if (cls.Contains("two hand sword")) slug = "Two_Hand_Swords";
        else if (cls.Contains("one hand sword") || cls.Contains("sword")) slug = "One_Hand_Swords";
        else if (cls.Contains("two hand axe")) slug = "Two_Hand_Axes";
        else if (cls.Contains("one hand axe") || cls.Contains("axe")) slug = "One_Hand_Axes";
        else if (cls.Contains("body armour"))
            slug = ResolveArmourSlug("Body_Armours", item.Defences, allowTriple: true);
        else if (cls.Contains("helmet"))
            slug = ResolveArmourSlug("Helmets", item.Defences, allowTriple: false);
        else if (cls.Contains("glove"))
            slug = ResolveArmourSlug("Gloves", item.Defences, allowTriple: false);
        else if (cls.Contains("boot"))
            slug = ResolveArmourSlug("Boots", item.Defences, allowTriple: false);
        else if (cls.Contains("shield"))
        {
            bool hasEv = (item.Defences?.Evasion ?? 0) > 0;
            bool hasEs = (item.Defences?.EnergyShield ?? 0) > 0;
            slug = hasEv ? "Shields_str_dex" : hasEs ? "Shields_str_int" : "Shields_str";
        }
        else
            slug = "Bows";

        return list.FirstOrDefault(c => c.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase)) ?? list[0];
    }

    /// <summary>
    /// Matches a ParsedItem's existing modifiers against a poe2db dataset to discover which ModFamilies and Tags
    /// are already on the item (used to block duplicate mod families and power Homogenising Omen filtering).
    /// </summary>
    public static (HashSet<string> ExistingFamilies, HashSet<string> ExistingTags) DetectExistingModFamiliesAndTags(
        ParsedItem item,
        Poe2DbItemClassDataset dataset)
    {
        var families = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var candidates = dataset.Modifiers
            .Where(m => m.Pool is Poe2DbModPool.Base or Poe2DbModPool.Desecrated or Poe2DbModPool.SpecialCurrency)
            .ToList();

        foreach (var mod in item.Mods)
        {
            if (mod.Kind is ModKind.Implicit or ModKind.Enchant or ModKind.Rune)
                continue;

            var normItem = WellOfSoulsMatcherService.NormalizeForMatching(mod.RawText);
            if (string.IsNullOrWhiteSpace(normItem))
                continue;

            var itemTokens = Tokenize(normItem);
            if (itemTokens.Count == 0)
                continue;

            Poe2DbModifier? best = null;
            double bestScore = 0;

            foreach (var cand in candidates)
            {
                var candTokens = Tokenize(cand.NormalizedPattern);
                if (candTokens.Count == 0)
                    continue;

                int inter = itemTokens.Count(t => candTokens.Contains(t));
                int union = itemTokens.Count + candTokens.Count - inter;
                double jaccard = union > 0 ? (double)inter / union : 0;
                double coverage = (double)inter / candTokens.Count;
                double score = (jaccard * 0.6) + (coverage * 0.4);

                if (score > bestScore)
                {
                    bestScore = score;
                    best = cand;
                }
            }

            if (best is not null && bestScore >= 0.58)
            {
                if (!string.IsNullOrWhiteSpace(best.ModFamily))
                    families.Add(best.ModFamily);

                foreach (var t in best.Tags)
                {
                    if (!t.EndsWith("_mod", StringComparison.OrdinalIgnoreCase))
                        tags.Add(t);
                }
            }
        }

        return (families, tags);
    }

    private static string ResolveArmourSlug(string prefix, DefenceInfo? def, bool allowTriple)
    {
        bool ar = (def?.Armour ?? 0) > 0;
        bool ev = (def?.Evasion ?? 0) > 0;
        bool es = (def?.EnergyShield ?? 0) > 0;

        if (ar && ev && es && allowTriple) return $"{prefix}_str_dex_int";
        if (ar && ev) return $"{prefix}_str_dex";
        if (ar && es) return $"{prefix}_str_int";
        if (ev && es) return $"{prefix}_dex_int";
        if (ev) return $"{prefix}_dex";
        if (es) return $"{prefix}_int";
        return $"{prefix}_str";
    }

    private static void ParsePoolArray(
        JsonElement root,
        string propertyName,
        Poe2DbModPool pool,
        string sectionTitle,
        List<Poe2DbModifier> output,
        ref int seq)
    {
        if (!root.TryGetProperty(propertyName, out var arr) || arr.ValueKind != JsonValueKind.Array)
            return;

        foreach (var item in arr.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                continue;

            var rawStr = GetString(item, "str");
            var displayText = CleanHtml(rawStr);
            if (string.IsNullOrWhiteSpace(displayText))
                continue;

            var rawName = GetString(item, "Name");
            var cleanName = CleanHtml(rawName);
            var genId = GetString(item, "ModGenerationTypeID");
            var affixKind = genId switch
            {
                "1" => "Prefix",
                "2" => "Suffix",
                "5" => "Corrupted",
                _ => pool == Poe2DbModPool.Corrupted ? "Corrupted" : "Mod"
            };

            int level = Math.Max(1, GetInt(item, "Level", fallback: 1));
            int weight = Math.Max(0, GetInt(item, "DropChance", fallback: pool is Poe2DbModPool.Essence or Poe2DbModPool.PerfectEssence ? 0 : 1));
            bool removes = GetBool(item, "Removes");

            var families = GetStringArray(item, "ModFamilyList");
            var family = families.Count > 0 ? families[0] : (GetString(item, "Code") is { Length: > 0 } code ? code : displayText);

            var tags = GetStringArray(item, "fossil_no");
            var poolLabel = ResolvePoolLabel(pool, sectionTitle, tags);
            string? sourceCurrency = pool is Poe2DbModPool.Essence or Poe2DbModPool.PerfectEssence
                ? cleanName
                : null;

            var normalized = WellOfSoulsMatcherService.NormalizeForMatching(displayText);
            output.Add(new Poe2DbModifier(
                Id: $"{propertyName}_{++seq}",
                Name: cleanName,
                AffixKind: affixKind,
                Pool: pool,
                PoolLabel: poolLabel,
                Tier: 1,
                RequiredLevel: level,
                Weight: weight,
                ModFamily: family,
                DisplayText: displayText,
                NormalizedPattern: normalized,
                Tags: tags,
                SourceCurrency: sourceCurrency,
                RemovesRandomMod: removes,
                SectionKey: propertyName,
                SectionTitle: sectionTitle));
        }
    }

    private static List<Poe2DbModifier> AssignTiers(List<Poe2DbModifier> rawMods)
    {
        var result = new List<Poe2DbModifier>(rawMods.Count);

        foreach (var group in rawMods.GroupBy(m => (m.SectionKey, m.AffixKind, m.ModFamily)))
        {
            if (group.Any(m => m.Pool == Poe2DbModPool.Corrupted))
            {
                foreach (var m in group)
                    result.Add(m with { Tier = 0 });
                continue;
            }

            // Highest required iLvl = Tier 1 (PoE 2 standard tier numbering)
            var ordered = group
                .OrderByDescending(m => m.RequiredLevel)
                .ThenBy(m => m.Weight)
                .ToList();

            for (int i = 0; i < ordered.Count; i++)
                result.Add(ordered[i] with { Tier = i + 1 });
        }

        return result;
    }

    private static string ResolvePoolLabel(Poe2DbModPool pool, string sectionTitle, IReadOnlyList<string> tags)
    {
        if (pool == Poe2DbModPool.Desecrated)
        {
            if (tags.Any(t => t.Equals("ulaman_mod", StringComparison.OrdinalIgnoreCase))) return "Ulaman";
            if (tags.Any(t => t.Equals("amanamu_mod", StringComparison.OrdinalIgnoreCase))) return "Amanamu";
            if (tags.Any(t => t.Equals("kurgal_mod", StringComparison.OrdinalIgnoreCase))) return "Kurgal";
            return "Desecrated";
        }

        return pool switch
        {
            Poe2DbModPool.Base => "Base",
            Poe2DbModPool.Essence => "Essence",
            Poe2DbModPool.PerfectEssence => "Perfect Essence",
            Poe2DbModPool.Corrupted => sectionTitle,
            Poe2DbModPool.SpecialCurrency => sectionTitle,
            _ => sectionTitle
        };
    }

    public static string CleanHtml(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var s = BrTagRegex().Replace(raw, " / ");
        s = NdashSpanRegex().Replace(s, "-");
        s = HtmlTagRegex().Replace(s, string.Empty);
        s = WebUtility.HtmlDecode(s);
        s = s.Replace("—", "-").Replace("–", "-");
        return MultiSpaceRegex().Replace(s, " ").Trim();
    }

    private static string GetString(JsonElement obj, string prop)
    {
        if (!obj.TryGetProperty(prop, out var el))
            return string.Empty;

        return el.ValueKind switch
        {
            JsonValueKind.String => el.GetString() ?? string.Empty,
            JsonValueKind.Number => el.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => string.Empty
        };
    }

    private static int GetInt(JsonElement obj, string prop, int fallback)
    {
        if (!obj.TryGetProperty(prop, out var el))
            return fallback;

        if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var i))
            return i;

        if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), out var parsed))
            return parsed;

        return fallback;
    }

    private static bool GetBool(JsonElement obj, string prop)
    {
        if (!obj.TryGetProperty(prop, out var el))
            return false;

        return el.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.String => el.GetString() is "1" or "true" or "True",
            JsonValueKind.Number => el.TryGetInt32(out var n) && n != 0,
            _ => false
        };
    }

    private static List<string> GetStringArray(JsonElement obj, string prop)
    {
        var list = new List<string>();
        if (!obj.TryGetProperty(prop, out var el) || el.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var item in el.EnumerateArray())
        {
            var s = item.ValueKind == JsonValueKind.String ? item.GetString() : item.GetRawText();
            if (!string.IsNullOrWhiteSpace(s))
                list.Add(s.Trim());
        }

        return list;
    }

    private static HashSet<string> Tokenize(string normalized) =>
        normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t != "#" && t.Length > 1)
            .ToHashSet(StringComparer.Ordinal);

    private static string SanitizeFileName(string slug) =>
        string.Concat(slug.Select(c => char.IsLetterOrDigit(c) || c is '_' or '-' ? c : '_'));
}
