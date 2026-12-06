using System.Text.Json;
using PoE2Companion.Core.Models;

namespace PoE2Companion.Core.Services;

/// <summary>
/// Clean-room CS:GO / CS2 Case Opening Simulator engine with authentic drop odds,
/// float/wear calculation, StatTrak™ rolls, and horizontal roulette reel generation.
/// </summary>
public sealed class CaseSimulatorService
{
    public const int ReelLength = 56;
    public const int WinnerReelIndex = 45;
    public const int CurrentEconomyResetVersion = 2;

    // Tightened drop probabilities (rare items are rarer, boosted by Memory Game Luck Boost)
    public const double ProbGold = 0.0018;       // 0.18%  (1 in 555)
    public const double ProbCovert = 0.0048;     // 0.48%  (1 in 208)
    public const double ProbClassified = 0.0240; // 2.40%  (1 in 42)
    public const double ProbRestricted = 0.1350; // 13.50% (1 in 7.4)
    // Remaining 83.44% = Mil-Spec

    public static IReadOnlyList<CaseDefinition> AllCases { get; } = CaseCatalogExpansion.BuildExpandedCases(BuildCases());
    public static CaseDefinition OmniverseVaultCase { get; } = CaseCatalogExpansion.BuildOmniverseAllInOneCase(AllCases);

    public static IReadOnlyList<(string Badge, string MultText, string OddsText, string ColorHex)> VariantCatalogDisplay { get; } =
    [
        ("✦ GLITTER", "1.8×", "2.90%", "#FDA4AF"),
        ("✨ SHINY", "2.4×", "1.85%", "#38BDF8"),
        ("🥈 FOIL", "3.2×", "1.15%", "#E2E8F0"),
        ("🦪 PEARL", "4.2×", "0.70%", "#C4B5FD"),
        ("🧊 BLACK ICE", "5.0×", "0.52%", "#38E8FF"),
        ("🔥 MAGMA", "5.5×", "0.40%", "#FB7045"),
        ("🌈 HOLO", "6.0×", "0.38%", "#F472B6"),
        ("❄ FROSTBURN", "7.0×", "0.30%", "#7DD3FC"),
        ("✴ FRACTURED", "8.0×", "0.20%", "#CBD5E1"),
        ("☠ DESECRATED", "10.0×", "0.12%", "#A3E635"),
        ("✨ ENLIGHTENED", "12.0×", "0.07%", "#FDE68A"),
        ("🌀 VOID", "20.0×", "0.04%", "#A78BFA"),
        ("⚡ METABREAK", "18.0×", "0.04%", "#FF1E56"),
        ("🌑 DARK", "30.0×", "0.025%", "#64748B"),
        ("▧ GLITCH", "50.0×", "0.012%", "#00F5D4"),
        ("👑 OMNIPOTENT", "100×", "0.0005%", "#FFF1A8"),
        ("🌟 MYTHIC", "150×", "0.00035%", "#FF7AF5"),
        ("🔥 PRIMORDIAL", "250×", "0.00020%", "#FF5722"),
        ("👑 ONE ABOVE ALL", "500×", "0.00010%", "#FFFBEB"),
        ("💀 IMAGINEDYING", "1,000×", "0.00004%", "#FF0055"),
        ("🌌 GALAXY", "1,500×", "0.000018%", "#B983FF")
    ];

    private static readonly JsonSerializerOptions StateJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string GetDefaultStateFilePath()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PoE2Companion");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "case_sim_state.json");
    }

    public const double DefaultStartingWalletUsd = 500.0;

    public static CaseSimPersistentState LoadPersistentState(string? filePath = null)
    {
        var path = filePath ?? GetDefaultStateFilePath();
        try
        {
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<CaseSimPersistentState>(json, StateJsonOptions);
                if (loaded is not null)
                {
                    return loaded with
                    {
                        Inventory = loaded.Inventory ?? [],
                        WalletBalanceUsd = loaded.WalletBalanceUsd ?? DefaultStartingWalletUsd
                    };
                }
            }
        }
        catch
        {
            // Fall back to fresh state if corrupted
        }

        return new CaseSimPersistentState(0, 0, 0, 0, null, [], DefaultStartingWalletUsd, null, CurrentEconomyResetVersion);
    }

    public static void SavePersistentState(CaseSimPersistentState state, string? filePath = null)
    {
        var path = filePath ?? GetDefaultStateFilePath();
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);

            var tmpPath = path + ".tmp";
            File.WriteAllText(tmpPath, JsonSerializer.Serialize(state, StateJsonOptions));
            File.Move(tmpPath, path, overwrite: true);
        }
        catch
        {
            // Non-fatal persistence error
        }
    }

    public CaseItemRarity RollRarity(Random rng, double luckMultiplier = 1.0)
    {
        double mult = Math.Clamp(luckMultiplier, 1.0, 4.0);
        double r = rng.NextDouble();
        double pGold = ProbGold * mult;
        double pCovert = ProbCovert * mult;
        double pClass = ProbClassified * Math.Min(mult, 2.2);
        double pRest = ProbRestricted * Math.Min(mult, 1.4);

        if (r < pGold) return CaseItemRarity.ExceedinglyRare;
        if (r < pGold + pCovert) return CaseItemRarity.Covert;
        if (r < pGold + pCovert + pClass) return CaseItemRarity.Classified;
        if (r < pGold + pCovert + pClass + pRest) return CaseItemRarity.Restricted;
        return CaseItemRarity.MilSpec;
    }

    // Base odds are before title/luck bonuses. Galaxy is the absolute rarest at 1 in 5,555,555.
    public const double ProbGalaxy = 0.00000018;
    public const double ProbImagineDying = 0.0000004;
    public const double ProbOneAboveAll = 0.0000010;
    public const double ProbPrimordial = 0.0000020;
    public const double ProbMythic = 0.0000035;
    public const double ProbOmnipotent = 0.000005;
    public const double ProbGlitch = 0.00012;
    public const double ProbDark = 0.00025;
    public const double ProbVoid = 0.0004;
    public const double ProbMetaBreak = 0.0004;   // 0.04% (1 in 2,500) — 18.0x value
    public const double ProbEnlightened = 0.0007;
    public const double ProbDesecrated = 0.0012;
    public const double ProbFractured = 0.0020;
    public const double ProbFrostburn = 0.0030;
    public const double ProbHolographic = 0.0038; // 0.38% (1 in 263)   — 6.0x value
    public const double ProbMagma = 0.0040;
    public const double ProbBlackIce = 0.0052;    // 0.52% (1 in 192)   — 5.0x value
    public const double ProbPearlescent = 0.0070; // 0.70% (1 in 143)   — 4.2x value
    public const double ProbFoil = 0.0115;        // 1.15% (1 in 87)    — 3.2x value
    public const double ProbShiny = 0.0185;       // 1.85% (1 in 54)    — 2.4x value
    public const double ProbGlitter = 0.0290;     // 2.90% (1 in 34)    — 1.8x value

    public static IReadOnlyList<ProfileTitleDefinition> AllPrestigeTitles { get; } =
    [
        new("exile", "⚔ Exile of Wraeclast", 0, "#94A3B8", "Starter title for every wanderer stepping onto the beach."),
        new("flipper", "💎 Divine Syndicate Broker 💎", 2_500, "#4ADE80", "Controls the Chaos-to-Divine spread across every league."),
        new("high_roller", "🔥 Vaal Double-Corruptor 🔥", 15_000, "#60A5FA", "Slams Vaal Orbs on Mirrors without flinching."),
        new("black_ice_king", "🧊 GLACIER BLACK ICE LORD 🧊", 50_000, "#38E8FF", "Forged in permafrost — commands the crystalline Black Ice aura."),
        new("mirror_hunter", "🪞 PHANTOM MIRROR HARVESTER 🪞", 125_000, "#C084FC", "Haunts every reliquary until the Mirror of Kalandra drops."),
        new("supercar_tycoon", "🏎 APEX HYPERCAR EMPEROR 🏎", 350_000, "#F59E0B", "Private underground hangar filled with Bugattis & Koenigseggs."),
        new("wraeclast_baron", "👑 CELESTIAL ATLAS TYCOON 👑", 1_500_000, "#F97316", "Owns the entire economy — glowing solar flare aura."),
        new("holo_overlord", "🌈 PRISMATIC HOLO OVERLORD 🌈", 7_500_000, "#F472B6", "Radiates hyper-saturated holographic neon spectrum energy."),
        new("mirror_sovereign", "👑✨ SOVEREIGN OF THE ETERNAL MIRROR ✨👑", 100_000_000, "#FFD700", "Divine gilded crown aura — pinnacle of Wraeclast wealth."),
        new("metabreaker", "⚡🔥 METABREAKER: REALITY SHATTERER 🔥⚡", 250_000_000, "#FF1E56", "Animated crimson & cyan wings, chromatic overload & apex prestige!"),
        // 7 Transcendent Ultra-Prestige Titles BEYOND MetaBreaker (Crazy Multi-Wing + Chromatic Vortex Auras!)
        new("void_emperor", "🌌⚡ VOID EMPEROR: SINGULARITY ⚡🌌", 500_000_000, "#A855F7", "TRANSCENDENT — Collapsing event-horizon vortex, dual violet plasma wings & +150% variant odds!"),
        new("chronos_architect", "⏳✨ CHRONOS ARCHITECT: TIME BREAKER ✨⏳", 1_000_000_000, "#38BDF8", "TRANSCENDENT — Rotating astral clockwork halo, temporal wings & +185% variant odds!"),
        new("celestial_seraph", "👼🔥 CELESTIAL SERAPHIM: SIX-WINGED 🔥👼", 2_500_000_000, "#FDE047", "TRANSCENDENT — Blazing six-wing solar seraphim aura & +220% variant odds!"),
        new("hypernova_titan", "☄️💥 HYPERNOVA TITAN: STAR DEVOURER 💥☄️", 5_000_000_000, "#FB7185", "TRANSCENDENT — Supernova shockwave rings, crimson starfire wings & +260% variant odds!"),
        new("quantum_phantom", "💠🌀 QUANTUM PHANTOM: MULTIVERSE KING 🌀💠", 10_000_000_000, "#2DD4BF", "TRANSCENDENT — Phase-shifting quantum prism aura, emerald-cyan wings & +300% variant odds!"),
        new("omega_leviathan", "🐉⚡ OMEGA LEVIATHAN: ABYSSAL GOD ⚡🐉", 25_000_000_000, "#F97316", "TRANSCENDENT — Molten dragonfire storm, double-helical wings & +350% variant odds!"),
        new("eternity_absolute", "👑🌌∞ ABSOLUTE ETERNITY: BEYOND REALITY ∞🌌👑", 100_000_000_000, "#FFFFFF", "Prismatic reality-bending cosmos aura, white-gold wings & +400% variant odds!"),
        // 5 Mythic High-Roller Trillionaire Titles
        new("astral_overgod", "🌠👑 ASTRAL OVERGOD: COSMOS SOVEREIGN 👑🌠", 250_000_000_000, "#38E8FF", "HIGH-ROLLER — Astral hyper-wings, cosmic nebula aura & +450% variant odds!"),
        new("genesis_prime", "⚡🌌 GENESIS PRIME: ORIGIN OF LOOT 🌌⚡", 500_000_000_000, "#F472B6", "HIGH-ROLLER — Primordial plasma wings, creation burst aura & +500% variant odds!"),
        new("mythic_paragon", "💎🔥 MYTHIC TRILLIONAIRE: PARAGON OF GREED 🔥💎", 1_000_000_000_000, "#FFD700", "TRILLIONAIRE — Pure 24K liquid-gold wings, sovereign aura & +560% variant odds!"),
        new("dimension_eater", "🌀👁 DIMENSION EATER: BEYOND INFINITY 👁🌀", 5_000_000_000_000, "#A855F7", "TRILLIONAIRE — Rift-tearing abyssal wings, singularity halo & +625% variant odds!"),
        new("the_one_above", "👑⚡∞ THE ONE ABOVE ALL: SUPREME ARCHITECT ∞⚡👑", 25_000_000_000_000, "#FFFFFF", "ABSOLUTE APEX — Omnipotent radiant wings, supreme cosmic halo & +700% variant odds!"),
        new("cosmic_overlord", "🌠 COSMIC OVERLORD: STARFORGER 🌠", 50_000_000_000_000, "#67E8F9", "Forges constellations into a living crown. +750% variant odds!"),
        new("infinite_archon", "♾️ INFINITE ARCHON: TIMELESS SOVEREIGN ♾️", 100_000_000_000_000, "#A78BFA", "A clockwork halo folds through eternity. +800% variant odds!"),
        new("primordial_reaper", "🔥 PRIMORDIAL REAPER: FIRST FLAME 🔥", 250_000_000_000_000, "#FB7185", "Ancient starfire trails from a blazing mantle. +850% variant odds!"),
        new("paradox_crown", "🌀 PARADOX CROWN: REALITY UNBOUND 🌀", 500_000_000_000_000, "#2DD4BF", "Mirrored timelines orbit a fractured crown. +900% variant odds!"),
        new("voidstar_eternal", "🌌 VOIDSTAR ETERNAL: NIGHT INFINITE 🌌", 1_000_000_000_000_000, "#C084FC", "A radiant singularity eclipses the title frame. +950% variant odds!"),
        new("worlds_unmade", "💫 WORLDS UNMADE: MULTIVERSE END 💫", 2_500_000_000_000_000, "#FACC15", "A cascade of collapsing worlds follows your name. +1000% variant odds!"),
        new("omni_finality", "👑∞ OMNIPOTENT FINALITY: LAST LIGHT ∞👑", 5_000_000_000_000_000, "#FFFFFF", "The final crown beyond every known tier. +1100% variant odds!"),
        // 30 Ultra-Endgame Godly Titles ($15Q -> $100 No)
        new("god_01", "⚡🔥 THUNDERBORN SOVEREIGN 🔥⚡", 1.5e16, "#38BDF8", "GODLY TIER I — Crackling sky-fire & storm wings. +1200% variant odds!"),
        new("god_02", "🌋👑 MAGMA TITAN OF THE CORE 👑🌋", 4.0e16, "#FB7045", "GODLY TIER II — Erupting planetary flame mantle. +1300% variant odds!"),
        new("god_03", "❄️⚡ ABSOLUTE ZERO EMPEROR ⚡❄️", 1.0e17, "#67E8F9", "GODLY TIER III — Shatters galaxies in eternal permafrost. +1400% variant odds!"),
        new("god_04", "🌌🔥 ECLIPSE HARBINGER 🔥🌌", 2.5e17, "#C084FC", "GODLY TIER IV — Swallows twin suns behind a violet halo. +1500% variant odds!"),
        new("god_05", "⚔️⚡ VALKYRIE OVERLORD ⚡⚔️", 6.0e17, "#FDE047", "GODLY TIER V — Golden seraphic wings & thunder strikes. +1650% variant odds!"),
        new("god_06", "🩸👑 CRIMSON ABYSS MONARCH 👑🩸", 1.5e18, "#FF1E56", "GODLY TIER VI — Crimson plasma storm & blood-moon crown. +1800% variant odds!"),
        new("god_07", "💎🌌 DIAMOND NEBULA DEITY 🌌💎", 4.0e18, "#38E8FF", "GODLY TIER VII — Crystallized starlight wings & prism flares. +1950% variant odds!"),
        new("god_08", "🐉🔥 CELESTIAL WYRM EMPEROR 🔥🐉", 1.0e19, "#F97316", "GODLY TIER VIII — Ancient dragonfire inferno & twin wings. +2100% variant odds!"),
        new("god_09", "⏳⚡ ETERNITY WEAVER ⚡⏳", 2.5e19, "#A78BFA", "GODLY TIER IX — Rewrites every spin across all timelines. +2250% variant odds!"),
        new("god_10", "🌠👑 STARLIGHT ASCENDANT 👑🌠", 6.0e19, "#F472B6", "GODLY TIER X — Radiant supernova wings & cosmic sparks. +2400% variant odds!"),
        new("god_11", "🌀🔥 RIFT DEVOURER PRIME 🔥🌀", 1.5e20, "#2DD4BF", "GODLY TIER XI — Tears open dimensional vaults at will. +2600% variant odds!"),
        new("god_12", "⚡👑 STORMFORGED ARCHON 👑⚡", 4.0e20, "#60A5FA", "GODLY TIER XII — Endless chain-lightning corona. +2800% variant odds!"),
        new("god_13", "🔥💀 HELLFIRE SERAPHIM 💀🔥", 1.0e21, "#EF4444", "GODLY TIER XIII — Blazing underworld wings & ember storm. +3000% variant odds!"),
        new("god_14", "🌈⚡ PRISMATIC GOD-EMPEROR ⚡🌈", 2.5e21, "#E879F9", "GODLY TIER XIV — Full-spectrum chromatic overdrive. +3200% variant odds!"),
        new("god_15", "👑🌌 GALACTIC SINGULARITY 🌌👑", 6.0e21, "#FACC15", "GODLY TIER XV — Gravity bends around your nameplate. +3400% variant odds!"),
        new("god_16", "☄️🔥 COMET SOVEREIGN 🔥☄️", 1.5e22, "#FB923C", "GODLY TIER XVI — Impact-crater flames & solar flares. +3600% variant odds!"),
        new("god_17", "💠⚡ QUANTUM DEMIURGE ⚡💠", 4.0e22, "#22D3EE", "GODLY TIER XVII — Exists in every jackpot simultaneously. +3800% variant odds!"),
        new("god_18", "🌑👑 SHADOW OF CREATION 👑🌑", 1.0e23, "#94A3B8", "GODLY TIER XVIII — Dark-matter wings & void lightning. +4000% variant odds!"),
        new("god_19", "✨🔥 SOLARIS IMMORTALIS 🔥✨", 2.5e23, "#FDE68A", "GODLY TIER XIX — Blinding twin-star aureole. +4200% variant odds!"),
        new("god_20", "⚡🌌 THUNDER OF THE COSMOS 🌌⚡", 6.0e23, "#818CF8", "GODLY TIER XX — Multi-bolt celestial thunderhead. +4400% variant odds!"),
        new("god_21", "🔥👑 PRIMORDIAL FLAME LORD 👑🔥", 1.5e24, "#FF5722", "GODLY TIER XXI — First Fire that ignited the universe. +4600% variant odds!"),
        new("god_22", "🌟⚡ MYTHIC HYPER-SOVEREIGN ⚡🌟", 4.0e24, "#FF7AF5", "GODLY TIER XXII — Mythic radiance beyond mortal comprehension. +4800% variant odds!"),
        new("god_23", "🌀👑 OMNIVERSAL ARCHITECT 👑🌀", 1.0e25, "#34D399", "GODLY TIER XXIII — Builds entire multiverses for loot. +5000% variant odds!"),
        new("god_24", "⚡🔥 APOCALYPSE SERAPH 🔥⚡", 3.0e25, "#F43F5E", "GODLY TIER XXIV — Six-winged cataclysmic storm aura. +5200% variant odds!"),
        new("god_25", "💎👑 INFINITE TREASURY GOD 👑💎", 1.0e26, "#FFD700", "GODLY TIER XXV — Infinite liquid-gold vortex. +5400% variant odds!"),
        new("god_26", "🌌⚡ BEYOND THE EVENT HORIZON ⚡🌌", 3.0e26, "#A855F7", "GODLY TIER XXVI — Pure singularity halo & cosmic lightning. +5600% variant odds!"),
        new("god_27", "🔥👑 ALPHA & OMEGA INCARNATE 👑🔥", 1.0e27, "#FB7185", "GODLY TIER XXVII — Beginning and end of every case. +5800% variant odds!"),
        new("god_28", "☀️👑 RADIANT ONE ABOVE ALL 👑☀️", 5.0e27, "#FFFBEB", "GODLY TIER XXVIII — Blinding supreme creator radiance. +6000% variant odds!"),
        new("god_29", "💀⚡ IMAGINEDYING ASCENDED ⚡💀", 2.5e28, "#FF0055", "GODLY TIER XXIX — Reality-shattering crimson-void storm. +6250% variant odds!"),
        new("god_30", "👑💀∞ THE UNDISPUTED ABSOLUTE ∞💀👑", 1.0e29, "#FFFFFF", "ULTIMATE APEX — Max wings, fire, lightning & +6500% variant odds!"),
        // 10 Insane Over-The-Top DIAMOND-ONLY Titles (Rainbow Text & Borders + Glitch + Shake + Wings + Fire + Lightning!)
        new("dia_01", "💎🌈 PRISM GLITCH OVERLORD 🌈💎", 0, "#38E8FF", "DIAMOND EXCLUSIVE — Rainbow text & border, glitch ghosting, tremor shake, fire & lightning! +7000% variant odds!", DiamondPrice: 5),
        new("dia_02", "⚡💎 CHROMATIC SINGULARITY GOD 💎⚡", 0, "#FF7AF5", "DIAMOND EXCLUSIVE — Hyper-chromatic glitch overload & reality quake! +7800% variant odds!", DiamondPrice: 10),
        new("dia_03", "🔥💎 RAINBOW SERAPHIM INCARNATE 💎🔥", 0, "#FACC15", "DIAMOND EXCLUSIVE — Full rainbow plasma wings, fire plumes & glitch storm! +8600% variant odds!", DiamondPrice: 15),
        new("dia_04", "🌀💎 CORRUPTED REALITY MONARCH 💎🌀", 0, "#00F5D4", "DIAMOND EXCLUSIVE — Fractured RGB glitch aura & continuous seismic shake! +9500% variant odds!", DiamondPrice: 22),
        new("dia_05", "👑💎 ASTRAL HYPER-DEITY 💎👑", 0, "#FFFFFF", "DIAMOND EXCLUSIVE — Blinding diamond-spectrum halo, lightning & rainbow fire! +10500% variant odds!", DiamondPrice: 30),
        new("dia_06", "💀💎 GLITCHED OMNIVERSE REAPER 💎💀", 0, "#FF0055", "DIAMOND EXCLUSIVE — Reality-breaking glitch tremor & crimson-rainbow storm! +11500% variant odds!", DiamondPrice: 40),
        new("dia_07", "🌌💎 INFINITE DIMENSION BREAKER 💎🌌", 0, "#A855F7", "DIAMOND EXCLUSIVE — Collapsing rainbow cosmos & thunderous wing aura! +12500% variant odds!", DiamondPrice: 55),
        new("dia_08", "☄️💎 SUPERNOVA GLITCH ARCHITECT 💎☄️", 0, "#FB7185", "DIAMOND EXCLUSIVE — Unstable rainbow core, dual-bolt lightning & glitch! +13500% variant odds!", DiamondPrice: 70),
        new("dia_09", "☀️💎 SUPREME DIAMOND ONE ABOVE ALL 💎☀️", 0, "#FFFBEB", "DIAMOND EXCLUSIVE — Absolute transcendent rainbow-glitch radiance! +14250% variant odds!", DiamondPrice: 85),
        new("dia_10", "👑💎💀∞ BEYOND IMAGINEDYING ∞💀💎👑", 0, "#FFFFFF", "ULTIMATE 100-DIAMOND APEX — Every effect maxed: Rainbow, Glitch, Shake, Wings, Fire & Lightning! +15000% variant odds!", DiamondPrice: 100),
        // 30 NEW Winged-God titles: wings, halos, fire, lightning, rainbow, glitch & more (22 money + 8 diamond)
        new("wing_01", "🪽⚡ STORMWING HERALD ⚡🪽", 5e29, "#7DD3FC", "WINGED GOD — Twin storm-wings crackle with chain lightning. +6700% variant odds!"),
        new("wing_02", "🔥🪽 PHOENIX REBORN SOVEREIGN 🪽🔥", 2e30, "#FB923C", "WINGED GOD — Burns, falls, rises again — wings of living flame. +6850% variant odds!"),
        new("wing_03", "❄️🪽 FROSTWING ARCHANGEL 🪽❄️", 8e30, "#A5F3FC", "WINGED GOD — Glacial feathers shed glittering ice across the screen. +7000% variant odds!"),
        new("wing_04", "🌑🪽 NIGHTFEATHER ECLIPSE LORD 🪽🌑", 3e31, "#A78BFA", "WINGED GOD — Swallows the sun beneath wings of pure night. +7150% variant odds!"),
        new("wing_05", "✨🪽 GILDED HALO SERAPH 🪽✨", 1e32, "#FDE047", "WINGED GOD — A blazing golden halo crowns triple-layered wings. +7300% variant odds!"),
        new("wing_06", "🌈🪽 PRISMWING DEITY 🪽🌈", 4e32, "#F472B6", "WINGED GOD — Every feather refracts the full rainbow spectrum. +7450% variant odds!"),
        new("wing_07", "💀🪽 RAVEN KING OF THE VOID 🪽💀", 1.5e33, "#C084FC", "WINGED GOD — Void-black wings trailing orbiting dark stars. +7600% variant odds!"),
        new("wing_08", "🐉🪽 WYRMWING DRAGON EMPEROR 🪽🐉", 6e33, "#F97316", "WINGED GOD — Dragonfire embers pour off colossal leathery wings. +7750% variant odds!"),
        new("wing_09", "🌩🪽 THUNDERBIRD OVERLORD 🪽🌩", 2.5e34, "#60A5FA", "WINGED GOD — Every wingbeat calls down a sky-splitting thunderbolt. +7900% variant odds!"),
        new("wing_10", "💠🪽 QUANTUM ANGEL OF ERRORS 🪽💠", 1e35, "#22D3EE", "WINGED GOD — Glitching rainbow wings that exist in two places at once. +8050% variant odds!"),
        new("wing_11", "☀️🪽 SOLAR WINGED SOVEREIGN 🪽☀️", 4e35, "#FBBF24", "WINGED GOD — Radiant sunbeams burst from wings of molten gold. +8200% variant odds!"),
        new("wing_12", "🩸🪽 BLOOD MOON ARCHANGEL 🪽🩸", 1.5e36, "#F43F5E", "WINGED GOD — Crimson wings beneath a bleeding moon of shadow. +8350% variant odds!"),
        new("wing_13", "🌠🪽 STARFALL VALKYRIE QUEEN 🪽🌠", 6e36, "#E879F9", "WINGED GOD — Rides a rain of falling stars on shimmering wings. +8500% variant odds!"),
        new("wing_14", "⚔️🪽 WARWING CELESTIAL BLADE 🪽⚔️", 2.5e37, "#FACC15", "WINGED GOD — Wings of living blades fanning blinding light rays. +8650% variant odds!"),
        new("wing_15", "🌌🪽 GALAXYWING DEMIURGE 🪽🌌", 1e38, "#818CF8", "WINGED GOD — Entire galaxies orbit the beat of its wings. +8800% variant odds!"),
        new("wing_16", "💎🪽 DIAMOND FEATHER EMPEROR 🪽💎", 4e38, "#67E8F9", "WINGED GOD — Flawless crystal feathers throw prism sparks everywhere. +8950% variant odds!"),
        new("wing_17", "🌀🪽 RIFTWING DIMENSION GOD 🪽🌀", 1.5e39, "#2DD4BF", "WINGED GOD — Tears the fabric of reality with every flap. +9100% variant odds!"),
        new("wing_18", "🔥⚡ INFERNO THUNDER SERAPH ⚡🔥", 6e39, "#FB7185", "WINGED GOD — Fire AND lightning wreathe a six-winged storm. +9250% variant odds!"),
        new("wing_19", "👁🪽 ALL-SEEING ARCHANGEL OF ETERNITY 🪽👁", 2.5e40, "#FEF08A", "WINGED GOD — A thousand-eyed halo watches over endless time. +9400% variant odds!"),
        new("wing_20", "🌟🪽 SUPERNOVA WINGED TITAN 🪽🌟", 1e41, "#FDBA74", "WINGED GOD — A dying star explodes out of its wings — in rainbow. +9550% variant odds!"),
        new("wing_21", "♾️🪽 INFINITE FEATHER OMNIARCH 🪽♾️", 5e42, "#FFFFFF", "WINGED GOD — Wings with no end, a halo with no beginning. +9700% variant odds!"),
        new("wing_22", "👑🪽 THE WINGED ABSOLUTE: GOD OF ALL SKIES 🪽👑", 5e44, "#FFFFFF", "WINGED GOD — The final form: halo, fire, lightning, rays and wings without limit. +9850% variant odds!"),
        new("wingd_1", "💎🪽 RAINBOW STORMWING MESSIAH 🪽💎", 0, "#38E8FF", "DIAMOND WINGED GOD — Maximum flair: wings, halo, fire, lightning, rainbow, glitch & tremor! +15500% variant odds!", DiamondPrice: 120),
        new("wingd_2", "💎⚡ CHROMATIC THUNDER ARCHANGEL ⚡💎", 0, "#FF7AF5", "DIAMOND WINGED GOD — Maximum flair: wings, halo, fire, lightning, rainbow, glitch & tremor! +16800% variant odds!", DiamondPrice: 150),
        new("wingd_3", "💎🔥 PHOENIX PRISM IMMORTAL 🔥💎", 0, "#FACC15", "DIAMOND WINGED GOD — Maximum flair: wings, halo, fire, lightning, rainbow, glitch & tremor! +18300% variant odds!", DiamondPrice: 190),
        new("wingd_4", "💎🌀 GLITCHWING REALITY HERETIC 🌀💎", 0, "#00F5D4", "DIAMOND WINGED GOD — Maximum flair: wings, halo, fire, lightning, rainbow, glitch & tremor! +20000% variant odds!", DiamondPrice: 240),
        new("wingd_5", "💎👁 HALO OF A THOUSAND SUNS 👁💎", 0, "#FFFBEB", "DIAMOND WINGED GOD — Maximum flair: wings, halo, fire, lightning, rainbow, glitch & tremor! +21900% variant odds!", DiamondPrice: 300),
        new("wingd_6", "💎💀 SERAPH OF THE BROKEN SKY 💀💎", 0, "#FF0055", "DIAMOND WINGED GOD — Maximum flair: wings, halo, fire, lightning, rainbow, glitch & tremor! +24000% variant odds!", DiamondPrice: 380),
        new("wingd_7", "💎🌌 COSMIC SIX-WINGED GOD-KING 🌌💎", 0, "#A855F7", "DIAMOND WINGED GOD — Maximum flair: wings, halo, fire, lightning, rainbow, glitch & tremor! +26300% variant odds!", DiamondPrice: 480),
        new("wingd_8", "💎👑 DIAMOND GOD WITH WINGS: BEYOND ALL 👑💎", 0, "#FFFFFF", "DIAMOND WINGED GOD — Maximum flair: wings, halo, fire, lightning, rainbow, glitch & tremor! +28800% variant odds!", DiamondPrice: 600),
        // 24 Iconic 1:1 MW2 Calling Card Titles (Animated 1:1 Callsign Art + Sheen!)
        new("mw2_heartbreaker", "Heartbreaker", 250_000, "#F472B6", "MW2 CALLING CARD — Animated 1:1 Heartbreaker banner. +15% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_heartbreaker.png"),
        new("mw2_pineapple", "Pineapple Express", 500_000, "#4ADE80", "MW2 CALLING CARD — Animated 1:1 Pineapple Express banner. +20% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_pineapple.png"),
        new("mw2_living_dead", "Living Dead", 1_000_000, "#F87171", "MW2 CALLING CARD — Animated 1:1 Living Dead banner. +25% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_living_dead.png"),
        new("mw2_juggernaut", "Juggernaut", 2_500_000, "#EF4444", "MW2 CALLING CARD — Animated 1:1 Juggernaut banner. +35% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_juggernaut.png"),
        new("mw2_cloak_dagger", "Cloak and Dagger", 5_000_000, "#38BDF8", "MW2 CALLING CARD — Animated 1:1 Cloak and Dagger banner. +45% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_cloak_dagger.png"),
        new("mw2_double_down", "Double Down", 10_000_000, "#4ADE80", "MW2 CALLING CARD — Animated 1:1 Double Down casino banner. +55% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_double_down.png"),
        new("mw2_pro_gambler", "Pro Gambler", 25_000_000, "#4ADE80", "MW2 CALLING CARD — Animated 1:1 Pro Gambler banner. +65% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_pro_gambler.png"),
        new("mw2_lucky_7", "Lucky 7", 50_000_000, "#86EFAC", "MW2 CALLING CARD — Animated 1:1 Lucky 7 banner. +75% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_lucky_7.png"),
        new("mw2_domino_effect", "The Domino Effect", 100_000_000, "#34D399", "MW2 CALLING CARD — Animated 1:1 Domino Effect banner. +85% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_domino_effect.png"),
        new("mw2_so_baked", "So Baked", 250_000_000, "#FACC15", "MW2 CALLING CARD — Animated 1:1 So Baked banner. +100% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_so_baked.png"),
        new("mw2_noob_tuber", "Noob Tuber", 500_000_000, "#FB923C", "MW2 CALLING CARD — Animated 1:1 Noob Tuber banner. +120% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_noob_tuber.png"),
        new("mw2_joint_ops", "Joint Ops", 1_000_000_000, "#22C55E", "MW2 CALLING CARD — Iconic animated 1:1 Joint Ops banner. +140% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_joint_ops.png"),
        new("mw2_high_command", "High Command", 2_500_000_000, "#4ADE80", "MW2 CALLING CARD — Iconic animated 1:1 High Command banner. +165% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_high_command.png"),
        new("mw2_blunt_trauma", "Blunt Trauma", 5_000_000_000, "#86EFAC", "MW2 CALLING CARD — Iconic animated 1:1 Blunt Trauma banner. +190% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_blunt_trauma.png"),
        new("mw2_desert_eagle", "Desert Eagle", 10_000_000_000, "#FFD700", "MW2 CALLING CARD — Golden Skull animated 1:1 Desert Eagle banner. +220% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_desert_eagle.png"),
        new("mw2_spas12", "SPAS-12", 25_000_000_000, "#FFD700", "MW2 CALLING CARD — Golden Skull animated 1:1 SPAS-12 banner. +260% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_spas12.png"),
        new("mw2_rpg7", "RPG-7", 50_000_000_000, "#FACC15", "MW2 CALLING CARD — Golden Skull animated 1:1 RPG-7 banner. +300% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_rpg7.png"),
        new("mw2_predator", "Predator Missile", 100_000_000_000, "#F59E0B", "MW2 CALLING CARD — Golden Skull animated 1:1 Predator Missile banner. +350% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_predator.png"),
        new("mw2_harrier", "Harrier Strike", 250_000_000_000, "#FB923C", "MW2 CALLING CARD — Golden Skull animated 1:1 Harrier Strike banner. +400% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_harrier.png"),
        new("mw2_pave_low", "Pave Low", 500_000_000_000, "#F97316", "MW2 CALLING CARD — Golden Skull animated 1:1 Pave Low banner. +460% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_pave_low.png"),
        new("mw2_chopper_gunner", "Chopper Gunner", 1_000_000_000_000, "#FFD700", "MW2 CALLING CARD — Golden Skull animated 1:1 Chopper Gunner banner. +520% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_chopper_gunner.png"),
        new("mw2_ac130", "AC130", 5_000_000_000_000, "#FFD700", "MW2 CALLING CARD — Golden Skull animated 1:1 AC130 Above banner. +600% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_ac130.png"),
        new("mw2_omnipotent", "MW2 Omnipotent", 25_000_000_000_000, "#38E8FF", "MW2 CALLING CARD — Animated 1:1 Ghost Squad Omnipotent banner. +700% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_omnipotent.png"),
        new("mw2_the_legend", "The Legend", 100_000_000_000_000, "#FFFFFF", "MW2 CALLING CARD — Animated 1:1 The Legend prestige banner. +850% variant odds!", BannerImageUri: "pack://application:,,,/Assets/Callsigns/mw2_the_legend.png")
    ];

    public static IReadOnlyList<ProfileEmblemDefinition> AllEmblems { get; } =
    [
        new("emb_crosshair", "Red Crosshair", "pack://application:,,,/Assets/Emblems/emb_crosshair.png", 0, "#EF4444", "Starter tactical crosshair emblem."),
        new("emb_humvee", "Armored Humvee", "pack://application:,,,/Assets/Emblems/emb_humvee.png", 50_000, "#D6D3D1", "Classic MW2 armored convoy emblem."),
        new("emb_hyena", "Laughing Hyena", "pack://application:,,,/Assets/Emblems/emb_hyena.png", 100_000, "#A8A29E", "Fierce scavenger predator emblem."),
        new("emb_icecream", "Soft Serve Cone", "pack://application:,,,/Assets/Emblems/emb_icecream.png", 150_000, "#FDE68A", "Classic MW2 ice cream cone emblem."),
        new("emb_pyramid", "All-Seeing Pyramid", "pack://application:,,,/Assets/Emblems/emb_pyramid.png", 250_000, "#FACC15", "Illuminated golden pyramid emblem."),
        new("emb_king_gorilla", "King Kong", "pack://application:,,,/Assets/Emblems/emb_king_gorilla.png", 500_000, "#F59E0B", "Crowned silverback gorilla emblem."),
        new("emb_kitty", "Tactical Kitten", "pack://application:,,,/Assets/Emblems/emb_kitty.png", 750_000, "#CBD5E1", "Fan-favorite wide-eyed kitten emblem."),
        new("emb_gold_coin", "Golden Skull Coin", "pack://application:,,,/Assets/Emblems/emb_gold_coin.png", 1_000_000, "#FFD700", "24K embossed skull medallion."),
        new("emb_gold_skull", "Winged Gold Skull", "pack://application:,,,/Assets/Emblems/emb_gold_skull.png", 2_500_000, "#FFD700", "Iconic winged golden skull emblem."),
        new("emb_daisy", "White Daisy", "pack://application:,,,/Assets/Emblems/emb_daisy.png", 3_000_000, "#F8FAFC", "Peaceful daisy flower emblem."),
        new("emb_nuke", "Tactical Nuke", "pack://application:,,,/Assets/Emblems/emb_nuke.png", 5_000_000, "#FACC15", "25-Killstreak Tactical Nuke emblem!"),
        new("emb_blood_hand", "Bloody Handprint", "pack://application:,,,/Assets/Emblems/emb_blood_hand.png", 7_500_000, "#EF4444", "Crimson handprint emblem."),
        new("emb_rhino", "Armored Rhino", "pack://application:,,,/Assets/Emblems/emb_rhino.png", 10_000_000, "#94A3B8", "Charging rhinoceros emblem."),
        new("emb_shuriken", "Steel Shuriken", "pack://application:,,,/Assets/Emblems/emb_shuriken.png", 15_000_000, "#E2E8F0", "Ninja throwing star emblem."),
        new("emb_grim_skull", "Grim Reaper Skull", "pack://application:,,,/Assets/Emblems/emb_grim_skull.png", 25_000_000, "#CBD5E1", "Dark weathered skull emblem."),
        new("emb_tiger", "Bengal Tiger", "pack://application:,,,/Assets/Emblems/emb_tiger.png", 40_000_000, "#FB923C", "Fierce close-up tiger emblem."),
        new("emb_treasure", "Treasure Chest", "pack://application:,,,/Assets/Emblems/emb_treasure.png", 60_000_000, "#FACC15", "Overflowing gold treasure chest."),
        new("emb_pig", "War Pig", "pack://application:,,,/Assets/Emblems/emb_pig.png", 75_000_000, "#FDA4AF", "Classic cartoon War Pig emblem."),
        new("emb_leaf", "Joint Ops Leaf", "pack://application:,,,/Assets/Emblems/emb_leaf.png", 100_000_000, "#4ADE80", "Iconic MW2 green leaf emblem."),
        new("emb_xray_skull", "X-Ray Skull", "pack://application:,,,/Assets/Emblems/emb_xray_skull.png", 150_000_000, "#38BDF8", "Medical X-Ray skull scan emblem."),
        new("emb_biohazard_red", "Crimson Biohazard", "pack://application:,,,/Assets/Emblems/emb_biohazard_red.png", 250_000_000, "#EF4444", "Infected crimson biohazard emblem."),
        new("emb_bomb", "Cartoon Bomb", "pack://application:,,,/Assets/Emblems/emb_bomb.png", 400_000_000, "#F87171", "Smiling lit bomb emblem."),
        new("emb_knuckles", "Brass Knuckles", "pack://application:,,,/Assets/Emblems/emb_knuckles.png", 600_000_000, "#D6D3D1", "Heavy melee brass knuckles emblem."),
        new("emb_flame_skel", "Flaming Skeleton", "pack://application:,,,/Assets/Emblems/emb_flame_skel.png", 1_000_000_000, "#F97316", "Blazing fire skeleton emblem."),
        new("emb_samurai", "Oni Samurai", "pack://application:,,,/Assets/Emblems/emb_samurai.png", 2_500_000_000, "#EF4444", "Glowing-eyed samurai helmet emblem."),
        new("emb_lion_crest", "Royal Lion Crest", "pack://application:,,,/Assets/Emblems/emb_lion_crest.png", 5_000_000_000, "#FACC15", "Gilded royal lion emblem."),
        new("emb_red_skull", "Crimson Commander", "pack://application:,,,/Assets/Emblems/emb_red_skull.png", 10_000_000_000, "#EF4444", "Red skull badge emblem."),
        new("emb_frog", "Poison Dart Frog", "pack://application:,,,/Assets/Emblems/emb_frog.png", 25_000_000_000, "#4ADE80", "Vibrant jungle dart frog emblem."),
        new("emb_owl", "Golden Owl", "pack://application:,,,/Assets/Emblems/emb_owl.png", 50_000_000_000, "#A3E635", "Ornate nocturnal owl emblem."),
        new("emb_born_helmet", "Born to Kill", "pack://application:,,,/Assets/Emblems/emb_born_helmet.png", 100_000_000_000, "#84CC16", "Classic peace-sign combat helmet."),
        new("emb_eyeball", "Flying Eyeball", "pack://application:,,,/Assets/Emblems/emb_eyeball.png", 250_000_000_000, "#FACC15", "Winged lightning eyeball emblem."),
        new("emb_medkit", "Field Medkit", "pack://application:,,,/Assets/Emblems/emb_medkit.png", 500_000_000_000, "#4ADE80", "Combat medic supply kit emblem."),
        new("emb_riot_shield", "Riot Shield", "pack://application:,,,/Assets/Emblems/emb_riot_shield.png", 1_000_000_000_000, "#94A3B8", "Bullet-scarred Riot Shield emblem."),
        new("emb_smiley_akimbo", "Akimbo Smiley", "pack://application:,,,/Assets/Emblems/emb_smiley_akimbo.png", 5_000_000_000_000, "#FACC15", "Dual-wielding smiley face emblem."),
        new("emb_bear", "Roaring Grizzly", "pack://application:,,,/Assets/Emblems/emb_bear.png", 25_000_000_000_000, "#A8A29E", "Furious roaring bear emblem."),
        new("emb_biohazard_gold", "Infected Biohazard", "pack://application:,,,/Assets/Emblems/emb_biohazard_gold.png", 0, "#FACC15", "DIAMOND EMBLEM — Toxic gold biohazard.", DiamondPrice: 3),
        new("emb_lightbulb", "Mastermind Bulb", "pack://application:,,,/Assets/Emblems/emb_lightbulb.png", 0, "#FDE047", "DIAMOND EMBLEM — Glowing filament lightbulb.", DiamondPrice: 5),
        new("emb_burger_town", "Burger Town", "pack://application:,,,/Assets/Emblems/emb_burger_town.png", 0, "#38E8FF", "DIAMOND EMBLEM — Defend Burger Town, Ramirez!", DiamondPrice: 8)
    ];

    public static ProfileTitleDefinition GetAscensionTitle(int ascensionLevel) => ascensionLevel switch
    {
        <= 1 => new("asc_1", "✦ Ascendant I — Awakened ✦", 0, "#38BDF8", "Unlocked by completing Ascension Prestige #1 (+0.5× permanent luck)."),
        2 => new("asc_2", "✦ Ascendant II — Riftwalker ✦", 0, "#60A5FA", "Unlocked by completing Ascension Prestige #2 (+1.0× permanent luck)."),
        3 => new("asc_3", "✦ Ascendant III — Voidbreaker ✦", 0, "#A855F7", "Unlocked by completing Ascension Prestige #3 (+1.5× permanent luck)."),
        4 => new("asc_4", "✦ Ascendant IV — Starforged ✦", 0, "#C084FC", "Unlocked by completing Ascension Prestige #4 (+2.0× permanent luck)."),
        5 => new("asc_5", "🔥 Ascendant V — Eclipse Sovereign 🔥", 0, "#F97316", "Unlocked by completing Ascension Prestige #5 (+2.5× permanent luck)."),
        6 => new("asc_6", "🧊 Ascendant VI — Absolute Zero 🧊", 0, "#38E8FF", "Unlocked by completing Ascension Prestige #6 (+3.0× permanent luck)."),
        7 => new("asc_7", "🌈 Ascendant VII — Astral Architect 🌈", 0, "#F472B6", "Unlocked by completing Ascension Prestige #7 (+3.5× permanent luck)."),
        8 => new("asc_8", "👑 Ascendant VIII — Eternal Arbiter 👑", 0, "#FACC15", "Unlocked by completing Ascension Prestige #8 (+4.0× permanent luck)."),
        9 => new("asc_9", "⚡ Ascendant IX — Reality Weaver ⚡", 0, "#FB7185", "Unlocked by completing Ascension Prestige #9 (+4.5× permanent luck)."),
        10 => new("asc_10", "⚡👑 ASCENDED GOD X — OMNIPOTENT 👑⚡", 0, "#FF1E56", "Ascension Prestige X (+5.0× permanent luck & cosmic wing aura!)."),
        11 => new("asc_11", "🌌 Ascendant XI — Nebula Monarch 🌌", 0, "#38BDF8", "Ascension Prestige XI (+5.5× permanent luck & 23% Bank interest!)."),
        12 => new("asc_12", "🔥 Ascendant XII — Solar Overlord 🔥", 0, "#F97316", "Ascension Prestige XII (+6.0× permanent luck & 25% Bank interest!)."),
        13 => new("asc_13", "🧊 Ascendant XIII — Cryo Seraph 🧊", 0, "#38E8FF", "Ascension Prestige XIII (+6.5× permanent luck & 27% Bank interest!)."),
        14 => new("asc_14", "💠 Ascendant XIV — Prism Warden 💠", 0, "#2DD4BF", "Ascension Prestige XIV (+7.0× permanent luck & 29% Bank interest!)."),
        15 => new("asc_15", "⚡ Ascendant XV — Chronos Deity ⚡", 0, "#A855F7", "Ascension Prestige XV (+7.5× permanent luck & 31% Bank interest!)."),
        16 => new("asc_16", "🌈 Ascendant XVI — Multiverse Titan 🌈", 0, "#F472B6", "Ascension Prestige XVI (+8.0× permanent luck & 33% Bank interest!)."),
        17 => new("asc_17", "☄️ Ascendant XVII — Supernova King ☄️", 0, "#FB7185", "Ascension Prestige XVII (+8.5× permanent luck & 35% Bank interest!)."),
        18 => new("asc_18", "🐉 Ascendant XVIII — Abyssal Dragon 🐉", 0, "#FACC15", "Ascension Prestige XVIII (+9.0× permanent luck & 37% Bank interest!)."),
        19 => new("asc_19", "👑 Ascendant XIX — Eternal Demiurge 👑", 0, "#FFD700", "Ascension Prestige XIX (+9.5× permanent luck & 39% Bank interest!)."),
        20 => new("asc_20", "👑🌌∞ ASCENDED XX — SUPREME IMMORTAL ∞🌌👑", 0, "#FFFFFF", "Ascension Prestige XX (+10.0× permanent luck & 41% Bank interest!)."),
        21 => new("asc_21", "🌠 Ascendant XXI — Event Horizon 🌠", 0, "#38E8FF", "Prestige XXI · +10.5× permanent luck."),
        22 => new("asc_22", "🔥 Ascendant XXII — Star Eater 🔥", 0, "#FB7045", "Prestige XXII · +11.0× permanent luck."),
        23 => new("asc_23", "🌀 Ascendant XXIII — Void Cartographer 🌀", 0, "#A78BFA", "Prestige XXIII · +11.5× permanent luck."),
        24 => new("asc_24", "⚡ Ascendant XXIV — Reality Engine ⚡", 0, "#FACC15", "Prestige XXIV · +12.0× permanent luck."),
        25 => new("asc_25", "👑 Ascendant XXV — Infinite Sovereign 👑", 0, "#FFFFFF", "Prestige XXV · +12.5× permanent luck."),
        26 => new("asc_26", "💠 Ascendant XXVI — Prism Singularity 💠", 0, "#2DD4BF", "Prestige XXVI · +13.0× permanent luck."),
        27 => new("asc_27", "☄️ Ascendant XXVII — Cosmic Architect ☄️", 0, "#F472B6", "Prestige XXVII · +13.5× permanent luck."),
        28 => new("asc_28", "🐉 Ascendant XXVIII — Worldforged Dragon 🐉", 0, "#F97316", "Prestige XXVIII · +14.0× permanent luck."),
        29 => new("asc_29", "🌌 Ascendant XXIX — Eternal Multiverse 🌌", 0, "#C084FC", "Prestige XXIX · +14.5× permanent luck."),
        _ => new("asc_30", "👑∞ ASCENDED XXX — THE LAST HORIZON ∞👑", 0, "#FFFFFF", "MAX PRESTIGE XXX · +15× permanent luck.")
    };

    public static double GetTitleVariantOddsBonus(string titleId) => titleId switch
    {
        "exile" => 0.02,
        "flipper" => 0.05,
        "high_roller" => 0.10,
        "black_ice_king" => 0.16,
        "mirror_hunter" => 0.22,
        "supercar_tycoon" => 0.30,
        "wraeclast_baron" => 0.42,
        "holo_overlord" => 0.58,
        "mirror_sovereign" => 0.80,
        "metabreaker" => 1.20,
        "void_emperor" => 1.50,
        "chronos_architect" => 1.85,
        "celestial_seraph" => 2.20,
        "hypernova_titan" => 2.60,
        "quantum_phantom" => 3.00,
        "omega_leviathan" => 3.50,
        "eternity_absolute" => 4.00,
        "astral_overgod" => 4.50,
        "genesis_prime" => 5.00,
        "mythic_paragon" => 5.60,
        "dimension_eater" => 6.25,
                "the_one_above" => 7.00,
        "cosmic_overlord" => 7.50,
        "infinite_archon" => 8.00,
        "primordial_reaper" => 8.50,
        "paradox_crown" => 9.00,
        "voidstar_eternal" => 9.50,
        "worlds_unmade" => 10.00,
        "omni_finality" => 11.00,
        "god_01" => 12.00, "god_02" => 13.00, "god_03" => 14.00, "god_04" => 15.00, "god_05" => 16.50,
        "god_06" => 18.00, "god_07" => 19.50, "god_08" => 21.00, "god_09" => 22.50, "god_10" => 24.00,
        "god_11" => 26.00, "god_12" => 28.00, "god_13" => 30.00, "god_14" => 32.00, "god_15" => 34.00,
        "god_16" => 36.00, "god_17" => 38.00, "god_18" => 40.00, "god_19" => 42.00, "god_20" => 44.00,
        "god_21" => 46.00, "god_22" => 48.00, "god_23" => 50.00, "god_24" => 52.00, "god_25" => 54.00,
        "god_26" => 56.00, "god_27" => 58.00, "god_28" => 60.00, "god_29" => 62.50, "god_30" => 65.00,
        "wing_01" => 67.0,
        "wing_02" => 68.5,
        "wing_03" => 70.0,
        "wing_04" => 71.5,
        "wing_05" => 73.0,
        "wing_06" => 74.5,
        "wing_07" => 76.0,
        "wing_08" => 77.5,
        "wing_09" => 79.0,
        "wing_10" => 80.5,
        "wing_11" => 82.0,
        "wing_12" => 83.5,
        "wing_13" => 85.0,
        "wing_14" => 86.5,
        "wing_15" => 88.0,
        "wing_16" => 89.5,
        "wing_17" => 91.0,
        "wing_18" => 92.5,
        "wing_19" => 94.0,
        "wing_20" => 95.5,
        "wing_21" => 97.0,
        "wing_22" => 98.5,
        "wingd_1" => 155.0,
        "wingd_2" => 168.0,
        "wingd_3" => 183.0,
        "wingd_4" => 200.0,
        "wingd_5" => 219.0,
        "wingd_6" => 240.0,
        "wingd_7" => 263.0,
        "wingd_8" => 288.0,
        "dia_01" => 70.00, "dia_02" => 78.00, "dia_03" => 86.00, "dia_04" => 95.00, "dia_05" => 105.00,
        "dia_06" => 115.00, "dia_07" => 125.00, "dia_08" => 135.00, "dia_09" => 142.50, "dia_10" => 150.00,
        "mw2_heartbreaker" => 0.15, "mw2_pineapple" => 0.20, "mw2_living_dead" => 0.25, "mw2_juggernaut" => 0.35,
        "mw2_cloak_dagger" => 0.45, "mw2_double_down" => 0.55, "mw2_pro_gambler" => 0.65, "mw2_lucky_7" => 0.75,
        "mw2_domino_effect" => 0.85, "mw2_so_baked" => 1.00, "mw2_noob_tuber" => 1.20, "mw2_joint_ops" => 1.40,
        "mw2_high_command" => 1.65, "mw2_blunt_trauma" => 1.90, "mw2_desert_eagle" => 2.20, "mw2_spas12" => 2.60,
        "mw2_rpg7" => 3.00, "mw2_predator" => 3.50, "mw2_harrier" => 4.00, "mw2_pave_low" => 4.60,
        "mw2_chopper_gunner" => 5.20, "mw2_ac130" => 6.00, "mw2_omnipotent" => 7.00, "mw2_the_legend" => 8.50,
        "asc_1" => 0.06,
        "asc_2" => 0.12,
        "asc_3" => 0.18,
        "asc_4" => 0.24,
        "asc_5" => 0.30,
        "asc_6" => 0.36,
        "asc_7" => 0.42,
        "asc_8" => 0.48,
        "asc_9" => 0.54,
        "asc_10" => 0.60,
        "asc_11" => 0.66,
        "asc_12" => 0.72,
        "asc_13" => 0.78,
        "asc_14" => 0.84,
        "asc_15" => 0.90,
        "asc_16" => 0.96,
        "asc_17" => 1.02,
        "asc_18" => 1.08,
        "asc_19" => 1.14,
        "asc_20" => 1.20,
        "asc_21" => 1.26,
        "asc_22" => 1.32,
        "asc_23" => 1.38,
        "asc_24" => 1.44,
        "asc_25" => 1.50,
        "asc_26" => 1.56,
        "asc_27" => 1.62,
        "asc_28" => 1.68,
        "asc_29" => 1.74,
        "asc_30" => 1.80,
        _ => 0.02
    };

    public static double GetVariantMultiplier(CaseItemVariant variant) => variant switch
    {
        CaseItemVariant.Galaxy => 1500.0,
        CaseItemVariant.ImagineDying => 1000.0,
        CaseItemVariant.OneAboveAll => 500.0,
        CaseItemVariant.Primordial => 250.0,
        CaseItemVariant.Mythic => 150.0,
        CaseItemVariant.Omnipotent => 100.0,
        CaseItemVariant.Glitch => 50.0,
        CaseItemVariant.Dark => 30.0,
        CaseItemVariant.Void => 20.0,
        CaseItemVariant.Enlightened => 12.0,
        CaseItemVariant.Desecrated => 10.0,
        CaseItemVariant.Fractured => 8.0,
        CaseItemVariant.Frostburn => 7.0,
        CaseItemVariant.Magma => 5.5,
        CaseItemVariant.MetaBreak => 18.0,
        CaseItemVariant.Holographic => 6.0,
        CaseItemVariant.BlackIce => 5.0,
        CaseItemVariant.Pearlescent => 4.2,
        CaseItemVariant.Foil => 3.2,
        CaseItemVariant.Shiny => 2.4,
        CaseItemVariant.Glitter => 1.8,
        _ => 1.0
    };

    public CaseItemVariant RollVariant(Random rng, double luckMultiplier = 1.0, double variantOddsMultiplier = 1.0)
    {
        const double totalBaseVariantChance = 0.087075;
        double mult = Math.Min(Math.Clamp(luckMultiplier * variantOddsMultiplier, 1.0, 12.0), 0.80 / totalBaseVariantChance);
        double r = rng.NextDouble();
        double acc = 0;
        foreach (var (variant, probability) in VariantProbabilities)
        {
            acc += probability * mult;
            if (r < acc) return variant;
        }
        return CaseItemVariant.Normal;
    }

    public CaseItemVariant RollModifierVariant(Random rng, IReadOnlyCollection<CaseItemVariant> alreadyApplied)
    {
        var available = VariantProbabilities.Where(x => !alreadyApplied.Contains(x.Variant)).ToArray();
        double total = available.Sum(x => x.Probability);
        if (total <= 0) return CaseItemVariant.Normal;

        double roll = rng.NextDouble() * total;
        foreach (var (variant, probability) in available)
        {
            roll -= probability;
            if (roll < 0) return variant;
        }
        return available[^1].Variant;
    }

    private static readonly (CaseItemVariant Variant, double Probability)[] VariantProbabilities =
    [
        (CaseItemVariant.Galaxy, ProbGalaxy),
        (CaseItemVariant.ImagineDying, ProbImagineDying),
        (CaseItemVariant.OneAboveAll, ProbOneAboveAll),
        (CaseItemVariant.Primordial, ProbPrimordial),
        (CaseItemVariant.Mythic, ProbMythic),
        (CaseItemVariant.Omnipotent, ProbOmnipotent),
        (CaseItemVariant.Glitch, ProbGlitch),
        (CaseItemVariant.Dark, ProbDark),
        (CaseItemVariant.Void, ProbVoid),
        (CaseItemVariant.MetaBreak, ProbMetaBreak),
        (CaseItemVariant.Enlightened, ProbEnlightened),
        (CaseItemVariant.Desecrated, ProbDesecrated),
        (CaseItemVariant.Fractured, ProbFractured),
        (CaseItemVariant.Frostburn, ProbFrostburn),
        (CaseItemVariant.Holographic, ProbHolographic),
        (CaseItemVariant.Magma, ProbMagma),
        (CaseItemVariant.BlackIce, ProbBlackIce),
        (CaseItemVariant.Pearlescent, ProbPearlescent),
        (CaseItemVariant.Foil, ProbFoil),
        (CaseItemVariant.Shiny, ProbShiny),
        (CaseItemVariant.Glitter, ProbGlitter)
    ];

    /// <summary>
    /// Rolls a primary variant and then permits additional distinct variants to stack
    /// (e.g. Shiny + Foil Bone at the same time!).
    /// </summary>
    public (CaseItemVariant Primary, List<CaseItemVariant>? Extras) RollVariants(Random rng, double luckMultiplier = 1.0, double variantOddsMultiplier = 1.0)
    {
        var first = RollVariant(rng, luckMultiplier, variantOddsMultiplier);
        if (first == CaseItemVariant.Normal)
            return (CaseItemVariant.Normal, null);

        var rolled = new List<CaseItemVariant> { first };
        double stackLuck = Math.Sqrt(Math.Clamp(luckMultiplier, 1.0, 4.0));

        // Allow up to 7 distinct variants to stack on a single item at once.
        double nextStackChance = 0.18 * stackLuck;
        while (rolled.Count < 7 && rng.NextDouble() < nextStackChance)
        {
            var second = RollDistinctBonusVariant(rng, rolled);
            if (second == CaseItemVariant.Normal) break;
            rolled.Add(second);
            nextStackChance *= 0.56;
        }

        // Keep the rarest variant primary for color, badges, and celebration styling.
        rolled.Sort((a, b) => CaseItemVariantPresentation.Tier(b).CompareTo(CaseItemVariantPresentation.Tier(a)));
        return (rolled[0], rolled.Count > 1 ? rolled.Skip(1).ToList() : null);
    }

    private static CaseItemVariant RollDistinctBonusVariant(Random rng, List<CaseItemVariant> exclude)
    {
        var pool = new[]
        {
            (CaseItemVariant.Glitter, 32.0), (CaseItemVariant.Shiny, 24.0),
            (CaseItemVariant.Foil, 17.0), (CaseItemVariant.Pearlescent, 11.0),
            (CaseItemVariant.BlackIce, 8.5), (CaseItemVariant.Magma, 8.0),
            (CaseItemVariant.Frostburn, 7.0), (CaseItemVariant.Fractured, 5.5),
            (CaseItemVariant.Holographic, 5.0), (CaseItemVariant.Desecrated, 4.0),
            (CaseItemVariant.Enlightened, 3.0), (CaseItemVariant.Void, 2.0),
            (CaseItemVariant.Dark, 1.5), (CaseItemVariant.MetaBreak, 1.2),
            (CaseItemVariant.Glitch, 0.35), (CaseItemVariant.Omnipotent, 0.05),
            (CaseItemVariant.Mythic, 0.025), (CaseItemVariant.Primordial, 0.012),
            (CaseItemVariant.OneAboveAll, 0.005), (CaseItemVariant.ImagineDying, 0.002),
            (CaseItemVariant.Galaxy, 0.0009)
        }.Where(x => !exclude.Contains(x.Item1)).ToList();

        if (pool.Count == 0) return CaseItemVariant.Normal;
        double total = pool.Sum(x => x.Item2);
        double pick = rng.NextDouble() * total;
        double acc = 0;
        foreach (var (v, w) in pool)
        {
            acc += w;
            if (pick <= acc) return v;
        }
        return pool[^1].Item1;
    }

    public static string GenerateFriendCode(Random? rng = null)
    {
        rng ??= Random.Shared;
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        string Part(int len) => new(Enumerable.Range(0, len).Select(_ => chars[rng.Next(chars.Length)]).ToArray());
        return $"EXILE-{Part(4)}-{Part(4)}";
    }

    public static string EncodeFriendShareCode(FriendProfileEntry entry)
    {
        var json = JsonSerializer.Serialize(entry, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        var b64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"POE2F1:{b64}";
    }

    public static bool TryDecodeFriendShareCode(string? raw, out FriendProfileEntry? entry)
    {
        entry = null;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var trimmed = raw.Trim();
        if (!trimmed.StartsWith("POE2F1:", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            var payload = trimmed[7..].Replace('-', '+').Replace('_', '/');
            int pad = payload.Length % 4;
            if (pad == 2) payload += "==";
            else if (pad == 3) payload += "=";
            var json = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(payload));
            var decoded = JsonSerializer.Deserialize<FriendProfileEntry>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (decoded is null || string.IsNullOrWhiteSpace(decoded.FriendCode) || string.IsNullOrWhiteSpace(decoded.DisplayName))
                return false;
            entry = decoded;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public CaseRolledItem RollUpgradedReward(double targetValueUsd, Random rng)
    {
        var allItems = AllCases
            .SelectMany(c => c.Items.Select(i => (CaseName: c.Name, Item: i)))
            .ToList();

        // Find items whose base value is near or below targetValueUsd and scale via wear/variant
        var candidates = allItems
            .OrderBy(x => Math.Abs(x.Item.BaseFieldTestedValueUsd * 1.4 - targetValueUsd))
            .Take(8)
            .ToList();

        var pick = candidates[rng.Next(candidates.Count)];
        var variant = targetValueUsd >= pick.Item.BaseFieldTestedValueUsd * 5.0
            ? CaseItemVariant.Holographic
            : targetValueUsd >= pick.Item.BaseFieldTestedValueUsd * 2.5
                ? CaseItemVariant.Shiny
                : RollVariant(rng);

        double floatVal = Math.Clamp(0.01 + rng.NextDouble() * 0.14, 0.001, 0.25);
        var (wearName, wearShort, _) = GetWearFromFloat(floatVal);
        double finalVal = Math.Round(Math.Max(targetValueUsd * (0.94 + rng.NextDouble() * 0.16), 0.10), 2);

        return new CaseRolledItem(
            pick.Item,
            $"Upgrader ({pick.CaseName})",
            IsStatTrak: rng.NextDouble() < 0.20,
            floatVal,
            wearName,
            wearShort,
            finalVal,
            DateTimeOffset.UtcNow,
            CaseSkinImageCatalog.ResolveImageUrl(pick.Item.Weapon, pick.Item.SkinName),
            variant);
    }

    public CaseRolledItem RollSingleItem(CaseDefinition caseDef, Random rng, double luckMultiplier = 1.0, double variantOddsMultiplier = 1.0)
    {
        double effectiveLuck = Math.Max(0.25, luckMultiplier * caseDef.RareOddsScale);
        CaseItemDefinition? independentDrop = null;
        foreach (var candidate in caseDef.Items.Where(i => i.IndependentDropChance is > 0))
        {
            if (rng.NextDouble() < Math.Clamp(candidate.IndependentDropChance!.Value, 0, 1))
            {
                independentDrop = candidate;
                break;
            }
        }

        var rarity = independentDrop?.Rarity ?? RollRarity(rng, effectiveLuck);
        var pool = caseDef.Items.Where(i => i.Rarity == rarity && i.IndependentDropChance is null).ToList();
        if (pool.Count == 0)
            pool = caseDef.Items.Where(i => i.IndependentDropChance is null).ToList();
        if (pool.Count == 0)
            pool = caseDef.Items.ToList();

        var item = independentDrop ?? pool[rng.Next(pool.Count)];
        bool isStatTrak = caseDef.HasStatTrak && item.CanBeStatTrak && rng.NextDouble() < 0.10;
        var (variant, extraVariants) = RollVariants(rng, luckMultiplier, variantOddsMultiplier);

        double u = (rng.NextDouble() + rng.NextDouble() * 0.5) / 1.5;
        double floatVal = Math.Clamp(item.MinFloat + u * (item.MaxFloat - item.MinFloat), 0.0001, 0.9999);
        var (wearName, wearShort, wearMult) = GetWearFromFloat(floatVal);

        double statMult = isStatTrak ? 1.85 : 1.0;
        double variantMult = GetVariantMultiplier(variant);
        if (extraVariants is not null)
        {
            foreach (var ev in extraVariants)
                variantMult *= GetVariantMultiplier(ev);
        }
        double lowFloatBonus = floatVal < 0.01 ? 1.35 : (floatVal < 0.03 ? 1.15 : 1.0);
        double value = Math.Round(Math.Max(0.05, item.BaseFieldTestedValueUsd * wearMult * statMult * variantMult * lowFloatBonus), 2);
        if (caseDef.MaxItemValueUsd is double cap)
            value = Math.Min(value, cap);

        return new CaseRolledItem(
            item,
            caseDef.Name,
            isStatTrak,
            floatVal,
            wearName,
            wearShort,
            value,
            DateTimeOffset.UtcNow,
            CaseSkinImageCatalog.ResolveImageUrl(item.Weapon, item.SkinName),
            variant,
            extraVariants);
    }

    public CaseSpinResult GenerateSpin(CaseDefinition caseDef, Random rng, int reelLength = ReelLength, int winnerIndex = WinnerReelIndex, double luckMultiplier = 1.0, double variantOddsMultiplier = 1.0)
    {
        int len = Math.Max(16, reelLength);
        int winIdx = Math.Clamp(winnerIndex, 8, len - 4);
        var winner = RollSingleItem(caseDef, rng, luckMultiplier, variantOddsMultiplier);
        var cards = new List<CaseReelCard>(len);

        for (int i = 0; i < len; i++)
        {
            if (i == winIdx)
            {
                bool gold = winner.Item.Rarity == CaseItemRarity.ExceedinglyRare;
                cards.Add(new CaseReelCard(
                    gold ? "★ RARE SPECIAL" : winner.Item.Weapon,
                    gold ? "★ ★ ★" : winner.Item.SkinName,
                    winner.Item.Rarity,
                    winner.RarityColorHex,
                    gold,
                    winner.IsStatTrak,
                    IsWinner: true,
                    ImageUrl: gold ? null : winner.ImageUrl,
                    Variant: winner.Variant,
                    ExtraVariants: winner.ExtraVariants));
            }
            else
            {
                var filler = RollSingleItem(caseDef, rng, luckMultiplier);
                bool gold = filler.Item.Rarity == CaseItemRarity.ExceedinglyRare;
                cards.Add(new CaseReelCard(
                    gold ? "★ RARE SPECIAL" : filler.Item.Weapon,
                    gold ? "★ ★ ★" : filler.Item.SkinName,
                    filler.Item.Rarity,
                    filler.RarityColorHex,
                    gold,
                    filler.IsStatTrak,
                    IsWinner: false,
                    ImageUrl: gold ? null : filler.ImageUrl,
                    Variant: filler.Variant,
                    ExtraVariants: filler.ExtraVariants));
            }
        }

        // Random landing offset within [-0.36, +0.36] of card width for authentic near-miss tension
        double subOffset = (rng.NextDouble() - 0.5) * 0.72;
        return new CaseSpinResult(winner, cards, winIdx, subOffset);
    }

    public static (string WearName, string WearShort, double ValueMultiplier) GetWearFromFloat(double floatVal) => floatVal switch
    {
        < 0.07 => ("Factory New", "FN", 2.35),
        < 0.15 => ("Minimal Wear", "MW", 1.55),
        < 0.38 => ("Field-Tested", "FT", 1.00),
        < 0.45 => ("Well-Worn", "WW", 0.78),
        _ => ("Battle-Scarred", "BS", 0.62)
    };

    public static string GetRarityColorHex(CaseItemRarity rarity) => rarity switch
    {
        CaseItemRarity.ExceedinglyRare => "#FFD700",
        CaseItemRarity.Covert => "#EB4B4B",
        CaseItemRarity.Classified => "#D32CE6",
        CaseItemRarity.Restricted => "#8847FF",
        _ => "#4B69FF"
    };

    private static IReadOnlyList<CaseDefinition> BuildCases() =>
    [
        new("kilowatt", "Kilowatt Case", "Kukri Knives · AK-47 Inheritance · AWP Chrome Cannon", 3.34, true,
        [
            new("★ Kukri Knife", "Fade", CaseItemRarity.ExceedinglyRare, 780, 0.00, 0.08),
            new("★ Kukri Knife", "Slaughter", CaseItemRarity.ExceedinglyRare, 540, 0.01, 0.26),
            new("★ Kukri Knife", "Crimson Web", CaseItemRarity.ExceedinglyRare, 460, 0.06, 0.80),
            new("★ Kukri Knife", "Case Hardened", CaseItemRarity.ExceedinglyRare, 410, 0.00, 0.99),
            new("★ Kukri Knife", "Vanilla", CaseItemRarity.ExceedinglyRare, 390, 0.06, 0.38),
            new("AK-47", "Inheritance", CaseItemRarity.Covert, 88, 0.00, 0.80),
            new("AWP", "Chrome Cannon", CaseItemRarity.Covert, 44, 0.00, 1.00),
            new("M4A1-S", "Black Lotus", CaseItemRarity.Classified, 16, 0.00, 0.70),
            new("USP-S", "Jawbreaker", CaseItemRarity.Classified, 12, 0.00, 1.00),
            new("Zeus x27", "Olympus", CaseItemRarity.Classified, 9.5, 0.00, 0.67),
            new("Glock-18", "Block-18", CaseItemRarity.Restricted, 1.85, 0.00, 0.67),
            new("M4A4", "Etch Lord", CaseItemRarity.Restricted, 1.65, 0.00, 1.00),
            new("Five-SeveN", "Hybrid", CaseItemRarity.Restricted, 1.40, 0.00, 1.00),
            new("MP7", "Just Smile", CaseItemRarity.Restricted, 1.15, 0.00, 1.00),
            new("Sawed-Off", "Analog Input", CaseItemRarity.Restricted, 1.05, 0.00, 0.62),
            new("Dual Berettas", "Hideout", CaseItemRarity.MilSpec, 0.14),
            new("MAC-10", "Light Box", CaseItemRarity.MilSpec, 0.22),
            new("Nova", "Dark Sigil", CaseItemRarity.MilSpec, 0.12),
            new("SSG 08", "Dezastre", CaseItemRarity.MilSpec, 0.18),
            new("Tec-9", "Slag", CaseItemRarity.MilSpec, 0.15),
            new("UMP-45", "Motorized", CaseItemRarity.MilSpec, 0.13),
            new("XM1014", "Irezumi", CaseItemRarity.MilSpec, 0.16)
        ]),

        new("chroma2", "Chroma 2 Case", "Karambit & M9 Doppler · M4A1-S Hyper Beast · MAC-10 Neon Rider", 5.39, true,
        [
            new("★ Karambit", "Doppler (Sapphire)", CaseItemRarity.ExceedinglyRare, 4800, 0.00, 0.08),
            new("★ M9 Bayonet", "Doppler (Ruby)", CaseItemRarity.ExceedinglyRare, 3900, 0.00, 0.08),
            new("★ Karambit", "Marble Fade", CaseItemRarity.ExceedinglyRare, 1450, 0.00, 0.08),
            new("★ M9 Bayonet", "Tiger Tooth", CaseItemRarity.ExceedinglyRare, 1050, 0.00, 0.08),
            new("★ Bayonet", "Doppler (Phase 2)", CaseItemRarity.ExceedinglyRare, 640, 0.00, 0.08),
            new("M4A1-S", "Hyper Beast", CaseItemRarity.Covert, 38, 0.00, 1.00),
            new("MAC-10", "Neon Rider", CaseItemRarity.Covert, 14, 0.00, 0.45),
            new("Galil AR", "Eco", CaseItemRarity.Classified, 7.5, 0.10, 0.85),
            new("Five-SeveN", "Monkey Business", CaseItemRarity.Classified, 6.2, 0.10, 0.90),
            new("FAMAS", "Djinn", CaseItemRarity.Classified, 5.4, 0.00, 1.00),
            new("AWP", "Worm God", CaseItemRarity.Restricted, 1.80, 0.00, 0.45),
            new("MAG-7", "Heat", CaseItemRarity.Restricted, 1.45, 0.00, 1.00),
            new("CZ75-Auto", "Pole Position", CaseItemRarity.Restricted, 1.20, 0.00, 0.70),
            new("UMP-45", "Grand Prix", CaseItemRarity.Restricted, 0.95, 0.25, 0.35),
            new("AK-47", "Elite Build", CaseItemRarity.MilSpec, 1.45),
            new("Desert Eagle", "Bronze Deco", CaseItemRarity.MilSpec, 0.35),
            new("MP7", "Armor Core", CaseItemRarity.MilSpec, 0.22),
            new("Negev", "Man-o'-war", CaseItemRarity.MilSpec, 0.18),
            new("P250", "Valence", CaseItemRarity.MilSpec, 0.26),
            new("Sawed-Off", "Origami", CaseItemRarity.MilSpec, 0.20)
        ]),

        new("breakout", "Operation Breakout Weapon Case", "Butterfly Knives · M4A1-S Cyrex · P90 Asiimov · Glock Water Elemental", 11.99, true,
        [
            new("★ Butterfly Knife", "Fade", CaseItemRarity.ExceedinglyRare, 3150, 0.00, 0.08),
            new("★ Butterfly Knife", "Slaughter", CaseItemRarity.ExceedinglyRare, 1780, 0.01, 0.26),
            new("★ Butterfly Knife", "Crimson Web", CaseItemRarity.ExceedinglyRare, 1120, 0.06, 0.80),
            new("★ Butterfly Knife", "Case Hardened", CaseItemRarity.ExceedinglyRare, 1080, 0.00, 0.99),
            new("★ Butterfly Knife", "Vanilla", CaseItemRarity.ExceedinglyRare, 1490, 0.06, 0.38),
            new("M4A1-S", "Cyrex", CaseItemRarity.Covert, 28, 0.00, 0.50),
            new("P90", "Asiimov", CaseItemRarity.Covert, 12.5, 0.00, 0.92),
            new("Desert Eagle", "Conspiracy", CaseItemRarity.Classified, 7.2, 0.00, 0.30),
            new("Five-SeveN", "Fowl Play", CaseItemRarity.Classified, 4.8, 0.00, 1.00),
            new("Glock-18", "Water Elemental", CaseItemRarity.Classified, 6.4, 0.00, 0.70),
            new("Nova", "Koi", CaseItemRarity.Restricted, 1.35, 0.00, 0.30),
            new("P250", "Supernova", CaseItemRarity.Restricted, 1.45, 0.00, 0.40),
            new("PP-Bizon", "Osiris", CaseItemRarity.Restricted, 1.20, 0.00, 0.50),
            new("CZ75-Auto", "Tigris", CaseItemRarity.Restricted, 1.15, 0.00, 1.00),
            new("MP7", "Urban Hazard", CaseItemRarity.MilSpec, 0.42),
            new("Negev", "Desert-Strike", CaseItemRarity.MilSpec, 0.35),
            new("P2000", "Ivory", CaseItemRarity.MilSpec, 0.38),
            new("SSG 08", "Abyss", CaseItemRarity.MilSpec, 0.55),
            new("UMP-45", "Labyrinth", CaseItemRarity.MilSpec, 0.34)
        ]),

        new("bravo", "Operation Bravo Case", "AK-47 Fire Serpent · Karambit Fade · AWP Graphite", 54.49, true,
        [
            new("★ Karambit", "Fade", CaseItemRarity.ExceedinglyRare, 2650, 0.00, 0.08),
            new("★ Karambit", "Case Hardened (Blue Gem)", CaseItemRarity.ExceedinglyRare, 3200, 0.00, 0.99),
            new("★ M9 Bayonet", "Crimson Web", CaseItemRarity.ExceedinglyRare, 980, 0.06, 0.80),
            new("★ Bayonet", "Slaughter", CaseItemRarity.ExceedinglyRare, 590, 0.01, 0.26),
            new("AK-47", "Fire Serpent", CaseItemRarity.Covert, 840, 0.06, 0.76),
            new("Desert Eagle", "Golden Koi", CaseItemRarity.Covert, 92, 0.00, 0.12),
            new("AWP", "Graphite", CaseItemRarity.Classified, 165, 0.00, 0.12),
            new("P2000", "Ocean Foam", CaseItemRarity.Classified, 138, 0.00, 0.12),
            new("P90", "Emerald Dragon", CaseItemRarity.Classified, 120, 0.06, 0.52),
            new("M4A4", "Zirka", CaseItemRarity.Restricted, 24, 0.06, 0.42),
            new("M4A1-S", "Bright Water", CaseItemRarity.Restricted, 32, 0.10, 0.22),
            new("USP-S", "Overgrowth", CaseItemRarity.Restricted, 22, 0.06, 0.80),
            new("MAC-10", "Graven", CaseItemRarity.Restricted, 18, 0.06, 0.80),
            new("SG 553", "Wave Spray", CaseItemRarity.MilSpec, 4.20),
            new("Dual Berettas", "Black Limba", CaseItemRarity.MilSpec, 4.50),
            new("Nova", "Tempest", CaseItemRarity.MilSpec, 4.10),
            new("Galil AR", "Shattered", CaseItemRarity.MilSpec, 4.80),
            new("G3SG1", "Demeter", CaseItemRarity.MilSpec, 3.90),
            new("UMP-45", "Bone Pile", CaseItemRarity.MilSpec, 4.40)
        ]),

        new("cobble", "Cobblestone Souvenir Package", "AWP Dragon Lore · M4A1-S Knight · Souvenir Golds", 1150.00, false,
        [
            new("★ Souvenir AWP", "Dragon Lore", CaseItemRarity.ExceedinglyRare, 32000, 0.00, 0.70, false),
            new("AWP", "Dragon Lore", CaseItemRarity.Covert, 6800, 0.00, 0.70, false),
            new("M4A1-S", "Knight", CaseItemRarity.Classified, 1850, 0.00, 0.10, false),
            new("Desert Eagle", "Hand Cannon", CaseItemRarity.Restricted, 460, 0.01, 0.70, false),
            new("CZ75-Auto", "Chalice", CaseItemRarity.Restricted, 420, 0.00, 0.10, false),
            new("MP9", "Dark Age", CaseItemRarity.MilSpec, 88, 0.00, 0.22, false),
            new("P2000", "Chainmail", CaseItemRarity.MilSpec, 76, 0.00, 0.22, false),
            new("USP-S", "Royal Blue", CaseItemRarity.MilSpec, 52, 0.06, 0.80, false),
            new("MAG-7", "Silver", CaseItemRarity.MilSpec, 44, 0.00, 0.08, false),
            new("MAC-10", "Indigo", CaseItemRarity.MilSpec, 28, 0.06, 0.80, false)
        ]),

        new("poe2_reliquary", "PoE 2 Mirror Reliquary", "Mirror of Kalandra · Temporalis · Astramentis · Dream Fragments · HOWA · Ingenuity", 4.99, true,
        [
            new("★ Reliquary", "Mirror of Kalandra (Foil)", CaseItemRarity.ExceedinglyRare, 1650, 0.00, 0.05),
            new("★ Reliquary", "Temporalis Silk Robe (Foil)", CaseItemRarity.ExceedinglyRare, 1180, 0.00, 0.10),
            new("★ Reliquary", "Astramentis Stellar Amulet", CaseItemRarity.ExceedinglyRare, 820, 0.00, 0.15),
            new("★ Reliquary", "Dream Fragments Sapphire Ring", CaseItemRarity.ExceedinglyRare, 640, 0.00, 0.15),
            new("★ Reliquary", "Morior Invictus Grand Regalia", CaseItemRarity.ExceedinglyRare, 520, 0.00, 0.20),
            new("Unique Belt", "Headhunter", CaseItemRarity.Covert, 165, 0.00, 0.35),
            new("Unique Belt", "Ingenuity (80% Roll)", CaseItemRarity.Covert, 145, 0.00, 0.35),
            new("Unique Gloves", "Hand of Wisdom and Action", CaseItemRarity.Covert, 128, 0.00, 0.30),
            new("Unique Flask", "Olroth's Resolve", CaseItemRarity.Covert, 96, 0.00, 0.30),
            new("Unique Jewel", "Against the Darkness (Extra Lightning)", CaseItemRarity.Classified, 54, 0.00, 0.50),
            new("Unique Jewel", "Controlled Metamorphosis", CaseItemRarity.Classified, 42, 0.00, 0.40),
            new("Unique Flask", "Melting Maelstrom", CaseItemRarity.Classified, 38, 0.00, 0.35),
            new("Unique Jewel", "Heroic Tragedy", CaseItemRarity.Classified, 34, 0.00, 0.45),
            new("Currency", "Omen of Sinistral Erasure", CaseItemRarity.Classified, 46, 0.00, 0.30),
            new("Currency", "Omen of Whittling", CaseItemRarity.Restricted, 16.50, 0.00, 0.50),
            new("Currency", "Omen of Dextral Annulment", CaseItemRarity.Restricted, 12.80, 0.00, 0.50),
            new("Currency", "Perfect Jeweller's Orb", CaseItemRarity.Restricted, 9.50, 0.00, 0.50),
            new("Currency", "Perfect Exalted Orb", CaseItemRarity.Restricted, 6.40, 0.00, 0.50),
            new("Currency", "Divine Orb", CaseItemRarity.Restricted, 3.60, 0.00, 0.50),
            new("Currency", "Exalted Orb", CaseItemRarity.MilSpec, 0.22),
            new("Currency", "Chaos Orb", CaseItemRarity.MilSpec, 0.38),
            new("Currency", "Vaal Orb", CaseItemRarity.MilSpec, 0.18),
            new("Currency", "Orb of Annulment", CaseItemRarity.MilSpec, 0.55),
            new("Currency", "Regal Orb", CaseItemRarity.MilSpec, 0.14)
        ]),

        new("minecraft_free", "Minecraft Loot Chest (FREE)", "Free Case · Nether Star · Netherite Sword · Elytra · Totem (Max $500)", 0.00, false,
        [
            new("★ Artifact", "Nether Star", CaseItemRarity.ExceedinglyRare, 240, 0.00, 0.25, false),
            new("★ Artifact", "Netherite Sword (Sharpness V)", CaseItemRarity.ExceedinglyRare, 195, 0.00, 0.30, false),
            new("★ Artifact", "Totem of Undying", CaseItemRarity.ExceedinglyRare, 165, 0.00, 0.35, false),
            new("★ Artifact", "Elytra Wings", CaseItemRarity.ExceedinglyRare, 150, 0.00, 0.40, false),
            new("Rare Gear", "Diamond Sword", CaseItemRarity.Covert, 42, 0.00, 0.50, false),
            new("Rare Gear", "Enchanted Golden Apple", CaseItemRarity.Covert, 36, 0.00, 0.40, false),
            new("Rare Gear", "Trident", CaseItemRarity.Covert, 28, 0.00, 0.55, false),
            new("Treasure", "Diamond", CaseItemRarity.Classified, 7.50, 0.00, 0.60, false),
            new("Treasure", "Emerald", CaseItemRarity.Classified, 5.20, 0.00, 0.60, false),
            new("Treasure", "Ender Pearl", CaseItemRarity.Classified, 3.80, 0.00, 0.60, false),
            new("Ore", "Gold Ingot", CaseItemRarity.Restricted, 1.35, 0.00, 0.70, false),
            new("Ore", "Iron Ingot", CaseItemRarity.Restricted, 0.95, 0.00, 0.70, false),
            new("Ore", "Redstone Dust", CaseItemRarity.Restricted, 0.75, 0.00, 0.75, false),
            new("Ore", "Lapis Lazuli", CaseItemRarity.Restricted, 0.70, 0.00, 0.75, false),
            new("Ore", "Coal", CaseItemRarity.Restricted, 0.55, 0.00, 0.80, false),
            new("Loot", "Apple", CaseItemRarity.MilSpec, 0.16, 0.00, 0.85, false),
            new("Loot", "Stick", CaseItemRarity.MilSpec, 0.06, 0.00, 0.90, false),
            new("Loot", "Feather", CaseItemRarity.MilSpec, 0.09, 0.00, 0.90, false),
            new("Loot", "Bone", CaseItemRarity.MilSpec, 0.11, 0.00, 0.90, false),
            new("Loot", "Wheat", CaseItemRarity.MilSpec, 0.08, 0.00, 0.90, false)
        ], MaxItemValueUsd: 500.0),

        new("exotic_cars", "Exotic Supercars Case", "High-Roller Crate · Bugatti Chiron · Koenigsegg Jesko · Pagani Huayra · LaFerrari", 400.00, false,
        [
            new("★ Hypercar", "Bugatti Chiron Super Sport", CaseItemRarity.ExceedinglyRare, 45000, 0.00, 0.15, false),
            new("★ Hypercar", "Koenigsegg Jesko Absolut", CaseItemRarity.ExceedinglyRare, 38000, 0.00, 0.15, false),
            new("★ Hypercar", "Pagani Huayra R", CaseItemRarity.ExceedinglyRare, 34000, 0.00, 0.15, false),
            new("★ Hypercar", "Aston Martin Valkyrie", CaseItemRarity.ExceedinglyRare, 30000, 0.00, 0.18, false),
            new("Supercar", "Ferrari LaFerrari", CaseItemRarity.Covert, 7500, 0.00, 0.25, false),
            new("Supercar", "Lamborghini Aventador SVJ", CaseItemRarity.Covert, 5800, 0.00, 0.30, false),
            new("Supercar", "McLaren P1", CaseItemRarity.Covert, 5200, 0.00, 0.30, false),
            new("Luxury", "Rolls-Royce Phantom VIII", CaseItemRarity.Classified, 1950, 0.00, 0.35, false),
            new("Track", "Porsche 911 GT3 RS", CaseItemRarity.Classified, 1650, 0.00, 0.35, false),
            new("GT", "Mercedes-AMG GT R", CaseItemRarity.Classified, 1250, 0.00, 0.40, false),
            new("Sport", "Audi R8 V10 Performance", CaseItemRarity.Restricted, 480, 0.00, 0.50, false),
            new("Sport", "Nissan GT-R Nismo", CaseItemRarity.Restricted, 410, 0.00, 0.55, false),
            new("Coupe", "BMW M4 Competition", CaseItemRarity.Restricted, 340, 0.00, 0.60, false),
            new("Muscle", "Ford Mustang GT", CaseItemRarity.MilSpec, 125, 0.00, 0.75, false),
            new("Roadster", "Mazda MX-5 Miata", CaseItemRarity.MilSpec, 95, 0.00, 0.80, false),
            new("Daily", "Honda Civic Type R", CaseItemRarity.MilSpec, 85, 0.00, 0.85, false)
        ])
    ];
}
