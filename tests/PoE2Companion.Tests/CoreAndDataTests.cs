using System.Text.RegularExpressions;
using PoE2Companion.Core.Models;
using PoE2Companion.Core.Services;
using PoE2Companion.Data;
using Xunit;

namespace PoE2Companion.Tests;

public sealed class CoreAndDataTests
{
    [Fact]
    public void ItemParser_ParsesRareBowWithDpsAndTaggedMods()
    {
        var parser = new PoE2ItemParser();
        const string sample = """
            Item Class: Bows
            Rarity: Rare
            Viper Song
            Dualstring Bow
            --------
            Quality: +20% (augmented)
            Physical Damage: 80-160 (augmented)
            Elemental Damage: 20-40 (fire), 10-50 (lightning)
            Critical Hit Chance: 6.50%
            Attacks per Second: 1.50 (augmented)
            --------
            Sockets: S S
            --------
            Item Level: 81
            --------
            Bow Attacks fire an additional Arrow (implicit)
            --------
            142% increased Physical Damage
            +28% to Fire Resistance (fractured)
            +12% Attack Speed (desecrated)
            """;

        var item = parser.Parse(sample);

        Assert.NotNull(item);
        Assert.Equal("Bows", item.ItemClass);
        Assert.Equal(ItemRarity.Rare, item.Rarity);
        Assert.Equal("Viper Song", item.Name);
        Assert.Equal("Dualstring Bow", item.BaseType);
        Assert.Equal(81, item.ItemLevel);
        Assert.Equal(20, item.Quality);
        Assert.Equal(2, item.SocketCount);
        Assert.NotNull(item.WeaponDps);
        Assert.Equal(180.0, item.WeaponDps.PhysicalDps);
        Assert.Equal(90.0, item.WeaponDps.ElementalDps);
        Assert.Equal(270.0, item.WeaponDps.TotalDps);

        Assert.Equal(4, item.Mods.Count);
        Assert.Equal(ModKind.Implicit, item.Mods[0].Kind);
        Assert.Equal(ModKind.Explicit, item.Mods[1].Kind);
        Assert.Equal(ModKind.Fractured, item.Mods[2].Kind);
        Assert.Equal(ModKind.Desecrated, item.Mods[3].Kind);
        Assert.Equal("+#% to Fire Resistance", item.Mods[2].NormalizedTemplate);
        Assert.Single(item.Mods[2].Values);
        Assert.Equal(28, item.Mods[2].Values[0]);
    }

    [Fact]
    public void ItemParser_ParsesCurrencyStackAndCorruptedFlag()
    {
        var parser = new PoE2ItemParser();
        const string sample = """
            Item Class: Stackable Currency
            Rarity: Currency
            Divine Orb
            --------
            Stack Size: 12/20
            --------
            Randomises the numeric values of the random modifiers on an item
            """;

        var item = parser.Parse(sample);

        Assert.NotNull(item);
        Assert.Equal(ItemRarity.Currency, item.Rarity);
        Assert.Equal("Divine Orb", item.BaseType);
        Assert.Equal(12, item.StackSize);
        Assert.Equal(20, item.MaxStackSize);
    }

    [Fact]
    public void RegexBuilder_MatchesThresholdsCorrectlyAndTracksLength()
    {
        var svc = new RegexBuilderService();
        var result = svc.Build(new RegexBuildRequest(
            IncludeTerms: ["movement speed", "maximum life"],
            ExcludeTerms: ["reflect", "no regen"],
            MinItemQuantity: 85));

        Assert.Contains("\"movement speed|maximum life\"", result.Pattern);
        Assert.Contains("!\"reflect|no regen\"", result.Pattern);
        Assert.False(result.ExceedsPoE2Limit);

        var numRegex = new Regex($"^{RegexBuilderService.BuildAtLeastRegex(85)}$");
        Assert.DoesNotMatch(numRegex, "84");
        Assert.Matches(numRegex, "85");
        Assert.Matches(numRegex, "90");
        Assert.Matches(numRegex, "120");
    }

    [Fact]
    public void ClientLogWatcher_ParsesGeneratingAreaAndEnteredLines()
    {
        var gen = ClientLogWatcherService.TryParseLine(
            "2026/12/04 11:10:01 123456 [INFO Client 9999] Generating level 68 area \"MapSwampTower\" with seed 42");
        Assert.NotNull(gen);
        Assert.Equal("MapSwampTower", gen.AreaName);
        Assert.Equal(68, gen.AreaLevel);

        var entered = ClientLogWatcherService.TryParseLine(
            "2026/12/04 11:10:05 123460 [INFO Client 9999] : You have entered The Ziggurat Refuge.");
        Assert.NotNull(entered);
        Assert.Equal("The Ziggurat Refuge", entered.AreaName);
        Assert.Null(entered.AreaLevel);
    }

    [Fact]
    public void SpeedrunTimer_TracksSplitsAndPersonalBests()
    {
        var timer = new SpeedrunTimerService();
        timer.LoadPersonalBests(new Dictionary<string, TimeSpan>
        {
            ["Clearfell"] = TimeSpan.FromSeconds(100)
        });

        timer.Start();
        var split = timer.RecordZoneSplit("Clearfell", TimeSpan.FromSeconds(88));

        Assert.NotNull(split);
        Assert.Equal(TimeSpan.FromSeconds(88), split.SplitTime);
        Assert.Equal(TimeSpan.FromSeconds(-12), split.Delta);
        Assert.Equal(TimeSpan.FromSeconds(88), timer.GetPersonalBests()["Clearfell"]);
    }

    [Fact]
    public void LocalDatabase_PersistsSettingsPresetsAndHistory()
    {
        var tempDb = Path.Combine(Path.GetTempPath(), $"poe2companion_test_{Guid.NewGuid():N}.db");
        try
        {
            var db = new LocalDatabase(tempDb);

            var customSettings = AppSettings.Default with { League = "Dawn of the Hunt", PriceCheckHotkey = "Alt+D" };
            db.SaveSettings(customSettings);
            var loaded = db.LoadSettings();
            Assert.Equal("Dawn of the Hunt", loaded.League);
            Assert.Equal("Alt+D", loaded.PriceCheckHotkey);

            var preset = new RegexPreset("p1", "My Maps", "Waystones", "!\"reflect\"", DateTimeOffset.UtcNow);
            db.UpsertRegexPreset(preset);
            Assert.Contains(db.GetRegexPresets(), p => p.Id == "p1" && p.Name == "My Maps");

            db.AddPriceCheckHistory("Viper Song — Dualstring Bow", "Dualstring Bow", "Rare", "5 div", "https://www.pathofexile.com/trade2");
            var hist = db.GetRecentPriceChecks(5);
            Assert.Single(hist);
            Assert.Equal("5 div", hist[0].SuggestedPrice);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(tempDb))
                File.Delete(tempDb);
        }
    }

    [Fact]
    public void ItemParser_HandlesCtrlAltCAdvancedDescriptionsAndSuperiorPrefix()
    {
        var parser = new PoE2ItemParser();
        const string advancedSample = """
            Item Class: Body Armours
            Rarity: Normal
            Superior Expert Waxed Jacket
            --------
            Quality: +18% (augmented)
            Evasion Rating: 412 (augmented)
            Energy Shield: 158 (augmented)
            --------
            Item Level: 82
            --------
            { Prefix Modifier "Resplendent" (Tier: 1) — Defences, Energy Shield }
            +64(60-72) to maximum Energy Shield
            { Desecrated Modifier "of the Abyss" (Tier: 1) — Resistance, Chaos }
            +23(20-25)% to Chaos Resistance
            """;

        var item = parser.Parse(advancedSample);

        Assert.NotNull(item);
        Assert.Equal("Expert Waxed Jacket", item.BaseType);
        Assert.Equal(82, item.ItemLevel);
        Assert.Equal(2, item.Mods.Count);
        Assert.Equal("+# to maximum Energy Shield", item.Mods[0].NormalizedTemplate);
        Assert.Equal(64, item.Mods[0].Values[0]);
        Assert.Equal(ModKind.Desecrated, item.Mods[1].Kind);
        Assert.Equal(23, item.Mods[1].Values[0]);
    }

    [Fact]
    public void WellOfSoulsMatcher_EnforcesBoneTierItemLevelAndOmenRules()
    {
        var tempCatalog = Path.Combine(Path.GetTempPath(), $"wos_test_{Guid.NewGuid():N}.json");
        try
        {
            var svc = new WellOfSoulsMatcherService(tempCatalog);
            var gnawedJaw = WellOfSoulsMatcherService.AllDesecrationItems.First(b => b.Id == "gnawed_jawbone");
            var preservedJaw = WellOfSoulsMatcherService.AllDesecrationItems.First(b => b.Id == "preserved_jawbone");
            var ancientJaw = WellOfSoulsMatcherService.AllDesecrationItems.First(b => b.Id == "ancient_jawbone");
            var preservedRib = WellOfSoulsMatcherService.AllDesecrationItems.First(b => b.Id == "preserved_rib");

            // 1. Gnawed bone rejects iLvl > 64
            var gnawedTooHigh = svc.EvaluateRollablePool(new WellOfSoulsQueryContext(gnawedJaw, ItemLevel: 82));
            Assert.False(gnawedTooHigh.IsValidCombination);
            Assert.Contains("64", gnawedTooHigh.ValidationWarning);

            // 2. Ancient bone excludes low-tier filler mods (< iLvl 40) compared to Preserved at iLvl 82
            var preservedPool = svc.EvaluateRollablePool(new WellOfSoulsQueryContext(preservedJaw, ItemLevel: 82));
            var ancientPool = svc.EvaluateRollablePool(new WellOfSoulsQueryContext(ancientJaw, ItemLevel: 82));
            Assert.True(preservedPool.IsValidCombination);
            Assert.True(ancientPool.IsValidCombination);
            Assert.All(ancientPool.RollableMods, r => Assert.True(r.Mod.MinItemLevel >= 40));
            Assert.True(ancientPool.TotalPoolWeight < preservedPool.TotalPoolWeight);

            // 3. Omen of Sinistral Necromancy returns Prefixes only
            var prefixOnly = svc.EvaluateRollablePool(new WellOfSoulsQueryContext(preservedJaw, ItemLevel: 82, DesecrationOmenMode.SinistralNecromancy));
            Assert.True(prefixOnly.IsValidCombination);
            Assert.All(prefixOnly.RollableMods, r => Assert.Equal("Prefix", r.Mod.AffixKind));
            Assert.Equal(0, prefixOnly.SuffixPoolWeight);

            // 4. Omen of the Sovereign filters to Ulaman on Jawbone and rejects Rib
            var ulamanJaw = svc.EvaluateRollablePool(new WellOfSoulsQueryContext(preservedJaw, ItemLevel: 82, DesecrationOmenMode.Sovereign));
            Assert.True(ulamanJaw.IsValidCombination);
            Assert.All(ulamanJaw.RollableMods, r => Assert.Equal("Ulaman", r.Mod.PoolSource));

            var ulamanRib = svc.EvaluateRollablePool(new WellOfSoulsQueryContext(preservedRib, ItemLevel: 82, DesecrationOmenMode.Sovereign));
            Assert.False(ulamanRib.IsValidCombination);

            // 5. OCR analysis enriches matched choices with active pool weights & odds
            var ribCtx = new WellOfSoulsQueryContext(preservedRib, ItemLevel: 82);
            var boxes = new List<OcrTextBox>
            {
                new("Well of Souls", 100, 10, 180, 22),
                new("+52 to Spirit", 50, 80, 160, 20),
                new("35% increased Movement Speed", 50, 180, 260, 20),
                new("+25% to Chaos Resistance", 50, 280, 220, 20),
                new("Confirm", 140, 380, 80, 22)
            };

            var report = svc.AnalyzeOcrResult(boxes, ribCtx, screenOffsetX: 100, screenOffsetY: 50);

            Assert.Equal(3, report.Choices.Count);
            Assert.True(report.ActivePoolTotalWeight > 0);
            Assert.All(report.Choices, c =>
            {
                Assert.NotNull(c.MatchedMod);
                Assert.NotNull(c.PoolWeight);
                Assert.NotNull(c.SinglePickProbability);
                Assert.True(c.ChanceInThreeChoices > 0);
            });
            Assert.Contains("Spirit", report.Choices[0].MatchedMod!.DisplayText);
            Assert.Contains("Movement Speed", report.Choices[1].MatchedMod!.DisplayText);
            Assert.Contains("Chaos Resistance", report.Choices[2].MatchedMod!.DisplayText);
        }
        finally
        {
            if (File.Exists(tempCatalog))
                File.Delete(tempCatalog);
        }
    }

    [Fact]
    public void RitualEvaluator_RanksMatchesByEconomyValueAndAssignsTiers()
    {
        var evaluator = new RitualRewardEvaluatorService();
        var now = DateTimeOffset.UtcNow;
        var rates = new List<EconomyRate>
        {
            new("Divine Orb", "Currency", 120, 1.0, 30, 2.5, now),
            new("Greater Jeweller's Orb", "Currency", 22, 0.18, 5, 0.0, now),
            new("Orb of Alchemy", "Currency", 1.5, 0.012, 0.4, 0.0, now)
        };

        var matches = new List<RitualTemplateMatch>
        {
            new("orb_of_alchemy", 0.88, 10, 10, 48, 48),
            new("divine_orb", 0.94, 70, 10, 48, 48),
            new("greater_jewellers_orb", 0.81, 130, 10, 48, 48)
        };

        var report = evaluator.Evaluate(matches, rates, templatesLoaded: 3, screenOffsetX: 200, screenOffsetY: 100);

        Assert.Equal(3, report.Rewards.Count);
        Assert.Equal("Divine Orb", report.Rewards[0].ItemName);
        Assert.Equal("Jackpot", report.Rewards[0].TierLabel);
        Assert.Equal(270, report.Rewards[0].ScreenX);
        Assert.Equal("High", report.Rewards[1].TierLabel);
        Assert.Equal("Low", report.Rewards[2].TierLabel);
    }

    [Fact]
    public void Poe2DbModifiersClient_ParsesEmbeddedModsViewHtmlAndComputesTiers()
    {
        const string sampleHtml = """
            <html><body><script>
            new ModsView({
              "normal": [
                { "Name": "Heavy", "Level": "11", "ModGenerationTypeID": "1", "ModFamilyList": ["LocalPhysicalDamagePercent"], "DropChance": "1000", "str": "<span class='mod-value'>(50<span class=\"ndash\">—</span>64)</span>% increased Physical Damage", "fossil_no": ["physical", "damage", "attack"] },
                { "Name": "Merciless", "Level": "82", "ModGenerationTypeID": "1", "ModFamilyList": ["LocalPhysicalDamagePercent"], "DropChance": "250", "str": "<span class='mod-value'>(155<span class=\"ndash\">—</span>169)</span>% increased Physical Damage", "fossil_no": ["physical", "damage", "attack"] },
                { "Name": "of Celebration", "Level": "77", "ModGenerationTypeID": "2", "ModFamilyList": ["IncreasedAttackSpeed"], "DropChance": "300", "str": "<span class='mod-value'>(23<span class=\"ndash\">—</span>27)</span>% increased Attack Speed", "fossil_no": ["attack", "speed"] }
              ],
              "desecrated": [
                { "Name": "Amanamu's", "Level": "65", "ModGenerationTypeID": "1", "ModFamilyList": ["CompanionDamage"], "DropChance": 1, "str": "Companions deal <span class='mod-value'>(40<span class=\"ndash\">—</span>59)</span>% increased Damage<br>and more", "fossil_no": ["unveiled_mod", "amanamu_mod"] }
              ],
              "essence": [
                { "Name": "<a href=\"Lesser_Essence_of_Flames\"><img src=\"x\"/>Lesser Essence of Flames</a>", "Level": "6", "ModGenerationTypeID": "1", "ModFamilyList": ["FireDamage"], "DropChance": 0, "str": "Adds <span class='mod-value'>(4<span class=\"ndash\">—</span>6)</span> to <span class='mod-value'>(7<span class=\"ndash\">—</span>10)</span> Fire Damage", "fossil_no": ["fire", "damage"], "Removes": false }
              ],
              "perfect_essence": [
                { "Name": "<a href=\"Perfect_Essence_of_Abrasion\">Perfect Essence of Abrasion</a>", "Level": "72", "ModGenerationTypeID": "1", "ModFamilyList": ["MartialWeaponGainedDamage"], "DropChance": 0, "str": "Gain (15-20)% of Damage as Extra Physical Damage", "fossil_no": ["physical", "damage"], "Removes": true }
              ],
              "corrupted": [
                { "Name": "CorruptionPhys", "Level": "1", "ModGenerationTypeID": "5", "ModFamilyList": ["LocalPhysicalDamagePercent"], "DropChance": 1, "str": "(15-25)% increased Physical Damage", "fossil_no": ["physical"] }
              ]
            });
            </script></body></html>
            """;

        var cat = new Poe2DbItemCategory("Bows", "Bows", "Weapons");
        var dataset = Poe2DbModifiersClient.ParseItemClassPageHtml(sampleHtml, cat);

        Assert.Equal(7, dataset.Modifiers.Count);

        var t1Phys = dataset.Modifiers.Single(m => m.Name == "Merciless");
        var t2Phys = dataset.Modifiers.Single(m => m.Name == "Heavy");
        Assert.Equal(1, t1Phys.Tier);
        Assert.Equal(2, t2Phys.Tier);
        Assert.Equal("(155-169)% increased Physical Damage", t1Phys.DisplayText);
        Assert.Equal(250, t1Phys.Weight);

        var desec = dataset.Modifiers.Single(m => m.Pool == Poe2DbModPool.Desecrated);
        Assert.Equal("Amanamu", desec.PoolLabel);
        Assert.Contains(" / and more", desec.DisplayText);

        var perfEss = dataset.Modifiers.Single(m => m.Pool == Poe2DbModPool.PerfectEssence);
        Assert.Equal("Perfect Essence of Abrasion", perfEss.SourceCurrency);
        Assert.True(perfEss.RemovesRandomMod);
    }

    [Fact]
    public void CraftingOutcomePreviewService_AppliesBlockingOmensSearchHitChanceAndSimulation()
    {
        var dataset = new Poe2DbItemClassDataset(
            Slug: "Bows",
            DisplayName: "Bows",
            SourceUrl: "https://poe2db.tw/us/Bows#ModifiersCalc",
            FetchedAtUtc: DateTimeOffset.UtcNow,
            Modifiers:
            [
                new("b1", "Merciless", "Prefix", Poe2DbModPool.Base, "Base", 1, 82, 200, "LocalPhysicalDamagePercent", "(155-169)% increased Physical Damage", "#% increased physical damage", ["physical", "damage"]),
                new("b2", "Heavy", "Prefix", Poe2DbModPool.Base, "Base", 2, 11, 800, "LocalPhysicalDamagePercent", "(50-64)% increased Physical Damage", "#% increased physical damage", ["physical", "damage"]),
                new("b3", "Flaring", "Prefix", Poe2DbModPool.Base, "Base", 1, 77, 300, "LocalAddedPhysicalDamage", "Adds (28-40) to (50-65) Physical Damage", "adds # to # physical damage", ["physical", "damage"]),
                new("b4", "of Celebration", "Suffix", Poe2DbModPool.Base, "Base", 1, 77, 500, "IncreasedAttackSpeed", "(23-27)% increased Attack Speed", "#% increased attack speed", ["attack", "speed"]),
                new("d1", "Amanamu's", "Prefix", Poe2DbModPool.Desecrated, "Amanamu", 1, 65, 1, "CompanionDamage", "Companions deal (40-59)% increased Damage", "companions deal #% increased damage", ["amanamu_mod"])
            ]);

        var svc = new CraftingOutcomePreviewService();
        var exalt = CraftingOutcomePreviewService.AllMethods.First(m => m.Method == CraftingMethod.ExaltedOrAugment);
        var perfectExalt = CraftingOutcomePreviewService.AllMethods.First(m => m.Method == CraftingMethod.PerfectExalted);
        var preservedDesec = CraftingOutcomePreviewService.AllMethods.First(m => m.Method == CraftingMethod.DesecratePreserved);
        var noneOmen = CraftingOutcomePreviewService.AllOmens.First(o => o.Filter == CraftingOmenFilter.None);
        var liegeOmen = CraftingOutcomePreviewService.AllOmens.First(o => o.Filter == CraftingOmenFilter.LiegeAmanamu);

        // 1. Existing family blocking removes LocalPhysicalDamagePercent from eligible pool weight
        var blocked = svc.Evaluate(dataset, new CraftingPreviewRequest(
            ItemLevel: 82,
            Method: exalt,
            Omen: noneOmen,
            UseAbyssalEchoesReroll: false,
            ExcludeExistingModFamilies: true,
            ExistingModFamilies: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "LocalPhysicalDamagePercent" },
            ExistingModTags: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "physical" },
            SearchFilter: "speed"));

        Assert.True(blocked.IsValidCombination);
        Assert.Equal(2, blocked.BlockedCount);
        Assert.Equal(800, blocked.TotalPoolWeight); // Flaring (300) + Celebration (500)
        Assert.Equal(1, blocked.MatchingFilterCount);
        Assert.Equal(500.0 / 800.0, blocked.MatchingFilterSingleRollChance, precision: 4);

        // 2. Perfect Exalted filters out iLvl 11 filler mod
        var perf = svc.Evaluate(dataset, new CraftingPreviewRequest(
            ItemLevel: 82,
            Method: perfectExalt,
            Omen: noneOmen,
            UseAbyssalEchoesReroll: false,
            ExcludeExistingModFamilies: false,
            ExistingModFamilies: new HashSet<string>(),
            ExistingModTags: new HashSet<string>()));

        Assert.All(perf.Rows, r => Assert.True(r.Mod.RequiredLevel >= 50));

        // 3. Omen of the Liege on Desecration filters to Amanamu only + SimulateCraft draws valid outcome
        var amanamu = svc.Evaluate(dataset, new CraftingPreviewRequest(
            ItemLevel: 82,
            Method: preservedDesec,
            Omen: liegeOmen,
            UseAbyssalEchoesReroll: false,
            ExcludeExistingModFamilies: false,
            ExistingModFamilies: new HashSet<string>(),
            ExistingModTags: new HashSet<string>()));

        Assert.True(amanamu.IsValidCombination);
        Assert.Single(amanamu.Rows);
        Assert.Equal("Amanamu", amanamu.Rows[0].Mod.PoolLabel);

        var sim = svc.SimulateCraft(perf, new Random(42));
        Assert.Single(sim.RolledOutcomes);
    }

    [Fact]
    public void Poe2DbModifiersClient_MapsParsedItemDefencesToExactArmourAndWeaponCategories()
    {
        var parser = new PoE2ItemParser();
        const string evEsBody = """
            Item Class: Body Armours
            Rarity: Rare
            Viper Shroud
            Expert Waxed Jacket
            --------
            Evasion Rating: 412
            Energy Shield: 158
            --------
            Item Level: 82
            --------
            +64 to maximum Energy Shield
            """;

        var item = parser.Parse(evEsBody);
        Assert.NotNull(item);

        var category = Poe2DbModifiersClient.SuggestCategoryForItem(item!);
        Assert.Equal("Body_Armours_dex_int", category.Slug);
    }

    [Fact]
    public void CraftingBoard_SeparatesCurrenciesIntoSideBySidePrefixSuffixSectionsWithPerFamilyOdds()
    {
        const string html = """
            <html><body><script>
            new ModsView({
              "config": {
                "normal": { "title": "Base" },
                "destruction": { "title": "<a href=\"Thruds_Might\">Thrud's Might</a>" },
                "desecrated": { "title": "Desecrated Modifiers" },
                "essence": { "title": "Essence" },
                "perfect_essence": { "title": "Perfect Essence / Alloy" },
                "corrupted": { "title": "Corrupted (Vaal Orb)" }
              },
              "normal": [
                { "Name": "Merciless", "Level": "82", "ModGenerationTypeID": "1", "ModFamilyList": ["LocalPhysicalDamagePercent"], "DropChance": "200", "str": "(170-179)% increased Physical Damage", "fossil_no": ["physical", "damage"] },
                { "Name": "Heavy", "Level": "11", "ModGenerationTypeID": "1", "ModFamilyList": ["LocalPhysicalDamagePercent"], "DropChance": "800", "str": "(50-64)% increased Physical Damage", "fossil_no": ["physical", "damage"] },
                { "Name": "of Celebration", "Level": "77", "ModGenerationTypeID": "2", "ModFamilyList": ["IncreasedAttackSpeed"], "DropChance": "1000", "str": "(26-28)% increased Attack Speed", "fossil_no": ["attack", "speed"] }
              ],
              "destruction": [
                { "Name": "ThrudSpeed", "Level": "65", "ModGenerationTypeID": "1", "ModFamilyList": ["SpeedMag"], "DropChance": "1", "str": "(25-30)% increased Explicit Speed Modifier magnitudes", "fossil_no": ["speed"] },
                { "Name": "ThrudPhys", "Level": "65", "ModGenerationTypeID": "2", "ModFamilyList": ["PhysMag"], "DropChance": "1", "str": "(10-15)% increased Explicit Physical Modifier magnitudes", "fossil_no": ["physical"] }
              ],
              "desecrated": [
                { "Name": "Amanamu's", "Level": "65", "ModGenerationTypeID": "1", "ModFamilyList": ["FirePen"], "DropChance": 1, "str": "Attacks with this Weapon Penetrate (15-25)% Fire Resistance", "fossil_no": ["amanamu_mod", "fire"] },
                { "Name": "Kurgal's", "Level": "65", "ModGenerationTypeID": "2", "ModFamilyList": ["CostEff"], "DropChance": 1, "str": "(8-15)% increased Cost Efficiency of Attacks", "fossil_no": ["kurgal_mod", "attack"] }
              ],
              "essence": [
                { "Name": "<a>Greater Essence of Flames</a>", "Level": "60", "ModGenerationTypeID": "1", "ModFamilyList": ["FireDamage"], "DropChance": 0, "str": "Adds (56-70) to (84-107) Fire Damage", "fossil_no": ["fire"] }
              ],
              "perfect_essence": [
                { "Name": "<a>Perfect Essence of Abrasion</a>", "Level": "72", "ModGenerationTypeID": "1", "ModFamilyList": ["ExtraPhys"], "DropChance": 0, "str": "Gain (25-33)% of Damage as Extra Physical Damage", "fossil_no": ["physical"], "Removes": true }
              ],
              "corrupted": [
                { "Name": "Corr1", "Level": "1", "ModGenerationTypeID": "5", "ModFamilyList": ["CorrPhys"], "DropChance": 1, "str": "(15-25)% increased Physical Damage", "fossil_no": ["physical"] }
              ]
            });
            </script></body></html>
            """;

        var ds = Poe2DbModifiersClient.ParseItemClassPageHtml(html, new Poe2DbItemCategory("Bows", "Bows", "Two Handed Weapons"));
        var svc = new CraftingOutcomePreviewService();
        var req = new CraftingPreviewRequest(
            ItemLevel: 82,
            Method: CraftingOutcomePreviewService.AllMethods[0],
            Omen: CraftingOutcomePreviewService.AllOmens[0],
            UseAbyssalEchoesReroll: false,
            ExcludeExistingModFamilies: false,
            ExistingModFamilies: new HashSet<string>(),
            ExistingModTags: new HashSet<string>());

        var board = svc.EvaluateBoardByCurrency(ds, req);

        Assert.True(board.IsValidCombination);
        Assert.Equal(6, board.Sections.Count);

        var baseSec = board.Sections[0];
        Assert.Equal("Base", baseSec.SectionTitle);
        Assert.True(baseSec.IsTwoColumnAffix);
        Assert.Single(baseSec.LeftColumn.Families);
        Assert.Equal(2, baseSec.LeftColumn.Families[0].TierCount);
        Assert.Equal(0.5, baseSec.LeftColumn.Families[0].CombinedSingleRollProbability, precision: 4); // 1000 / 2000
        Assert.Equal(0.5, baseSec.RightColumn.Families[0].CombinedSingleRollProbability, precision: 4); // 1000 / 2000

        Assert.Contains(board.Sections, s => s.SectionTitle == "Thrud's Might" && s.HasLeftColumn && s.HasRightColumn);
        Assert.Contains(board.Sections, s => s.SectionTitle == "Desecrated Modifiers" && s.HasLeftColumn && s.HasRightColumn);
        Assert.Contains(board.Sections, s => s.SectionTitle == "Essence" && s.LeftColumn.Families[0].PrimaryChanceBadge == "100%");
        Assert.Contains(board.Sections, s => s.SectionTitle == "Perfect Essence / Alloy");
        Assert.Contains(board.Sections, s => s.SectionKey == "corrupted" && !s.IsTwoColumnAffix);

        var groups = Poe2DbModifiersClient.BuildCategoryGroups();
        Assert.Equal(14, groups.Count); // All 14 groups from poe2db.tw/us/Modifiers
    }

    [Fact]
    public void CraftingSimulator_ExcludesSelectedFamiliesEnforces3P3SSlotsAndRecalculatesChances()
    {
        var dataset = new Poe2DbItemClassDataset(
            Slug: "Bows",
            DisplayName: "Bows",
            SourceUrl: "https://poe2db.tw/us/Bows#ModifiersCalc",
            FetchedAtUtc: DateTimeOffset.UtcNow,
            Modifiers:
            [
                new("p_light", "Arcing", "Prefix", Poe2DbModPool.Base, "Base", 1, 81, 400, "AddedLightningDamage", "Adds (1-12) to (202-234) Lightning Damage", "adds # to # lightning damage", ["elemental", "lightning", "attack"], SectionKey: "normal", SectionTitle: "Base"),
                new("p_phys", "Flaring", "Prefix", Poe2DbModPool.Base, "Base", 1, 75, 400, "AddedPhysicalDamage", "Adds (26-39) to (44-66) Physical Damage", "adds # to # physical damage", ["physical", "attack"], SectionKey: "normal", SectionTitle: "Base"),
                new("p_fire", "Incinerating", "Prefix", Poe2DbModPool.Base, "Base", 1, 81, 200, "AddedFireDamage", "Adds (88-101) to (133-154) Fire Damage", "adds # to # fire damage", ["elemental", "fire", "attack"], SectionKey: "normal", SectionTitle: "Base"),
                new("p_acc", "OfAccuracy", "Prefix", Poe2DbModPool.Base, "Base", 1, 82, 200, "Accuracy", "+(551-650) to Accuracy Rating", "+# to accuracy rating", ["attack"], SectionKey: "normal", SectionTitle: "Base"),
                new("s_as", "of Celebration", "Suffix", Poe2DbModPool.Base, "Base", 1, 77, 500, "AttackSpeed", "(26-28)% increased Attack Speed", "#% increased attack speed", ["attack", "speed"], SectionKey: "normal", SectionTitle: "Base"),
                new("s_dex", "of the Wind", "Suffix", Poe2DbModPool.Base, "Base", 1, 76, 500, "Dexterity", "+(31-33) to Dexterity", "+# to dexterity", ["attribute"], SectionKey: "normal", SectionTitle: "Base"),
                new("pe_1", "Perfect Essence of Flames", "Prefix", Poe2DbModPool.PerfectEssence, "Perfect Essence", 1, 72, 0, "ExtraFire", "Gain (25-33)% of Damage as Extra Fire Damage", "gain #% as extra fire", ["fire"], SourceCurrency: "Perfect Essence of Flames", RemovesRandomMod: true, SectionKey: "perfect_essence", SectionTitle: "Perfect Essence / Alloy"),
                new("c_1", "CorrPhys", "Corrupted", Poe2DbModPool.Corrupted, "Corrupted (Vaal Orb)", 0, 1, 1, "CorrPhys", "(15-25)% increased Physical Damage", "#% increased physical damage", ["physical"], SectionKey: "corrupted", SectionTitle: "Corrupted (Vaal Orb)")
            ]);

        var svc = new CraftingOutcomePreviewService();
        var exalt = CraftingOutcomePreviewService.AllMethods[0];
        var noneOmen = CraftingOutcomePreviewService.AllOmens[0];
        var homoOmen = CraftingOutcomePreviewService.AllOmens.First(o => o.Filter == CraftingOmenFilter.HomogenisingMatchExistingTags);

        // 1. Selecting Lightning Damage removes AddedLightningDamage from remaining outcomes and recalculates weights
        var lightMod = CraftingOutcomePreviewService.CreateSimulatedMod(dataset.Modifiers[0]);
        var afterLight = svc.EvaluateSimulatorBoard(dataset, new CraftingSimulatorRequest(82, exalt, noneOmen, [lightMod]));

        Assert.Equal(1, afterLight.PrefixCount);
        Assert.Equal(0, afterLight.SuffixCount);
        Assert.Equal(1800, afterLight.RemainingBaseWeight); // 2200 - 400
        var baseSec = afterLight.RemainingSections.Single(s => s.SectionKey == "normal");
        Assert.DoesNotContain(baseSec.LeftColumn.Families, f => f.ModFamily == "AddedLightningDamage");
        Assert.Contains("lightning", afterLight.ActiveItemTags);

        // 2. Homogenising Omen with Lightning Damage excludes Dexterity (only 'attribute' tag) and keeps Attack/Elemental mods
        var homoReport = svc.EvaluateSimulatorBoard(dataset, new CraftingSimulatorRequest(82, exalt, homoOmen, [lightMod]));
        var homoBase = homoReport.RemainingSections.Single(s => s.SectionKey == "normal");
        Assert.DoesNotContain(homoBase.RightColumn.Families, f => f.ModFamily == "Dexterity");
        Assert.Contains(homoBase.RightColumn.Families, f => f.ModFamily == "AttackSpeed");

        // 3. Filling all 3 Prefixes makes next Exalt 100% Suffixes (0 remaining Base Prefixes)
        var physMod = CraftingOutcomePreviewService.CreateSimulatedMod(dataset.Modifiers[1]);
        var fireMod = CraftingOutcomePreviewService.CreateSimulatedMod(dataset.Modifiers[2]);
        var fullPrefixes = svc.EvaluateSimulatorBoard(dataset, new CraftingSimulatorRequest(82, exalt, noneOmen, [lightMod, physMod, fireMod]));

        Assert.True(fullPrefixes.PrefixesFull);
        Assert.False(fullPrefixes.SuffixesFull);
        Assert.Equal(0, fullPrefixes.RemainingBasePrefixWeight);
        Assert.Equal(1000, fullPrefixes.RemainingBaseSuffixWeight);

        var nextExalt = svc.RollWeightedBaseOutcome(dataset, new CraftingSimulatorRequest(82, exalt, noneOmen, [lightMod, physMod, fireMod]), rng: new Random(7));
        Assert.NotNull(nextExalt);
        Assert.Equal("Suffix", nextExalt!.Mod.AffixKind);

        // 4. Perfect Essence & Corrupted Implicits still appear even when Prefixes are full
        Assert.Contains(fullPrefixes.RemainingSections, s => s.SectionKey == "perfect_essence");
        Assert.Contains(fullPrefixes.RemainingSections, s => s.SectionKey == "corrupted");
    }

    [Fact]
    public void GggTradeClient_ResolvesStatsAndBuildsBroadFilteredPayload()
    {
        const string sampleStatsJson = """
            {
              "result": [
                {
                  "id": "explicit",
                  "label": "Explicit",
                  "entries": [
                    { "id": "explicit.stat_1509134228", "text": "#% increased Physical Damage (local)", "type": "explicit" },
                    { "id": "explicit.stat_3336890334", "text": "Adds # to # Lightning Damage", "type": "explicit" },
                    { "id": "explicit.stat_210067635", "text": "#% increased Attack Speed (local)", "type": "explicit" }
                  ]
                },
                {
                  "id": "desecrated",
                  "label": "Desecrated",
                  "entries": [
                    { "id": "desecrated.stat_2923486259", "text": "+#% to Chaos Resistance", "type": "desecrated" }
                  ]
                }
              ]
            }
            """;

        var catalog = GggTradeClient.ParseStatsCatalogJson(sampleStatsJson);
        Assert.Equal(4, catalog.Count);

        var client = new GggTradeClient();
        var physMod = new ParsedMod("142% increased Physical Damage", "#% increased Physical Damage", ModKind.Explicit, [142]);
        var lightMod = new ParsedMod("Adds 24 to 48 Lightning Damage", "Adds # to # Lightning Damage", ModKind.Explicit, [24, 48]);
        var chaosMod = new ParsedMod("+24% to Chaos Resistance", "+#% to Chaos Resistance", ModKind.Desecrated, [24]);

        var resolvedPhys = client.ResolveModToTradeStat(physMod, catalog);
        var resolvedLight = client.ResolveModToTradeStat(lightMod, catalog);
        var resolvedChaos = client.ResolveModToTradeStat(chaosMod, catalog);

        Assert.Equal("explicit.stat_1509134228", resolvedPhys?.Id);
        Assert.Equal("explicit.stat_3336890334", resolvedLight?.Id);
        Assert.Equal("desecrated.stat_2923486259", resolvedChaos?.Id);
        Assert.Equal(36.0, GggTradeClient.ComputeComparableValue(lightMod));

        var parser = new PoE2ItemParser();
        var item = parser.Parse("""
            Item Class: Bows
            Rarity: Rare
            Viper Song
            Dualstring Bow
            --------
            Item Level: 82
            --------
            142% increased Physical Damage
            Adds 24 to 48 Lightning Damage
            """);

        Assert.NotNull(item);

        // User unchecks Lightning Damage and unchecks Exact Base -> broad Bow category query with only Physical Damage min 115 + DPS min 300
        var options = new PriceCheckSearchOptions(
            MatchExactBaseType: false,
            UseItemLevelFilter: true,
            MinItemLevel: 80,
            UseWeaponDpsFilter: true,
            MinWeaponDps: 300,
            CorruptedFilter: null,
            StatFilters: [new TradeStatFilterSpec("explicit.stat_1509134228", Min: 115, Max: null)]);

        var payloadJson = System.Text.Json.JsonSerializer.Serialize(GggTradeClient.BuildSearchPayload(item!, options));
        Assert.Contains("explicit.stat_1509134228", payloadJson);
        Assert.DoesNotContain("explicit.stat_3336890334", payloadJson);
        Assert.Contains("weapon.bow", payloadJson);
        Assert.DoesNotContain("Dualstring Bow", payloadJson);
        Assert.Contains("\"ilvl\":{\"min\":80}", payloadJson);
        Assert.Contains("\"dps\":{\"min\":300}", payloadJson);
    }

    [Fact]
    public void PoeNinjaClient_ParsesIconsCoreRatesAndLeaguesAndBaseSearchFiltersGroups()
    {
        const string overviewJson = """
            {
              "core": {
                "primary": "divine",
                "rates": { "exalted": 480.0, "chaos": 2.5 },
                "items": [
                  { "id": "divine", "name": "Divine Orb", "image": "/gen/image/divine.png", "category": "Currency" }
                ]
              },
              "items": [
                { "id": "alch", "name": "Orb of Alchemy", "image": "/gen/image/alch.png", "category": "Currency" }
              ],
              "lines": [
                { "id": "divine", "primaryValue": 1.0, "sparkline": { "totalChange": 3.2 } },
                { "id": "alch", "primaryValue": 0.01, "sparkline": { "totalChange": -1.5 } }
              ]
            }
            """;

        var rates = PoeNinjaClient.ParseCurrencyOverviewJson(overviewJson);
        Assert.Equal(2, rates.Count);
        Assert.Equal("Divine Orb", rates[0].Name);
        Assert.Equal(480.0, rates[0].ExaltedValue);
        Assert.Equal(2.5, rates[0].ChaosValue);
        Assert.Equal("https://web.poecdn.com/gen/image/divine.png", rates[0].IconUrl);
        Assert.Equal("https://web.poecdn.com/gen/image/alch.png", rates[1].IconUrl);

        var leagues = PoeNinjaClient.ParseEconomyLeaguesJson("""
            { "economyLeagues": [ { "name": "Forbidden Rites" }, { "name": "Standard" } ] }
            """);
        Assert.Equal(["Forbidden Rites", "Standard"], leagues);

        var allGroups = Poe2DbModifiersClient.BuildCategoryGroups();
        var dexInt = Poe2DbModifiersClient.FilterCategoryGroups(allGroups, "dex_int");
        Assert.NotEmpty(dexInt);
        Assert.All(dexInt.SelectMany(g => g.Items), it => Assert.Contains("dex_int", it.Slug, StringComparison.OrdinalIgnoreCase));

        var tablets = Poe2DbModifiersClient.FilterCategoryGroups(allGroups, "tablet");
        Assert.Single(tablets);
        Assert.Equal("Tablet", tablets[0].GroupName);
        Assert.Equal(8, tablets[0].Items.Count);
    }

    [Fact]
    public void GitHubAutoUpdater_ComparesVersionsParsesReleaseAndBuildsSafeSwapScript()
    {
        Assert.True(GitHubAutoUpdaterService.IsNewerVersion("1.0.0", "v1.0.1"));
        Assert.True(GitHubAutoUpdaterService.IsNewerVersion("1.0.9+abc123", "v1.0.10"));
        Assert.False(GitHubAutoUpdaterService.IsNewerVersion("1.0.5", "v1.0.5"));
        Assert.False(GitHubAutoUpdaterService.IsNewerVersion("1.1.0", "v1.0.9"));

        const string releaseJson = """
            {
              "tag_name": "v1.0.4",
              "name": "PoE2Companion v1.0.4",
              "html_url": "https://github.com/bobcodeemail/PoE2Companion/releases/tag/v1.0.4",
              "body": "Latest build",
              "published_at": "2026-12-04T13:55:00Z",
              "assets": [
                {
                  "name": "PoE2Companion.exe",
                  "url": "https://api.github.com/repos/bobcodeemail/PoE2Companion/releases/assets/999",
                  "browser_download_url": "https://github.com/bobcodeemail/PoE2Companion/releases/download/v1.0.4/PoE2Companion.exe",
                  "size": 108000000
                }
              ]
            }
            """;

        var rel = GitHubAutoUpdaterService.ParseLatestReleaseJson(releaseJson);
        Assert.NotNull(rel);
        Assert.Equal("v1.0.4", rel!.TagName);
        Assert.Equal("PoE2Companion.exe", rel.AssetName);
        Assert.Equal("https://api.github.com/repos/bobcodeemail/PoE2Companion/releases/assets/999", rel.AssetApiUrl);

        var script = GitHubAutoUpdaterService.BuildWindowsSwapScript(1234, @"C:\Tools\PoE2Companion.exe", @"C:\Temp\new.exe");
        Assert.Contains("set \"PID=1234\"", script);
        Assert.Contains("copy /Y \"%NEWEXE%\" \"%TARGET%\"", script);
        Assert.Contains("start \"\" \"%TARGET%\"", script);
    }

    [Fact]
    public void PoeNinjaClient_ReconstructsSevenDaySeriesAndComputesCrossCurrencyCosts()
    {
        var now = DateTimeOffset.UtcNow;
        var divine = new EconomyRate("Divine Orb", "Currency", 480.0, 1.0, 2.4, 20.0, now, "https://web.poecdn.com/div.png", [0.0, 5.0, 10.0, 15.0, 20.0]);
        var exalted = new EconomyRate("Exalted Orb", "Currency", 1.0, 1.0 / 480.0, 0.005, 0.0, now, "https://web.poecdn.com/ex.png");
        var chaos = new EconomyRate("Chaos Orb", "Currency", 200.0, 200.0 / 480.0, 1.0, 0.0, now, "https://web.poecdn.com/chaos.png");

        var series = PoeNinjaClient.ReconstructSevenDayPrices(divine, inDivine: false);
        Assert.Equal(5, series.Count);
        Assert.Equal(400.0, series[0], precision: 1); // 480 / 1.2 = 400 baseline
        Assert.Equal(480.0, series[^1], precision: 1);

        var cross = PoeNinjaClient.ComputeCrossRates(divine, [divine, exalted, chaos], amount: 5.0);
        Assert.Equal(2, cross.Count);

        var exRow = cross.Single(c => c.TargetName == "Exalted Orb");
        Assert.Equal(480.0, exRow.PerOneSelected, precision: 1);
        Assert.Equal(2400.0, exRow.ForSelectedAmount, precision: 1);

        var chaosRow = cross.Single(c => c.TargetName == "Chaos Orb");
        Assert.Equal(2.4, chaosRow.PerOneSelected, precision: 2);
        Assert.Equal(12.0, chaosRow.ForSelectedAmount, precision: 2);
    }

    [Fact]
    public void Poe2DbModifiersClient_ParsesSpecificBaseItemTypesAndImplicits()
    {
        const string sampleHtml = """
            <div class="col"><div class="d-flex border-top rounded"><div class="flex-shrink-0"><a class="whiteitem Bow" data-hover="https://cdn.poe2db.tw/cache2/us/Poe_Data_BaseItemTypes_hover/abc" href="Dualstring_Bow"><img src="https://cdn.poe2db.tw/image/Bow06.webp" /></a></div><div class="flex-grow-1 ms-2"><a class="whiteitem Bow" data-hover="https://cdn.poe2db.tw/cache2/us/Poe_Data_BaseItemTypes_hover/abc" href="Dualstring_Bow">Dualstring Bow</a><div><div class="property">Physical Damage: 19-35</div><div class="property">Attacks per Second: 1.15</div><div class="requirements">Requires: Level 28, 52 Dex</div><div class="implicitMod">+50% Surpassing chance to fire an additional Arrow</div></div></div></div></div>
            """;

        var bases = Poe2DbModifiersClient.ParseBaseItemTypes(sampleHtml);
        Assert.Single(bases);
        Assert.Equal("Dualstring Bow", bases[0].Name);
        Assert.Equal("Dualstring_Bow", bases[0].Slug);
        Assert.Equal(28, bases[0].RequiredLevel);
        Assert.Contains("Physical Damage: 19-35", bases[0].PropertiesSummary);
        Assert.Contains("additional Arrow", bases[0].ImplicitMod);
    }

    [Fact]
    public void AtziriTempleService_CheatSheetAndConnectionRulesAreAccurate()
    {
        var svc = new AtziriTempleService();
        var sheet = svc.GetCheatSheet();
        Assert.Equal(16, sheet.Count);

        var spymaster = svc.GetCheatSheet("spymaster");
        Assert.Contains(spymaster, r => r.Kind == TempleRoomKind.Spymaster);

        // Placement vs connectivity-only check
        Assert.True(svc.CanRoomsConnect(TempleRoomKind.Garrison, TempleRoomKind.Spymaster, forPlacement: true));
        Assert.False(svc.CanRoomsConnect(TempleRoomKind.Commander, TempleRoomKind.LegionBarrack, forPlacement: true, allowRussianTech: false));
        Assert.True(svc.CanRoomsConnect(TempleRoomKind.Commander, TempleRoomKind.LegionBarrack, forPlacement: false));
        Assert.False(svc.CanRoomsConnect(TempleRoomKind.SealedVault, TempleRoomKind.Armoury, forPlacement: true));
        Assert.True(svc.CanRoomsConnect(TempleRoomKind.SealedVault, TempleRoomKind.Path, forPlacement: true));
    }

    [Fact]
    public void AtziriTempleService_TransformsGarrisonAndAppliesGeneratorPower()
    {
        var svc = new AtziriTempleService();
        var grid = new TempleRoomKind[AtziriTempleService.GridSize, AtziriTempleService.GridSize];
        var boosts = new int[AtziriTempleService.GridSize, AtziriTempleService.GridSize];
        var locks = new bool[AtziriTempleService.GridSize, AtziriTempleService.GridSize];

        // Entrance is (4,8). Place Garrison at (4,7) + Spymaster at (3,7) + Armoury at (5,7) -> Legion Barrack T3
        grid[4, 7] = TempleRoomKind.Garrison;
        grid[3, 7] = TempleRoomKind.Spymaster;
        grid[5, 7] = TempleRoomKind.Armoury;
        // Place Path at (4,6), Generator at (4,5), SynthfleshLab at (3,5) -> powered +1 tier
        grid[4, 6] = TempleRoomKind.Path;
        grid[4, 5] = TempleRoomKind.Generator;
        grid[5, 6] = TempleRoomKind.Smithy;
        grid[6, 6] = TempleRoomKind.GolemWorks;

        var report = svc.EvaluateGrid(grid, boosts, locks, TempleRoomKind.Empty, allowRussianTech: false);
        var legionCell = report.Cells.Single(c => c.X == 4 && c.Y == 7);
        Assert.Equal(TempleRoomKind.LegionBarrack, legionCell.Kind);
        Assert.Equal(3, legionCell.ComputedTier);

        var smithyCell = report.Cells.Single(c => c.X == 5 && c.Y == 6);
        Assert.True(smithyCell.IsPowered);
        Assert.Equal(3, smithyCell.ComputedTier); // T2 from GolemWorks + 1 from Generator power = T3
    }

    [Fact]
    public void AtziriTempleService_BuiltInRouteTemplatesConnectCleanlyToAtziri()
    {
        var svc = new AtziriTempleService();
        foreach (var tpl in AtziriTempleService.BuiltInTemplates.Where(t => t.Placements.Count > 0))
        {
            var grid = new TempleRoomKind[AtziriTempleService.GridSize, AtziriTempleService.GridSize];
            var boosts = new int[AtziriTempleService.GridSize, AtziriTempleService.GridSize];
            var locks = new bool[AtziriTempleService.GridSize, AtziriTempleService.GridSize];

            foreach (var p in tpl.Placements)
            {
                grid[p.X, p.Y] = p.Kind;
                boosts[p.X, p.Y] = p.ManualTierBoost;
                locks[p.X, p.Y] = p.IsLocked;
            }

            var report = svc.EvaluateGrid(grid, boosts, locks, TempleRoomKind.Empty, tpl.RequiresRussianTech);
            Assert.True(report.ConnectsToAtziri, $"Template '{tpl.Name}' must connect to Atziri at (4,0).");
            Assert.Equal(report.TotalRoomCount, report.ConnectedRoomCount);
            Assert.NotEmpty(report.ActiveBonuses);
        }
    }

    [Fact]
    public void CaseSimulatorService_GeneratesValidReelsFloatsAndAuthenticOdds()
    {
        var svc = new CaseSimulatorService();
        Assert.True(CaseSimulatorService.AllCases.Count >= 5);

        var rng = new Random(1337);
        foreach (var c in CaseSimulatorService.AllCases)
        {
            foreach (var item in c.Items)
            {
                var img = CaseSkinImageCatalog.ResolveImageUrl(item.Weapon, item.SkinName);
                Assert.False(string.IsNullOrWhiteSpace(img), $"Missing image URL for {item.FullName} in {c.Name}");
            }

            var spin = svc.GenerateSpin(c, rng);
            Assert.Equal(CaseSimulatorService.ReelLength, spin.ReelCards.Count);
            Assert.True(spin.ReelCards[spin.WinnerIndex].IsWinner);
            Assert.InRange(spin.Winner.FloatValue, 0.0001, 0.9999);
            Assert.True(spin.Winner.ValueUsd > 0);
        }

        // Verify authentic drop distribution across 10,000 rolls
        int blues = 0, golds = 0;
        for (int i = 0; i < 10_000; i++)
        {
            var r = svc.RollRarity(rng);
            if (r == CaseItemRarity.MilSpec) blues++;
            if (r == CaseItemRarity.ExceedinglyRare) golds++;
        }

        Assert.InRange(blues, 8000, 8700); // ~83.44%
        Assert.InRange(golds, 4, 45);      // ~0.18% (expected ~18)

        // Verify free Minecraft Loot Chest never exceeds $500 max item value
        var mcCase = CaseSimulatorService.AllCases.Single(c => c.Id == "minecraft_free");
        Assert.Equal(0.0, mcCase.OpenCostUsd);
        for (int i = 0; i < 400; i++)
        {
            var mcRoll = svc.RollSingleItem(mcCase, rng);
            Assert.True(mcRoll.ValueUsd <= 500.0, $"Minecraft item exceeded $500 cap: {mcRoll.DisplayTitle} (${mcRoll.ValueUsd})");
        }

        // Verify Operation Breakout case exists and state persists across restarts/updates
        var breakout = CaseSimulatorService.AllCases.Single(c => c.Id == "breakout");
        var rolled = svc.RollSingleItem(breakout, rng);
        var tmpFile = Path.Combine(Path.GetTempPath(), $"poe2c_casesim_test_{Guid.NewGuid():N}.json");
        try
        {
            var savedState = new CaseSimPersistentState(12, 1, 143.88, 22.50, "breakout", [rolled], 742.15);
            CaseSimulatorService.SavePersistentState(savedState, tmpFile);
            var loaded = CaseSimulatorService.LoadPersistentState(tmpFile);
            Assert.Equal(12, loaded.CasesOpenedCount);
            Assert.Equal(1, loaded.GoldsHitCount);
            Assert.Equal(143.88, loaded.TotalSpentUsd, 2);
            Assert.Equal(742.15, loaded.WalletBalanceUsd!.Value, 2);
            Assert.Equal("breakout", loaded.LastSelectedCaseId);
            Assert.Single(loaded.Inventory);
            Assert.Equal(rolled.DisplayTitle, loaded.Inventory[0].DisplayTitle);
        }
        finally
        {
            if (File.Exists(tmpFile)) File.Delete(tmpFile);
        }
    }
}
