using System.Text;

namespace PoE2Companion.Core.Services;

public sealed record RegexBuildRequest(
    IReadOnlyList<string> IncludeTerms,
    IReadOnlyList<string> ExcludeTerms,
    int? MinItemQuantity = null,
    int? MinItemRarity = null,
    int? MinPackSize = null,
    int? MinWaystoneDropChance = null);

public sealed record RegexBuildResult(
    string Pattern,
    int Length,
    int MaxRecommendedLength,
    bool ExceedsPoE2Limit);

/// <summary>
/// Generates compact Path of Exile 2 stash/vendor/waystone search regex strings
/// respecting the in-game 250-character search bar limit.
/// </summary>
public sealed class RegexBuilderService
{
    public const int PoE2SearchBarMaxLength = 250;

    public RegexBuildResult Build(RegexBuildRequest request)
    {
        var tokens = new List<string>();

        var includes = request.IncludeTerms
            .Select(NormalizeToken)
            .Where(t => !string.IsNullOrEmpty(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (includes.Count == 1)
            tokens.Add(QuoteIfNeeded(includes[0]));
        else if (includes.Count > 1)
            tokens.Add($"\"{string.Join('|', includes)}\"");

        var excludes = request.ExcludeTerms
            .Select(NormalizeToken)
            .Where(t => !string.IsNullOrEmpty(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (excludes.Count == 1)
            tokens.Add($"!{QuoteIfNeeded(excludes[0])}");
        else if (excludes.Count > 1)
            tokens.Add($"!\"{string.Join('|', excludes)}\"");

        if (request.MinItemQuantity is > 0)
            tokens.Add($"\"quant.*\\+{BuildAtLeastRegex(request.MinItemQuantity.Value)}%\"");

        if (request.MinItemRarity is > 0)
            tokens.Add($"\"rarity.*\\+{BuildAtLeastRegex(request.MinItemRarity.Value)}%\"");

        if (request.MinPackSize is > 0)
            tokens.Add($"\"pack.*\\+{BuildAtLeastRegex(request.MinPackSize.Value)}%\"");

        if (request.MinWaystoneDropChance is > 0)
            tokens.Add($"\"waystone.*\\+{BuildAtLeastRegex(request.MinWaystoneDropChance.Value)}%\"");

        var pattern = string.Join(' ', tokens);
        return new RegexBuildResult(
            Pattern: pattern,
            Length: pattern.Length,
            MaxRecommendedLength: PoE2SearchBarMaxLength,
            ExceedsPoE2Limit: pattern.Length > PoE2SearchBarMaxLength);
    }

    /// <summary>
    /// Builds a compact regex matching any non-negative integer >= minValue (e.g. >= 80 -> "([89]\d|\d{3,})").
    /// </summary>
    public static string BuildAtLeastRegex(int minValue)
    {
        if (minValue <= 0)
            return @"\d+";

        if (minValue < 10)
            return $"([{minValue}-9]|\\d{{2,}})";

        if (minValue < 100)
        {
            int tens = minValue / 10;
            int ones = minValue % 10;
            var parts = new List<string>();
            if (ones == 0)
            {
                parts.Add(tens == 9 ? @"9\d" : $"[{tens}-9]\\d");
            }
            else
            {
                parts.Add($"{tens}[{ones}-9]");
                if (tens < 9)
                    parts.Add(tens + 1 == 9 ? @"9\d" : $"[{tens + 1}-9]\\d");
            }
            parts.Add(@"\d{3,}");
            return $"({string.Join('|', parts)})";
        }

        // 100..999 (round down cleanly to nearest 10 for compactness in PoE search bar)
        int hundreds = minValue / 100;
        int remTens = (minValue % 100) / 10;
        var hParts = new List<string>();
        if (remTens == 0)
        {
            hParts.Add(hundreds == 9 ? @"9\d\d" : $"[{hundreds}-9]\\d\\d");
        }
        else
        {
            hParts.Add($"{hundreds}[{remTens}-9]\\d");
            if (hundreds < 9)
                hParts.Add(hundreds + 1 == 9 ? @"9\d\d" : $"[{hundreds + 1}-9]\\d\\d");
        }
        hParts.Add(@"\d{4,}");
        return $"({string.Join('|', hParts)})";
    }

    private static string NormalizeToken(string raw)
    {
        var trimmed = raw.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return string.Empty;

        var sb = new StringBuilder(trimmed.Length);
        foreach (char c in trimmed)
        {
            if (c == '"')
                continue;
            sb.Append(c);
        }
        return sb.ToString();
    }

    private static string QuoteIfNeeded(string token) =>
        token.Contains(' ') || token.Contains('|') ? $"\"{token}\"" : token;
}
