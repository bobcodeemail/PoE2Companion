using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// Full Well of Souls (Desecration) pool evaluator and OCR matcher.
/// Computes eligible modifiers, weights, single-pick %, and 3-choice reveal odds
/// based on the selected Desecration bone, tier (Gnawed/Preserved/Ancient), Item Level, and active Omen.
/// </summary>
public sealed partial class WellOfSoulsMatcherService
{
    [GeneratedRegex(@"[+-]?\d+(?:\.\d+)?")]
    private static partial Regex NumberRegex();

    [GeneratedRegex(@"[^a-z0-9#%\s]+")]
    private static partial Regex NoisePunctRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static IReadOnlyList<DesecrationItemOption> AllDesecrationItems { get; } =
    [
        new("gnawed_jawbone", "Gnawed Jawbone (Weapons · Max iLvl 64)", DesecrationBoneSlot.Jawbone, DesecrationBoneTier.Gnawed, "Weapons & Quivers", MaxItemLevel: 64, MinModLevelFloor: 1),
        new("preserved_jawbone", "Preserved Jawbone (Weapons · Any iLvl)", DesecrationBoneSlot.Jawbone, DesecrationBoneTier.Preserved, "Weapons & Quivers", MaxItemLevel: null, MinModLevelFloor: 1),
        new("ancient_jawbone", "Ancient Jawbone (Weapons · Mod Lvl 40+)", DesecrationBoneSlot.Jawbone, DesecrationBoneTier.Ancient, "Weapons & Quivers", MaxItemLevel: null, MinModLevelFloor: 40),

        new("gnawed_rib", "Gnawed Rib (Armour · Max iLvl 64)", DesecrationBoneSlot.Rib, DesecrationBoneTier.Gnawed, "Armour & Shields", MaxItemLevel: 64, MinModLevelFloor: 1),
        new("preserved_rib", "Preserved Rib (Armour · Any iLvl)", DesecrationBoneSlot.Rib, DesecrationBoneTier.Preserved, "Armour & Shields", MaxItemLevel: null, MinModLevelFloor: 1),
        new("ancient_rib", "Ancient Rib (Armour · Mod Lvl 40+)", DesecrationBoneSlot.Rib, DesecrationBoneTier.Ancient, "Armour & Shields", MaxItemLevel: null, MinModLevelFloor: 40),

        new("gnawed_collarbone", "Gnawed Collarbone (Jewellery · Max iLvl 64)", DesecrationBoneSlot.Collarbone, DesecrationBoneTier.Gnawed, "Rings, Amulets & Belts", MaxItemLevel: 64, MinModLevelFloor: 1),
        new("preserved_collarbone", "Preserved Collarbone (Jewellery · Any iLvl)", DesecrationBoneSlot.Collarbone, DesecrationBoneTier.Preserved, "Rings, Amulets & Belts", MaxItemLevel: null, MinModLevelFloor: 1),
        new("ancient_collarbone", "Ancient Collarbone (Jewellery · Mod Lvl 40+)", DesecrationBoneSlot.Collarbone, DesecrationBoneTier.Ancient, "Rings, Amulets & Belts", MaxItemLevel: null, MinModLevelFloor: 40),

        new("preserved_cranium", "Preserved Cranium (Jewels · Any iLvl)", DesecrationBoneSlot.Cranium, DesecrationBoneTier.Preserved, "Jewels", MaxItemLevel: null, MinModLevelFloor: 1),
        new("preserved_vertebrae", "Preserved Vertebrae (Waystones · Any iLvl)", DesecrationBoneSlot.Vertebrae, DesecrationBoneTier.Preserved, "Waystones", MaxItemLevel: null, MinModLevelFloor: 1)
    ];

    private readonly List<WellOfSoulsModEntry> _catalog = [];

    public string CatalogPath { get; }
    public IReadOnlyList<WellOfSoulsModEntry> Catalog => _catalog;

    public WellOfSoulsMatcherService(string? catalogPath = null)
    {
        CatalogPath = string.IsNullOrWhiteSpace(catalogPath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PoE2Companion",
                "well_of_souls_mods_v2.json")
            : catalogPath;

        LoadOrSeedCatalog();
    }

    public void LoadOrSeedCatalog()
    {
        _catalog.Clear();

        if (File.Exists(CatalogPath))
        {
            try
            {
                var json = File.ReadAllText(CatalogPath);
                var loaded = JsonSerializer.Deserialize<List<WellOfSoulsModEntry>>(json, JsonOptions);
                if (loaded is { Count: > 0 })
                {
                    _catalog.AddRange(loaded);
                    return;
                }
            }
            catch
            {
                // Fall back to default seed if user JSON is malformed
            }
        }

        _catalog.AddRange(CreateDefaultCatalog());
        SaveCatalog();
    }

    public void SaveCatalog()
    {
        var dir = Path.GetDirectoryName(CatalogPath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(_catalog, JsonOptions);
        File.WriteAllText(CatalogPath, json);
    }

    public static DesecrationItemOption SuggestBoneForItem(ParsedItem item)
    {
        int ilvl = item.ItemLevel ?? 80;
        var cls = item.ItemClass.ToLowerInvariant();
        var baseName = item.BaseType.ToLowerInvariant();

        DesecrationBoneSlot slot;
        if (cls.Contains("waystone") || baseName.Contains("waystone"))
            slot = DesecrationBoneSlot.Vertebrae;
        else if (cls.Contains("jewel") || baseName.Contains("jewel") || baseName.Contains("diamond") || baseName.Contains("ruby") || baseName.Contains("emerald") || baseName.Contains("sapphire"))
            slot = DesecrationBoneSlot.Cranium;
        else if (cls.Contains("ring") || cls.Contains("amulet") || cls.Contains("belt"))
            slot = DesecrationBoneSlot.Collarbone;
        else if (cls.Contains("armour") || cls.Contains("helmet") || cls.Contains("glove") || cls.Contains("boot") || cls.Contains("shield") || cls.Contains("focus") || cls.Contains("foci") || cls.Contains("buckler"))
            slot = DesecrationBoneSlot.Rib;
        else
            slot = DesecrationBoneSlot.Jawbone;

        if (slot is DesecrationBoneSlot.Cranium or DesecrationBoneSlot.Vertebrae)
            return AllDesecrationItems.First(b => b.Slot == slot);

        var preferredTier = ilvl <= 64 ? DesecrationBoneTier.Gnawed : DesecrationBoneTier.Preserved;
        return AllDesecrationItems.First(b => b.Slot == slot && b.Tier == preferredTier);
    }

    /// <summary>
    /// Computes every modifier that can roll for the chosen Desecration Bone, Item Level, and Omen,
    /// along with exact weights, single-pick %, 3-choice reveal odds, and Abyssal Echoes reroll odds.
    /// </summary>
    public WellOfSoulsPoolEvaluation EvaluateRollablePool(WellOfSoulsQueryContext context)
    {
        int ilvl = Math.Clamp(context.ItemLevel, 1, 100);
        var bone = context.DesecrationItem;

        // 1. Check Gnawed max item level restriction
        if (bone.MaxItemLevel is { } maxIlvl && ilvl > maxIlvl)
        {
            return new WellOfSoulsPoolEvaluation(
                Context: context,
                IsValidCombination: false,
                ValidationWarning: $"{bone.DisplayName} cannot be used on Item Level {ilvl} (max iLvl {maxIlvl}). Switch to Preserved or Ancient.",
                TotalPoolWeight: 0,
                PrefixPoolWeight: 0,
                SuffixPoolWeight: 0,
                RollableMods: []);
        }

        // 2. Check Abyssal Lord Omen slot compatibility (Weapons & Jewellery only)
        if (context.Omen is DesecrationOmenMode.Sovereign or DesecrationOmenMode.Liege or DesecrationOmenMode.Blackblooded
            && bone.Slot is not (DesecrationBoneSlot.Jawbone or DesecrationBoneSlot.Collarbone))
        {
            return new WellOfSoulsPoolEvaluation(
                Context: context,
                IsValidCombination: false,
                ValidationWarning: $"Omen of the {context.Omen} only applies to Weapons (Jawbone) or Jewellery (Collarbone), not {bone.Slot}.",
                TotalPoolWeight: 0,
                PrefixPoolWeight: 0,
                SuffixPoolWeight: 0,
                RollableMods: []);
        }

        var eligible = _catalog
            .Where(m => m.Slot == bone.Slot)
            .Where(m => m.MinItemLevel <= ilvl)
            .Where(m => m.MinItemLevel >= bone.MinModLevelFloor)
            .Where(m => MatchesOmenFilter(m, context.Omen))
            .Where(m => m.Weight > 0)
            .ToList();

        int totalWeight = eligible.Sum(m => m.Weight);
        int prefixWeight = eligible.Where(m => m.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase)).Sum(m => m.Weight);
        int suffixWeight = eligible.Where(m => m.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase)).Sum(m => m.Weight);

        var rollable = new List<WellOfSoulsRollableMod>(eligible.Count);
        foreach (var mod in eligible)
        {
            double p1 = totalWeight > 0 ? (double)mod.Weight / totalWeight : 0;
            double p3 = ComputeThreeChoiceProbability(mod.Weight, totalWeight, eligible.Count);
            double pEcho = 1.0 - Math.Pow(1.0 - p3, 2);

            rollable.Add(new WellOfSoulsRollableMod(mod, p1, p3, pEcho));
        }

        // Sort highest tier / highest probability first for quick reading
        var ordered = rollable
            .OrderBy(r => r.Mod.AffixKind)
            .ThenBy(r => r.Mod.Tier)
            .ThenByDescending(r => r.Mod.Weight)
            .ToList();

        string? warning = ordered.Count == 0
            ? $"No modifiers in catalog match {bone.DisplayName} at iLvl {ilvl} with Omen '{context.Omen}'."
            : null;

        return new WellOfSoulsPoolEvaluation(
            Context: context,
            IsValidCombination: ordered.Count > 0,
            ValidationWarning: warning,
            TotalPoolWeight: totalWeight,
            PrefixPoolWeight: prefixWeight,
            SuffixPoolWeight: suffixWeight,
            RollableMods: ordered);
    }

    public WellOfSoulsScanReport AnalyzeOcrResult(
        IReadOnlyList<OcrTextBox> boxes,
        WellOfSoulsQueryContext context,
        int screenOffsetX = 0,
        int screenOffsetY = 0)
    {
        var pool = EvaluateRollablePool(context);
        var poolLookup = pool.RollableMods.ToDictionary(r => r.Mod.Id, StringComparer.OrdinalIgnoreCase);

        var filtered = boxes
            .Where(b => !string.IsNullOrWhiteSpace(b.Text) && !IsUiChromeNoise(b.Text))
            .OrderBy(b => b.Y)
            .ThenBy(b => b.X)
            .ToList();

        if (filtered.Count == 0)
        {
            return new WellOfSoulsScanReport(
                DateTimeOffset.UtcNow,
                boxes.Count,
                screenOffsetX,
                screenOffsetY,
                context,
                pool.TotalPoolWeight,
                []);
        }

        var clusters = ClusterIntoChoices(filtered);
        var choices = new List<WellOfSoulsChoiceMatch>();

        // Prefer matching against the active bone/iLvl/omen pool first, then fall back to slot catalog
        var searchPool = pool.RollableMods.Count > 0
            ? pool.RollableMods.Select(r => r.Mod).ToList()
            : _catalog.Where(m => m.Slot == context.DesecrationItem.Slot).ToList();

        for (int i = 0; i < clusters.Count; i++)
        {
            var group = clusters[i];
            var combinedText = string.Join(" ", group.Select(g => g.Text.Trim()));
            var (bestMod, confidence) = MatchBestModifier(combinedText, searchPool);

            // If low confidence against narrowed pool, try full catalog as fallback
            if (confidence < 0.45)
            {
                var (fallbackMod, fallbackConf) = MatchBestModifier(combinedText, _catalog);
                if (fallbackConf > confidence + 0.15)
                {
                    bestMod = fallbackMod;
                    confidence = fallbackConf;
                }
            }

            WellOfSoulsModEntry? matched = confidence >= 0.35 ? bestMod : null;
            int? weight = matched?.Weight;
            double? p1 = null;
            double? p3 = null;

            if (matched is not null && poolLookup.TryGetValue(matched.Id, out var rollInfo))
            {
                p1 = rollInfo.SinglePickProbability;
                p3 = context.UseAbyssalEchoesReroll ? rollInfo.ChanceWithEchoesReroll : rollInfo.ChanceInThreeChoices;
            }
            else if (matched is not null && pool.TotalPoolWeight > 0)
            {
                p1 = (double)matched.Weight / pool.TotalPoolWeight;
                p3 = ComputeThreeChoiceProbability(matched.Weight, pool.TotalPoolWeight, Math.Max(3, pool.RollableMods.Count));
            }

            double minX = group.Min(g => g.X);
            double minY = group.Min(g => g.Y);
            double maxX = group.Max(g => g.X + g.Width);
            double maxY = group.Max(g => g.Y + g.Height);

            choices.Add(new WellOfSoulsChoiceMatch(
                ChoiceIndex: i + 1,
                RawOcrText: combinedText,
                MatchedMod: matched,
                Confidence: Math.Round(confidence, 3),
                AnchorX: screenOffsetX + minX,
                AnchorY: screenOffsetY + minY,
                Width: Math.Max(40, maxX - minX),
                Height: Math.Max(24, maxY - minY),
                PoolWeight: weight,
                SinglePickProbability: p1,
                ChanceInThreeChoices: p3));
        }

        return new WellOfSoulsScanReport(
            DateTimeOffset.UtcNow,
            boxes.Count,
            screenOffsetX,
            screenOffsetY,
            context,
            pool.TotalPoolWeight,
            choices);
    }

    public (WellOfSoulsModEntry? Entry, double Score) MatchBestModifier(
        string rawOcrText,
        IReadOnlyList<WellOfSoulsModEntry>? candidates = null)
    {
        var list = candidates ?? _catalog;
        var normInput = NormalizeForMatching(rawOcrText);
        if (string.IsNullOrWhiteSpace(normInput))
            return (null, 0);

        var inputTokens = Tokenize(normInput);
        if (inputTokens.Count == 0)
            return (null, 0);

        // Extract first numeric value in OCR text (if present) to help disambiguate between tiers of the same mod
        double? observedNum = ExtractFirstNumber(rawOcrText);

        WellOfSoulsModEntry? best = null;
        double bestScore = 0;

        foreach (var entry in list)
        {
            var normPattern = NormalizeForMatching(entry.NormalizedPattern);
            var patternTokens = Tokenize(normPattern);
            if (patternTokens.Count == 0)
                continue;

            int intersection = inputTokens.Count(t => patternTokens.Contains(t));
            int union = inputTokens.Count + patternTokens.Count - intersection;
            double jaccard = union > 0 ? (double)intersection / union : 0;
            double coverage = (double)intersection / patternTokens.Count;
            double substringBonus = normInput.Contains(normPattern, StringComparison.Ordinal) ? 0.20 : 0;
            double rangeBonus = observedNum is { } n && IsNumberInRange(n, entry.RollRange) ? 0.12 : 0;

            double score = Math.Min(1.0, (jaccard * 0.50) + (coverage * 0.42) + substringBonus + rangeBonus);
            if (score > bestScore)
            {
                bestScore = score;
                best = entry;
            }
        }

        return (best, bestScore);
    }

    private static bool MatchesOmenFilter(WellOfSoulsModEntry mod, DesecrationOmenMode omen) => omen switch
    {
        DesecrationOmenMode.None => true,
        DesecrationOmenMode.SinistralNecromancy => mod.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase),
        DesecrationOmenMode.DextralNecromancy => mod.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase),
        DesecrationOmenMode.Sovereign => mod.PoolSource.Equals("Ulaman", StringComparison.OrdinalIgnoreCase),
        DesecrationOmenMode.Liege => mod.PoolSource.Equals("Amanamu", StringComparison.OrdinalIgnoreCase),
        DesecrationOmenMode.Blackblooded => mod.PoolSource.Equals("Kurgal", StringComparison.OrdinalIgnoreCase),
        _ => true
    };

    /// <summary>
    /// Computes approximate probability of seeing a mod among 3 distinct choices drawn without replacement.
    /// </summary>
    public static double ComputeThreeChoiceProbability(int modWeight, int totalWeight, int poolCount)
    {
        if (totalWeight <= 0 || modWeight <= 0 || poolCount <= 0)
            return 0;
        if (poolCount <= 3)
            return 1.0;

        double avgOther = (double)(totalWeight - modWeight) / (poolCount - 1);
        double w1 = totalWeight;
        double w2 = Math.Max(modWeight, w1 - avgOther);
        double w3 = Math.Max(modWeight, w2 - avgOther);

        double miss1 = (w1 - modWeight) / w1;
        double miss2 = (w2 - modWeight) / w2;
        double miss3 = (w3 - modWeight) / w3;

        return Math.Clamp(1.0 - (miss1 * miss2 * miss3), 0.0, 1.0);
    }

    private static double? ExtractFirstNumber(string text)
    {
        var m = NumberRegex().Match(text);
        if (m.Success && double.TryParse(m.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var val))
            return Math.Abs(val);
        return null;
    }

    private static bool IsNumberInRange(double value, string rollRange)
    {
        var nums = NumberRegex().Matches(rollRange)
            .Select(m => double.TryParse(m.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? (double?)Math.Abs(v) : null)
            .Where(v => v.HasValue)
            .Select(v => v!.Value)
            .ToList();

        if (nums.Count >= 2)
            return value >= nums[0] && value <= nums[1];
        if (nums.Count == 1)
            return Math.Abs(value - nums[0]) < 0.01;
        return false;
    }

    private static List<List<OcrTextBox>> ClusterIntoChoices(List<OcrTextBox> boxes)
    {
        var heights = boxes.Select(b => Math.Max(12, b.Height)).OrderBy(h => h).ToList();
        double medianH = heights[heights.Count / 2];
        double gapThreshold = Math.Max(22, medianH * 1.6);

        var clusters = new List<List<OcrTextBox>>();
        List<OcrTextBox>? current = null;
        double currentBottom = 0;

        foreach (var box in boxes)
        {
            if (current is null || (box.Y - currentBottom) > gapThreshold)
            {
                current = [box];
                clusters.Add(current);
                currentBottom = box.Y + box.Height;
            }
            else
            {
                current.Add(box);
                currentBottom = Math.Max(currentBottom, box.Y + box.Height);
            }
        }

        if (clusters.Count > 3)
        {
            clusters = clusters
                .OrderByDescending(c => c.Sum(b => b.Text.Length))
                .Take(3)
                .OrderBy(c => c.Min(b => b.Y))
                .ToList();
        }

        return clusters;
    }

    private static bool IsUiChromeNoise(string text)
    {
        var t = text.Trim();
        return t.Length < 4
            || t.Equals("Reveal", StringComparison.OrdinalIgnoreCase)
            || t.Equals("Confirm", StringComparison.OrdinalIgnoreCase)
            || t.Equals("Cancel", StringComparison.OrdinalIgnoreCase)
            || t.Equals("Well of Souls", StringComparison.OrdinalIgnoreCase)
            || t.StartsWith("Choose ", StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizeForMatching(string raw)
    {
        var lower = raw.ToLowerInvariant().Replace("—", " ").Replace("–", " ");
        var noNums = NumberRegex().Replace(lower, "#");
        var cleaned = NoisePunctRegex().Replace(noNums, " ");
        return MultiSpaceRegex().Replace(cleaned, " ").Trim();
    }

    private static HashSet<string> Tokenize(string normalized) =>
        normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t != "#" && t.Length > 1)
            .ToHashSet(StringComparer.Ordinal);

    private static List<WellOfSoulsModEntry> CreateDefaultCatalog() =>
    [
        // ================= JAWBONE (Weapons & Quivers) =================
        new("jaw_phys_t1", "#% increased Physical Damage", "#% increased physical damage", "Prefix", 1, 82, 150, DesecrationBoneSlot.Jawbone, "Standard", "155-169%", ["Damage", "Physical"], "Top physical scaling"),
        new("jaw_phys_t2", "#% increased Physical Damage", "#% increased physical damage", "Prefix", 2, 73, 300, DesecrationBoneSlot.Jawbone, "Standard", "135-154%", ["Damage", "Physical"], "High physical scaling"),
        new("jaw_phys_t3", "#% increased Physical Damage", "#% increased physical damage", "Prefix", 3, 55, 550, DesecrationBoneSlot.Jawbone, "Standard", "110-134%", ["Damage", "Physical"], "Mid physical scaling"),
        new("jaw_phys_t5", "#% increased Physical Damage", "#% increased physical damage", "Prefix", 5, 22, 900, DesecrationBoneSlot.Jawbone, "Standard", "65-84%", ["Damage", "Physical"], "Low-tier filler (filtered by Ancient)"),
        new("jaw_flat_phys_t1", "Adds # to # Physical Damage", "adds # to # physical damage", "Prefix", 1, 77, 250, DesecrationBoneSlot.Jawbone, "Standard", "28-56", ["Damage", "Physical"], "Top flat physical"),
        new("jaw_flat_phys_t3", "Adds # to # Physical Damage", "adds # to # physical damage", "Prefix", 3, 38, 700, DesecrationBoneSlot.Jawbone, "Standard", "12-24", ["Damage", "Physical"], "Low flat physical (filtered by Ancient)"),
        new("jaw_flat_ele_t1", "Adds # to # Lightning Damage", "adds # to # lightning damage", "Prefix", 1, 75, 400, DesecrationBoneSlot.Jawbone, "Standard", "8-145", ["Damage", "Elemental", "Lightning"], "Top flat lightning"),
        new("jaw_spell_t1", "#% increased Spell Damage", "#% increased spell damage", "Prefix", 1, 78, 250, DesecrationBoneSlot.Jawbone, "Standard", "90-109%", ["Damage", "Caster"], "Top spell damage"),
        new("jaw_desec_extra_light", "Gain #% of Damage as Extra Lightning Damage", "gain #% of damage as extra lightning damage", "Prefix", 1, 75, 200, DesecrationBoneSlot.Jawbone, "Desecrated", "15-24%", ["Damage", "Elemental", "Desecrated"], "Exclusive Desecrated prefix"),
        new("jaw_ulaman_phys_chaos", "Gain #% of Physical Damage as Extra Chaos Damage", "gain #% of physical damage as extra chaos damage", "Prefix", 1, 72, 220, DesecrationBoneSlot.Jawbone, "Ulaman", "14-22%", ["Damage", "Chaos", "Ulaman"], "Omen of the Sovereign target"),
        new("jaw_ulaman_impale", "#% chance to Impale on Hit with Attacks", "#% chance to impale on hit with attacks", "Suffix", 1, 68, 260, DesecrationBoneSlot.Jawbone, "Ulaman", "25-35%", ["Physical", "Attack", "Ulaman"], "Ulaman suffix"),
        new("jaw_amanamu_minion", "Minions deal #% increased Damage", "minions deal #% increased damage", "Prefix", 1, 70, 260, DesecrationBoneSlot.Jawbone, "Amanamu", "45-65%", ["Minion", "Amanamu"], "Omen of the Liege target"),
        new("jaw_amanamu_as", "#% increased Attack Speed with Abyssal Synergy", "#% increased attack speed", "Suffix", 1, 74, 240, DesecrationBoneSlot.Jawbone, "Amanamu", "18-24%", ["Speed", "Attack", "Amanamu"], "Amanamu suffix"),
        new("jaw_kurgal_spell_crit", "#% increased Critical Spell Damage Bonus", "#% increased critical spell damage bonus", "Suffix", 1, 76, 220, DesecrationBoneSlot.Jawbone, "Kurgal", "30-45%", ["Critical", "Caster", "Kurgal"], "Omen of the Blackblooded target"),
        new("jaw_kurgal_cast", "#% increased Cast Speed and Mana Regeneration", "#% increased cast speed", "Suffix", 1, 70, 260, DesecrationBoneSlot.Jawbone, "Kurgal", "18-25%", ["Speed", "Caster", "Kurgal"], "Kurgal suffix"),
        new("jaw_as_t1", "#% increased Attack Speed", "#% increased attack speed", "Suffix", 1, 77, 300, DesecrationBoneSlot.Jawbone, "Standard", "23-27%", ["Attack", "Speed"], "Top attack speed"),
        new("jaw_as_t4", "#% increased Attack Speed", "#% increased attack speed", "Suffix", 4, 30, 800, DesecrationBoneSlot.Jawbone, "Standard", "11-14%", ["Attack", "Speed"], "Low attack speed (filtered by Ancient)"),
        new("jaw_proj_lvl_t1", "+# to Level of all Projectile Skills", "# to level of all projectile skills", "Suffix", 1, 81, 125, DesecrationBoneSlot.Jawbone, "Standard", "+4 to +5", ["Gem", "Projectile"], "Chase weapon suffix"),
        new("jaw_crit_t1", "+#% to Critical Hit Chance", "#% to critical hit chance", "Suffix", 1, 73, 350, DesecrationBoneSlot.Jawbone, "Standard", "3.5-4.5%", ["Critical"], "Base crit roll"),

        // ================= RIB (Armour & Shields) =================
        new("rib_life_t1", "+# to maximum Life", "# to maximum life", "Prefix", 1, 81, 350, DesecrationBoneSlot.Rib, "Standard", "130-159", ["Life"], "Top flat Life"),
        new("rib_life_t3", "+# to maximum Life", "# to maximum life", "Prefix", 3, 44, 750, DesecrationBoneSlot.Rib, "Standard", "75-94", ["Life"], "Mid flat Life"),
        new("rib_life_t6", "+# to maximum Life", "# to maximum life", "Prefix", 6, 15, 1000, DesecrationBoneSlot.Rib, "Standard", "25-39", ["Life"], "Low Life (filtered by Ancient)"),
        new("rib_es_t1", "+# to maximum Energy Shield", "# to maximum energy shield", "Prefix", 1, 80, 350, DesecrationBoneSlot.Rib, "Standard", "85-105", ["Defences", "Energy Shield"], "Top flat ES"),
        new("rib_pct_es_t1", "#% increased Energy Shield", "#% increased energy shield", "Prefix", 1, 78, 350, DesecrationBoneSlot.Rib, "Standard", "80-100%", ["Defences", "Energy Shield"], "Top % ES"),
        new("rib_spirit_t1", "+# to Spirit", "# to spirit", "Prefix", 1, 78, 220, DesecrationBoneSlot.Rib, "Desecrated", "45-60", ["Spirit", "Desecrated"], "High-demand Body Armour Spirit"),
        new("rib_ms_t1", "#% increased Movement Speed", "#% increased movement speed", "Prefix", 1, 82, 200, DesecrationBoneSlot.Rib, "Standard", "35%", ["Speed"], "Top Boots Movement Speed"),
        new("rib_ms_t2", "#% increased Movement Speed", "#% increased movement speed", "Prefix", 2, 65, 400, DesecrationBoneSlot.Rib, "Standard", "30%", ["Speed"], "30% Boots Movement Speed"),
        new("rib_chaos_res_t1", "+#% to Chaos Resistance", "#% to chaos resistance", "Suffix", 1, 81, 200, DesecrationBoneSlot.Rib, "Standard", "23-27%", ["Resistance", "Chaos"], "Top Chaos Res"),
        new("rib_fire_res_t1", "+#% to Fire Resistance", "#% to fire resistance", "Suffix", 1, 76, 450, DesecrationBoneSlot.Rib, "Standard", "41-45%", ["Resistance", "Fire"], "Top Fire Res"),
        new("rib_fire_res_t5", "+#% to Fire Resistance", "#% to fire resistance", "Suffix", 5, 20, 1000, DesecrationBoneSlot.Rib, "Standard", "16-20%", ["Resistance", "Fire"], "Low Fire Res (filtered by Ancient)"),
        new("rib_desec_phys_taken", "#% of Physical Damage from Hits taken as Chaos Damage", "#% of physical damage from hits taken as chaos damage", "Prefix", 1, 75, 180, DesecrationBoneSlot.Rib, "Desecrated", "6-10%", ["Defences", "Chaos", "Desecrated"], "Exclusive Desecrated mitigation"),

        // ================= COLLARBONE (Jewellery & Belts) =================
        new("col_spirit_t1", "+# to Spirit", "# to spirit", "Prefix", 1, 75, 250, DesecrationBoneSlot.Collarbone, "Standard", "40-50", ["Spirit"], "Amulet Spirit prefix"),
        new("col_life_t1", "+# to maximum Life", "# to maximum life", "Prefix", 1, 74, 450, DesecrationBoneSlot.Collarbone, "Standard", "80-99", ["Life"], "Top Jewellery Life"),
        new("col_life_t4", "+# to maximum Life", "# to maximum life", "Prefix", 4, 24, 900, DesecrationBoneSlot.Collarbone, "Standard", "30-44", ["Life"], "Low Life (filtered by Ancient)"),
        new("col_rarity_t1", "#% increased Rarity of Items found", "#% increased rarity of items found", "Prefix", 1, 78, 250, DesecrationBoneSlot.Collarbone, "Standard", "24-30%", ["Drop"], "High-value MF prefix"),
        new("col_all_skills_t1", "+# to Level of all Spell Skills", "# to level of all spell skills", "Suffix", 1, 79, 120, DesecrationBoneSlot.Collarbone, "Standard", "+3", ["Gem", "Caster"], "Chase Amulet suffix"),
        new("col_all_res_t1", "+#% to all Elemental Resistances", "#% to all elemental resistances", "Suffix", 1, 75, 300, DesecrationBoneSlot.Collarbone, "Standard", "15-18%", ["Resistance", "Elemental"], "All-res suffix"),
        new("col_chaos_res_t1", "+#% to Chaos Resistance", "#% to chaos resistance", "Suffix", 1, 78, 220, DesecrationBoneSlot.Collarbone, "Standard", "23-27%", ["Resistance", "Chaos"], "Top Chaos Res"),
        new("col_ulaman_dmg", "#% increased Global Physical Damage", "#% increased global physical damage", "Prefix", 1, 72, 240, DesecrationBoneSlot.Collarbone, "Ulaman", "22-32%", ["Damage", "Physical", "Ulaman"], "Omen of the Sovereign target"),
        new("col_amanamu_minion", "Minions have #% increased Attack and Cast Speed", "minions have #% increased attack and cast speed", "Suffix", 1, 72, 240, DesecrationBoneSlot.Collarbone, "Amanamu", "12-18%", ["Minion", "Speed", "Amanamu"], "Omen of the Liege target"),
        new("col_kurgal_es_recharge", "#% faster start of Energy Shield Recharge", "#% faster start of energy shield recharge", "Suffix", 1, 72, 240, DesecrationBoneSlot.Collarbone, "Kurgal", "25-35%", ["Energy Shield", "Kurgal"], "Omen of the Blackblooded target"),

        // ================= CRANIUM (Jewels) =================
        new("cra_crit_bonus", "+#% to Critical Damage Bonus", "#% to critical damage bonus", "Suffix", 1, 1, 350, DesecrationBoneSlot.Cranium, "Standard", "12-18%", ["Critical"], "Jewel crit multi"),
        new("cra_max_es", "#% increased maximum Energy Shield", "#% increased maximum energy shield", "Prefix", 1, 1, 300, DesecrationBoneSlot.Cranium, "Standard", "12-18%", ["Defences", "Energy Shield"], "Jewel % ES"),
        new("cra_attack_speed", "#% increased Attack Speed", "#% increased attack speed", "Suffix", 1, 1, 400, DesecrationBoneSlot.Cranium, "Standard", "4-6%", ["Speed", "Attack"], "Jewel attack speed"),
        new("cra_desec_pen", "Damage Penetrates #% Elemental Resistances", "damage penetrates #% elemental resistances", "Prefix", 1, 65, 200, DesecrationBoneSlot.Cranium, "Desecrated", "6-10%", ["Damage", "Elemental", "Desecrated"], "Desecrated jewel pen"),

        // ================= VERTEBRAE (Waystones) =================
        new("ver_quant_pack", "#% increased Quantity of Items found and #% increased Pack Size", "#% increased quantity of items found", "Prefix", 1, 65, 300, DesecrationBoneSlot.Vertebrae, "Desecrated", "15-25% / 10-15%", ["Waystone", "Desecrated"], "High-juice waystone mod"),
        new("ver_rarity", "#% increased Rarity of Items found in this Area", "#% increased rarity of items found in this area", "Prefix", 1, 65, 450, DesecrationBoneSlot.Vertebrae, "Desecrated", "45-70%", ["Waystone", "Drop", "Desecrated"], "Magic-find waystone mod"),
        new("ver_rare_monsters", "#% increased number of Rare Monsters", "#% increased number of rare monsters", "Suffix", 1, 65, 350, DesecrationBoneSlot.Vertebrae, "Desecrated", "25-40%", ["Waystone", "Desecrated"], "Extra rares waystone mod")
    ];
}
