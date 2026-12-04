using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// Cross-references OpenCV Ritual template detections against live poe.ninja economy prices
/// and assigns highlight tiers (Jackpot / High / Medium / Low).
/// </summary>
public sealed class RitualRewardEvaluatorService
{
    public RitualScanReport Evaluate(
        IReadOnlyList<RitualTemplateMatch> matches,
        IReadOnlyList<EconomyRate> economyRates,
        int templatesLoaded,
        int screenOffsetX = 0,
        int screenOffsetY = 0)
    {
        var rateByNormalizedName = new Dictionary<string, EconomyRate>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in economyRates)
            rateByNormalizedName[NormalizeName(r.Name)] = r;

        var rewards = new List<RitualRewardValuation>();
        foreach (var m in matches)
        {
            var norm = NormalizeName(m.ItemName);
            EconomyRate? rate = null;

            if (!rateByNormalizedName.TryGetValue(norm, out rate))
            {
                rate = economyRates.FirstOrDefault(r =>
                    NormalizeName(r.Name).Contains(norm, StringComparison.OrdinalIgnoreCase)
                    || norm.Contains(NormalizeName(r.Name), StringComparison.OrdinalIgnoreCase));
            }

            double ex = rate?.ExaltedValue ?? 0;
            double div = rate?.DivineValue ?? 0;
            string tier = ClassifyTier(ex, div);

            rewards.Add(new RitualRewardValuation(
                ItemName: rate?.Name ?? PrettifyTemplateName(m.ItemName),
                MatchConfidence: Math.Round(m.Confidence, 3),
                ExaltedValue: ex,
                DivineValue: div,
                TierLabel: tier,
                ScreenX: screenOffsetX + m.X,
                ScreenY: screenOffsetY + m.Y,
                Width: m.Width,
                Height: m.Height));
        }

        var ordered = rewards
            .OrderByDescending(r => r.ExaltedValue)
            .ThenByDescending(r => r.MatchConfidence)
            .ToList();

        return new RitualScanReport(
            DateTimeOffset.UtcNow,
            templatesLoaded,
            screenOffsetX,
            screenOffsetY,
            ordered);
    }

    public static string ClassifyTier(double exaltedValue, double divineValue)
    {
        if (divineValue >= 0.8 || exaltedValue >= 80)
            return "Jackpot";
        if (exaltedValue >= 15)
            return "High";
        if (exaltedValue >= 3)
            return "Medium";
        return "Low";
    }

    public static string NormalizeName(string raw) =>
        raw.Replace('_', ' ')
            .Replace('-', ' ')
            .Replace("'", string.Empty)
            .Trim()
            .ToLowerInvariant();

    private static string PrettifyTemplateName(string raw)
    {
        var clean = raw.Replace('_', ' ').Replace('-', ' ').Trim();
        return string.Join(' ', clean.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
    }
}
