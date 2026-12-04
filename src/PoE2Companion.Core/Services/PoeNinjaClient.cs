using System.Text.Json;
using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// Direct public poe.ninja PoE 2 economy &amp; league fetcher (no intermediate third-party servers).
/// </summary>
public sealed class PoeNinjaClient
{
    private const string PoeCdnOrigin = "https://web.poecdn.com";
    private readonly HttpClient _http;

    public PoeNinjaClient(HttpClient? httpClient = null)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
        {
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("PoE2Companion/0.3 (Local Privacy-First Overlay)");
        }
    }

    public async Task<IReadOnlyList<string>> FetchEconomyLeaguesAsync(CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.GetAsync("https://poe.ninja/poe2/api/data/index-state", ct);
            if (!resp.IsSuccessStatusCode)
                return ["Standard", "Hardcore"];

            var raw = await resp.Content.ReadAsStringAsync(ct);
            var parsed = ParseEconomyLeaguesJson(raw);
            return parsed.Count > 0 ? parsed : ["Standard", "Hardcore"];
        }
        catch
        {
            return ["Standard", "Hardcore"];
        }
    }

    public static IReadOnlyList<string> ParseEconomyLeaguesJson(string json)
    {
        var list = new List<string>();
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("economyLeagues", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var item in arr.EnumerateArray())
        {
            if (item.TryGetProperty("name", out var nEl) && nEl.GetString() is { Length: > 0 } name)
            {
                if (!list.Contains(name, StringComparer.OrdinalIgnoreCase))
                    list.Add(name);
            }
        }
        return list;
    }

    public async Task<IReadOnlyList<EconomyRate>> FetchCurrencyRatesAsync(string league, CancellationToken ct = default)
    {
        var safeLeague = Uri.EscapeDataString(string.IsNullOrWhiteSpace(league) ? "Standard" : league.Trim());
        var url = $"https://poe.ninja/poe2/api/economy/exchange/current/overview?league={safeLeague}&type=Currency";

        try
        {
            using var resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
                return GetFallbackRates();

            var raw = await resp.Content.ReadAsStringAsync(ct);
            var rates = ParseCurrencyOverviewJson(raw);
            return rates.Count > 0 ? rates : GetFallbackRates();
        }
        catch
        {
            return GetFallbackRates();
        }
    }

    public static IReadOnlyList<EconomyRate> ParseCurrencyOverviewJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var now = DateTimeOffset.UtcNow;

        var metaById = new Dictionary<string, (string Name, string Category, string? IconUrl)>(StringComparer.OrdinalIgnoreCase);

        void CollectItems(JsonElement container)
        {
            if (!container.TryGetProperty("items", out var itemsEl) || itemsEl.ValueKind != JsonValueKind.Array)
                return;

            foreach (var it in itemsEl.EnumerateArray())
            {
                var id = it.TryGetProperty("id", out var idP) ? idP.GetString() : null;
                var name = it.TryGetProperty("name", out var nP) ? nP.GetString() : null;
                var cat = it.TryGetProperty("category", out var cP) ? cP.GetString() ?? "Currency" : "Currency";
                var img = it.TryGetProperty("image", out var iP) ? iP.GetString() : null;

                if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(name))
                    metaById[id] = (name, cat, NormalizeIconUrl(img));
            }
        }

        CollectItems(root);

        // Read core currency base (e.g. primary = "divine", rates = { exalted: 488.2, chaos: 2.34 })
        string primaryCurrencyId = "divine";
        double exaltedPerPrimary = 100.0;
        double chaosPerPrimary = 25.0;

        if (root.TryGetProperty("core", out var coreEl) && coreEl.ValueKind == JsonValueKind.Object)
        {
            CollectItems(coreEl);

            if (coreEl.TryGetProperty("primary", out var pEl) && pEl.GetString() is { Length: > 0 } pId)
                primaryCurrencyId = pId;

            if (coreEl.TryGetProperty("rates", out var ratesEl) && ratesEl.ValueKind == JsonValueKind.Object)
            {
                if (ratesEl.TryGetProperty("exalted", out var exEl) && exEl.ValueKind == JsonValueKind.Number && exEl.GetDouble() > 0)
                    exaltedPerPrimary = exEl.GetDouble();
                if (ratesEl.TryGetProperty("chaos", out var chEl) && chEl.ValueKind == JsonValueKind.Number && chEl.GetDouble() > 0)
                    chaosPerPrimary = chEl.GetDouble();
            }
        }

        var rates = new List<EconomyRate>();
        if (root.TryGetProperty("lines", out var linesEl) && linesEl.ValueKind == JsonValueKind.Array)
        {
            bool primaryIsDivine = primaryCurrencyId.Equals("divine", StringComparison.OrdinalIgnoreCase);

            // If primary wasn't divine (legacy fallback), find divine's primaryValue
            double divineInPrimary = 1.0;
            if (!primaryIsDivine)
            {
                foreach (var line in linesEl.EnumerateArray())
                {
                    var id = line.TryGetProperty("id", out var idP) ? idP.GetString() : null;
                    var primary = line.TryGetProperty("primaryValue", out var pv) && pv.ValueKind == JsonValueKind.Number ? pv.GetDouble() : 0;
                    if (id is not null && id.Equals("divine", StringComparison.OrdinalIgnoreCase) && primary > 0)
                        divineInPrimary = primary;
                }
            }

            foreach (var line in linesEl.EnumerateArray())
            {
                var id = line.TryGetProperty("id", out var idP) ? idP.GetString() : null;
                if (string.IsNullOrEmpty(id))
                    continue;

                var (name, cat, iconUrl) = metaById.TryGetValue(id, out var mapped)
                    ? mapped
                    : (id, "Currency", null);

                var primaryVal = line.TryGetProperty("primaryValue", out var pv) && pv.ValueKind == JsonValueKind.Number
                    ? pv.GetDouble()
                    : 0;

                double? change = null;
                if (line.TryGetProperty("sparkline", out var sp) && sp.TryGetProperty("totalChange", out var tc) && tc.ValueKind == JsonValueKind.Number)
                    change = tc.GetDouble();

                double divineVal = primaryIsDivine ? primaryVal : (divineInPrimary > 0 ? primaryVal / divineInPrimary : 0);
                double exaltedVal = primaryIsDivine ? primaryVal * exaltedPerPrimary : primaryVal;
                double chaosVal = primaryIsDivine ? primaryVal * chaosPerPrimary : 0;

                rates.Add(new EconomyRate(
                    Name: name,
                    Category: cat,
                    ExaltedValue: Math.Round(exaltedVal, 2),
                    DivineValue: Math.Round(divineVal, 4),
                    ChaosValue: Math.Round(chaosVal, 2),
                    Change24hPercent: change,
                    FetchedAtUtc: now,
                    IconUrl: iconUrl));
            }
        }

        return rates
            .OrderByDescending(r => r.DivineValue)
            .ThenByDescending(r => r.ExaltedValue)
            .ToList();
    }

    public static string? NormalizeIconUrl(string? rawImage)
    {
        if (string.IsNullOrWhiteSpace(rawImage))
            return null;

        if (rawImage.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || rawImage.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return rawImage;
        }

        return rawImage.StartsWith('/')
            ? $"{PoeCdnOrigin}{rawImage}"
            : $"{PoeCdnOrigin}/{rawImage}";
    }

    private static IReadOnlyList<EconomyRate> GetFallbackRates()
    {
        var now = DateTimeOffset.UtcNow;
        return
        [
            new EconomyRate("Divine Orb", "Currency", 100.0, 1.0, 25.0, 0.0, now,
                "https://web.poecdn.com/gen/image/WzI1LDE0LHsiZiI6IjJESXRlbXMvQ3VycmVuY3kvQ3VycmVuY3lNb2RWYWx1ZXMiLCJzY2FsZSI6MSwicmVhbG0iOiJwb2UyIn1d/2986e220b3/CurrencyModValues.png"),
            new EconomyRate("Chaos Orb", "Currency", 4.0, 0.04, 1.0, 0.0, now,
                "https://web.poecdn.com/gen/image/WzI1LDE0LHsiZiI6IjJESXRlbXMvQ3VycmVuY3kvQ3VycmVuY3lSZXJvbGxSYXJlIiwic2NhbGUiOjEsInJlYWxtIjoicG9lMiJ9XQ/c0ca392a78/CurrencyRerollRare.png"),
            new EconomyRate("Exalted Orb", "Currency", 1.0, 0.01, 0.25, 0.0, now,
                "https://web.poecdn.com/gen/image/WzI1LDE0LHsiZiI6IjJESXRlbXMvQ3VycmVuY3kvQ3VycmVuY3lBZGRNb2RUb1JhcmUiLCJzY2FsZSI6MSwicmVhbG0iOiJwb2UyIn1d/ad7c366789/CurrencyAddModToRare.png")
        ];
    }
}
