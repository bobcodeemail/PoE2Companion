using System.Globalization;
using System.Text.RegularExpressions;
using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// Clean-room parser for Path of Exile 2 Ctrl+C and Ctrl+Alt+C clipboard item text.
/// </summary>
public sealed partial class PoE2ItemParser
{
    private const string SectionSeparator = "--------";

    [GeneratedRegex(@"^(\d+)-(\d+)$")]
    private static partial Regex RangeRegex();

    [GeneratedRegex(@"[+-]?\d+(?:\.\d+)?")]
    private static partial Regex NumberRegex();

    [GeneratedRegex(@"^(.+?)\s*\((implicit|crafted|fractured|enchant|rune|desecrated|augmented)\)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex ModTagSuffixRegex();

    // Matches PoE 2 Ctrl+Alt+C inline roll range annotations like "142(140-154)" or "+28(25-30)" -> keeps the rolled value
    [GeneratedRegex(@"([+-]?\d+(?:\.\d+)?)\s*\(\s*[+-]?\d+(?:\.\d+)?\s*-\s*[+-]?\d+(?:\.\d+)?\s*\)")]
    private static partial Regex AdvancedRollRangeRegex();

    // Matches PoE 2 Ctrl+Alt+C modifier header lines like: { Prefix Modifier "Merciless" (Tier: 1) — Damage, Physical }
    [GeneratedRegex(@"^\{\s*(Prefix|Suffix|Implicit|Corrupted|Desecrated|Enchant|Rune)?\s*Modifier.*\}$", RegexOptions.IgnoreCase)]
    private static partial Regex AdvancedModHeaderRegex();

    public bool LooksLikePoE2Item(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var trimmed = text.Trim().TrimStart('\uFEFF');
        return trimmed.Contains("Rarity:", StringComparison.OrdinalIgnoreCase)
            && (trimmed.Contains(SectionSeparator, StringComparison.Ordinal)
                || trimmed.Contains("Item Class:", StringComparison.OrdinalIgnoreCase));
    }

    public ParsedItem? Parse(string? rawText)
    {
        if (!LooksLikePoE2Item(rawText))
            return null;

        var normalized = rawText!.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        var rawSections = normalized
            .Split(SectionSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(lines => lines.Length > 0)
            .ToList();

        if (rawSections.Count == 0)
            return null;

        string itemClass = string.Empty;
        var rarity = ItemRarity.Unknown;
        string name = string.Empty;
        string baseType = string.Empty;

        var header = rawSections[0];
        var titleLines = new List<string>();
        foreach (var line in header)
        {
            if (line.StartsWith("Item Class:", StringComparison.OrdinalIgnoreCase))
            {
                itemClass = line["Item Class:".Length..].Trim();
            }
            else if (line.StartsWith("Rarity:", StringComparison.OrdinalIgnoreCase))
            {
                rarity = ParseRarity(line["Rarity:".Length..].Trim());
            }
            else if (!line.StartsWith("<<", StringComparison.Ordinal))
            {
                titleLines.Add(CleanItemTitle(line));
            }
        }

        if (titleLines.Count == 1)
        {
            name = titleLines[0];
            baseType = StripQualityPrefix(titleLines[0]);
        }
        else if (titleLines.Count >= 2)
        {
            name = titleLines[0];
            baseType = StripQualityPrefix(titleLines[1]);
        }

        if (string.IsNullOrWhiteSpace(baseType))
            return null;

        int? itemLevel = null;
        int? quality = null;
        int? stackSize = null;
        int? maxStackSize = null;
        int? waystoneTier = null;
        int? gemLevel = null;
        int socketCount = 0;
        bool isCorrupted = false;
        bool isUnidentified = false;
        bool isMirrored = false;

        (double Min, double Max)? physDmg = null;
        double eleMin = 0, eleMax = 0;
        (double Min, double Max)? chaosDmg = null;
        double? aps = null;
        double? crit = null;

        int? armour = null;
        int? evasion = null;
        int? energyShield = null;
        int? blockChance = null;
        int? spirit = null;

        var mods = new List<ParsedMod>();

        for (int i = 1; i < rawSections.Count; i++)
        {
            var section = rawSections[i];

            if (IsSingleFlagSection(section, "Corrupted"))
            {
                isCorrupted = true;
                continue;
            }
            if (IsSingleFlagSection(section, "Unidentified"))
            {
                isUnidentified = true;
                continue;
            }
            if (IsSingleFlagSection(section, "Mirrored"))
            {
                isMirrored = true;
                continue;
            }
            if (IsSingleFlagSection(section, "Sanctified") || IsSingleFlagSection(section, "Desecrated"))
            {
                continue;
            }

            if (section[0].StartsWith("Requirements:", StringComparison.OrdinalIgnoreCase)
                || section[0].StartsWith("Note:", StringComparison.OrdinalIgnoreCase)
                || section[0].StartsWith("Place into", StringComparison.OrdinalIgnoreCase)
                || section[0].StartsWith("Right click", StringComparison.OrdinalIgnoreCase)
                || section[0].StartsWith("Can be used", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            bool sectionContainsMetadata = false;
            var candidateModLines = new List<string>();
            ModKind? pendingAdvancedKind = null;

            foreach (var rawLine in section)
            {
                // Handle Ctrl+Alt+C modifier header lines
                var advHeader = AdvancedModHeaderRegex().Match(rawLine);
                if (advHeader.Success)
                {
                    var kindToken = advHeader.Groups[1].Value.ToLowerInvariant();
                    pendingAdvancedKind = kindToken switch
                    {
                        "implicit" => ModKind.Implicit,
                        "desecrated" => ModKind.Desecrated,
                        "enchant" => ModKind.Enchant,
                        "rune" => ModKind.Rune,
                        _ => null
                    };
                    continue;
                }

                // Strip inline (min-max) roll ranges from Ctrl+Alt+C lines
                var line = AdvancedRollRangeRegex().Replace(rawLine, "$1");

                if (TryParseIntPrefixed(line, "Item Level:", out var ilvl))
                {
                    itemLevel = ilvl;
                    sectionContainsMetadata = true;
                }
                else if (TryParseIntPrefixed(line, "Quality:", out var qual))
                {
                    quality = qual;
                    sectionContainsMetadata = true;
                }
                else if (TryParseIntPrefixed(line, "Waystone Tier:", out var wt))
                {
                    waystoneTier = wt;
                    sectionContainsMetadata = true;
                }
                else if (TryParseIntPrefixed(line, "Level:", out var lvl) && rarity == ItemRarity.Gem)
                {
                    gemLevel = lvl;
                    sectionContainsMetadata = true;
                }
                else if (line.StartsWith("Stack Size:", StringComparison.OrdinalIgnoreCase))
                {
                    var val = line["Stack Size:".Length..].Trim().Replace(",", string.Empty);
                    var parts = val.Split('/');
                    if (parts.Length == 2
                        && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var s)
                        && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var m))
                    {
                        stackSize = s;
                        maxStackSize = m;
                    }
                    sectionContainsMetadata = true;
                }
                else if (line.StartsWith("Sockets:", StringComparison.OrdinalIgnoreCase))
                {
                    var sockVal = line["Sockets:".Length..].Trim();
                    socketCount = sockVal.Count(c => c is 'S' or 'R' or 'G' or 'B' or 'W' or 'A');
                    sectionContainsMetadata = true;
                }
                else if (line.StartsWith("Physical Damage:", StringComparison.OrdinalIgnoreCase))
                {
                    physDmg = ParseDamageRanges(line["Physical Damage:".Length..]);
                    sectionContainsMetadata = true;
                }
                else if (line.StartsWith("Elemental Damage:", StringComparison.OrdinalIgnoreCase)
                         || line.StartsWith("Fire Damage:", StringComparison.OrdinalIgnoreCase)
                         || line.StartsWith("Cold Damage:", StringComparison.OrdinalIgnoreCase)
                         || line.StartsWith("Lightning Damage:", StringComparison.OrdinalIgnoreCase))
                {
                    var idx = line.IndexOf(':');
                    var parsed = ParseDamageRanges(line[(idx + 1)..]);
                    if (parsed is not null)
                    {
                        eleMin += parsed.Value.Min;
                        eleMax += parsed.Value.Max;
                    }
                    sectionContainsMetadata = true;
                }
                else if (line.StartsWith("Chaos Damage:", StringComparison.OrdinalIgnoreCase))
                {
                    chaosDmg = ParseDamageRanges(line["Chaos Damage:".Length..]);
                    sectionContainsMetadata = true;
                }
                else if (line.StartsWith("Attacks per Second:", StringComparison.OrdinalIgnoreCase))
                {
                    aps = ParseFirstDouble(line["Attacks per Second:".Length..]);
                    sectionContainsMetadata = true;
                }
                else if (line.StartsWith("Critical Hit Chance:", StringComparison.OrdinalIgnoreCase)
                         || line.StartsWith("Critical Strike Chance:", StringComparison.OrdinalIgnoreCase))
                {
                    var idx = line.IndexOf(':');
                    crit = ParseFirstDouble(line[(idx + 1)..]);
                    sectionContainsMetadata = true;
                }
                else if (TryParseIntPrefixed(line, "Armour:", out var arm))
                {
                    armour = arm;
                    sectionContainsMetadata = true;
                }
                else if (TryParseIntPrefixed(line, "Evasion Rating:", out var eva))
                {
                    evasion = eva;
                    sectionContainsMetadata = true;
                }
                else if (TryParseIntPrefixed(line, "Energy Shield:", out var es))
                {
                    energyShield = es;
                    sectionContainsMetadata = true;
                }
                else if (TryParseIntPrefixed(line, "Block chance:", out var blk))
                {
                    blockChance = blk;
                    sectionContainsMetadata = true;
                }
                else if (TryParseIntPrefixed(line, "Spirit:", out var spi))
                {
                    spirit = spi;
                    sectionContainsMetadata = true;
                }
                else if (line.StartsWith("Weapon Range:", StringComparison.OrdinalIgnoreCase)
                         || line.StartsWith("Reload Time:", StringComparison.OrdinalIgnoreCase)
                         || line.StartsWith("Area Level:", StringComparison.OrdinalIgnoreCase)
                         || line.StartsWith("Charm Slots:", StringComparison.OrdinalIgnoreCase)
                         || line.StartsWith("Duration:", StringComparison.OrdinalIgnoreCase)
                         || line.StartsWith("Charges:", StringComparison.OrdinalIgnoreCase)
                         || line.StartsWith("Recovers ", StringComparison.OrdinalIgnoreCase)
                         || line.StartsWith("Consumes ", StringComparison.OrdinalIgnoreCase)
                         || line.StartsWith("Currently has ", StringComparison.OrdinalIgnoreCase))
                {
                    sectionContainsMetadata = true;
                }
                else
                {
                    candidateModLines.Add(pendingAdvancedKind is { } k && !ModTagSuffixRegex().IsMatch(line)
                        ? $"{line} ({k.ToString().ToLowerInvariant()})"
                        : line);
                }
            }

            if (sectionContainsMetadata || candidateModLines.Count == 0)
                continue;

            if (rarity == ItemRarity.Unique && i == rawSections.Count - 1 && !candidateModLines.Any(LooksLikeModLine))
                continue;

            foreach (var modLine in candidateModLines)
            {
                if (IsLikelyFlavourOrInstruction(modLine))
                    continue;
                mods.Add(ParseModLine(modLine));
            }
        }

        WeaponDpsInfo? weaponDps = null;
        if (aps is > 0 && (physDmg is not null || eleMax > 0 || chaosDmg is not null))
        {
            double pDps = physDmg is { } p ? ((p.Min + p.Max) / 2.0) * aps.Value : 0;
            double eDps = eleMax > 0 ? ((eleMin + eleMax) / 2.0) * aps.Value : 0;
            double cDps = chaosDmg is { } c ? ((c.Min + c.Max) / 2.0) * aps.Value : 0;
            weaponDps = new WeaponDpsInfo(
                Math.Round(pDps, 1),
                Math.Round(eDps, 1),
                Math.Round(cDps, 1),
                Math.Round(pDps + eDps + cDps, 1),
                aps.Value,
                crit);
        }

        DefenceInfo? defences = (armour ?? evasion ?? energyShield ?? blockChance ?? spirit) is not null
            ? new DefenceInfo(armour, evasion, energyShield, blockChance, spirit)
            : null;

        return new ParsedItem(
            RawText: normalized,
            ItemClass: itemClass,
            Rarity: rarity,
            Name: name,
            BaseType: baseType,
            ItemLevel: itemLevel,
            Quality: quality,
            StackSize: stackSize,
            MaxStackSize: maxStackSize,
            WaystoneTier: waystoneTier,
            GemLevel: gemLevel,
            SocketCount: socketCount,
            IsCorrupted: isCorrupted,
            IsUnidentified: isUnidentified,
            IsMirrored: isMirrored,
            WeaponDps: weaponDps,
            Defences: defences,
            Mods: mods);
    }

    private static string CleanItemTitle(string line) =>
        Regex.Replace(line, @"<<[^>]+>>", string.Empty).Trim();

    private static string StripQualityPrefix(string title)
    {
        if (title.StartsWith("Superior ", StringComparison.OrdinalIgnoreCase))
            return title["Superior ".Length..].Trim();
        return title.Trim();
    }

    private static ParsedMod ParseModLine(string rawLine)
    {
        var kind = ModKind.Explicit;
        var clean = rawLine.Trim();

        var tagMatch = ModTagSuffixRegex().Match(clean);
        if (tagMatch.Success)
        {
            clean = tagMatch.Groups[1].Value.Trim();
            kind = tagMatch.Groups[2].Value.ToLowerInvariant() switch
            {
                "implicit" => ModKind.Implicit,
                "crafted" => ModKind.Crafted,
                "fractured" => ModKind.Fractured,
                "enchant" => ModKind.Enchant,
                "rune" => ModKind.Rune,
                "desecrated" => ModKind.Desecrated,
                _ => ModKind.Explicit
            };
        }

        var values = new List<double>();
        var template = NumberRegex().Replace(clean, m =>
        {
            if (double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
                values.Add(val);
            return m.Value.StartsWith('+') ? "+#" : "#";
        });

        return new ParsedMod(
            RawText: rawLine,
            NormalizedTemplate: template,
            Kind: kind,
            Values: values,
            SelectedByDefault: kind is ModKind.Explicit or ModKind.Fractured or ModKind.Desecrated);
    }

    private static bool LooksLikeModLine(string line) =>
        ModTagSuffixRegex().IsMatch(line) || NumberRegex().IsMatch(line);

    private static bool IsLikelyFlavourOrInstruction(string line) =>
        line.StartsWith("Can only be", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("Shift click", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("Travel to", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("Requires ", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("Hold ", StringComparison.OrdinalIgnoreCase);

    private static bool IsSingleFlagSection(string[] lines, string flag) =>
        lines.Length == 1 && lines[0].Equals(flag, StringComparison.OrdinalIgnoreCase);

    private static bool TryParseIntPrefixed(string line, string prefix, out int value)
    {
        value = 0;
        if (!line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        var num = ParseFirstDouble(line[prefix.Length..]);
        if (num is null)
            return false;

        value = (int)Math.Round(num.Value);
        return true;
    }

    private static double? ParseFirstDouble(string text)
    {
        var match = NumberRegex().Match(text);
        if (match.Success && double.TryParse(match.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
            return v;
        return null;
    }

    private static (double Min, double Max)? ParseDamageRanges(string text)
    {
        var cleaned = Regex.Replace(text, @"\([^)]*\)", string.Empty);
        double minSum = 0, maxSum = 0;
        bool found = false;

        foreach (var part in cleaned.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var m = RangeRegex().Match(part);
            if (m.Success
                && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var lo)
                && double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var hi))
            {
                minSum += lo;
                maxSum += hi;
                found = true;
            }
        }

        return found ? (minSum, maxSum) : null;
    }

    private static ItemRarity ParseRarity(string value) => value.ToLowerInvariant() switch
    {
        "normal" => ItemRarity.Normal,
        "magic" => ItemRarity.Magic,
        "rare" => ItemRarity.Rare,
        "unique" => ItemRarity.Unique,
        "currency" => ItemRarity.Currency,
        "gem" => ItemRarity.Gem,
        "divination card" => ItemRarity.DivinationCard,
        "quest" => ItemRarity.Quest,
        _ => ItemRarity.Unknown
    };
}
