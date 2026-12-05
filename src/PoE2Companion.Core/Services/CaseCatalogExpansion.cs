using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// Provides the massive Season 3 item expansions (2.5x-3x items per existing case)
/// plus 10 brand-new themed cases (Siege Alpha Pack, PC Hardware GPU/CPU/RAM,
/// Fortnite Chapter 1 Weapons & Consumables, Elden Ring, Valorant, OSRS, Terraria,
/// Vintage Pokemon, 5-Star Wish Banner, and Swiss Luxury Watches).
/// </summary>
public static class CaseCatalogExpansion
{
    public static IReadOnlyList<CaseDefinition> BuildExpandedCases(IReadOnlyList<CaseDefinition> baseCases)
    {
        var list = new List<CaseDefinition>(baseCases.Count + 15);

        foreach (var c in baseCases)
        {
            var extras = GetBonusItemsForExistingCase(c.Id);
            if (extras.Count > 0)
            {
                var merged = new List<CaseItemDefinition>(c.Items.Count + extras.Count);
                merged.AddRange(c.Items);
                merged.AddRange(extras);
                list.Add(c with { Items = merged });
            }
            else
            {
                list.Add(c);
            }
        }

        var newCases = BuildTenNewCases();
        list.AddRange(newCases);
        list.AddRange(BuildFiveGameCases());
        list.Add(BuildDestiny2Case());
        list.Add(BuildPlanetsCase());
        list.Add(Build100DiamondSupremeCase(list));
        return list;
    }

    private static CaseDefinition BuildPlanetsCase()
    {
        static CaseItemDefinition I(string name, CaseItemRarity rarity, double value) => new("Celestial World", name, rarity, value, 0, 0.85, false);
        return new(
            "cosmos_planets",
            "🪐 Cosmic Observatory — Planets & Worlds",
            "Our most rewarding cash case (40× stakes / 36× rewards): real planets, moons & exoplanets from across the cosmos.",
            100_000.00,
            false,
            [
                I("Sagittarius A* (Black Hole)", CaseItemRarity.ExceedinglyRare, 2_232_000),
                I("Kepler-452b (Super-Earth)", CaseItemRarity.ExceedinglyRare, 1_728_000),
                I("Saturn (Diamond Rings)", CaseItemRarity.ExceedinglyRare, 1_476_000),
                I("Jupiter (Great Red Spot)", CaseItemRarity.Covert, 352_800),
                I("Neptune (Diamond Rain)", CaseItemRarity.Covert, 295_200),
                I("Uranus (Ice Giant)", CaseItemRarity.Covert, 244_800),
                I("Earth (Pale Blue Dot)", CaseItemRarity.Classified, 86_400),
                I("Mars (Olympus Mons)", CaseItemRarity.Classified, 70_200),
                I("Titan (Methane Seas)", CaseItemRarity.Classified, 59_400),
                I("Europa (Subsurface Ocean)", CaseItemRarity.Classified, 52_200),
                I("Venus (Golden Cloud Deck)", CaseItemRarity.Restricted, 23_400),
                I("Mercury (Solar Forge)", CaseItemRarity.Restricted, 18_720),
                I("Pluto (Heart of Tombaugh)", CaseItemRarity.Restricted, 15_120),
                I("The Moon (Sea of Tranquility)", CaseItemRarity.MilSpec, 6_840),
                I("Ceres (Dwarf World)", CaseItemRarity.MilSpec, 4_680),
                I("Halley's Comet", CaseItemRarity.MilSpec, 3_420)
            ]);
    }

    private static CaseDefinition BuildDestiny2Case()
    {
        static CaseItemDefinition I(string name, CaseItemRarity rarity, double value) => new("Destiny 2 Exotic", name, rarity, value, 0, 0.85, false);
        return new(
            "destiny2_exotic",
            "Destiny 2 — Exotic Engram Vault",
            "Iconic Raid & Exotic weapons decrypted from Master Rahool's Golden Engrams.",
            44.99,
            false,
            [
                I("Gjallarhorn", CaseItemRarity.ExceedinglyRare, 18500),
                I("Vex Mythoclast", CaseItemRarity.ExceedinglyRare, 14200),
                I("One Thousand Voices", CaseItemRarity.ExceedinglyRare, 11800),
                I("Ace of Spades", CaseItemRarity.Covert, 2400),
                I("Anarchy", CaseItemRarity.Covert, 1950),
                I("Divinity", CaseItemRarity.Covert, 1650),
                I("Thorn", CaseItemRarity.Classified, 540),
                I("The Last Word", CaseItemRarity.Classified, 480),
                I("Whisper of the Worm", CaseItemRarity.Classified, 420),
                I("Outbreak Perfected", CaseItemRarity.Restricted, 145),
                I("Osteo Striga", CaseItemRarity.Restricted, 120),
                I("Witherhoard", CaseItemRarity.Restricted, 95),
                I("Telesto", CaseItemRarity.MilSpec, 28),
                I("Sunshot", CaseItemRarity.MilSpec, 22),
                I("Trinity Ghoul", CaseItemRarity.MilSpec, 16),
                I("Riskrunner", CaseItemRarity.MilSpec, 12)
            ]);
    }

    private static CaseDefinition Build100DiamondSupremeCase(List<CaseDefinition> existingCases)
    {
        var distinct = existingCases
            .SelectMany(c => c.Items)
            .GroupBy(i => i.FullName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(x => x.BaseFieldTestedValueUsd).First())
            .OrderByDescending(i => i.BaseFieldTestedValueUsd)
            .ToList();

        // Top 5 items are GUARANTEED massive profit ($60B–$150B base);
        // Every other item sits below break-even on base roll, but can skyrocket into profit with modifiers!
        double[] top5Values = [150_000_000_000.0, 120_000_000_000.0, 95_000_000_000.0, 75_000_000_000.0, 60_000_000_000.0];
        var scaledItems = new List<CaseItemDefinition>(distinct.Count);
        for (int idx = 0; idx < distinct.Count; idx++)
        {
            var src = distinct[idx];
            if (idx < 5)
            {
                scaledItems.Add(src with { Rarity = CaseItemRarity.ExceedinglyRare, BaseFieldTestedValueUsd = top5Values[idx] });
            }
            else
            {
                double baseVal = src.Rarity switch
                {
                    CaseItemRarity.ExceedinglyRare => 18_000_000_000.0,
                    CaseItemRarity.Covert => 6_500_000_000.0,
                    CaseItemRarity.Classified => 1_800_000_000.0,
                    CaseItemRarity.Restricted => 450_000_000.0,
                    _ => 95_000_000.0
                };
                // Demote non-top-5 ExceedinglyRare items to Covert so ONLY the top 5 are Gold guaranteed-profit hits!
                var rarity = src.Rarity == CaseItemRarity.ExceedinglyRare ? CaseItemRarity.Covert : src.Rarity;
                scaledItems.Add(src with { Rarity = rarity, BaseFieldTestedValueUsd = baseVal });
            }
        }

        return new(
            "diamond_100_all_items",
            "💎 100-DIAMOND SUPREME OMNICRATE",
            "Every single item in the game for 100 💎 Diamonds! ONLY the Top 5 Golds guarantee profit — every other item needs modifiers to profit!",
            0,
            true,
            scaledItems,
            DiamondOpenCost: 100);
    }

    public static CaseDefinition BuildOmniverseAllInOneCase(IReadOnlyList<CaseDefinition> existingCases)
    {
        var allItems = existingCases
            .Where(c => !c.IsDiamondCase && !c.IsWalletScaledCase)
            .SelectMany(c => c.Items)
            .GroupBy(i => i.FullName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        return new(
            "omniverse_all_in_one",
            "🌌 OMNIVERSE ALL-IN-ONE VAULT (1/10,000 Secret Event · 15% Wallet · Up to 5×)",
            "Ultra-rare 1-in-10,000 anomaly vault! Costs 15% of your current Wallet — top pulls pay up to 5× your current Wallet!",
            0,
            true,
            allItems,
            WalletPercentCost: 0.15,
            MaxWinWalletMultiplier: 5.0);
    }

    private static IReadOnlyList<CaseDefinition> BuildFiveGameCases()
    {
        static CaseItemDefinition I(string weapon, string name, CaseItemRarity rarity, double value) => new(weapon, name, rarity, value, 0, 0.85, false);
        return
        [
            new("zelda_hyrule_reliquary", "The Legend of Zelda - Hyrule Reliquary", "Relics, instruments, and legendary gear from Hyrule.", 24.99, false,
            [I("Zelda Relic","Triforce",CaseItemRarity.ExceedinglyRare,12500), I("Zelda Relic","Master Sword",CaseItemRarity.ExceedinglyRare,4200), I("Zelda Relic","Hylian Shield",CaseItemRarity.Covert,980), I("Zelda Relic","Ocarina of Time",CaseItemRarity.Covert,720), I("Zelda Relic","Light Dragon Scale",CaseItemRarity.Classified,240), I("Zelda Relic","Majora's Mask",CaseItemRarity.Classified,180), I("Zelda Relic","Biggoron Sword",CaseItemRarity.Restricted,65), I("Zelda Relic","Mirror Shield",CaseItemRarity.Restricted,38), I("Zelda Relic","Rupee Cache",CaseItemRarity.MilSpec,8), I("Zelda Relic","Korok Seed",CaseItemRarity.MilSpec,2)]),
            new("halo_spartan_armory", "Halo - Spartan Armory", "Covenant tech and UNSC hardware recovered from the ring.", 29.99, false,
            [I("Halo Relic","Energy Sword",CaseItemRarity.ExceedinglyRare,8500), I("Halo Relic","MJOLNIR Mark VI Helmet",CaseItemRarity.ExceedinglyRare,3200), I("Halo Relic","SPNKr Rocket Launcher",CaseItemRarity.Covert,740), I("Halo Relic","Needler",CaseItemRarity.Covert,510), I("Halo Relic","Warthog Access Key",CaseItemRarity.Classified,190), I("Halo Relic","Active Camouflage Module",CaseItemRarity.Classified,145), I("Halo Relic","Battle Rifle",CaseItemRarity.Restricted,58), I("Halo Relic","Covenant Carbine",CaseItemRarity.Restricted,32), I("Halo Relic","UNSC Data Pad",CaseItemRarity.MilSpec,7), I("Halo Relic","Plasma Grenade",CaseItemRarity.MilSpec,2.5)]),
            new("diablo_hellforge_cache", "Diablo - Hellforge Cache", "Sanctified artifacts and forbidden relics from Sanctuary.", 34.99, false,
            [I("Diablo Relic","Harlequin Crest",CaseItemRarity.ExceedinglyRare,15000), I("Diablo Relic","The Stone of Jordan",CaseItemRarity.ExceedinglyRare,4900), I("Diablo Relic","Tyrael's Might",CaseItemRarity.Covert,1100), I("Diablo Relic","The Grandfather",CaseItemRarity.Covert,850), I("Diablo Relic","Annihilus Charm",CaseItemRarity.Classified,275), I("Diablo Relic","Hellfire Torch",CaseItemRarity.Classified,185), I("Diablo Relic","Horadric Cube",CaseItemRarity.Restricted,72), I("Diablo Relic","Rakanishu's Blade",CaseItemRarity.Restricted,40), I("Diablo Relic","Perfect Skull",CaseItemRarity.MilSpec,9), I("Diablo Relic","Town Portal Scroll",CaseItemRarity.MilSpec,3)]),
            new("mario_powerup_parade", "Super Mario - Power-Up Parade", "Iconic power-ups and keepsakes from the Mushroom Kingdom.", 19.99, false,
            [I("Mario Keepsake","Super Star",CaseItemRarity.ExceedinglyRare,7200), I("Mario Keepsake","Crown",CaseItemRarity.ExceedinglyRare,2600), I("Mario Keepsake","Golden Mushroom",CaseItemRarity.Covert,620), I("Mario Keepsake","F.L.U.D.D.",CaseItemRarity.Covert,430), I("Mario Keepsake","Tanooki Suit",CaseItemRarity.Classified,165), I("Mario Keepsake","Fire Flower",CaseItemRarity.Classified,115), I("Mario Keepsake","Cape Feather",CaseItemRarity.Restricted,44), I("Mario Keepsake","1-Up Mushroom",CaseItemRarity.Restricted,24), I("Mario Keepsake","Super Bell",CaseItemRarity.MilSpec,6), I("Mario Keepsake","Coin",CaseItemRarity.MilSpec,1.5)]),
            new("lol_hextech_chest", "League of Legends - Hextech Masterwork Chest", "Mythic & Legendary Runeterra items forged in Piltover.", 22.99, false,
            [I("LoL Item","Rabadon's Deathcap",CaseItemRarity.ExceedinglyRare,11000), I("LoL Item","Infinity Edge",CaseItemRarity.ExceedinglyRare,4500), I("LoL Item","Trinity Force",CaseItemRarity.Covert,920), I("LoL Item","Zhonya's Hourglass",CaseItemRarity.Covert,680), I("LoL Item","Blade of the Ruined King",CaseItemRarity.Classified,225), I("LoL Item","Guardian Angel",CaseItemRarity.Classified,160), I("LoL Item","Phantom Dancer",CaseItemRarity.Restricted,62), I("LoL Item","Bloodthirster",CaseItemRarity.Restricted,38), I("LoL Item","Doran's Blade",CaseItemRarity.MilSpec,8), I("LoL Item","Health Potion",CaseItemRarity.MilSpec,2)])
        ];
    }
    private static IReadOnlyList<CaseItemDefinition> GetBonusItemsForExistingCase(string caseId) => caseId switch
    {
        "kilowatt" =>
        [
            new("★ Kukri Knife", "Blue Steel", CaseItemRarity.ExceedinglyRare, 430, 0.00, 0.90),
            new("★ Kukri Knife", "Stained", CaseItemRarity.ExceedinglyRare, 360, 0.00, 0.90),
            new("★ Kukri Knife", "Night Stripe", CaseItemRarity.ExceedinglyRare, 330, 0.06, 0.80),
            new("★ Kukri Knife", "Scorched", CaseItemRarity.ExceedinglyRare, 285, 0.06, 0.80),
            new("M4A4", "Temukau", CaseItemRarity.Covert, 64, 0.00, 0.80),
            new("Desert Eagle", "Printstream", CaseItemRarity.Covert, 52, 0.00, 0.80),
            new("AK-47", "Head Shot", CaseItemRarity.Covert, 39, 0.00, 1.00),
            new("AWP", "Neo-Noir", CaseItemRarity.Classified, 24, 0.00, 0.50),
            new("M4A1-S", "Player Two", CaseItemRarity.Classified, 22, 0.00, 0.84),
            new("Glock-18", "Neo-Noir", CaseItemRarity.Classified, 14, 0.00, 1.00),
            new("USP-S", "Printstream", CaseItemRarity.Classified, 34, 0.00, 0.85),
            new("P250", "See Ya Later", CaseItemRarity.Classified, 8.5, 0.00, 0.70),
            new("AK-47", "Ice Coaled", CaseItemRarity.Restricted, 7.2, 0.00, 0.77),
            new("M4A4", "Spider Lily", CaseItemRarity.Restricted, 4.1, 0.00, 1.00),
            new("AWP", "Atheris", CaseItemRarity.Restricted, 3.8, 0.00, 1.00),
            new("Desert Eagle", "Trigger Discipline", CaseItemRarity.Restricted, 2.2, 0.00, 0.97),
            new("MP9", "Starlight Protector", CaseItemRarity.Restricted, 3.4, 0.00, 0.80),
            new("MAC-10", "Disco Tech", CaseItemRarity.Restricted, 2.9, 0.00, 1.00),
            new("FAMAS", "Commemoration", CaseItemRarity.Restricted, 5.1, 0.00, 0.50),
            new("Galil AR", "Chromatic Aberration", CaseItemRarity.Restricted, 2.6, 0.00, 1.00),
            new("P90", "Freight", CaseItemRarity.MilSpec, 0.25),
            new("MP5-SD", "Kitbash", CaseItemRarity.MilSpec, 0.20),
            new("AUG", "Luxe Trim", CaseItemRarity.MilSpec, 0.19),
            new("SG 553", "Cyberforce", CaseItemRarity.MilSpec, 0.17),
            new("CZ75-Auto", "Distressed", CaseItemRarity.MilSpec, 0.15),
            new("PP-Bizon", "Space Cat", CaseItemRarity.MilSpec, 0.24),
            new("R8 Revolver", "Crazy 8", CaseItemRarity.MilSpec, 0.28),
            new("MAG-7", "Foresight", CaseItemRarity.MilSpec, 0.14),
            new("Negev", "Drop Me", CaseItemRarity.MilSpec, 0.16),
            new("M249", "O.S.I.P.R.", CaseItemRarity.MilSpec, 0.18),
            new("G3SG1", "Dream Glade", CaseItemRarity.MilSpec, 0.21),
            new("SCAR-20", "Fragments", CaseItemRarity.MilSpec, 0.19)
        ],
        "chroma2" =>
        [
            new("★ Karambit", "Doppler (Ruby)", CaseItemRarity.ExceedinglyRare, 4600, 0.00, 0.08),
            new("★ M9 Bayonet", "Doppler (Sapphire)", CaseItemRarity.ExceedinglyRare, 4400, 0.00, 0.08),
            new("★ Flip Knife", "Doppler (Sapphire)", CaseItemRarity.ExceedinglyRare, 2100, 0.00, 0.08),
            new("★ Gut Knife", "Doppler (Ruby)", CaseItemRarity.ExceedinglyRare, 620, 0.00, 0.08),
            new("★ Bayonet", "Marble Fade", CaseItemRarity.ExceedinglyRare, 760, 0.00, 0.08),
            new("AWP", "Hyper Beast", CaseItemRarity.Covert, 48, 0.00, 1.00),
            new("AK-47", "Neon Revolution", CaseItemRarity.Covert, 32, 0.00, 0.80),
            new("M4A4", "Desolate Space", CaseItemRarity.Classified, 11.5, 0.00, 1.00),
            new("USP-S", "Kill Confirmed", CaseItemRarity.Classified, 46, 0.00, 1.00),
            new("Desert Eagle", "Kumicho Dragon", CaseItemRarity.Classified, 19, 0.00, 0.76),
            new("Glock-18", "Wasteland Rebel", CaseItemRarity.Classified, 8.8, 0.00, 0.54),
            new("P90", "Shallow Grave", CaseItemRarity.Restricted, 3.2, 0.00, 0.75),
            new("SSG 08", "Dragonfire", CaseItemRarity.Restricted, 9.4, 0.00, 0.50),
            new("M4A1-S", "Decimator", CaseItemRarity.Restricted, 14.5, 0.00, 0.85),
            new("AK-47", "Point Disarray", CaseItemRarity.Restricted, 12.2, 0.00, 0.67),
            new("MP7", "Bloodsport", CaseItemRarity.Restricted, 2.4, 0.00, 0.65),
            new("Nova", "Hyper Beast", CaseItemRarity.Restricted, 11.0, 0.00, 0.60),
            new("Tec-9", "Fuel Injector", CaseItemRarity.Restricted, 2.8, 0.00, 1.00),
            new("Five-SeveN", "Hyper Beast", CaseItemRarity.Restricted, 26.0, 0.00, 1.00),
            new("Dual Berettas", "Royal Consorts", CaseItemRarity.MilSpec, 0.45),
            new("G3SG1", "Flux", CaseItemRarity.MilSpec, 0.55),
            new("XM1014", "Teclu Burner", CaseItemRarity.MilSpec, 0.42),
            new("AUG", "Fleet Flock", CaseItemRarity.MilSpec, 0.68),
            new("SG 553", "Triarch", CaseItemRarity.MilSpec, 0.34),
            new("PP-Bizon", "Judgement of Anubis", CaseItemRarity.MilSpec, 0.95),
            new("P2000", "Imperial Dragon", CaseItemRarity.MilSpec, 0.88),
            new("MAC-10", "Malachite", CaseItemRarity.MilSpec, 0.38),
            new("MP9", "Deadly Poison", CaseItemRarity.MilSpec, 0.31),
            new("SCAR-20", "Powercore", CaseItemRarity.MilSpec, 0.29),
            new("M249", "Nebula Crusader", CaseItemRarity.MilSpec, 0.36)
        ],
        "breakout" =>
        [
            new("★ Butterfly Knife", "Doppler (Sapphire)", CaseItemRarity.ExceedinglyRare, 6200, 0.00, 0.08),
            new("★ Butterfly Knife", "Gamma Doppler (Emerald)", CaseItemRarity.ExceedinglyRare, 6800, 0.00, 0.08),
            new("★ Butterfly Knife", "Tiger Tooth", CaseItemRarity.ExceedinglyRare, 1850, 0.00, 0.08),
            new("★ Butterfly Knife", "Marble Fade", CaseItemRarity.ExceedinglyRare, 2150, 0.00, 0.08),
            new("AWP", "Asiimov", CaseItemRarity.Covert, 115, 0.18, 1.00),
            new("AK-47", "Vulcan", CaseItemRarity.Covert, 165, 0.00, 0.90),
            new("M4A4", "Asiimov", CaseItemRarity.Covert, 92, 0.18, 1.00),
            new("USP-S", "Orion", CaseItemRarity.Classified, 38, 0.00, 0.50),
            new("Glock-18", "Water Elemental", CaseItemRarity.Classified, 9.5, 0.00, 0.70),
            new("AK-47", "Redline", CaseItemRarity.Classified, 24, 0.10, 0.70),
            new("AWP", "Redline", CaseItemRarity.Classified, 36, 0.10, 0.40),
            new("M4A1-S", "Atomic Alloy", CaseItemRarity.Classified, 29, 0.00, 0.90),
            new("P250", "Supernova", CaseItemRarity.Restricted, 2.2, 0.00, 0.40),
            new("CZ75-Auto", "Tigris", CaseItemRarity.Restricted, 1.9, 0.00, 1.00),
            new("Nova", "Koi", CaseItemRarity.Restricted, 1.7, 0.00, 0.30),
            new("PP-Bizon", "Osiris", CaseItemRarity.Restricted, 1.5, 0.00, 0.50),
            new("Five-SeveN", "Fowl Play", CaseItemRarity.Restricted, 4.2, 0.00, 1.00),
            new("SSG 08", "Abyss", CaseItemRarity.Restricted, 1.8, 0.00, 1.00),
            new("UMP-45", "Labyrinth", CaseItemRarity.MilSpec, 0.55),
            new("MP7", "Urban Hazard", CaseItemRarity.MilSpec, 0.48),
            new("Negev", "Desert-Strike", CaseItemRarity.MilSpec, 0.42),
            new("P2000", "Ivory", CaseItemRarity.MilSpec, 0.52),
            new("Dual Berettas", "Urban Shock", CaseItemRarity.MilSpec, 0.65),
            new("Desert Eagle", "Naga", CaseItemRarity.MilSpec, 0.95),
            new("G3SG1", "Murky", CaseItemRarity.MilSpec, 0.38),
            new("MAC-10", "Tatter", CaseItemRarity.MilSpec, 0.60),
            new("Sawed-Off", "Highwayman", CaseItemRarity.MilSpec, 0.50),
            new("XM1014", "Heaven Guard", CaseItemRarity.MilSpec, 0.72),
            new("AUG", "Torque", CaseItemRarity.MilSpec, 0.85)
        ],
        "poe2_reliquary" =>
        [
            new("★ Reliquary", "Kalandra's Touch (Foil)", CaseItemRarity.ExceedinglyRare, 1320, 0.00, 0.08),
            new("★ Reliquary", "Original Sin Amethyst Ring", CaseItemRarity.ExceedinglyRare, 1480, 0.00, 0.08),
            new("★ Reliquary", "Mageblood Heavy Belt (Relic)", CaseItemRarity.ExceedinglyRare, 1540, 0.00, 0.08),
            new("★ Reliquary", "Rite of Passage Golden Charm", CaseItemRarity.ExceedinglyRare, 920, 0.00, 0.12),
            new("Unique Body", "Kaom's Heart", CaseItemRarity.Covert, 118, 0.00, 0.35),
            new("Unique Shield", "Mahuxotl's Machination", CaseItemRarity.Covert, 134, 0.00, 0.35),
            new("Unique Staff", "The Adorned Diamond", CaseItemRarity.Covert, 152, 0.00, 0.30),
            new("Unique Helmet", "Crown of Eyes", CaseItemRarity.Covert, 88, 0.00, 0.35),
            new("Unique Ring", "Ventor's Gamble (Perf Roll)", CaseItemRarity.Covert, 112, 0.00, 0.25),
            new("Unique Jewel", "Prism of Belief (+3 Skill)", CaseItemRarity.Classified, 64, 0.00, 0.40),
            new("Unique Amulet", "Choir of the Storm", CaseItemRarity.Classified, 48, 0.00, 0.45),
            new("Unique Boots", "Trampletoe", CaseItemRarity.Classified, 36, 0.00, 0.45),
            new("Unique Gloves", "Maligaro's Virtuosity", CaseItemRarity.Classified, 32, 0.00, 0.50),
            new("Unique Bow", "Widowhail (250% Quiver)", CaseItemRarity.Classified, 44, 0.00, 0.40),
            new("Currency", "Omen of Dextral Erasure", CaseItemRarity.Classified, 49, 0.00, 0.35),
            new("Currency", "Omen of Sinistral Annulment", CaseItemRarity.Restricted, 18.50, 0.00, 0.50),
            new("Currency", "Omen of Greater Exaltation", CaseItemRarity.Restricted, 11.40, 0.00, 0.50),
            new("Currency", "Greater Jeweller's Orb", CaseItemRarity.Restricted, 5.20, 0.00, 0.55),
            new("Currency", "Distilled Isolation", CaseItemRarity.Restricted, 14.20, 0.00, 0.50),
            new("Currency", "Distilled Suffering", CaseItemRarity.Restricted, 8.90, 0.00, 0.50),
            new("Currency", "Soul Core of Azcapa", CaseItemRarity.Restricted, 12.10, 0.00, 0.50),
            new("Currency", "Soul Core of Zalatl", CaseItemRarity.Restricted, 7.60, 0.00, 0.50),
            new("Currency", "Lesser Jeweller's Orb", CaseItemRarity.MilSpec, 0.42),
            new("Currency", "Artificer's Orb", CaseItemRarity.MilSpec, 0.34),
            new("Currency", "Orb of Alchemy", CaseItemRarity.MilSpec, 0.26),
            new("Currency", "Orb of Chance", CaseItemRarity.MilSpec, 0.48),
            new("Currency", "Gemcutter's Prism", CaseItemRarity.MilSpec, 0.62),
            new("Currency", "Glassblower's Bauble", CaseItemRarity.MilSpec, 0.31),
            new("Currency", "Armourer's Scrap", CaseItemRarity.MilSpec, 0.16),
            new("Currency", "Blacksmith's Whetstone", CaseItemRarity.MilSpec, 0.19),
            new("Currency", "Arcanist's Etcher", CaseItemRarity.MilSpec, 0.28),
            new("Currency", "Simulacrum Splinter", CaseItemRarity.MilSpec, 0.35),
            new("Currency", "Breach Splinter", CaseItemRarity.MilSpec, 0.29)
        ],
        "minecraft_free" =>
        [
            new("★ Artifact", "Dragon Egg", CaseItemRarity.ExceedinglyRare, 260, 0.00, 0.20, false),
            new("★ Artifact", "Heavy Core (Mace)", CaseItemRarity.ExceedinglyRare, 225, 0.00, 0.25, false),
            new("★ Artifact", "Beacon Block", CaseItemRarity.ExceedinglyRare, 210, 0.00, 0.25, false),
            new("★ Artifact", "Netherite Chestplate", CaseItemRarity.ExceedinglyRare, 185, 0.00, 0.30, false),
            new("Rare Gear", "Netherite Pickaxe", CaseItemRarity.Covert, 48, 0.00, 0.40, false),
            new("Rare Gear", "Netherite Ingot", CaseItemRarity.Covert, 44, 0.00, 0.45, false),
            new("Rare Gear", "Heart of the Sea", CaseItemRarity.Covert, 38, 0.00, 0.45, false),
            new("Rare Gear", "Shulker Box", CaseItemRarity.Covert, 32, 0.00, 0.50, false),
            new("Treasure", "Enchanted Book (Mending)", CaseItemRarity.Classified, 12.5, 0.00, 0.55, false),
            new("Treasure", "Eye of Ender", CaseItemRarity.Classified, 9.2, 0.00, 0.60, false),
            new("Treasure", "Golden Apple", CaseItemRarity.Classified, 8.4, 0.00, 0.60, false),
            new("Treasure", "Blaze Rod", CaseItemRarity.Classified, 6.2, 0.00, 0.60, false),
            new("Treasure", "Diamond Pickaxe", CaseItemRarity.Classified, 10.5, 0.00, 0.55, false),
            new("Ore", "Amethyst Shard", CaseItemRarity.Restricted, 1.65, 0.00, 0.70, false),
            new("Ore", "Copper Ingot", CaseItemRarity.Restricted, 1.15, 0.00, 0.75, false),
            new("Ore", "Obsidian Block", CaseItemRarity.Restricted, 1.85, 0.00, 0.70, false),
            new("Ore", "Quartz Crystal", CaseItemRarity.Restricted, 1.25, 0.00, 0.75, false),
            new("Ore", "Glowstone Dust", CaseItemRarity.Restricted, 1.10, 0.00, 0.75, false),
            new("Ore", "Slimeball", CaseItemRarity.Restricted, 1.40, 0.00, 0.75, false),
            new("Loot", "Cobblestone", CaseItemRarity.MilSpec, 0.07, 0.00, 0.90, false),
            new("Loot", "Oak Planks", CaseItemRarity.MilSpec, 0.08, 0.00, 0.90, false),
            new("Loot", "Bread", CaseItemRarity.MilSpec, 0.14, 0.00, 0.85, false),
            new("Loot", "String", CaseItemRarity.MilSpec, 0.10, 0.00, 0.90, false),
            new("Loot", "Gunpowder", CaseItemRarity.MilSpec, 0.19, 0.00, 0.85, false),
            new("Loot", "Leather", CaseItemRarity.MilSpec, 0.15, 0.00, 0.85, false),
            new("Loot", "Torch", CaseItemRarity.MilSpec, 0.09, 0.00, 0.90, false),
            new("Loot", "Arrow", CaseItemRarity.MilSpec, 0.12, 0.00, 0.90, false),
            new("Loot", "Rotten Flesh", CaseItemRarity.MilSpec, 0.05, 0.00, 0.95, false),
            new("Loot", "Carrot", CaseItemRarity.MilSpec, 0.11, 0.00, 0.90, false)
        ],
        "exotic_cars" =>
        [
            new("★ Hypercar", "Bugatti Tourbillon V16", CaseItemRarity.ExceedinglyRare, 49500, 0.00, 0.12, false),
            new("★ Hypercar", "Pagani Utopia Roadster", CaseItemRarity.ExceedinglyRare, 41000, 0.00, 0.15, false),
            new("★ Hypercar", "Ferrari F80", CaseItemRarity.ExceedinglyRare, 43500, 0.00, 0.14, false),
            new("★ Hypercar", "McLaren W1", CaseItemRarity.ExceedinglyRare, 36500, 0.00, 0.15, false),
            new("★ Hypercar", "Koenigsegg Gemera", CaseItemRarity.ExceedinglyRare, 33000, 0.00, 0.16, false),
            new("Supercar", "Lamborghini Revuelto", CaseItemRarity.Covert, 8200, 0.00, 0.22, false),
            new("Supercar", "Ferrari SF90 XX Stradale", CaseItemRarity.Covert, 8900, 0.00, 0.22, false),
            new("Supercar", "McLaren 765LT", CaseItemRarity.Covert, 6100, 0.00, 0.28, false),
            new("Supercar", "Porsche 918 Spyder", CaseItemRarity.Covert, 9400, 0.00, 0.22, false),
            new("Supercar", "Ford GT Carbon Series", CaseItemRarity.Covert, 6600, 0.00, 0.26, false),
            new("Luxury", "Bentley Continental GT Speed", CaseItemRarity.Classified, 1820, 0.00, 0.35, false),
            new("Luxury", "Rolls-Royce Spectre EV", CaseItemRarity.Classified, 2200, 0.00, 0.32, false),
            new("Track", "Porsche 911 GT2 RS", CaseItemRarity.Classified, 2450, 0.00, 0.32, false),
            new("GT", "Ferrari 812 Competizione", CaseItemRarity.Classified, 2850, 0.00, 0.30, false),
            new("GT", "Aston Martin DBS 770", CaseItemRarity.Classified, 1550, 0.00, 0.38, false),
            new("Sport", "Corvette Z06 C8", CaseItemRarity.Restricted, 560, 0.00, 0.45, false),
            new("Sport", "Lotus Emira V6", CaseItemRarity.Restricted, 440, 0.00, 0.50, false),
            new("Sport", "BMW M3 CS", CaseItemRarity.Restricted, 495, 0.00, 0.50, false),
            new("Sport", "Mercedes-AMG C63 S", CaseItemRarity.Restricted, 385, 0.00, 0.55, false),
            new("Sport", "Lexus LFA V10", CaseItemRarity.Restricted, 690, 0.00, 0.42, false),
            new("Coupe", "Toyota GR Supra 3.0", CaseItemRarity.MilSpec, 145, 0.00, 0.70, false),
            new("Coupe", "Nissan Z Nismo", CaseItemRarity.MilSpec, 138, 0.00, 0.72, false),
            new("Muscle", "Dodge Challenger Hellcat", CaseItemRarity.MilSpec, 165, 0.00, 0.68, false),
            new("Muscle", "Chevrolet Camaro ZL1", CaseItemRarity.MilSpec, 155, 0.00, 0.70, false),
            new("Daily", "Subaru WRX STI", CaseItemRarity.MilSpec, 112, 0.00, 0.78, false),
            new("Daily", "Volkswagen Golf R", CaseItemRarity.MilSpec, 118, 0.00, 0.78, false),
            new("Daily", "Toyota GR Yaris", CaseItemRarity.MilSpec, 108, 0.00, 0.80, false),
            new("Roadster", "Porsche 718 Boxster", CaseItemRarity.MilSpec, 142, 0.00, 0.72, false)
        ],
        _ =>
        [
            new("★ Knife", "Karambit | Lore", CaseItemRarity.ExceedinglyRare, 1650, 0.00, 0.40),
            new("★ Knife", "M9 Bayonet | Autotronic", CaseItemRarity.ExceedinglyRare, 1280, 0.00, 0.45),
            new("AK-47", "Fuel Injector", CaseItemRarity.Covert, 145, 0.00, 1.00),
            new("AWP", "Containment Breach", CaseItemRarity.Covert, 96, 0.00, 1.00),
            new("M4A1-S", "Printstream", CaseItemRarity.Covert, 168, 0.00, 0.80),
            new("Desert Eagle", "Blaze", CaseItemRarity.Classified, 480, 0.00, 0.08),
            new("USP-S", "Neo-Noir", CaseItemRarity.Classified, 26, 0.00, 0.70),
            new("Glock-18", "Fade", CaseItemRarity.Classified, 620, 0.00, 0.08),
            new("M4A4", "The Emperor", CaseItemRarity.Classified, 34, 0.00, 0.80),
            new("AWP", "Wildfire", CaseItemRarity.Classified, 58, 0.01, 0.70),
            new("AK-47", "Empress", CaseItemRarity.Restricted, 28, 0.00, 1.00),
            new("P90", "Death by Kitty", CaseItemRarity.Restricted, 44, 0.08, 0.32),
            new("MP9", "Hot Rod", CaseItemRarity.Restricted, 62, 0.00, 0.08),
            new("Five-SeveN", "Angry Mob", CaseItemRarity.Restricted, 6.5, 0.00, 0.70),
            new("MAC-10", "Neon Rider", CaseItemRarity.Restricted, 8.2, 0.00, 0.45),
            new("SSG 08", "Blood in the Water", CaseItemRarity.Restricted, 38, 0.06, 0.20),
            new("P250", "Muertos", CaseItemRarity.MilSpec, 3.8),
            new("Tec-9", "Isaac", CaseItemRarity.MilSpec, 1.4),
            new("UMP-45", "Primal Saber", CaseItemRarity.MilSpec, 2.6),
            new("FAMAS", "Roll Cage", CaseItemRarity.MilSpec, 3.1),
            new("Galil AR", "Cerberus", CaseItemRarity.MilSpec, 9.5),
            new("Nova", "Antique", CaseItemRarity.MilSpec, 5.2),
            new("MP7", "Nemesis", CaseItemRarity.MilSpec, 4.6),
            new("Sawed-Off", "The Kraken", CaseItemRarity.MilSpec, 4.1)
        ]
    };

    private static IReadOnlyList<CaseDefinition> BuildTenNewCases() =>
    [
        // 1. Rainbow Six Siege — Alpha Pack (Black Ice skins are the rarest!)
        new("r6_alpha_pack", "R6 Siege — Alpha Pack", "Black Ice R4-C · MP5 · 416-C · SMG-11 · Glacier · Plasma Pink", 8.50, false,
        [
            new("★ Black Ice", "R4-C (Ash) — Black Ice", CaseItemRarity.ExceedinglyRare, 2850, 0.00, 0.08, false),
            new("★ Black Ice", "MP5 (Doc / Rook) — Black Ice", CaseItemRarity.ExceedinglyRare, 2450, 0.00, 0.08, false),
            new("★ Black Ice", "416-C Carbine (Jäger) — Black Ice", CaseItemRarity.ExceedinglyRare, 2600, 0.00, 0.08, false),
            new("★ Black Ice", "SMG-11 (Smoke / Mute) — Black Ice", CaseItemRarity.ExceedinglyRare, 2200, 0.00, 0.08, false),
            new("★ Black Ice", "AK-12 (Ace / Fuze) — Black Ice", CaseItemRarity.ExceedinglyRare, 2350, 0.00, 0.08, false),
            new("★ Black Ice", "MP7 (Bandit) — Black Ice", CaseItemRarity.ExceedinglyRare, 2150, 0.00, 0.08, false),
            new("★ Black Ice", "L85A2 (Sledge) — Black Ice", CaseItemRarity.ExceedinglyRare, 1950, 0.00, 0.10, false),
            new("Black Ice", "G8A1 (IQ / Amaru) — Black Ice", CaseItemRarity.Covert, 420, 0.00, 0.18, false),
            new("Black Ice", "556XI (Thermite) — Black Ice", CaseItemRarity.Covert, 385, 0.00, 0.18, false),
            new("Black Ice", "C8-SFW (Buck) — Black Ice", CaseItemRarity.Covert, 360, 0.00, 0.20, false),
            new("Black Ice", "P90 — Black Ice", CaseItemRarity.Covert, 310, 0.00, 0.20, false),
            new("Black Ice", "F2 (Twitch) — Black Ice", CaseItemRarity.Covert, 445, 0.00, 0.16, false),
            new("Siege Legendary", "Glacier Universal Skin", CaseItemRarity.Covert, 520, 0.00, 0.12, false),
            new("Siege Legendary", "Plasma Pink Universal", CaseItemRarity.Classified, 95, 0.00, 0.30, false),
            new("Siege Legendary", "Onami Seasonal", CaseItemRarity.Classified, 88, 0.00, 0.30, false),
            new("Siege Legendary", "Aki no Tsuru", CaseItemRarity.Classified, 74, 0.00, 0.35, false),
            new("Siege Legendary", "Crossfader", CaseItemRarity.Classified, 68, 0.00, 0.35, false),
            new("Siege Legendary", "Chroma Streaks Attachment", CaseItemRarity.Classified, 82, 0.00, 0.30, false),
            new("Siege Legendary", "R4-C | Piña Colada", CaseItemRarity.Classified, 62, 0.00, 0.35, false),
            new("Siege Legendary", "Vector .45 | Thermal Antipodes", CaseItemRarity.Classified, 54, 0.00, 0.35, false),
            new("Siege Epic", "MPX | Valkyrie Gold", CaseItemRarity.Restricted, 14.5, 0.00, 0.50, false),
            new("Siege Epic", "M762 | Polish Hussar", CaseItemRarity.Restricted, 12.8, 0.00, 0.50, false),
            new("Siege Epic", "Type-89 | Hibana Blossom", CaseItemRarity.Restricted, 11.4, 0.00, 0.55, false),
            new("Siege Epic", "T-5 SMG | Jade Dragon", CaseItemRarity.Restricted, 13.2, 0.00, 0.50, false),
            new("Siege Epic", "K1A | Vigil Carbon", CaseItemRarity.Restricted, 10.6, 0.00, 0.55, false),
            new("Siege Epic", "ALDA 5.56 | Maestro Royal", CaseItemRarity.Restricted, 11.8, 0.00, 0.55, false),
            new("Siege Epic", "M590A1 | Royal Guard", CaseItemRarity.Restricted, 9.5, 0.00, 0.60, false),
            new("Siege Epic", "D-50 | Royal Flush", CaseItemRarity.Restricted, 12.0, 0.00, 0.55, false),
            new("Siege Rare", "G36C | Arctic Camo", CaseItemRarity.MilSpec, 1.45, 0.00, 0.80, false),
            new("Siege Rare", "UMP45 | Urban Digital", CaseItemRarity.MilSpec, 1.15, 0.00, 0.85, false),
            new("Siege Rare", "MP5K | Woodland", CaseItemRarity.MilSpec, 1.05, 0.00, 0.85, false),
            new("Siege Rare", "AUG A2 | Cobalt", CaseItemRarity.MilSpec, 1.65, 0.00, 0.80, false),
            new("Siege Rare", "M4 | Olive Drab", CaseItemRarity.MilSpec, 1.25, 0.00, 0.85, false),
            new("Siege Uncommon", "P12 | Matte Grey", CaseItemRarity.MilSpec, 0.65, 0.00, 0.90, false),
            new("Siege Uncommon", "PMM | Soviet Steel", CaseItemRarity.MilSpec, 0.85, 0.00, 0.90, false),
            new("Siege Uncommon", "Super Shorty | Sandstorm", CaseItemRarity.MilSpec, 0.78, 0.00, 0.90, false),
            new("Siege Uncommon", "Alpha Charm | Chibi Recruit", CaseItemRarity.MilSpec, 0.92, 0.00, 0.85, false)
        ]),

        // 2. PC Components Crate — Strictly GPU, CPU, and RAM (RTX 5090 & 64GB DDR5 rarest!)
        new("pc_master_race", "PC Components Crate (GPU/CPU/RAM)", "RTX 5090 · 64GB DDR5-8000 · Ryzen 9 9950X3D · Strictly GPU, CPU & RAM", 76.50, false,
        [
            new("★ GPU", "NVIDIA GeForce RTX 5090 Founders Edition (32GB)", CaseItemRarity.ExceedinglyRare, 14500, 0.00, 0.08, false),
            new("★ RAM", "64GB DDR5-8000 Corsair Dominator Titanium", CaseItemRarity.ExceedinglyRare, 12200, 0.00, 0.08, false),
            new("★ GPU", "ASUS ROG Astral RTX 5090 OC (32GB)", CaseItemRarity.ExceedinglyRare, 15200, 0.00, 0.08, false),
            new("★ RAM", "64GB DDR5-7600 G.Skill Trident Z5 Royal Gold", CaseItemRarity.ExceedinglyRare, 11800, 0.00, 0.08, false),
            new("★ CPU", "AMD Ryzen 9 9950X3D (16-Core 3D V-Cache)", CaseItemRarity.ExceedinglyRare, 10800, 0.00, 0.10, false),
            new("GPU", "NVIDIA GeForce RTX 5080 Founders Edition", CaseItemRarity.Covert, 1850, 0.00, 0.22, false),
            new("GPU", "NVIDIA GeForce RTX 4090 ROG Strix", CaseItemRarity.Covert, 2200, 0.00, 0.20, false),
            new("CPU", "AMD Ryzen 7 9800X3D", CaseItemRarity.Covert, 1450, 0.00, 0.25, false),
            new("CPU", "Intel Core i9-14900KS Special Edition", CaseItemRarity.Covert, 1380, 0.00, 0.25, false),
            new("RAM", "64GB DDR5-6400 Trident Z5 Neo RGB", CaseItemRarity.Covert, 1620, 0.00, 0.22, false),
            new("GPU", "AMD Radeon RX 7900 XTX Nitro+", CaseItemRarity.Classified, 480, 0.00, 0.35, false),
            new("GPU", "NVIDIA GeForce RTX 5070 Ti", CaseItemRarity.Classified, 540, 0.00, 0.35, false),
            new("GPU", "NVIDIA GeForce RTX 4080 Super", CaseItemRarity.Classified, 620, 0.00, 0.32, false),
            new("CPU", "AMD Ryzen 7 7800X3D", CaseItemRarity.Classified, 410, 0.00, 0.38, false),
            new("CPU", "Intel Core Ultra 9 285K", CaseItemRarity.Classified, 465, 0.00, 0.36, false),
            new("RAM", "32GB DDR5-6000 CL30 Vengeance RGB", CaseItemRarity.Classified, 340, 0.00, 0.40, false),
            new("RAM", "48GB DDR5-7200 TeamGroup T-Force Delta", CaseItemRarity.Classified, 390, 0.00, 0.38, false),
            new("GPU", "NVIDIA GeForce RTX 4070 Super", CaseItemRarity.Restricted, 118, 0.00, 0.50, false),
            new("GPU", "AMD Radeon RX 7800 XT", CaseItemRarity.Restricted, 96, 0.00, 0.52, false),
            new("GPU", "NVIDIA GeForce RTX 3080 Ti", CaseItemRarity.Restricted, 108, 0.00, 0.55, false),
            new("CPU", "AMD Ryzen 5 7600X", CaseItemRarity.Restricted, 74, 0.00, 0.55, false),
            new("CPU", "Intel Core i7-14700K", CaseItemRarity.Restricted, 98, 0.00, 0.52, false),
            new("CPU", "AMD Ryzen 7 5800X3D", CaseItemRarity.Restricted, 86, 0.00, 0.55, false),
            new("RAM", "32GB DDR4-3600 Ripjaws V", CaseItemRarity.Restricted, 62, 0.00, 0.58, false),
            new("RAM", "16GB DDR5-5600 Crucial Pro", CaseItemRarity.Restricted, 58, 0.00, 0.60, false),
            new("GPU", "NVIDIA GeForce RTX 3060 (12GB)", CaseItemRarity.MilSpec, 19.5, 0.00, 0.78, false),
            new("GPU", "NVIDIA GeForce GTX 1080 Ti (Legend)", CaseItemRarity.MilSpec, 24.0, 0.00, 0.75, false),
            new("GPU", "NVIDIA GeForce GTX 1060 (6GB)", CaseItemRarity.MilSpec, 12.5, 0.00, 0.82, false),
            new("GPU", "AMD Radeon RX 6600", CaseItemRarity.MilSpec, 14.2, 0.00, 0.80, false),
            new("GPU", "NVIDIA GeForce GT 710 (2GB)", CaseItemRarity.MilSpec, 4.8, 0.00, 0.90, false),
            new("CPU", "AMD Ryzen 5 5600", CaseItemRarity.MilSpec, 15.5, 0.00, 0.80, false),
            new("CPU", "Intel Core i5-12400F", CaseItemRarity.MilSpec, 16.0, 0.00, 0.80, false),
            new("CPU", "Intel Core i3-10100", CaseItemRarity.MilSpec, 9.2, 0.00, 0.85, false),
            new("CPU", "AMD FX-8350 Space Heater", CaseItemRarity.MilSpec, 6.4, 0.00, 0.90, false),
            new("RAM", "16GB DDR4-3200 Corsair LPX", CaseItemRarity.MilSpec, 11.0, 0.00, 0.82, false),
            new("RAM", "8GB DDR4-2666 Green PCB Stick", CaseItemRarity.MilSpec, 6.8, 0.00, 0.88, false),
            new("RAM", "4GB DDR3-1600 Vintage Stick", CaseItemRarity.MilSpec, 4.2, 0.00, 0.92, false)
        ]),

        // 3. Fortnite Chapter 1 Supply Drop (Strictly Chapter 1 Weapons & Consumables!)
        new("fortnite_ch1", "Fortnite Chapter 1 Supply Drop", "OG Ch1 · Infinity Blade · Gold SCAR · Gold Pump · Pirate Shop Access (1 in 137,500)", 6.99, false,
        [
            new("★ Pirate Shop Access", "Pirate Shop Access Token (2026 + 2027)", CaseItemRarity.ExceedinglyRare, 100_000, 0.00, 0.00, false, IndependentDropChance: 1.0 / 137_500.0),
            new("★ Ch1 Mythic", "Infinity Blade (Polar Peak)", CaseItemRarity.ExceedinglyRare, 2400, 0.00, 0.08, false),
            new("★ Ch1 Gold", "Gold SCAR (Assault Rifle)", CaseItemRarity.ExceedinglyRare, 1950, 0.00, 0.10, false),
            new("★ Ch1 Gold", "Gold Pump Shotgun (220 Headshot)", CaseItemRarity.ExceedinglyRare, 2150, 0.00, 0.10, false),
            new("★ Ch1 Gold", "Gold Heavy Sniper Rifle (Barrett)", CaseItemRarity.ExceedinglyRare, 1780, 0.00, 0.10, false),
            new("★ Ch1 Consumable", "Chug Jug (Full 200 HP/Shield)", CaseItemRarity.ExceedinglyRare, 1520, 0.00, 0.12, false),
            new("★ Ch1 Gold", "Gold Guided Missile (OG Vaulted)", CaseItemRarity.ExceedinglyRare, 1890, 0.00, 0.10, false),
            new("Ch1 Gold", "Gold Compact SMG (P90)", CaseItemRarity.Covert, 285, 0.00, 0.22, false),
            new("Ch1 Gold", "Gold Rocket Launcher (RPG)", CaseItemRarity.Covert, 320, 0.00, 0.20, false),
            new("Ch1 Gold", "Gold Bolt-Action Sniper", CaseItemRarity.Covert, 265, 0.00, 0.24, false),
            new("Ch1 Gold", "Gold Hand Cannon (Deagle)", CaseItemRarity.Covert, 240, 0.00, 0.25, false),
            new("Ch1 Gold", "Gold Suppressed SCAR", CaseItemRarity.Covert, 275, 0.00, 0.22, false),
            new("Ch1 Consumable", "Slurp Juice (OG Ch1)", CaseItemRarity.Covert, 215, 0.00, 0.25, false),
            new("Ch1 Epic", "Purple Tactical Shotgun", CaseItemRarity.Classified, 54, 0.00, 0.35, false),
            new("Ch1 Epic", "Purple Heavy Shotgun", CaseItemRarity.Classified, 62, 0.00, 0.35, false),
            new("Ch1 Epic", "Purple Double Barrel Shotgun", CaseItemRarity.Classified, 58, 0.00, 0.35, false),
            new("Ch1 Epic", "Purple FAMAS (Burst AR)", CaseItemRarity.Classified, 48, 0.00, 0.38, false),
            new("Ch1 Consumable", "Rift-To-Go", CaseItemRarity.Classified, 66, 0.00, 0.32, false),
            new("Ch1 Consumable", "Port-a-Fortress", CaseItemRarity.Classified, 52, 0.00, 0.38, false),
            new("Ch1 Consumable", "Boogie Bomb", CaseItemRarity.Classified, 44, 0.00, 0.40, false),
            new("Ch1 Consumable", "Launch Pad (Trap)", CaseItemRarity.Classified, 60, 0.00, 0.35, false),
            new("Ch1 Rare", "Blue Pump Shotgun", CaseItemRarity.Restricted, 14.5, 0.00, 0.50, false),
            new("Ch1 Rare", "Blue Hunting Rifle", CaseItemRarity.Restricted, 13.2, 0.00, 0.50, false),
            new("Ch1 Rare", "Blue Suppressed SMG", CaseItemRarity.Restricted, 11.8, 0.00, 0.55, false),
            new("Ch1 Rare", "Blue Drum Gun (Tommy Gun)", CaseItemRarity.Restricted, 16.5, 0.00, 0.48, false),
            new("Ch1 Consumable", "Shield Potion (Big Pot)", CaseItemRarity.Restricted, 10.5, 0.00, 0.55, false),
            new("Ch1 Consumable", "Mini Shield Potions (×3)", CaseItemRarity.Restricted, 11.2, 0.00, 0.55, false),
            new("Ch1 Consumable", "Chug Splash (×2)", CaseItemRarity.Restricted, 12.4, 0.00, 0.52, false),
            new("Ch1 Consumable", "Shockwave Grenade", CaseItemRarity.Restricted, 9.8, 0.00, 0.58, false),
            new("Ch1 Consumable", "Cozy Campfire", CaseItemRarity.Restricted, 8.9, 0.00, 0.60, false),
            new("Ch1 Common", "Grey Assault Rifle", CaseItemRarity.MilSpec, 1.35, 0.00, 0.80, false),
            new("Ch1 Common", "Grey Tactical SMG", CaseItemRarity.MilSpec, 1.15, 0.00, 0.82, false),
            new("Ch1 Common", "Grey Pistol", CaseItemRarity.MilSpec, 0.72, 0.00, 0.88, false),
            new("Ch1 Common", "Grey Revolver", CaseItemRarity.MilSpec, 0.85, 0.00, 0.85, false),
            new("Ch1 Common", "Green Burst AR", CaseItemRarity.MilSpec, 1.48, 0.00, 0.78, false),
            new("Ch1 Consumable", "Bandages (×5)", CaseItemRarity.MilSpec, 0.65, 0.00, 0.90, false),
            new("Ch1 Consumable", "Medkit", CaseItemRarity.MilSpec, 1.60, 0.00, 0.78, false),
            new("Ch1 Consumable", "Clinger Grenade", CaseItemRarity.MilSpec, 1.10, 0.00, 0.82, false),
            new("Ch1 Consumable", "Impulse Grenade", CaseItemRarity.MilSpec, 1.05, 0.00, 0.84, false),
            new("Ch1 Consumable", "OG Bush Disguise", CaseItemRarity.MilSpec, 1.85, 0.00, 0.75, false),
            new("Ch1 Consumable", "Foraged Apples", CaseItemRarity.MilSpec, 0.55, 0.00, 0.92, false)
        ]),

        // 4. Elden Ring — Remembrance Chest
        new("elden_ring", "Elden Ring — Remembrance Chest", "Hand of Malenia · Dark Moon Greatsword · Blasphemous Blade · Rivers of Blood", 14.99, false,
        [
            new("★ Remembrance", "Hand of Malenia (+10)", CaseItemRarity.ExceedinglyRare, 4600, 0.00, 0.10, false),
            new("★ Remembrance", "Dark Moon Greatsword (+10)", CaseItemRarity.ExceedinglyRare, 4200, 0.00, 0.10, false),
            new("★ Remembrance", "Sacred Relic Sword (Wave of Gold)", CaseItemRarity.ExceedinglyRare, 3950, 0.00, 0.12, false),
            new("★ Remembrance", "Blasphemous Blade (+10)", CaseItemRarity.ExceedinglyRare, 3800, 0.00, 0.12, false),
            new("★ Remembrance", "Starscourge Greatsword", CaseItemRarity.ExceedinglyRare, 3400, 0.00, 0.14, false),
            new("Legendary", "Rivers of Blood Katana", CaseItemRarity.Covert, 640, 0.00, 0.24, false),
            new("Legendary", "Moonveil Katana", CaseItemRarity.Covert, 520, 0.00, 0.25, false),
            new("Legendary", "Mohgwyn's Sacred Spear", CaseItemRarity.Covert, 590, 0.00, 0.24, false),
            new("Legendary", "Maliketh's Black Blade", CaseItemRarity.Covert, 680, 0.00, 0.22, false),
            new("Legendary", "Bolt of Gransax", CaseItemRarity.Covert, 495, 0.00, 0.26, false),
            new("Remembrance", "Bloodhound's Fang", CaseItemRarity.Classified, 128, 0.00, 0.35, false),
            new("Remembrance", "Sword of Night and Flame", CaseItemRarity.Classified, 145, 0.00, 0.35, false),
            new("Remembrance", "Eleonora's Poleblade", CaseItemRarity.Classified, 112, 0.00, 0.38, false),
            new("Remembrance", "Mimic Tear Ashes (+10)", CaseItemRarity.Classified, 165, 0.00, 0.32, false),
            new("Remembrance", "Black Knife Tiche Ashes", CaseItemRarity.Classified, 152, 0.00, 0.34, false),
            new("Remembrance", "Rotten Winged Sword Insignia", CaseItemRarity.Classified, 136, 0.00, 0.36, false),
            new("Weapon", "Greatsword (Colossal)", CaseItemRarity.Restricted, 29.0, 0.00, 0.50, false),
            new("Weapon", "Uchigatana", CaseItemRarity.Restricted, 24.5, 0.00, 0.52, false),
            new("Weapon", "Nagakiba", CaseItemRarity.Restricted, 32.0, 0.00, 0.50, false),
            new("Weapon", "Giant-Crusher Hammer", CaseItemRarity.Restricted, 27.5, 0.00, 0.52, false),
            new("Talisman", "Shard of Alexander", CaseItemRarity.Restricted, 35.0, 0.00, 0.48, false),
            new("Talisman", "Erdtree's Favor +2", CaseItemRarity.Restricted, 26.0, 0.00, 0.55, false),
            new("Consumable", "Hero's Rune [5]", CaseItemRarity.MilSpec, 3.8, 0.00, 0.78, false),
            new("Consumable", "Flask of Crimson Tears", CaseItemRarity.MilSpec, 2.9, 0.00, 0.80, false),
            new("Consumable", "Somber Smithing Stone [7]", CaseItemRarity.MilSpec, 3.4, 0.00, 0.80, false),
            new("Consumable", "Furlcalling Finger Remedy", CaseItemRarity.MilSpec, 1.8, 0.00, 0.85, false),
            new("Consumable", "Boiled Crab", CaseItemRarity.MilSpec, 2.6, 0.00, 0.82, false),
            new("Consumable", "Golden Rune [1]", CaseItemRarity.MilSpec, 1.4, 0.00, 0.90, false),
            new("Consumable", "Rowa Fruit", CaseItemRarity.MilSpec, 1.1, 0.00, 0.92, false)
        ]),

        // 5. Valorant — Night Market Vault
        new("valorant_vault", "Valorant — Night Market Vault", "★ Riot Gun Buddy · Kuronami no Yaiba · RGX Blade · Reaver Karambit · Prime Vandal", 12.50, false,
        [
            new("★ Buddy", "Riot Gun Buddy", CaseItemRarity.ExceedinglyRare, 6500, 0.00, 0.05, false),
            new("★ Melee", "Kuronami no Yaiba (Dual Chains)", CaseItemRarity.ExceedinglyRare, 4100, 0.00, 0.08, false),
            new("★ Melee", "RGX 11z Pro Firefly Butterfly", CaseItemRarity.ExceedinglyRare, 3650, 0.00, 0.10, false),
            new("★ Melee", "Reaver Karambit (Black/Red)", CaseItemRarity.ExceedinglyRare, 3850, 0.00, 0.10, false),
            new("★ Melee", "Champions 2021 Karambit", CaseItemRarity.ExceedinglyRare, 4800, 0.00, 0.08, false),
            new("★ Melee", "XERØFANG Knife", CaseItemRarity.ExceedinglyRare, 3200, 0.00, 0.12, false),
            new("Vandal", "Prelude to Chaos Vandal", CaseItemRarity.Covert, 490, 0.00, 0.22, false),
            new("Vandal", "Kuronami Vandal", CaseItemRarity.Covert, 520, 0.00, 0.20, false),
            new("Vandal", "Prime Vandal (Yellow)", CaseItemRarity.Covert, 440, 0.00, 0.24, false),
            new("Phantom", "Oni Phantom (White/Gold)", CaseItemRarity.Covert, 460, 0.00, 0.24, false),
            new("Operator", "Araxys Operator", CaseItemRarity.Covert, 480, 0.00, 0.22, false),
            new("Vandal", "Reaver Vandal", CaseItemRarity.Classified, 115, 0.00, 0.35, false),
            new("Phantom", "Recon Phantom", CaseItemRarity.Classified, 108, 0.00, 0.35, false),
            new("Phantom", "Spectrum Phantom (Zedd)", CaseItemRarity.Classified, 134, 0.00, 0.32, false),
            new("Sheriff", "Neo Frontier Sheriff", CaseItemRarity.Classified, 98, 0.00, 0.38, false),
            new("Operator", "Ion Operator", CaseItemRarity.Classified, 112, 0.00, 0.36, false),
            new("Ghost", "Sovereign Ghost", CaseItemRarity.Restricted, 24.0, 0.00, 0.50, false),
            new("Spectre", "Prime Spectre", CaseItemRarity.Restricted, 22.0, 0.00, 0.52, false),
            new("Classic", "Prime Classic", CaseItemRarity.Restricted, 19.5, 0.00, 0.55, false),
            new("Bulldog", "Araxys Bulldog", CaseItemRarity.Restricted, 21.0, 0.00, 0.54, false),
            new("Marshal", "Sovereign Marshal", CaseItemRarity.Restricted, 18.5, 0.00, 0.56, false),
            new("Sidearm", "Smite Classic", CaseItemRarity.MilSpec, 2.2, 0.00, 0.85, false),
            new("Sidearm", "Sakura Classic", CaseItemRarity.MilSpec, 3.1, 0.00, 0.80, false),
            new("SMG", "Avalanche Spectre", CaseItemRarity.MilSpec, 2.5, 0.00, 0.82, false),
            new("Rifle", "Wasteland Vandal", CaseItemRarity.MilSpec, 2.8, 0.00, 0.82, false),
            new("Shotgun", "Convex Judge", CaseItemRarity.MilSpec, 1.9, 0.00, 0.88, false)
        ]),

        // 6. RuneScape — Master Clue Casket
        new("osrs_casket", "OSRS — Master Clue Casket", "3rd Age Pickaxe · Twisted Bow · Tumeken's Shadow · Scythe of Vitur · Elysian", 19.99, false,
        [
            new("★ 3rd Age", "3rd Age Pickaxe", CaseItemRarity.ExceedinglyRare, 7200, 0.00, 0.08, false),
            new("★ 3rd Age", "3rd Age Druidic Robe Top", CaseItemRarity.ExceedinglyRare, 6400, 0.00, 0.08, false),
            new("★ Mega Rare", "Twisted Bow (Chambers)", CaseItemRarity.ExceedinglyRare, 5800, 0.00, 0.10, false),
            new("★ Mega Rare", "Tumeken's Shadow (ToA)", CaseItemRarity.ExceedinglyRare, 5500, 0.00, 0.10, false),
            new("★ Mega Rare", "Scythe of Vitur (ToB)", CaseItemRarity.ExceedinglyRare, 5200, 0.00, 0.10, false),
            new("Clue Rare", "Elysian Spirit Shield", CaseItemRarity.Covert, 920, 0.00, 0.22, false),
            new("Clue Rare", "Torva Full Helm", CaseItemRarity.Covert, 780, 0.00, 0.24, false),
            new("Clue Rare", "Zaryte Crossbow", CaseItemRarity.Covert, 690, 0.00, 0.25, false),
            new("Clue Rare", "Bloodhound Pet", CaseItemRarity.Covert, 980, 0.00, 0.20, false),
            new("Clue Rare", "Dragon Claws", CaseItemRarity.Classified, 195, 0.00, 0.35, false),
            new("Clue Rare", "Ranger Boots", CaseItemRarity.Classified, 168, 0.00, 0.36, false),
            new("Clue Rare", "Primordial Boots", CaseItemRarity.Classified, 152, 0.00, 0.38, false),
            new("Clue Rare", "Amulet of Torture (or)", CaseItemRarity.Classified, 144, 0.00, 0.38, false),
            new("Clue Rare", "Armadyl Godsword", CaseItemRarity.Classified, 138, 0.00, 0.40, false),
            new("Gear", "Abyssal Whip", CaseItemRarity.Restricted, 38.0, 0.00, 0.50, false),
            new("Gear", "Barrows — Dharok's Greataxe", CaseItemRarity.Restricted, 32.0, 0.00, 0.52, false),
            new("Gear", "Amulet of Fury", CaseItemRarity.Restricted, 29.0, 0.00, 0.55, false),
            new("Gear", "Dragon Warhammer", CaseItemRarity.Restricted, 44.0, 0.00, 0.48, false),
            new("Gear", "Occult Necklace", CaseItemRarity.Restricted, 24.0, 0.00, 0.58, false),
            new("Loot", "Rune Scimitar (Gilded)", CaseItemRarity.MilSpec, 5.2, 0.00, 0.78, false),
            new("Loot", "Dragon Dagger (p++)", CaseItemRarity.MilSpec, 4.6, 0.00, 0.80, false),
            new("Loot", "Purple Sweets (×25)", CaseItemRarity.MilSpec, 4.1, 0.00, 0.80, false),
            new("Loot", "Nature Runes (×200)", CaseItemRarity.MilSpec, 3.4, 0.00, 0.85, false),
            new("Loot", "Shark (Noted ×50)", CaseItemRarity.MilSpec, 2.9, 0.00, 0.86, false),
            new("Loot", "Cabbage (Troll Drop)", CaseItemRarity.MilSpec, 1.5, 0.00, 0.92, false)
        ]),

        // 7. Terraria — Moon Lord Treasure Bag
        new("terraria_moonlord", "Terraria — Moon Lord Treasure Bag", "Zenith · Terraprisma · Last Prism · Rod of Harmony · Meowmere · Star Wrath", 7.99, false,
        [
            new("★ Terraria", "Zenith (Legendary)", CaseItemRarity.ExceedinglyRare, 2750, 0.00, 0.08, false),
            new("★ Terraria", "Rod of Harmony", CaseItemRarity.ExceedinglyRare, 2450, 0.00, 0.10, false),
            new("★ Terraria", "Terraprisma (Daytime EoL)", CaseItemRarity.ExceedinglyRare, 2200, 0.00, 0.10, false),
            new("★ Terraria", "Last Prism (Mythical)", CaseItemRarity.ExceedinglyRare, 1980, 0.00, 0.12, false),
            new("Moon Lord", "Meowmere", CaseItemRarity.Covert, 310, 0.00, 0.22, false),
            new("Moon Lord", "Star Wrath", CaseItemRarity.Covert, 295, 0.00, 0.24, false),
            new("Moon Lord", "S.D.M.G. (Unreal)", CaseItemRarity.Covert, 330, 0.00, 0.22, false),
            new("Moon Lord", "Solar Eruption", CaseItemRarity.Covert, 260, 0.00, 0.25, false),
            new("Terraria", "Terra Blade", CaseItemRarity.Classified, 74, 0.00, 0.35, false),
            new("Terraria", "Vampire Knives", CaseItemRarity.Classified, 68, 0.00, 0.36, false),
            new("Terraria", "Razorblade Typhoon", CaseItemRarity.Classified, 62, 0.00, 0.38, false),
            new("Terraria", "Ankh Shield", CaseItemRarity.Classified, 82, 0.00, 0.34, false),
            new("Terraria", "Cell Phone", CaseItemRarity.Classified, 78, 0.00, 0.35, false),
            new("Terraria", "Night's Edge", CaseItemRarity.Restricted, 16.5, 0.00, 0.50, false),
            new("Terraria", "Megashark", CaseItemRarity.Restricted, 14.8, 0.00, 0.52, false),
            new("Terraria", "Daedalus Stormbow", CaseItemRarity.Restricted, 13.5, 0.00, 0.54, false),
            new("Terraria", "Luminite Bars (×40)", CaseItemRarity.Restricted, 18.0, 0.00, 0.50, false),
            new("Terraria", "Worm Scarf", CaseItemRarity.Restricted, 12.2, 0.00, 0.56, false),
            new("Terraria", "Copper Shortsword (Broken)", CaseItemRarity.MilSpec, 1.45, 0.00, 0.88, false),
            new("Terraria", "Gel (×99)", CaseItemRarity.MilSpec, 1.10, 0.00, 0.90, false),
            new("Terraria", "Greater Healing Potion", CaseItemRarity.MilSpec, 1.95, 0.00, 0.80, false),
            new("Terraria", "Suspicious Looking Eye", CaseItemRarity.MilSpec, 2.25, 0.00, 0.78, false),
            new("Terraria", "Torch (×50)", CaseItemRarity.MilSpec, 0.95, 0.00, 0.92, false)
        ]),

        // 8. Pokémon — Vintage 1st Edition Booster
        new("pokemon_vintage", "Pokémon — 1st Ed Vintage Booster", "PSA 10 Shadowless Charizard · Illustrator Pikachu · Moonbreon · Neo Lugia", 99.98, false,
        [
            new("★ Holo Card", "Illustrator Pikachu (PSA 10)", CaseItemRarity.ExceedinglyRare, 16500, 0.00, 0.06, false),
            new("★ Holo Card", "1st Ed Shadowless Charizard (PSA 10)", CaseItemRarity.ExceedinglyRare, 13800, 0.00, 0.08, false),
            new("★ Holo Card", "Umbreon VMAX Alt Art (Moonbreon)", CaseItemRarity.ExceedinglyRare, 9600, 0.00, 0.10, false),
            new("★ Holo Card", "1st Ed Neo Genesis Lugia Holo", CaseItemRarity.ExceedinglyRare, 11200, 0.00, 0.08, false),
            new("★ Holo Card", "Gold Star Rayquaza (Deoxys)", CaseItemRarity.ExceedinglyRare, 12400, 0.00, 0.08, false),
            new("Holo Card", "1st Ed Base Set Blastoise", CaseItemRarity.Covert, 1650, 0.00, 0.22, false),
            new("Holo Card", "1st Ed Base Set Venusaur", CaseItemRarity.Covert, 1420, 0.00, 0.24, false),
            new("Holo Card", "Shining Gyarados (Neo Revelation)", CaseItemRarity.Covert, 1580, 0.00, 0.22, false),
            new("Holo Card", "Gengar VMAX Alt Art", CaseItemRarity.Covert, 1280, 0.00, 0.25, false),
            new("Holo Card", "Base Set Mewtwo Holo", CaseItemRarity.Classified, 390, 0.00, 0.35, false),
            new("Holo Card", "Dark Charizard Holo (Team Rocket)", CaseItemRarity.Classified, 440, 0.00, 0.34, false),
            new("Holo Card", "Giratina V Alt Art", CaseItemRarity.Classified, 420, 0.00, 0.35, false),
            new("Holo Card", "Dragonite Fossil 1st Ed Holo", CaseItemRarity.Classified, 360, 0.00, 0.38, false),
            new("Card", "Alakazam Base Set Holo", CaseItemRarity.Restricted, 88, 0.00, 0.50, false),
            new("Card", "Zapdos Base Set Holo", CaseItemRarity.Restricted, 76, 0.00, 0.52, false),
            new("Card", "Gyarados Base Set Holo", CaseItemRarity.Restricted, 82, 0.00, 0.50, false),
            new("Card", "Eevee Reverse Holo", CaseItemRarity.Restricted, 58, 0.00, 0.55, false),
            new("Card", "Pikachu Red Cheeks (Base)", CaseItemRarity.MilSpec, 14.5, 0.00, 0.78, false),
            new("Card", "Charmander 1st Ed", CaseItemRarity.MilSpec, 12.8, 0.00, 0.80, false),
            new("Card", "Squirtle 1st Ed", CaseItemRarity.MilSpec, 12.2, 0.00, 0.80, false),
            new("Card", "Bulbasaur 1st Ed", CaseItemRarity.MilSpec, 11.8, 0.00, 0.82, false),
            new("Card", "Magikarp (Splash)", CaseItemRarity.MilSpec, 6.5, 0.00, 0.88, false),
            new("Card", "Fire Energy Card", CaseItemRarity.MilSpec, 4.2, 0.00, 0.92, false)
        ]),

        // 9. Celestial 5★ Wish Banner
        new("gacha_wish", "5★ Celestial Wish Banner", "Staff of Homa · Mistsplitter Reforged · Engulfing Lightning · Jade Winged-Spear", 9.99, false,
        [
            new("★ 5★ Wish", "Staff of Homa (R5)", CaseItemRarity.ExceedinglyRare, 3200, 0.00, 0.08, false),
            new("★ 5★ Wish", "Mistsplitter Reforged (R5)", CaseItemRarity.ExceedinglyRare, 2950, 0.00, 0.10, false),
            new("★ 5★ Wish", "Engulfing Lightning (R5)", CaseItemRarity.ExceedinglyRare, 2800, 0.00, 0.10, false),
            new("★ 5★ Wish", "Acheron — Along the Passing Shore", CaseItemRarity.ExceedinglyRare, 3100, 0.00, 0.08, false),
            new("5★ Wish", "Primordial Jade Winged-Spear", CaseItemRarity.Covert, 390, 0.00, 0.22, false),
            new("5★ Wish", "Wolf's Gravestone", CaseItemRarity.Covert, 360, 0.00, 0.24, false),
            new("5★ Wish", "Aqua Simulacra Bow", CaseItemRarity.Covert, 410, 0.00, 0.22, false),
            new("5★ Wish", "Skyward Harp", CaseItemRarity.Covert, 340, 0.00, 0.25, false),
            new("4★ Wish", "The Catch (R5)", CaseItemRarity.Classified, 88, 0.00, 0.35, false),
            new("4★ Wish", "Sacrificial Sword", CaseItemRarity.Classified, 74, 0.00, 0.38, false),
            new("4★ Wish", "Favonius Lance", CaseItemRarity.Classified, 68, 0.00, 0.38, false),
            new("4★ Wish", "Widsith Catalyst", CaseItemRarity.Classified, 79, 0.00, 0.36, false),
            new("4★ Wish", "Serpent Spine", CaseItemRarity.Restricted, 19.5, 0.00, 0.50, false),
            new("4★ Wish", "Stringless Bow", CaseItemRarity.Restricted, 17.0, 0.00, 0.52, false),
            new("4★ Wish", "Dragon's Bane", CaseItemRarity.Restricted, 15.8, 0.00, 0.55, false),
            new("3★ Wish", "Thrilling Tales of Dragon Slayers", CaseItemRarity.MilSpec, 2.4, 0.00, 0.80, false),
            new("3★ Wish", "Harbinger of Dawn", CaseItemRarity.MilSpec, 2.1, 0.00, 0.82, false),
            new("3★ Wish", "Debate Club", CaseItemRarity.MilSpec, 1.35, 0.00, 0.90, false),
            new("3★ Wish", "Cool Steel", CaseItemRarity.MilSpec, 1.50, 0.00, 0.88, false)
        ]),

        // 10. Swiss Horology Vault (Ultra High-Roller Luxury Watches — $4,250 · Extra Rare Odds!)
        new("luxury_watches", "Swiss Horology Vault (Watches)", "Patek Grandmaster Chime · Richard Mille · AP Royal Oak · Rolex Daytona Rainbow", 4250.00, false,
        [
            new("★ Timepiece", "Patek Philippe Grandmaster Chime", CaseItemRarity.ExceedinglyRare, 427500, 0.00, 0.08, false),
            new("★ Timepiece", "Richard Mille RM 65-01 Split-Seconds", CaseItemRarity.ExceedinglyRare, 360000, 0.00, 0.10, false),
            new("★ Timepiece", "Audemars Piguet Royal Oak Openworked", CaseItemRarity.ExceedinglyRare, 337500, 0.00, 0.10, false),
            new("★ Timepiece", "Rolex Cosmograph Daytona Rainbow", CaseItemRarity.ExceedinglyRare, 382500, 0.00, 0.08, false),
            new("★ Timepiece", "Jacob & Co. Astronomia Tourbillon", CaseItemRarity.ExceedinglyRare, 315000, 0.00, 0.12, false),
            new("Watch", "Patek Philippe Nautilus 5711 Tiffany", CaseItemRarity.Covert, 66000, 0.00, 0.20, false),
            new("Watch", "Rolex Day-Date 40 Platinum Ice Blue", CaseItemRarity.Covert, 54000, 0.00, 0.22, false),
            new("Watch", "Vacheron Constantin Overseas Tourbillon", CaseItemRarity.Covert, 58500, 0.00, 0.22, false),
            new("Watch", "A. Lange & Söhne Datograph", CaseItemRarity.Covert, 51000, 0.00, 0.24, false),
            new("Watch", "Rolex GMT-Master II Pepsi", CaseItemRarity.Classified, 14700, 0.00, 0.35, false),
            new("Watch", "Rolex Submariner Hulk", CaseItemRarity.Classified, 13800, 0.00, 0.35, false),
            new("Watch", "Omega Speedmaster Snoopy", CaseItemRarity.Classified, 12600, 0.00, 0.38, false),
            new("Watch", "Cartier Santos Skeleton", CaseItemRarity.Classified, 13350, 0.00, 0.36, false),
            new("Watch", "Tudor Black Bay 58", CaseItemRarity.Restricted, 3600, 0.00, 0.50, false),
            new("Watch", "Grand Seiko Snowflake", CaseItemRarity.Restricted, 4425, 0.00, 0.48, false),
            new("Watch", "IWC Big Pilot", CaseItemRarity.Restricted, 4800, 0.00, 0.48, false),
            new("Watch", "TAG Heuer Monaco Gulf", CaseItemRarity.Restricted, 3975, 0.00, 0.50, false),
            new("Watch", "Tissot PRX Powermatic 80", CaseItemRarity.MilSpec, 870, 0.00, 0.78, false),
            new("Watch", "Seiko 5 Sports GMT", CaseItemRarity.MilSpec, 720, 0.00, 0.80, false),
            new("Watch", "G-Shock CasiOak Metal", CaseItemRarity.MilSpec, 630, 0.00, 0.82, false),
            new("Watch", "Casio F-91W (God Tier Classic)", CaseItemRarity.MilSpec, 540, 0.00, 0.88, false)
        ], RareOddsScale: 0.42)
    ];
}
