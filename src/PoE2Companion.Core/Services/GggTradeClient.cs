using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// Direct public client for the official Path of Exile 2 Trade API (www.pathofexile.com).
/// Supports live Trade2 stat resolution (cached locally), interactive modifier filtering,
/// min/max roll bounds, broad category comparison, and GGG rate-limit header pacing.
/// </summary>
public sealed partial class GggTradeClient
{
    private const string BaseUrl = "https://www.pathofexile.com";

    [GeneratedRegex(@"[+-]?\d+(?:\.\d+)?")]
    private static partial Regex NumberRegex();

    [GeneratedRegex(@"\s*\(local\)\s*", RegexOptions.IgnoreCase)]
    private static partial Regex LocalSuffixRegex();

    [GeneratedRegex(@"[^a-z0-9#%\s]+")]
    private static partial Regex PunctRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();

    private readonly HttpClient _http;
    private readonly string _statsCachePath;
    private DateTimeOffset _nextAllowedRequestUtc = DateTimeOffset.MinValue;
    private IReadOnlyList<TradeStatEntry> _statsCatalog = [];
    private Dictionary<(string Type, string Normalized), TradeStatEntry> _exactLookup = new();
    private readonly SemaphoreSlim _statsLock = new(1, 1);

    public IReadOnlyList<TradeStatEntry> StatsCatalog => _statsCatalog;

    public GggTradeClient(HttpClient? httpClient = null, string? statsCachePath = null)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
        {
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("PoE2Companion/0.3 (Local Privacy-First Overlay)");
        }

        _statsCachePath = string.IsNullOrWhiteSpace(statsCachePath)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PoE2Companion", "trade2_stats_cache.json")
            : statsCachePath;
    }

    public async Task<IReadOnlyList<string>> GetLeaguesAsync(CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.GetAsync($"{BaseUrl}/api/trade2/data/leagues", ct);
            if (!resp.IsSuccessStatusCode)
                return ["Standard", "Hardcore"];

            using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (!doc.RootElement.TryGetProperty("result", out var arr) || arr.ValueKind != JsonValueKind.Array)
                return ["Standard", "Hardcore"];

            var leagues = new List<string>();
            foreach (var item in arr.EnumerateArray())
            {
                if (item.TryGetProperty("id", out var idProp) && idProp.GetString() is { Length: > 0 } id)
                    leagues.Add(id);
            }
            return leagues.Count > 0 ? leagues : ["Standard", "Hardcore"];
        }
        catch
        {
            return ["Standard", "Hardcore"];
        }
    }

    /// <summary>
    /// Ensures the official PoE 2 Trade API stats dictionary is loaded (from 7-day local disk cache or live API).
    /// </summary>
    public async Task<IReadOnlyList<TradeStatEntry>> EnsureStatsLoadedAsync(bool forceRefresh = false, CancellationToken ct = default)
    {
        if (!forceRefresh && _statsCatalog.Count > 0)
            return _statsCatalog;

        await _statsLock.WaitAsync(ct);
        try
        {
            if (!forceRefresh && _statsCatalog.Count > 0)
                return _statsCatalog;

            if (!forceRefresh && File.Exists(_statsCachePath))
            {
                try
                {
                    var age = DateTimeOffset.UtcNow - File.GetLastWriteTimeUtc(_statsCachePath);
                    if (age <= TimeSpan.FromDays(7))
                    {
                        var cachedJson = await File.ReadAllTextAsync(_statsCachePath, ct);
                        var parsed = ParseStatsCatalogJson(cachedJson);
                        if (parsed.Count > 0)
                        {
                            SetStatsCatalog(parsed);
                            return _statsCatalog;
                        }
                    }
                }
                catch
                {
                    // Ignore corrupt cache and refetch
                }
            }

            try
            {
                using var resp = await _http.GetAsync($"{BaseUrl}/api/trade2/data/stats", ct);
                if (resp.IsSuccessStatusCode)
                {
                    var rawJson = await resp.Content.ReadAsStringAsync(ct);
                    var parsed = ParseStatsCatalogJson(rawJson);
                    if (parsed.Count > 0)
                    {
                        SetStatsCatalog(parsed);
                        try
                        {
                            var dir = Path.GetDirectoryName(_statsCachePath);
                            if (!string.IsNullOrWhiteSpace(dir))
                                Directory.CreateDirectory(dir);
                            await File.WriteAllTextAsync(_statsCachePath, rawJson, ct);
                        }
                        catch
                        {
                            // Non-fatal cache write error
                        }
                    }
                }
            }
            catch
            {
                // Offline fallback: leave empty, searches still work by base/class/ilvl
            }

            return _statsCatalog;
        }
        finally
        {
            _statsLock.Release();
        }
    }

    public static IReadOnlyList<TradeStatEntry> ParseStatsCatalogJson(string rawJson)
    {
        var list = new List<TradeStatEntry>();
        using var doc = JsonDocument.Parse(rawJson);
        if (!doc.RootElement.TryGetProperty("result", out var groups) || groups.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var group in groups.EnumerateArray())
        {
            var groupId = group.TryGetProperty("id", out var gidEl) ? gidEl.GetString() ?? "explicit" : "explicit";
            if (!group.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array)
                continue;

            foreach (var entry in entries.EnumerateArray())
            {
                var id = entry.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                var text = entry.TryGetProperty("text", out var txtEl) ? txtEl.GetString() : null;
                var type = entry.TryGetProperty("type", out var typeEl) ? typeEl.GetString() ?? groupId : groupId;

                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(text))
                    continue;

                var normalized = NormalizeStatText(text);
                if (string.IsNullOrWhiteSpace(normalized))
                    continue;

                list.Add(new TradeStatEntry(id, text, type.ToLowerInvariant(), normalized));
            }
        }

        return list;
    }

    private void SetStatsCatalog(IReadOnlyList<TradeStatEntry> entries)
    {
        _statsCatalog = entries;
        var dict = new Dictionary<(string Type, string Normalized), TradeStatEntry>();
        foreach (var e in entries)
        {
            var key = (e.Type, e.NormalizedPattern);
            dict.TryAdd(key, e);
        }
        _exactLookup = dict;
    }

    /// <summary>
    /// Resolves a parsed PoE 2 item modifier to its official GGG Trade2 API stat entry.
    /// </summary>
    public TradeStatEntry? ResolveModToTradeStat(ParsedMod mod, IReadOnlyList<TradeStatEntry>? overrideCatalog = null)
    {
        var catalog = overrideCatalog ?? _statsCatalog;
        if (catalog.Count == 0)
            return null;

        var norm = NormalizeStatText(mod.NormalizedTemplate);
        if (string.IsNullOrWhiteSpace(norm))
            norm = NormalizeStatText(mod.RawText);
        if (string.IsNullOrWhiteSpace(norm))
            return null;

        var preferredTypes = GetPreferredStatTypes(mod.Kind);

        // 1. Fast exact normalized lookup (using indexed dictionary when using instance catalog)
        if (overrideCatalog is null && _exactLookup.Count > 0)
        {
            foreach (var t in preferredTypes)
            {
                if (_exactLookup.TryGetValue((t, norm), out var exact))
                    return exact;
            }
        }
        else
        {
            foreach (var t in preferredTypes)
            {
                var exact = catalog.FirstOrDefault(e => e.Type == t && e.NormalizedPattern == norm);
                if (exact is not null)
                    return exact;
            }
        }

        // 2. Fallback: high-confidence token overlap within preferred stat types
        var modTokens = Tokenize(norm);
        if (modTokens.Count < 2)
            return null;

        TradeStatEntry? best = null;
        double bestScore = 0;

        foreach (var t in preferredTypes)
        {
            foreach (var cand in catalog)
            {
                if (cand.Type != t)
                    continue;

                var candTokens = Tokenize(cand.NormalizedPattern);
                if (candTokens.Count == 0)
                    continue;

                int inter = modTokens.Count(tok => candTokens.Contains(tok));
                int union = modTokens.Count + candTokens.Count - inter;
                double jaccard = union > 0 ? (double)inter / union : 0;
                double coverage = (double)inter / Math.Max(modTokens.Count, candTokens.Count);
                double score = (jaccard * 0.65) + (coverage * 0.35);

                if (score > bestScore)
                {
                    bestScore = score;
                    best = cand;
                }
            }

            if (best is not null && bestScore >= 0.80)
                return best;
        }

        return bestScore >= 0.78 ? best : null;
    }

    /// <summary>
    /// Computes the numeric value GGG Trade API uses to filter a modifier (average for "Adds X to Y" ranges, single value otherwise).
    /// </summary>
    public static double? ComputeComparableValue(ParsedMod mod)
    {
        if (mod.Values.Count == 0)
            return null;

        if (mod.Values.Count >= 2 && mod.RawText.Contains(" to ", StringComparison.OrdinalIgnoreCase))
            return Math.Round((mod.Values[0] + mod.Values[1]) / 2.0, 1);

        return Math.Round(mod.Values[0], 2);
    }

    public static string NormalizeStatText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var s = text.Replace("\r\n", " ").Replace('\n', ' ');
        s = LocalSuffixRegex().Replace(s, " ");
        s = s.ToLowerInvariant();
        s = NumberRegex().Replace(s, "#");
        s = s.Replace("+#", "#").Replace("-#", "#");
        s = PunctRegex().Replace(s, " ");
        return MultiSpaceRegex().Replace(s, " ").Trim();
    }

    private static string[] GetPreferredStatTypes(ModKind kind) => kind switch
    {
        ModKind.Implicit => ["implicit", "explicit"],
        ModKind.Desecrated => ["desecrated", "explicit"],
        ModKind.Fractured => ["fractured", "explicit"],
        ModKind.Crafted => ["crafted", "explicit"],
        ModKind.Enchant => ["enchant", "implicit", "explicit"],
        ModKind.Rune => ["rune", "explicit"],
        ModKind.Pseudo => ["pseudo", "explicit"],
        _ => ["explicit", "desecrated", "fractured"]
    };

    private static HashSet<string> Tokenize(string normalized) =>
        normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t != "#" && t != "#%")
            .ToHashSet(StringComparer.Ordinal);

    public async Task<PriceCheckResult> SearchItemAsync(
        ParsedItem item,
        string league,
        PriceCheckSearchOptions? options = null,
        int maxListings = 10,
        CancellationToken ct = default)
    {
        await EnforceRateLimitPacingAsync(ct);

        var safeLeague = Uri.EscapeDataString(string.IsNullOrWhiteSpace(league) ? "Standard" : league);
        var queryPayload = BuildSearchPayload(item, options);
        var json = JsonSerializer.Serialize(queryPayload);

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/api/trade2/search/poe2/{safeLeague}")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

        using var resp = await _http.SendAsync(req, ct);
        UpdateRateLimitFromHeaders(resp);

        if (resp.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return new PriceCheckResult(
                string.Empty,
                $"{BaseUrl}/trade2/search/poe2/{safeLeague}",
                0,
                [],
                null,
                "GGG Trade API rate limit reached. Wait a few seconds and retry.");
        }

        if (!resp.IsSuccessStatusCode)
        {
            var errBody = await resp.Content.ReadAsStringAsync(ct);
            var detail = ExtractApiErrorMessage(errBody);
            return new PriceCheckResult(
                string.Empty,
                $"{BaseUrl}/trade2/search/poe2/{safeLeague}",
                0,
                [],
                null,
                $"GGG Trade API HTTP {(int)resp.StatusCode}: {detail}");
        }

        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = doc.RootElement;
        var queryId = root.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? string.Empty : string.Empty;
        var total = root.TryGetProperty("total", out var totalEl) ? totalEl.GetInt32() : 0;
        var tradeUrl = $"{BaseUrl}/trade2/search/poe2/{safeLeague}/{queryId}";

        if (!root.TryGetProperty("result", out var idsEl) || idsEl.ValueKind != JsonValueKind.Array)
            return new PriceCheckResult(queryId, tradeUrl, total, [], "No listings found", null);

        var ids = idsEl.EnumerateArray()
            .Select(e => e.GetString())
            .Where(s => !string.IsNullOrEmpty(s))
            .Take(Math.Clamp(maxListings, 1, 10))
            .ToList();

        if (ids.Count == 0)
            return new PriceCheckResult(queryId, tradeUrl, total, [], "No listings found", null);

        await EnforceRateLimitPacingAsync(ct);

        var fetchUrl = $"{BaseUrl}/api/trade2/fetch/{string.Join(',', ids)}?query={Uri.EscapeDataString(queryId)}&realm=poe2";
        using var fetchResp = await _http.GetAsync(fetchUrl, ct);
        UpdateRateLimitFromHeaders(fetchResp);

        if (!fetchResp.IsSuccessStatusCode)
        {
            return new PriceCheckResult(queryId, tradeUrl, total, [], null,
                $"Search succeeded ({total} matches) but fetch returned HTTP {(int)fetchResp.StatusCode}.");
        }

        var listings = new List<TradeListing>();
        using var fetchDoc = await JsonDocument.ParseAsync(await fetchResp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        if (fetchDoc.RootElement.TryGetProperty("result", out var resultsArr) && resultsArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in resultsArr.EnumerateArray())
            {
                if (!entry.TryGetProperty("listing", out var listingEl))
                    continue;
                if (!listingEl.TryGetProperty("price", out var priceEl))
                    continue;

                var amount = priceEl.TryGetProperty("amount", out var aEl) ? aEl.GetDouble() : 0;
                var currency = priceEl.TryGetProperty("currency", out var cEl) ? cEl.GetString() ?? "?" : "?";
                var account = listingEl.TryGetProperty("account", out var accEl) && accEl.TryGetProperty("name", out var nEl)
                    ? nEl.GetString() ?? "unknown"
                    : "unknown";
                var indexed = listingEl.TryGetProperty("indexed", out var idxEl) && DateTimeOffset.TryParse(idxEl.GetString(), out var dt)
                    ? dt
                    : DateTimeOffset.UtcNow;

                int? ilvl = null;
                bool corrupted = false;
                string itemName = item.BaseType;
                if (entry.TryGetProperty("item", out var itemEl))
                {
                    if (itemEl.TryGetProperty("ilvl", out var ilvlEl) && ilvlEl.ValueKind == JsonValueKind.Number)
                        ilvl = ilvlEl.GetInt32();
                    if (itemEl.TryGetProperty("corrupted", out var corrEl) && corrEl.ValueKind == JsonValueKind.True)
                        corrupted = true;
                    var nm = itemEl.TryGetProperty("name", out var nmEl) ? nmEl.GetString() : null;
                    var bt = itemEl.TryGetProperty("baseType", out var btEl) ? btEl.GetString() : null;
                    itemName = string.IsNullOrWhiteSpace(nm) ? (bt ?? item.BaseType) : $"{nm} {bt}".Trim();
                }

                listings.Add(new TradeListing(
                    entry.TryGetProperty("id", out var lid) ? lid.GetString() ?? string.Empty : string.Empty,
                    itemName,
                    amount,
                    currency,
                    account,
                    indexed,
                    ilvl,
                    corrupted));
            }
        }

        var suggested = ComputeSuggestedRange(listings);
        return new PriceCheckResult(queryId, tradeUrl, total, listings, suggested, null);
    }

    public static object BuildSearchPayload(ParsedItem item, PriceCheckSearchOptions? options = null)
    {
        var statFiltersPayload = new List<object>();
        if (options is { StatFilters.Count: > 0 })
        {
            foreach (var sf in options.StatFilters)
            {
                if (string.IsNullOrWhiteSpace(sf.StatId))
                    continue;

                var valDict = new Dictionary<string, object>();
                if (sf.Min.HasValue) valDict["min"] = sf.Min.Value;
                if (sf.Max.HasValue) valDict["max"] = sf.Max.Value;

                if (valDict.Count > 0)
                    statFiltersPayload.Add(new { id = sf.StatId, value = valDict, disabled = false });
                else
                    statFiltersPayload.Add(new { id = sf.StatId, disabled = false });
            }
        }

        var query = new Dictionary<string, object>
        {
            ["status"] = new { option = "online" },
            ["stats"] = new[] { new { type = "and", filters = statFiltersPayload } }
        };

        var filters = new Dictionary<string, object>();
        var typeFilters = new Dictionary<string, object>();
        var equipmentFilters = new Dictionary<string, object>();
        var miscFilters = new Dictionary<string, object>();

        bool matchExactBase = options?.MatchExactBaseType ?? true;

        if (item.Rarity == ItemRarity.Unique && !string.IsNullOrWhiteSpace(item.Name) && !item.IsUnidentified)
        {
            query["name"] = item.Name;
            query["type"] = item.BaseType;
        }
        else if (matchExactBase)
        {
            if (item.Rarity == ItemRarity.Magic)
                query["term"] = item.BaseType;
            else if (!string.IsNullOrWhiteSpace(item.BaseType))
                query["type"] = item.BaseType;
        }
        else
        {
            // Broad comparison across the entire item category (e.g. all Bows, all Rings, all Body Armours)
            var tradeCategory = MapItemClassToTradeCategory(item.ItemClass);
            if (!string.IsNullOrWhiteSpace(tradeCategory))
                typeFilters["category"] = new { option = tradeCategory };
            else if (!string.IsNullOrWhiteSpace(item.BaseType))
                query["type"] = item.BaseType;
        }

        bool isEquippableOrBase = item.Rarity is ItemRarity.Rare or ItemRarity.Normal or ItemRarity.Magic
            && !item.ItemClass.Contains("Currency", StringComparison.OrdinalIgnoreCase)
            && !item.ItemClass.Contains("Waystone", StringComparison.OrdinalIgnoreCase)
            && !item.ItemClass.Contains("Gem", StringComparison.OrdinalIgnoreCase);

        bool useIlvl = options?.UseItemLevelFilter ?? (isEquippableOrBase && item.ItemLevel is > 0);
        int? minIlvl = options is not null ? options.MinItemLevel : (item.ItemLevel is > 0 ? Math.Max(1, item.ItemLevel.Value - 2) : null);
        if (useIlvl && minIlvl is > 0)
            typeFilters["ilvl"] = new { min = minIlvl.Value };

        if (options is { UseWeaponDpsFilter: true, MinWeaponDps: > 0 })
            equipmentFilters["dps"] = new { min = Math.Round(options.MinWeaponDps.Value, 1) };

        if (item.GemLevel is > 0)
            miscFilters["gem_level"] = new { min = item.GemLevel.Value };

        bool? corruptedOpt = options is not null ? options.CorruptedFilter : (item.IsCorrupted ? true : null);
        if (corruptedOpt.HasValue)
            miscFilters["corrupted"] = new { option = corruptedOpt.Value ? "true" : "false" };

        if (typeFilters.Count > 0)
            filters["type_filters"] = new { filters = typeFilters };
        if (equipmentFilters.Count > 0)
            filters["equipment_filters"] = new { filters = equipmentFilters };
        if (miscFilters.Count > 0)
            filters["misc_filters"] = new { filters = miscFilters };

        if (item.WaystoneTier is > 0)
        {
            filters["map_filters"] = new
            {
                filters = new Dictionary<string, object>
                {
                    ["map_tier"] = new { min = item.WaystoneTier.Value, max = item.WaystoneTier.Value }
                }
            };
        }

        if (filters.Count > 0)
            query["filters"] = filters;

        return new
        {
            query,
            sort = new { price = "asc" }
        };
    }

    public static string? MapItemClassToTradeCategory(string itemClass)
    {
        if (string.IsNullOrWhiteSpace(itemClass))
            return null;

        var c = itemClass.Trim().ToLowerInvariant();
        if (c.Contains("crossbow")) return "weapon.crossbow";
        if (c.Contains("bow")) return "weapon.bow";
        if (c.Contains("quarterstaff") || c.Contains("quarterstaves")) return "weapon.warstaff";
        if (c.Contains("wand")) return "weapon.wand";
        if (c.Contains("sceptre")) return "weapon.sceptre";
        if (c.Contains("staff") || c.Contains("staves")) return "weapon.staff";
        if (c.Contains("spear")) return "weapon.spear";
        if (c.Contains("dagger")) return "weapon.dagger";
        if (c.Contains("claw")) return "weapon.claw";
        if (c.Contains("flail")) return "weapon.flail";
        if (c.Contains("two hand mace")) return "weapon.twomace";
        if (c.Contains("one hand mace") || c.Contains("mace")) return "weapon.onemace";
        if (c.Contains("two hand sword")) return "weapon.twosword";
        if (c.Contains("one hand sword") || c.Contains("sword")) return "weapon.onesword";
        if (c.Contains("two hand axe")) return "weapon.twoaxe";
        if (c.Contains("one hand axe") || c.Contains("axe")) return "weapon.oneaxe";
        if (c.Contains("quiver")) return "armour.quiver";
        if (c.Contains("focus") || c.Contains("foci")) return "armour.focus";
        if (c.Contains("buckler")) return "armour.buckler";
        if (c.Contains("shield")) return "armour.shield";
        if (c.Contains("body armour")) return "armour.chest";
        if (c.Contains("helmet")) return "armour.helmet";
        if (c.Contains("glove")) return "armour.gloves";
        if (c.Contains("boot")) return "armour.boots";
        if (c.Contains("ring")) return "accessory.ring";
        if (c.Contains("amulet")) return "accessory.amulet";
        if (c.Contains("belt")) return "accessory.belt";
        if (c.Contains("jewel")) return "jewel";
        if (c.Contains("waystone")) return "map.waystone";
        return null;
    }

    private static string ExtractApiErrorMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return "Unknown error";
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var err) && err.TryGetProperty("message", out var msg))
                return msg.GetString() ?? body;
        }
        catch
        {
            // Fall through to raw snippet
        }
        return body.Length > 180 ? body[..180] : body;
    }

    private static string? ComputeSuggestedRange(IReadOnlyList<TradeListing> listings)
    {
        if (listings.Count == 0)
            return "No priced listings";

        var topCurrency = listings
            .GroupBy(l => l.PriceCurrency, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .First();

        var prices = topCurrency.Select(l => l.PriceAmount).OrderBy(p => p).ToList();
        var min = prices[0];
        var median = prices[prices.Count / 2];
        return min == median
            ? $"{median:0.##} {topCurrency.Key}"
            : $"{min:0.##} – {median:0.##} {topCurrency.Key}";
    }

    private async Task EnforceRateLimitPacingAsync(CancellationToken ct)
    {
        var delay = _nextAllowedRequestUtc - DateTimeOffset.UtcNow;
        if (delay > TimeSpan.Zero)
            await Task.Delay(delay, ct);
    }

    private void UpdateRateLimitFromHeaders(HttpResponseMessage response)
    {
        if (response.Headers.RetryAfter?.Delta is { } retryDelta)
        {
            _nextAllowedRequestUtc = DateTimeOffset.UtcNow + retryDelta;
            return;
        }

        _nextAllowedRequestUtc = DateTimeOffset.UtcNow.AddMilliseconds(900);
    }
}
