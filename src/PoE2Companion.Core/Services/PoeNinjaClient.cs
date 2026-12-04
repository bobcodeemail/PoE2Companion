using System.Text.Json;
using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// Direct public poe.ninja economy fetcher (no intermediate third-party servers).
/// </summary>
public sealed class PoeNinjaClient
{
    private readonly HttpClient _http;

    public PoeNinjaClient(HttpClient? httpClient = null)
    {
        _http = httpClient ?? new HttpClient();
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
        {
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("PoE2Companion/0.1 (Local Privacy-First Overlay)");
        }
    }

    public async Task<IReadOnlyList<EconomyRate>> FetchCurrencyRatesAsync(string league, CancellationToken ct = default)
    {
        var safeLeague = Uri.EscapeDataString(string.IsNullOrWhiteSpace(league) ? "Standard" : league);
        var url = $"https://poe.ninja/poe2/api/economy/exchange/current/overview?league={safeLeague}&type=Currency";

        try
        {
            using var resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
                return GetFallbackRates();

            using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var root = doc.RootElement;
            var now = DateTimeOffset.UtcNow;

            var nameById = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("items", out var itemsEl) && itemsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in itemsEl.EnumerateArray())
                {
                    var id = it.TryGetProperty("id", out var idP) ? idP.GetString() : null;
                    var name = it.TryGetProperty("name", out var nP) ? nP.GetString() : null;
                    if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(name))
                        nameById[id] = name;
                }
            }

            var rates = new List<EconomyRate>();
            double divineInPrimary = 1.0;

            if (root.TryGetProperty("lines", out var linesEl) && linesEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var line in linesEl.EnumerateArray())
                {
                    var id = line.TryGetProperty("id", out var idP) ? idP.GetString() : null;
                    var primary = line.TryGetProperty("primaryValue", out var pv) && pv.ValueKind == JsonValueKind.Number
                        ? pv.GetDouble()
                        : 0;

                    if (id is not null && id.Equals("divine", StringComparison.OrdinalIgnoreCase) && primary > 0)
                        divineInPrimary = primary;
                }

                foreach (var line in linesEl.EnumerateArray())
                {
                    var id = line.TryGetProperty("id", out var idP) ? idP.GetString() : null;
                    if (string.IsNullOrEmpty(id))
                        continue;

                    var name = nameById.TryGetValue(id, out var mapped) ? mapped : id;
                    var primary = line.TryGetProperty("primaryValue", out var pv) && pv.ValueKind == JsonValueKind.Number
                        ? pv.GetDouble()
                        : 0;

                    double? change = null;
                    if (line.TryGetProperty("sparkline", out var sp) && sp.TryGetProperty("totalChange", out var tc) && tc.ValueKind == JsonValueKind.Number)
                        change = tc.GetDouble();

                    rates.Add(new EconomyRate(
                        Name: name,
                        Category: "Currency",
                        ExaltedValue: Math.Round(primary, 2),
                        DivineValue: divineInPrimary > 0 ? Math.Round(primary / divineInPrimary, 4) : 0,
                        ChaosValue: 0,
                        Change24hPercent: change,
                        FetchedAtUtc: now));
                }
            }

            return rates.Count > 0 ? rates : GetFallbackRates();
        }
        catch
        {
            return GetFallbackRates();
        }
    }

    private static IReadOnlyList<EconomyRate> GetFallbackRates()
    {
        var now = DateTimeOffset.UtcNow;
        return
        [
            new EconomyRate("Divine Orb", "Currency", 100.0, 1.0, 25.0, 0.0, now),
            new EconomyRate("Exalted Orb", "Currency", 1.0, 0.01, 0.25, 0.0, now),
            new EconomyRate("Chaos Orb", "Currency", 4.0, 0.04, 1.0, 0.0, now)
        ];
    }
}
