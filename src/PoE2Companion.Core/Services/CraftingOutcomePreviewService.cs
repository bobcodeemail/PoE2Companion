using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// Evaluates PoE 2 crafting outcomes, exact spawn weights, single-roll and 3-choice reveal odds,
/// blocked mod families, tag/search combined hit chances, and weighted craft simulations from poe2db.tw datasets.
/// </summary>
public sealed class CraftingOutcomePreviewService
{
    public static IReadOnlyList<CraftingMethodOption> AllMethods { get; } =
    [
        new(CraftingMethod.ExaltedOrAugment, "Exalted / Augment / Regal Orb", "Adds 1 random Prefix or Suffix from the base pool (excludes existing mod families).", null, 1, false, false),
        new(CraftingMethod.GreaterExalted, "Greater Exalted Orb (Mod Lvl 35+)", "Adds 1 modifier from the base pool with minimum modifier level 35.", null, 35, false, false),
        new(CraftingMethod.PerfectExalted, "Perfect Exalted Orb (Mod Lvl 50+)", "Adds 1 modifier from the base pool with minimum modifier level 50.", null, 50, false, false),
        new(CraftingMethod.ChaosOrb, "Chaos Orb (Replace 1 Mod)", "Removes 1 modifier and adds 1 random modifier from the base pool.", null, 1, false, false),
        new(CraftingMethod.AlchemyOrTransmute, "Alchemy / Transmutation (Fresh Roll)", "Rolls fresh base modifiers on a normal item (no blocked families).", null, 1, false, false),
        new(CraftingMethod.DesecrateGnawed, "Well of Souls — Gnawed Bone (Max iLvl 64)", "Desecrates item up to iLvl 64 (3-choice reveal from Base + Desecrated pool).", 64, 1, true, false),
        new(CraftingMethod.DesecratePreserved, "Well of Souls — Preserved Bone (Any iLvl)", "Desecrates any iLvl item (3-choice reveal from Base + Desecrated pool).", null, 1, true, false),
        new(CraftingMethod.DesecrateAncient, "Well of Souls — Ancient Bone (Mod Lvl 40+)", "Desecrates item with Mod Lvl 40+ floor (3-choice reveal from Base + Desecrated pool).", null, 40, true, false),
        new(CraftingMethod.DesecratedExclusivesOnly, "Well of Souls — Desecrated Exclusives Only", "Inspects only the exclusive Desecrated / Abyssal Lord mods for this item class.", null, 1, true, false),
        new(CraftingMethod.EssenceGuaranteed, "Essences & Perfect Essences (Guaranteed)", "Lists every guaranteed Essence and Perfect Essence outcome for this item class.", null, 1, false, true),
        new(CraftingMethod.VaalCorruption, "Vaal Orb (Corruption Implicits)", "Lists all possible Vaal Orb corrupted implicit outcomes and roll odds.", null, 1, false, false)
    ];

    public static IReadOnlyList<CraftingOmenOption> AllOmens { get; } =
    [
        new(CraftingOmenFilter.None, "None (Prefixes & Suffixes)"),
        new(CraftingOmenFilter.SinistralPrefixesOnly, "Sinistral Omen (Prefixes Only)"),
        new(CraftingOmenFilter.DextralSuffixesOnly, "Dextral Omen (Suffixes Only)"),
        new(CraftingOmenFilter.HomogenisingMatchExistingTags, "Homogenising Omen (Match Item's Existing Tags)"),
        new(CraftingOmenFilter.SovereignUlaman, "Omen of the Sovereign (Ulaman Pool)"),
        new(CraftingOmenFilter.LiegeAmanamu, "Omen of the Liege (Amanamu Pool)"),
        new(CraftingOmenFilter.BlackbloodedKurgal, "Omen of the Blackblooded (Kurgal Pool)")
    ];

    public CraftingPreviewReport Evaluate(Poe2DbItemClassDataset dataset, CraftingPreviewRequest request)
    {
        int ilvl = Math.Clamp(request.ItemLevel, 1, 100);
        var method = request.Method;
        var omen = request.Omen.Filter;

        if (method.MaxItemLevel is { } maxIlvl && ilvl > maxIlvl)
        {
            return EmptyInvalid(dataset, request,
                $"{method.DisplayName} cannot be used on Item Level {ilvl} (max iLvl {maxIlvl}). Switch to Preserved or Ancient.");
        }

        bool isLordOmen = omen is CraftingOmenFilter.SovereignUlaman or CraftingOmenFilter.LiegeAmanamu or CraftingOmenFilter.BlackbloodedKurgal;
        if (isLordOmen && method.Method is not (CraftingMethod.DesecrateGnawed or CraftingMethod.DesecratePreserved or CraftingMethod.DesecrateAncient or CraftingMethod.DesecratedExclusivesOnly))
        {
            return EmptyInvalid(dataset, request,
                $"{request.Omen.DisplayName} only applies to Well of Souls Desecration crafting methods.");
        }

        if (omen == CraftingOmenFilter.HomogenisingMatchExistingTags && request.ExistingModTags.Count == 0)
        {
            return EmptyInvalid(dataset, request,
                "Homogenising Omen requires an imported item with existing tagged modifiers. Click 'Paste Item & Preview' or 'Use Price-Check Item' first.");
        }

        // 1. Select candidate pools by crafting method
        IEnumerable<Poe2DbModifier> poolQuery = method.Method switch
        {
            CraftingMethod.EssenceGuaranteed => dataset.Modifiers.Where(m => m.Pool is Poe2DbModPool.Essence or Poe2DbModPool.PerfectEssence),
            CraftingMethod.VaalCorruption => dataset.Modifiers.Where(m => m.Pool == Poe2DbModPool.Corrupted),
            CraftingMethod.DesecratedExclusivesOnly => dataset.Modifiers.Where(m => m.Pool == Poe2DbModPool.Desecrated),
            CraftingMethod.DesecrateGnawed or CraftingMethod.DesecratePreserved or CraftingMethod.DesecrateAncient =>
                isLordOmen
                    ? dataset.Modifiers.Where(m => m.Pool == Poe2DbModPool.Desecrated)
                    : dataset.Modifiers.Where(m => m.Pool is Poe2DbModPool.Base or Poe2DbModPool.Desecrated),
            _ => dataset.Modifiers.Where(m => m.Pool == Poe2DbModPool.Base)
        };

        // 2. Apply item level and min mod level floor (except Essences & Corrupted implicits which ignore item level floor)
        if (method.Method is not (CraftingMethod.EssenceGuaranteed or CraftingMethod.VaalCorruption))
        {
            poolQuery = poolQuery
                .Where(m => m.RequiredLevel <= ilvl)
                .Where(m => m.RequiredLevel >= method.MinModLevelFloor);
        }

        // 3. Apply Omen filter
        poolQuery = omen switch
        {
            CraftingOmenFilter.SinistralPrefixesOnly => poolQuery.Where(m => m.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase)),
            CraftingOmenFilter.DextralSuffixesOnly => poolQuery.Where(m => m.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase)),
            CraftingOmenFilter.HomogenisingMatchExistingTags => poolQuery.Where(m => m.Tags.Any(t => request.ExistingModTags.Contains(t))),
            CraftingOmenFilter.SovereignUlaman => poolQuery.Where(m => m.PoolLabel.Equals("Ulaman", StringComparison.OrdinalIgnoreCase)),
            CraftingOmenFilter.LiegeAmanamu => poolQuery.Where(m => m.PoolLabel.Equals("Amanamu", StringComparison.OrdinalIgnoreCase)),
            CraftingOmenFilter.BlackbloodedKurgal => poolQuery.Where(m => m.PoolLabel.Equals("Kurgal", StringComparison.OrdinalIgnoreCase)),
            _ => poolQuery
        };

        var candidates = poolQuery.ToList();
        if (candidates.Count == 0)
        {
            return EmptyInvalid(dataset, request,
                $"No poe2db.tw modifiers match {dataset.DisplayName} (iLvl {ilvl}) for '{method.DisplayName}' with '{request.Omen.DisplayName}'.");
        }

        // 4. Separate blocked families (only when ExcludeExistingModFamilies is active and not Alchemy/Vaal)
        bool applyBlocking = request.ExcludeExistingModFamilies
            && request.ExistingModFamilies.Count > 0
            && method.Method is not (CraftingMethod.AlchemyOrTransmute or CraftingMethod.VaalCorruption);

        var eligibleMods = new List<Poe2DbModifier>();
        var blockedMods = new List<Poe2DbModifier>();

        foreach (var mod in candidates)
        {
            bool blocked = applyBlocking && !string.IsNullOrWhiteSpace(mod.ModFamily) && request.ExistingModFamilies.Contains(mod.ModFamily);
            if (blocked)
                blockedMods.Add(mod);
            else
                eligibleMods.Add(mod);
        }

        // Effective weight (poe2db reports 1 for corrupted/desecrated, 0 for deterministic essences)
        static int EffectiveWeight(Poe2DbModifier m, CraftingMethod method) =>
            method == CraftingMethod.EssenceGuaranteed ? 0 : Math.Max(1, m.Weight);

        int totalWeight = eligibleMods.Sum(m => EffectiveWeight(m, method.Method));
        int prefixWeight = eligibleMods
            .Where(m => m.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase))
            .Sum(m => EffectiveWeight(m, method.Method));
        int suffixWeight = eligibleMods
            .Where(m => m.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase))
            .Sum(m => EffectiveWeight(m, method.Method));

        var allRows = new List<CraftingOutcomeRow>(candidates.Count);
        foreach (var mod in eligibleMods)
        {
            int w = EffectiveWeight(mod, method.Method);
            double p1 = method.IsDeterministic
                ? 1.0
                : totalWeight > 0 ? (double)w / totalWeight : 0;
            double p3 = method.IsDeterministic
                ? 0
                : WellOfSoulsMatcherService.ComputeThreeChoiceProbability(w, totalWeight, eligibleMods.Count);
            double pEcho = method.IsDeterministic
                ? 0
                : 1.0 - Math.Pow(1.0 - p3, 2);

            allRows.Add(new CraftingOutcomeRow(mod, false, p1, p3, pEcho));
        }

        foreach (var mod in blockedMods)
        {
            allRows.Add(new CraftingOutcomeRow(mod, true, 0, 0, 0));
        }

        // 5. Apply live search/tag filter
        var filteredRows = ApplySearchFilter(allRows, request.SearchFilter)
            .OrderBy(r => r.IsBlockedByExisting)
            .ThenBy(r => r.Mod.AffixKind)
            .ThenBy(r => r.Mod.Pool)
            .ThenBy(r => r.Mod.Tier)
            .ThenByDescending(r => r.Mod.Weight)
            .ToList();

        var matchingEligible = filteredRows.Where(r => !r.IsBlockedByExisting).ToList();
        int matchingWeight = matchingEligible.Sum(r => EffectiveWeight(r.Mod, method.Method));
        double matchingSingleRoll = method.IsDeterministic
            ? (matchingEligible.Count > 0 ? 1.0 : 0)
            : totalWeight > 0 ? (double)matchingWeight / totalWeight : 0;
        double matchingThreeChoice = method.IsDeterministic || totalWeight <= 0
            ? 0
            : ComputeGroupThreeChoiceProbability(matchingWeight, totalWeight, eligibleMods.Count, matchingEligible.Count);

        string? note = null;
        if (method.Method is CraftingMethod.DesecrateGnawed or CraftingMethod.DesecratePreserved or CraftingMethod.DesecrateAncient
            && !isLordOmen
            && eligibleMods.Any(m => m.Pool == Poe2DbModPool.Desecrated && m.Weight <= 1)
            && eligibleMods.Any(m => m.Pool == Poe2DbModPool.Base && m.Weight > 10))
        {
            note = "Note: poe2db reports equal placeholder weight (1) for exclusive Desecrated mods vs. Base mod weights. Switch method to 'Desecrated Exclusives Only' or pick an Abyssal Lord Omen for pure exclusive odds.";
        }

        return new CraftingPreviewReport(
            Dataset: dataset,
            Request: request,
            IsValidCombination: true,
            ValidationWarning: note,
            TotalPoolWeight: totalWeight,
            PrefixWeight: prefixWeight,
            SuffixWeight: suffixWeight,
            EligibleCount: eligibleMods.Count,
            BlockedCount: blockedMods.Count,
            MatchingFilterCount: matchingEligible.Count,
            MatchingFilterWeight: matchingWeight,
            MatchingFilterSingleRollChance: matchingSingleRoll,
            MatchingFilterThreeChoiceChance: matchingThreeChoice,
            Rows: filteredRows);
    }

    /// <summary>
    /// Evaluates the full poe2db-style Crafting Board separated by currency / source
    /// (Base, Thrud's Might, Desecrated Modifiers, Essence, Perfect Essence / Alloy, Corrupted, etc.),
    /// with side-by-side Prefix | Suffix columns and expandable per-family tier breakdowns.
    /// </summary>
    public CraftingBoardReport EvaluateBoardByCurrency(Poe2DbItemClassDataset dataset, CraftingPreviewRequest request)
    {
        int ilvl = Math.Clamp(request.ItemLevel, 1, 100);
        var method = request.Method;
        var omen = request.Omen.Filter;

        string? warning = null;
        if (method.MaxItemLevel is { } maxIlvl && ilvl > maxIlvl)
        {
            warning = $"{method.DisplayName} max item level is {maxIlvl} (current item is iLvl {ilvl}). Switch to Standard / Preserved / Ancient for iLvl {ilvl}.";
        }
        else if (omen == CraftingOmenFilter.HomogenisingMatchExistingTags && request.ExistingModTags.Count == 0)
        {
            warning = "Homogenising Omen requires an imported item with existing tagged modifiers. Click 'Paste Item & Preview' or 'Use Price-Check Item' first.";
        }

        bool applyBlocking = request.ExcludeExistingModFamilies
            && request.ExistingModFamilies.Count > 0
            && method.Method is not (CraftingMethod.AlchemyOrTransmute or CraftingMethod.VaalCorruption);

        var sections = new List<CraftingCurrencySection>();
        int totalEligibleAcrossBoard = 0;
        int baseTotalWeight = 0;
        int basePrefixWeight = 0;
        int baseSuffixWeight = 0;
        int filterMatchBaseWeight = 0;
        var blockedFamiliesSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Preserve poe2db section order as parsed
        var groupedBySection = dataset.Modifiers
            .GroupBy(m => m.SectionKey, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var secGroup in groupedBySection)
        {
            var secKey = secGroup.Key;
            var secMods = secGroup.ToList();
            if (secMods.Count == 0)
                continue;

            var first = secMods[0];
            var secTitle = first.SectionTitle;
            var pool = first.Pool;
            bool isDeterministic = pool is Poe2DbModPool.Essence or Poe2DbModPool.PerfectEssence;
            bool isCorruptedPool = pool == Poe2DbModPool.Corrupted;

            IEnumerable<Poe2DbModifier> query = secMods;

            // Level & floor filtering (skip for Essences & Corrupted implicits so deterministic/Vaal pools always show)
            if (!isDeterministic && !isCorruptedPool)
            {
                if (method.MaxItemLevel is { } cap && ilvl > cap)
                    continue;

                query = query.Where(m => m.RequiredLevel <= ilvl);
                if (method.MinModLevelFloor > 1)
                    query = query.Where(m => m.RequiredLevel >= method.MinModLevelFloor);
            }

            // Omen filtering
            query = omen switch
            {
                CraftingOmenFilter.SinistralPrefixesOnly when !isCorruptedPool =>
                    query.Where(m => m.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase)),
                CraftingOmenFilter.DextralSuffixesOnly when !isCorruptedPool =>
                    query.Where(m => m.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase)),
                CraftingOmenFilter.HomogenisingMatchExistingTags when !isCorruptedPool && request.ExistingModTags.Count > 0 =>
                    query.Where(m => m.Tags.Any(t => request.ExistingModTags.Contains(t))),
                CraftingOmenFilter.SovereignUlaman when pool == Poe2DbModPool.Desecrated =>
                    query.Where(m => m.PoolLabel.Equals("Ulaman", StringComparison.OrdinalIgnoreCase)),
                CraftingOmenFilter.LiegeAmanamu when pool == Poe2DbModPool.Desecrated =>
                    query.Where(m => m.PoolLabel.Equals("Amanamu", StringComparison.OrdinalIgnoreCase)),
                CraftingOmenFilter.BlackbloodedKurgal when pool == Poe2DbModPool.Desecrated =>
                    query.Where(m => m.PoolLabel.Equals("Kurgal", StringComparison.OrdinalIgnoreCase)),
                _ => query
            };

            // If a Lord Omen is selected, focus only on Desecrated section
            if (omen is CraftingOmenFilter.SovereignUlaman or CraftingOmenFilter.LiegeAmanamu or CraftingOmenFilter.BlackbloodedKurgal
                && pool != Poe2DbModPool.Desecrated)
            {
                continue;
            }

            var activeMods = query.ToList();
            if (activeMods.Count == 0)
                continue;

            int EffectiveWeight(Poe2DbModifier m) => isDeterministic ? 0 : Math.Max(1, m.Weight);
            bool IsBlocked(Poe2DbModifier m) =>
                applyBlocking && !isCorruptedPool && !string.IsNullOrWhiteSpace(m.ModFamily) && request.ExistingModFamilies.Contains(m.ModFamily);

            var eligibleInSection = activeMods.Where(m => !IsBlocked(m)).ToList();
            int sectionTotalWeight = eligibleInSection.Sum(EffectiveWeight);
            int eligibleCount = eligibleInSection.Count;
            totalEligibleAcrossBoard += eligibleCount;

            foreach (var m in activeMods.Where(IsBlocked))
                blockedFamiliesSeen.Add(m.ModFamily);

            // Build outcome rows with exact section probabilities
            var sectionRows = new List<CraftingOutcomeRow>(activeMods.Count);
            foreach (var mod in activeMods)
            {
                bool blocked = IsBlocked(mod);
                int w = EffectiveWeight(mod);
                double p1 = blocked ? 0 : isDeterministic ? 1.0 : sectionTotalWeight > 0 ? (double)w / sectionTotalWeight : 0;
                double p3 = blocked || isDeterministic ? 0 : WellOfSoulsMatcherService.ComputeThreeChoiceProbability(w, sectionTotalWeight, eligibleCount);
                double pEcho = blocked || isDeterministic ? 0 : 1.0 - Math.Pow(1.0 - p3, 2);
                sectionRows.Add(new CraftingOutcomeRow(mod, blocked, p1, p3, pEcho));
            }

            // Apply live search filter (probabilities remain relative to full eligible section weight!)
            var visibleRows = ApplySearchFilter(sectionRows, request.SearchFilter).ToList();
            if (visibleRows.Count == 0)
                continue;

            if (pool == Poe2DbModPool.Base)
            {
                baseTotalWeight = sectionTotalWeight;
                basePrefixWeight = eligibleInSection.Where(m => m.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase)).Sum(EffectiveWeight);
                baseSuffixWeight = eligibleInSection.Where(m => m.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase)).Sum(EffectiveWeight);
                filterMatchBaseWeight = visibleRows.Where(r => !r.IsBlockedByExisting).Sum(r => EffectiveWeight(r.Mod));
            }

            bool hasPrefixOrSuffix = visibleRows.Any(r =>
                r.Mod.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase)
                || r.Mod.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase));

            if (hasPrefixOrSuffix && !isCorruptedPool)
            {
                var prefixRows = visibleRows.Where(r => r.Mod.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase)).ToList();
                var suffixRows = visibleRows.Where(r => r.Mod.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase)).ToList();

                var leftCol = BuildAffixColumn(secKey, secTitle, "Prefix", $"{secTitle} Prefix", isDeterministic, prefixRows, sectionTotalWeight, eligibleCount);
                var rightCol = BuildAffixColumn(secKey, secTitle, "Suffix", $"{secTitle} Suffix", isDeterministic, suffixRows, sectionTotalWeight, eligibleCount);

                var subtitle = BuildSectionSubtitle(pool, secTitle, method.MinModLevelFloor, isDeterministic);
                sections.Add(new CraftingCurrencySection(secKey, secTitle, subtitle, true, leftCol, rightCol));
            }
            else
            {
                var leftCol = BuildAffixColumn(secKey, secTitle, "Corrupted", $"{secTitle} Outcomes", isDeterministic, visibleRows, sectionTotalWeight, eligibleCount);
                var emptyRight = new CraftingAffixColumn(secKey, secTitle, "Suffix", string.Empty, isDeterministic, 0, 0, 0, 0, 0, 0, []);
                var subtitle = BuildSectionSubtitle(pool, secTitle, method.MinModLevelFloor, isDeterministic);
                sections.Add(new CraftingCurrencySection(secKey, secTitle, subtitle, false, leftCol, emptyRight));
            }
        }

        double filterBaseChance = baseTotalWeight > 0 ? (double)filterMatchBaseWeight / baseTotalWeight : 0;

        return new CraftingBoardReport(
            Dataset: dataset,
            Request: request,
            IsValidCombination: sections.Count > 0,
            ValidationWarning: warning,
            TotalVisibleSections: sections.Count,
            TotalEligibleMods: totalEligibleAcrossBoard,
            BlockedFamiliesCount: blockedFamiliesSeen.Count,
            BaseTotalWeight: baseTotalWeight,
            BasePrefixWeight: basePrefixWeight,
            BaseSuffixWeight: baseSuffixWeight,
            FilterMatchBaseSingleRollChance: filterBaseChance,
            Sections: sections);
    }

    private static CraftingAffixColumn BuildAffixColumn(
        string sectionKey,
        string sectionTitle,
        string affixKind,
        string headerTitle,
        bool isDeterministic,
        List<CraftingOutcomeRow> rows,
        int sectionTotalWeight,
        int sectionEligibleCount)
    {
        var familyGroups = new List<CraftingFamilyGroup>();

        foreach (var famGroup in rows.GroupBy(r => r.Mod.ModFamily, StringComparer.OrdinalIgnoreCase))
        {
            var tiers = famGroup
                .OrderBy(r => r.Mod.Tier)
                .ThenByDescending(r => r.Mod.RequiredLevel)
                .ToList();

            var top = tiers[0];
            bool blocked = tiers.All(t => t.IsBlockedByExisting);
            int combinedWeight = blocked || isDeterministic ? 0 : tiers.Sum(t => Math.Max(1, t.Mod.Weight));
            int maxLvl = tiers.Max(t => t.Mod.RequiredLevel);
            double combinedP1 = blocked ? 0 : isDeterministic ? 1.0 : sectionTotalWeight > 0 ? (double)combinedWeight / sectionTotalWeight : 0;
            double combinedP3 = blocked || isDeterministic
                ? 0
                : ComputeGroupThreeChoiceProbability(combinedWeight, sectionTotalWeight, sectionEligibleCount, tiers.Count);

            var badges = BuildTagBadges(top.Mod.Tags);
            string? sourceCurrency = tiers.Count == 1 ? top.Mod.SourceCurrency : top.Mod.SourceCurrency is not null ? $"{tiers.Count} Essences" : null;

            familyGroups.Add(new CraftingFamilyGroup(
                ModFamily: famGroup.Key,
                TopDisplayText: top.Mod.DisplayText,
                SourceCurrencyLabel: sourceCurrency,
                IsBlockedByExisting: blocked,
                IsDeterministic: isDeterministic,
                TierCount: tiers.Count,
                MaxRequiredLevel: maxLvl,
                CombinedWeight: combinedWeight,
                CombinedSingleRollProbability: combinedP1,
                CombinedThreeChoiceProbability: combinedP3,
                TagBadges: badges,
                Tiers: tiers));
        }

        var orderedFamilies = familyGroups
            .OrderBy(f => f.IsBlockedByExisting)
            .ThenByDescending(f => f.CombinedWeight)
            .ThenByDescending(f => f.MaxRequiredLevel)
            .ThenBy(f => f.TopDisplayText, StringComparer.OrdinalIgnoreCase)
            .ToList();

        int colWeight = orderedFamilies.Where(f => !f.IsBlockedByExisting).Sum(f => f.CombinedWeight);
        int colMaxLvl = orderedFamilies.Count > 0 ? orderedFamilies.Max(f => f.MaxRequiredLevel) : 0;
        int colTotalMods = rows.Count;
        int colEligibleMods = rows.Count(r => !r.IsBlockedByExisting);
        int colBlockedFamilies = orderedFamilies.Count(f => f.IsBlockedByExisting);
        double share = sectionTotalWeight > 0 ? (double)colWeight / sectionTotalWeight : 0;

        return new CraftingAffixColumn(
            SectionKey: sectionKey,
            SectionTitle: sectionTitle,
            AffixKind: affixKind,
            HeaderTitle: headerTitle,
            IsDeterministic: isDeterministic,
            TotalWeight: colWeight,
            MaxRequiredLevel: colMaxLvl,
            TotalModCount: colTotalMods,
            EligibleModCount: colEligibleMods,
            BlockedFamilyCount: colBlockedFamilies,
            AffixPoolShareProbability: share,
            Families: orderedFamilies);
    }

    private static string BuildSectionSubtitle(Poe2DbModPool pool, string title, int minModFloor, bool isDeterministic) => pool switch
    {
        Poe2DbModPool.Base => minModFloor > 1
            ? $"Exalt / Chaos / Augment / Regal (Mod Lvl {minModFloor}+ floor active)"
            : "Exalt / Chaos / Augment / Regal / Alchemy",
        Poe2DbModPool.Desecrated => "Well of Souls — Exclusive Desecrated & Abyssal Lord Modifiers (3-choice reveal)",
        Poe2DbModPool.Essence => "Lesser / Normal / Greater Essences (Guaranteed outcome)",
        Poe2DbModPool.PerfectEssence => "Perfect Essences & Alloys (Removes 1 random mod, guarantees outcome)",
        Poe2DbModPool.Corrupted => $"{title} — Possible Corruption Outcomes",
        _ => isDeterministic ? $"{title} (Guaranteed)" : $"{title} — Special Currency Modifiers"
    };

    private static IReadOnlyList<CraftingTagBadge> BuildTagBadges(IReadOnlyList<string> rawTags)
    {
        var badges = new List<CraftingTagBadge>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in rawTags)
        {
            if (raw.Equals("unveiled_mod", StringComparison.OrdinalIgnoreCase)
                || raw.Equals("default", StringComparison.OrdinalIgnoreCase))
                continue;

            var clean = raw.Replace("_mod", string.Empty, StringComparison.OrdinalIgnoreCase)
                           .Replace('_', ' ')
                           .Trim();

            if (string.IsNullOrWhiteSpace(clean) || !seen.Add(clean))
                continue;

            var label = char.ToUpperInvariant(clean[0]) + clean[1..];
            var (bg, fg) = GetTagColors(clean.ToLowerInvariant());
            badges.Add(new CraftingTagBadge(label, bg, fg));
        }

        return badges;
    }

    private static (string Bg, string Fg) GetTagColors(string tag) => tag switch
    {
        "fire" => ("#8C2B2B", "#FFE4E4"),
        "cold" => ("#22518A", "#E0F2FE"),
        "lightning" => ("#7A6018", "#FEF3C7"),
        "chaos" or "ulaman" or "amanamu" or "kurgal" => ("#6B2480", "#F5D0FE"),
        "life" => ("#8A2448", "#FFE4EE"),
        "mana" or "caster" or "energy shield" or "defences" => ("#2F4280", "#E0E7FF"),
        "physical" or "attack" => ("#59325C", "#F3E8FF"),
        "damage" or "elemental" or "elemental damage" or "physical damage" => ("#7A2952", "#FCE7F3"),
        "speed" or "critical" or "gem" => ("#1E6355", "#D1FAE5"),
        "resistance" or "attribute" => ("#4A3566", "#EDE9FE"),
        _ => ("#3E2257", "#E9D5FF")
    };

    /// <summary>
    /// Simulates a weighted craft outcome directly from the evaluated pool (1 roll for Exalt/Chaos/Vaal,
    /// 3 distinct mod families without replacement for Well of Souls).
    /// </summary>
    public SimulatedCraftResult SimulateCraft(CraftingPreviewReport report, Random? rng = null)
    {
        rng ??= Random.Shared;
        var eligible = report.Rows.Where(r => !r.IsBlockedByExisting).ToList();
        if (!report.IsValidCombination || eligible.Count == 0)
            return new SimulatedCraftResult("No eligible modifiers to simulate.", []);

        if (report.Request.Method.IsDeterministic)
        {
            var pick = eligible[rng.Next(eligible.Count)];
            return new SimulatedCraftResult(
                $"Deterministic Essence preview: {pick.SourceDisplay} -> {pick.Mod.DisplayText}",
                [pick]);
        }

        int drawCount = report.Request.Method.IsThreeChoiceReveal ? Math.Min(3, eligible.Count) : 1;
        var remaining = eligible.ToList();
        var rolled = new List<CraftingOutcomeRow>(drawCount);

        for (int i = 0; i < drawCount && remaining.Count > 0; i++)
        {
            int sumW = remaining.Sum(r => Math.Max(1, r.Mod.Weight));
            int roll = rng.Next(sumW);
            int acc = 0;
            CraftingOutcomeRow chosen = remaining[0];

            foreach (var row in remaining)
            {
                acc += Math.Max(1, row.Mod.Weight);
                if (roll < acc)
                {
                    chosen = row;
                    break;
                }
            }

            rolled.Add(chosen);
            // Draw without repeating the same ModFamily
            remaining.RemoveAll(r => r.Mod.Id == chosen.Mod.Id ||
                (!string.IsNullOrWhiteSpace(chosen.Mod.ModFamily) && r.Mod.ModFamily.Equals(chosen.Mod.ModFamily, StringComparison.OrdinalIgnoreCase)));
        }

        var summary = drawCount == 1
            ? $"Simulated {report.Request.Method.DisplayName}: [{rolled[0].TierBadge} {rolled[0].Mod.AffixKind}] {rolled[0].Mod.DisplayText} ({rolled[0].SingleRollPercent})"
            : $"Simulated 3-Choice Reveal: " + string.Join("  |  ", rolled.Select((r, idx) => $"#{idx + 1} [{r.TierBadge}] {r.Mod.DisplayText}"));

        return new SimulatedCraftResult(summary, rolled);
    }

    public static SimulatedItemMod CreateSimulatedMod(Poe2DbModifier modifier, string addedVia = "Selected") =>
        new(Guid.NewGuid().ToString("N")[..8], modifier, addedVia, BuildTagBadges(modifier.Tags));

    /// <summary>
    /// Evaluates the remaining rollable outcomes for every currency given the Prefixes &amp; Suffixes
    /// currently selected on the virtual item (blocking selected families, enforcing 3P/3S slot limits,
    /// and recalculating exact remaining roll chances).
    /// </summary>
    public CraftingSimulatorReport EvaluateSimulatorBoard(Poe2DbItemClassDataset dataset, CraftingSimulatorRequest request)
    {
        int ilvl = Math.Clamp(request.ItemLevel, 1, 100);
        int maxP = Math.Max(1, request.MaxPrefixes);
        int maxS = Math.Max(1, request.MaxSuffixes);

        int prefixCount = request.SelectedMods.Count(m => m.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase));
        int suffixCount = request.SelectedMods.Count(m => m.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase));
        bool prefixesFull = prefixCount >= maxP;
        bool suffixesFull = suffixCount >= maxS;
        bool isItemFull = prefixesFull && suffixesFull;

        var selectedFamilies = request.SelectedMods
            .Select(m => m.Modifier.ModFamily)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var activeItemTags = request.SelectedMods
            .SelectMany(m => m.Modifier.Tags)
            .Where(t => !string.IsNullOrWhiteSpace(t) && !t.EndsWith("_mod", StringComparison.OrdinalIgnoreCase) && !t.Equals("default", StringComparison.OrdinalIgnoreCase))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var method = request.OrbFloor;
        var omen = request.Omen.Filter;
        bool isChaosSwapMode = method.Method == CraftingMethod.ChaosOrb;

        string? warning = null;
        if (method.MaxItemLevel is { } cap && ilvl > cap)
        {
            warning = $"{method.DisplayName} max iLvl is {cap} (item is iLvl {ilvl}). Switch orb tier to Standard / Greater / Perfect / Ancient.";
        }
        else if (omen == CraftingOmenFilter.HomogenisingMatchExistingTags && activeItemTags.Count == 0)
        {
            warning = "Homogenising Omen needs at least 1 selected Prefix or Suffix on the item so its crafting tags can be matched.";
        }
        else if (isItemFull && !isChaosSwapMode)
        {
            warning = $"Item is full ({prefixCount}/{maxP} Prefixes, {suffixCount}/{maxS} Suffixes). Exalt/Augment/Desecrate need an open slot — remove a mod, use Annul, switch to Chaos Orb, or check Perfect Essences / Vaal Corruptions below.";
        }
        else if (prefixesFull && omen == CraftingOmenFilter.SinistralPrefixesOnly && !isChaosSwapMode)
        {
            warning = $"Prefixes are full ({prefixCount}/{maxP}) — Sinistral Omen cannot add another Prefix unless you remove one or use Chaos Orb.";
        }
        else if (suffixesFull && omen == CraftingOmenFilter.DextralSuffixesOnly && !isChaosSwapMode)
        {
            warning = $"Suffixes are full ({suffixCount}/{maxS}) — Dextral Omen cannot add another Suffix unless you remove one or use Chaos Orb.";
        }

        var sections = new List<CraftingCurrencySection>();
        int remainingBaseWeight = 0;
        int remainingBasePrefixWeight = 0;
        int remainingBaseSuffixWeight = 0;
        int filterMatchBaseWeight = 0;

        foreach (var secGroup in dataset.Modifiers.GroupBy(m => m.SectionKey, StringComparer.OrdinalIgnoreCase))
        {
            var secMods = secGroup.ToList();
            if (secMods.Count == 0)
                continue;

            var first = secMods[0];
            var secKey = secGroup.Key;
            var secTitle = first.SectionTitle;
            var pool = first.Pool;
            bool isDeterministic = pool is Poe2DbModPool.Essence or Poe2DbModPool.PerfectEssence;
            bool isCorruptedPool = pool == Poe2DbModPool.Corrupted;
            bool removesModFirst = pool == Poe2DbModPool.PerfectEssence || (pool == Poe2DbModPool.Base && isChaosSwapMode);

            IEnumerable<Poe2DbModifier> query = secMods;

            // 1. Exclude families already present on the virtual item (except corrupted implicits)
            if (!isCorruptedPool && selectedFamilies.Count > 0)
            {
                query = query.Where(m => string.IsNullOrWhiteSpace(m.ModFamily) || !selectedFamilies.Contains(m.ModFamily));
            }

            // 2. Enforce open Prefix / Suffix slots for additive crafts
            if (!isCorruptedPool && !removesModFirst)
            {
                if (prefixesFull)
                    query = query.Where(m => !m.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase));
                if (suffixesFull)
                    query = query.Where(m => !m.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase));
            }

            // 3. Enforce iLvl & orb floor
            if (!isDeterministic && !isCorruptedPool)
            {
                if (method.MaxItemLevel is { } maxIlvl && ilvl > maxIlvl)
                    continue;

                query = query.Where(m => m.RequiredLevel <= ilvl);
                if (method.MinModLevelFloor > 1)
                    query = query.Where(m => m.RequiredLevel >= method.MinModLevelFloor);
            }

            // 4. Apply Omen filter
            query = omen switch
            {
                CraftingOmenFilter.SinistralPrefixesOnly when !isCorruptedPool =>
                    query.Where(m => m.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase)),
                CraftingOmenFilter.DextralSuffixesOnly when !isCorruptedPool =>
                    query.Where(m => m.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase)),
                CraftingOmenFilter.HomogenisingMatchExistingTags when !isCorruptedPool && activeItemTags.Count > 0 =>
                    query.Where(m => m.Tags.Any(t => activeItemTags.Contains(t))),
                CraftingOmenFilter.SovereignUlaman when pool == Poe2DbModPool.Desecrated =>
                    query.Where(m => m.PoolLabel.Equals("Ulaman", StringComparison.OrdinalIgnoreCase)),
                CraftingOmenFilter.LiegeAmanamu when pool == Poe2DbModPool.Desecrated =>
                    query.Where(m => m.PoolLabel.Equals("Amanamu", StringComparison.OrdinalIgnoreCase)),
                CraftingOmenFilter.BlackbloodedKurgal when pool == Poe2DbModPool.Desecrated =>
                    query.Where(m => m.PoolLabel.Equals("Kurgal", StringComparison.OrdinalIgnoreCase)),
                _ => query
            };

            if (omen is CraftingOmenFilter.SovereignUlaman or CraftingOmenFilter.LiegeAmanamu or CraftingOmenFilter.BlackbloodedKurgal
                && pool != Poe2DbModPool.Desecrated)
            {
                continue;
            }

            var eligible = query.ToList();
            if (eligible.Count == 0)
                continue;

            int EffectiveWeight(Poe2DbModifier m) => isDeterministic ? 0 : Math.Max(1, m.Weight);
            int sectionTotalWeight = eligible.Sum(EffectiveWeight);

            var rows = new List<CraftingOutcomeRow>(eligible.Count);
            foreach (var mod in eligible)
            {
                int w = EffectiveWeight(mod);
                double p1 = isDeterministic ? 1.0 : sectionTotalWeight > 0 ? (double)w / sectionTotalWeight : 0;
                double p3 = isDeterministic ? 0 : WellOfSoulsMatcherService.ComputeThreeChoiceProbability(w, sectionTotalWeight, eligible.Count);
                double pEcho = isDeterministic ? 0 : 1.0 - Math.Pow(1.0 - p3, 2);
                rows.Add(new CraftingOutcomeRow(mod, false, p1, p3, pEcho));
            }

            var visibleRows = ApplySearchFilter(rows, request.SearchFilter).ToList();
            if (visibleRows.Count == 0)
                continue;

            if (pool == Poe2DbModPool.Base)
            {
                remainingBaseWeight = sectionTotalWeight;
                remainingBasePrefixWeight = eligible.Where(m => m.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase)).Sum(EffectiveWeight);
                remainingBaseSuffixWeight = eligible.Where(m => m.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase)).Sum(EffectiveWeight);
                filterMatchBaseWeight = visibleRows.Sum(r => EffectiveWeight(r.Mod));
            }

            bool hasPrefixOrSuffix = visibleRows.Any(r =>
                r.Mod.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase)
                || r.Mod.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase));

            if (hasPrefixOrSuffix && !isCorruptedPool)
            {
                var prefixRows = visibleRows.Where(r => r.Mod.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase)).ToList();
                var suffixRows = visibleRows.Where(r => r.Mod.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase)).ToList();

                var leftCol = BuildAffixColumn(secKey, secTitle, "Prefix", $"{secTitle} Prefix (Remaining)", isDeterministic, prefixRows, sectionTotalWeight, eligible.Count);
                var rightCol = BuildAffixColumn(secKey, secTitle, "Suffix", $"{secTitle} Suffix (Remaining)", isDeterministic, suffixRows, sectionTotalWeight, eligible.Count);
                var subtitle = BuildSimulatorSectionSubtitle(pool, secTitle, prefixesFull, suffixesFull, isChaosSwapMode, method.MinModLevelFloor);
                sections.Add(new CraftingCurrencySection(secKey, secTitle, subtitle, true, leftCol, rightCol));
            }
            else
            {
                var leftCol = BuildAffixColumn(secKey, secTitle, "Corrupted", $"{secTitle} Outcomes", isDeterministic, visibleRows, sectionTotalWeight, eligible.Count);
                var emptyRight = new CraftingAffixColumn(secKey, secTitle, "Suffix", string.Empty, isDeterministic, 0, 0, 0, 0, 0, 0, []);
                var subtitle = BuildSectionSubtitle(pool, secTitle, method.MinModLevelFloor, isDeterministic);
                sections.Add(new CraftingCurrencySection(secKey, secTitle, subtitle, false, leftCol, emptyRight));
            }
        }

        string rarityLabel = request.SelectedMods.Count == 0 ? "Normal"
            : request.SelectedMods.Count <= 2 && prefixCount <= 1 && suffixCount <= 1 ? "Magic"
            : "Rare";

        string slotNote = isItemFull
            ? $"{rarityLabel} · Prefixes {prefixCount}/{maxP} (FULL) · Suffixes {suffixCount}/{maxS} (FULL)"
            : prefixesFull
                ? $"{rarityLabel} · Prefixes {prefixCount}/{maxP} (FULL -> next Exalt 100% Suffix!) · Suffixes {suffixCount}/{maxS}"
                : suffixesFull
                    ? $"{rarityLabel} · Prefixes {prefixCount}/{maxP} · Suffixes {suffixCount}/{maxS} (FULL -> next Exalt 100% Prefix!)"
                    : $"{rarityLabel} · Prefixes {prefixCount}/{maxP} ({maxP - prefixCount} open) · Suffixes {suffixCount}/{maxS} ({maxS - suffixCount} open)";

        double filterMatchChance = remainingBaseWeight > 0 ? (double)filterMatchBaseWeight / remainingBaseWeight : 0;

        return new CraftingSimulatorReport(
            Dataset: dataset,
            Request: request,
            PrefixCount: prefixCount,
            SuffixCount: suffixCount,
            MaxPrefixes: maxP,
            MaxSuffixes: maxS,
            PrefixesFull: prefixesFull,
            SuffixesFull: suffixesFull,
            IsItemFull: isItemFull,
            ActiveItemTags: activeItemTags,
            SlotStatusSummary: slotNote,
            ValidationWarning: warning,
            RemainingBaseWeight: remainingBaseWeight,
            RemainingBasePrefixWeight: remainingBasePrefixWeight,
            RemainingBaseSuffixWeight: remainingBaseSuffixWeight,
            FilterMatchRemainingBaseChance: filterMatchChance,
            RemainingSections: sections);
    }

    /// <summary>
    /// Rolls 1 weighted base modifier from the simulator's remaining eligible Base pool (respecting slots, blocked families, and omen).
    /// </summary>
    public CraftingOutcomeRow? RollWeightedBaseOutcome(
        Poe2DbItemClassDataset dataset,
        CraftingSimulatorRequest request,
        int? overrideMinModLevelFloor = null,
        Random? rng = null)
    {
        rng ??= Random.Shared;
        var effectiveMethod = overrideMinModLevelFloor is { } floor
            ? request.OrbFloor with { MinModLevelFloor = floor, Method = CraftingMethod.ExaltedOrAugment }
            : request.OrbFloor;

        // Evaluate with empty search filter so search box doesn't distort actual orb roll
        var fullReport = EvaluateSimulatorBoard(dataset, request with { OrbFloor = effectiveMethod, SearchFilter = string.Empty });
        var baseSec = fullReport.RemainingSections.FirstOrDefault(s => s.SectionKey.Equals("normal", StringComparison.OrdinalIgnoreCase));
        if (baseSec is null)
            return null;

        var allTiers = baseSec.LeftColumn.Families.SelectMany(f => f.Tiers)
            .Concat(baseSec.RightColumn.Families.SelectMany(f => f.Tiers))
            .Where(t => !t.IsBlockedByExisting)
            .ToList();

        return DrawWeightedOne(allTiers, rng);
    }

    /// <summary>
    /// Draws up to 3 distinct-family Well of Souls choices from the simulator's remaining eligible Desecrated pool.
    /// </summary>
    public IReadOnlyList<CraftingOutcomeRow> RollSimulatorDesecrateChoices(
        Poe2DbItemClassDataset dataset,
        CraftingSimulatorRequest request,
        Random? rng = null)
    {
        rng ??= Random.Shared;
        var fullReport = EvaluateSimulatorBoard(dataset, request with { SearchFilter = string.Empty });
        var desecSec = fullReport.RemainingSections.FirstOrDefault(s => s.SectionKey.Equals("desecrated", StringComparison.OrdinalIgnoreCase));
        if (desecSec is null)
            return [];

        var remaining = desecSec.LeftColumn.Families.SelectMany(f => f.Tiers)
            .Concat(desecSec.RightColumn.Families.SelectMany(f => f.Tiers))
            .Where(t => !t.IsBlockedByExisting)
            .ToList();

        var picks = new List<CraftingOutcomeRow>();
        for (int i = 0; i < 3 && remaining.Count > 0; i++)
        {
            var chosen = DrawWeightedOne(remaining, rng);
            if (chosen is null)
                break;

            picks.Add(chosen);
            remaining.RemoveAll(r => r.Mod.Id == chosen.Mod.Id ||
                (!string.IsNullOrWhiteSpace(chosen.Mod.ModFamily) && r.Mod.ModFamily.Equals(chosen.Mod.ModFamily, StringComparison.OrdinalIgnoreCase)));
        }

        return picks;
    }

    /// <summary>
    /// Selects 1 existing mod to remove (Annulment / Chaos step 1), respecting Sinistral (Prefix) or Dextral (Suffix) omen.
    /// </summary>
    public SimulatedItemMod? PickModToRemove(
        IReadOnlyList<SimulatedItemMod> selectedMods,
        CraftingOmenFilter omen,
        Random? rng = null)
    {
        rng ??= Random.Shared;
        if (selectedMods.Count == 0)
            return null;

        var candidates = omen switch
        {
            CraftingOmenFilter.SinistralPrefixesOnly => selectedMods.Where(m => m.AffixKind.Equals("Prefix", StringComparison.OrdinalIgnoreCase)).ToList(),
            CraftingOmenFilter.DextralSuffixesOnly => selectedMods.Where(m => m.AffixKind.Equals("Suffix", StringComparison.OrdinalIgnoreCase)).ToList(),
            _ => selectedMods.ToList()
        };

        if (candidates.Count == 0)
            return null;

        return candidates[rng.Next(candidates.Count)];
    }

    private static CraftingOutcomeRow? DrawWeightedOne(List<CraftingOutcomeRow> candidates, Random rng)
    {
        if (candidates.Count == 0)
            return null;

        int sumW = candidates.Sum(r => Math.Max(1, r.Mod.Weight));
        int roll = rng.Next(sumW);
        int acc = 0;
        foreach (var row in candidates)
        {
            acc += Math.Max(1, row.Mod.Weight);
            if (roll < acc)
                return row;
        }
        return candidates[0];
    }

    private static string BuildSimulatorSectionSubtitle(
        Poe2DbModPool pool,
        string title,
        bool prefixesFull,
        bool suffixesFull,
        bool isChaosSwapMode,
        int minModFloor)
    {
        if (pool == Poe2DbModPool.Base)
        {
            if (isChaosSwapMode)
                return "Chaos Orb remaining pool (replaces 1 existing mod)";
            if (prefixesFull && !suffixesFull)
                return "Prefixes FULL — next Exalt/Augment is 100% guaranteed Suffix!";
            if (suffixesFull && !prefixesFull)
                return "Suffixes FULL — next Exalt/Augment is 100% guaranteed Prefix!";
            return minModFloor > 1
                ? $"Remaining Exalt / Augment / Regal outcomes (Mod Lvl {minModFloor}+)"
                : "Remaining Exalt / Augment / Regal outcomes after selected mods";
        }

        return BuildSectionSubtitle(pool, title, minModFloor, pool is Poe2DbModPool.Essence or Poe2DbModPool.PerfectEssence);
    }

    private static IEnumerable<CraftingOutcomeRow> ApplySearchFilter(IEnumerable<CraftingOutcomeRow> rows, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return rows;

        var terms = search.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (terms.Length == 0)
            return rows;

        // Match if ANY comma-separated term matches display text, mod name, family, pool, source, or tags
        return rows.Where(r => terms.Any(term =>
            r.Mod.DisplayText.Contains(term, StringComparison.OrdinalIgnoreCase)
            || r.Mod.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || r.Mod.ModFamily.Contains(term, StringComparison.OrdinalIgnoreCase)
            || r.Mod.PoolLabel.Contains(term, StringComparison.OrdinalIgnoreCase)
            || (r.Mod.SourceCurrency?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
            || r.Mod.Tags.Any(t => t.Contains(term, StringComparison.OrdinalIgnoreCase))));
    }

    private static double ComputeGroupThreeChoiceProbability(int groupWeight, int totalWeight, int poolCount, int groupCount)
    {
        if (groupWeight <= 0 || totalWeight <= 0 || groupCount <= 0)
            return 0;
        if (groupWeight >= totalWeight || poolCount - groupCount < 3)
            return 1.0;

        int otherCount = Math.Max(1, poolCount - groupCount);
        double avgOther = (double)(totalWeight - groupWeight) / otherCount;
        double w1 = totalWeight;
        double w2 = Math.Max(groupWeight, w1 - avgOther);
        double w3 = Math.Max(groupWeight, w2 - avgOther);

        double miss = ((w1 - groupWeight) / w1) * ((w2 - groupWeight) / w2) * ((w3 - groupWeight) / w3);
        return Math.Clamp(1.0 - miss, 0.0, 1.0);
    }

    private static CraftingPreviewReport EmptyInvalid(Poe2DbItemClassDataset dataset, CraftingPreviewRequest request, string warning) =>
        new(dataset, request, false, warning, 0, 0, 0, 0, 0, 0, 0, 0, 0, []);
}
