using System.IO;
using System.Runtime.InteropServices;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.Services;

/// <summary>
/// Zero-dependency procedural audio engine for CS:GO cases, Plinko, Blackjack, Slots,
/// and high-impact Gold / Glitter / Shiny / Foil / Pearlescent / Holographic / MetaBreak drops.
/// Supports real-time Master Volume scaling (0.0 to 1.0).
/// </summary>
public sealed class CaseAudioService : IDisposable
{
    private const int SampleRate = 44100;
    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndMemory = 0x0004;
    private const uint SndPurge = 0x0040;

    [DllImport("winmm.dll", SetLastError = false)]
    private static extern bool PlaySound(IntPtr pszSound, IntPtr hmod, uint fdwSound);

    private readonly Dictionary<string, float[]> _clips = new();
    private readonly Dictionary<string, (byte[] Data, GCHandle Handle)> _bakedWavs = new();
    private double _bakedVolume = -1.0;
    private DateTime _lastTickUtc = DateTime.MinValue;

    public bool IsEnabled { get; set; } = true;
    public double Volume { get; set; } = 0.85;

    public CaseAudioService()
    {
        // Pre-synthesize only hot-path low-latency clips at startup; heavy cinematic variant fanfares synthesize lazily on demand!
        _clips["unlock"] = SynthesizeUnlockClack();
        _clips["tick"] = SynthesizeReelTick();
        _clips["peg"] = SynthesizePlinkoPeg();
        _clips["reveal_common"] = SynthesizeChord([523.25, 659.25], 0.26, 0.25);
        _clips["reveal_rare"] = SynthesizeArpeggio([523.25, 659.25, 783.99, 1046.50], 0.055, 0.45, 0.32);
    }

    private float[]? GetOrSynthesizeClip(string key)
    {
        if (_clips.TryGetValue(key, out var existing))
            return existing;

        float[]? generated = key switch
        {
            "reveal_gold" => SynthesizeGoldImpactFanfare(),
            "reveal_glitter" => SynthesizeArpeggio([1318.51, 1567.98, 1760.0, 2093.0, 2637.02], 0.045, 0.72, 0.36),
            "reveal_shiny" => SynthesizeShinyChime(),
            "reveal_foil" => SynthesizeFoilRing(),
            "reveal_pearl" => SynthesizeArpeggio([587.33, 739.99, 880.0, 1174.66, 1479.98], 0.065, 0.95, 0.38),
            "reveal_holo" => SynthesizeHoloSweep(),
            "reveal_metabreak" => SynthesizeMetaBreakShatter(),
            "reveal_magma" => SynthesizeMagmaEruption(),
            "reveal_frostburn" => SynthesizeFrostburnShatter(),
            "reveal_fractured" => SynthesizeFracturedPrism(),
            "reveal_desecrated" => SynthesizeDesecratedDoomBell(),
            "reveal_enlightened" => SynthesizeEnlightenedOrgan(),
            "reveal_void" => SynthesizeVoidSingularity(),
            "reveal_dark" => SynthesizeDarkEclipseCannon(),
            "reveal_glitch" => SynthesizeGlitchOverload(),
            "reveal_omnipotent" => SynthesizeOmnipotentApocalypse(),
            "reveal_mythic" => SynthesizeMythicSupernova(),
            "reveal_primordial" => SynthesizePrimordialBigBang(),
            "reveal_oneaboveall" => SynthesizeOneAboveAllJudgment(),
            "reveal_imaginedying" => SynthesizeImagineDyingCataclysm(),
            "reveal_galaxy" => SynthesizeGalaxyBirth(),
            "slot_win" => SynthesizeArpeggio([659.25, 783.99, 1046.50, 1318.51, 1567.98], 0.05, 0.65, 0.40),
            "forge_charge" => SynthesizeForgeCharge(),
            "singularity_impact" => SynthesizeArpeggio([65.4, 98.0, 146.8, 220.0, 440.0, 880.0, 1760.0], 0.12, 1.25, 0.58),
            _ => null
        };
        if (generated is not null)
            _clips[key] = generated;
        return generated;
    }

    public void PlayUnlock() => PlayClip("unlock");
    public void PlayPlinkoPeg() => PlayClip("peg");
    public void PlaySlotWin() => PlayClip("slot_win");
    public void PlayModifierCharge() => PlayClip("forge_charge");
    public void PlaySingularityImpact() => PlayClip("singularity_impact");

    public void PlayReelTick()
    {
        var now = DateTime.UtcNow;
        if ((now - _lastTickUtc).TotalMilliseconds < 32)
            return;
        _lastTickUtc = now;
        PlayClip("tick");
    }

    public void PlayReveal(CaseItemRarity rarity, CaseItemVariant variant)
    {
        string key = variant switch
        {
            CaseItemVariant.Galaxy => "reveal_galaxy",
            CaseItemVariant.ImagineDying => "reveal_imaginedying",
            CaseItemVariant.OneAboveAll => "reveal_oneaboveall",
            CaseItemVariant.Primordial => "reveal_primordial",
            CaseItemVariant.Mythic => "reveal_mythic",
            CaseItemVariant.Omnipotent => "reveal_omnipotent",
            CaseItemVariant.Glitch => "reveal_glitch",
            CaseItemVariant.Dark => "reveal_dark",
            CaseItemVariant.Void => "reveal_void",
            CaseItemVariant.Enlightened => "reveal_enlightened",
            CaseItemVariant.Desecrated => "reveal_desecrated",
            CaseItemVariant.Fractured => "reveal_fractured",
            CaseItemVariant.Frostburn => "reveal_frostburn",
            CaseItemVariant.Magma => "reveal_magma",
            CaseItemVariant.MetaBreak => "reveal_metabreak",
            CaseItemVariant.Holographic => "reveal_holo",
            CaseItemVariant.BlackIce => "reveal_holo",
            CaseItemVariant.Pearlescent => "reveal_pearl",
            CaseItemVariant.Foil => "reveal_foil",
            CaseItemVariant.Shiny => "reveal_shiny",
            CaseItemVariant.Glitter => "reveal_glitter",
            _ => rarity switch
            {
                CaseItemRarity.ExceedinglyRare => "reveal_gold",
                CaseItemRarity.Covert or CaseItemRarity.Classified => "reveal_rare",
                _ => "reveal_common"
            }
        };
        PlayClip(key);
    }

    private static float[] SynthesizeForgeCharge()
    {
        const double seconds = 3.65;
        int count = (int)(SampleRate * seconds); var samples = new float[count];
        for (int i = 0; i < count; i++)
        {
            double t = i / (double)SampleRate, p = t / seconds;
            double envelope = Math.Pow(p, 0.7) * (1.0 - p) * 1.7;
            double freq = 95 + 540 * p * p;
            double trem = 0.72 + 0.28 * Math.Sin(2 * Math.PI * (4 + 12 * p) * t);
            samples[i] = (float)(envelope * trem * (Math.Sin(2 * Math.PI * freq * t) * 0.62 + Math.Sin(2 * Math.PI * freq * 1.51 * t) * 0.20 + (Random.Shared.NextDouble() - 0.5) * 0.08));
        }
        return samples;
    }

    private void PlayClip(string key)
    {
        double vol = Math.Clamp(Volume, 0.0, 1.0);
        if (!IsEnabled || vol <= 0.005)
            return;
        var samples = GetOrSynthesizeClip(key);
        if (samples is null)
            return;
        try
        {
            if (Math.Abs(_bakedVolume - vol) > 0.01)
            {
                if (_bakedVolume >= 0) PlaySound(IntPtr.Zero, IntPtr.Zero, SndPurge);
                FreeBakedWavs();
                _bakedVolume = vol;
            }
            if (!_bakedWavs.TryGetValue(key, out var clip))
            {
                var wav = WrapWavScaled(samples, vol);
                clip = (wav, GCHandle.Alloc(wav, GCHandleType.Pinned));
                _bakedWavs[key] = clip;
            }
            PlaySound(clip.Handle.AddrOfPinnedObject(), IntPtr.Zero, SndMemory | SndAsync | SndNoDefault);
        }
        catch { }
    }
    private void FreeBakedWavs()
    {
        foreach (var clip in _bakedWavs.Values)
        {
            if (clip.Handle.IsAllocated)
                clip.Handle.Free();
        }
        _bakedWavs.Clear();
    }

    private static float[] SynthesizeUnlockClack()
    {
        int n = (int)(SampleRate * 0.16);
        var buf = new float[n];
        var rng = new Random(42);
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double s = 0;
            if (t < 0.045)
            {
                double env = Math.Exp(-t * 95.0);
                double freq = Math.Max(300, 1400 - t * 9000);
                s += (Math.Sin(2 * Math.PI * freq * t) * 0.65 + (rng.NextDouble() * 2 - 1) * 0.35) * env;
            }
            if (t >= 0.065)
            {
                double dt = t - 0.065;
                double env = Math.Exp(-dt * 65.0);
                s += (Math.Sin(2 * Math.PI * 920 * dt) * 0.6 + Math.Sin(2 * Math.PI * 2250 * dt) * 0.4) * env;
            }
            buf[i] = (float)(s * 0.45);
        }
        return buf;
    }

    private static float[] SynthesizeReelTick()
    {
        int n = (int)(SampleRate * 0.024);
        var buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double env = Math.Exp(-t * 200.0);
            double freq = 1900.0 * Math.Exp(-t * 50.0) + 420.0;
            buf[i] = (float)((Math.Sin(2 * Math.PI * freq * t) * 0.75 + Math.Sin(2 * Math.PI * freq * 2.1 * t) * 0.25) * env * 0.36);
        }
        return buf;
    }

    private static float[] SynthesizePlinkoPeg()
    {
        int n = (int)(SampleRate * 0.045);
        var buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double env = Math.Exp(-t * 85.0);
            buf[i] = (float)(Math.Sin(2 * Math.PI * 1380.0 * t) * env * 0.30);
        }
        return buf;
    }

    // High-dopamine Gold Impact: heavy sub-bass slam + metallic shimmer + triumphant brass-bell fanfare
    private static float[] SynthesizeGoldImpactFanfare()
    {
        double[] notes = [392.00, 523.25, 659.25, 783.99, 1046.50, 1318.51, 1567.98, 2093.00];
        int n = (int)(SampleRate * 2.15);
        var buf = new float[n];
        var rng = new Random(7);
        double[] impactTimes = [0.0, 0.34];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            // Two cinematic impacts give the win a clear hit, then a second confirmation slam.
            foreach (double hit in impactTimes)
            {
                double dt = t - hit;
                if (dt >= 0 && dt < 0.75)
                {
                    double bass = 42 + 105 * Math.Exp(-dt * 7.5);
                    sig += Math.Sin(2 * Math.PI * bass * dt) * Math.Exp(-dt * 4.4) * (hit == 0 ? 0.62 : 0.35);
                    sig += (Math.Sin(2 * Math.PI * 145 * dt) + 0.45 * Math.Sin(2 * Math.PI * 213 * dt)) * Math.Exp(-dt * 13) * 0.16;
                    if (dt < 0.055) sig += (rng.NextDouble() * 2 - 1) * Math.Exp(-dt * 75) * 0.22;
                }
            }
            // Wide, ascending golden fanfare with bright bell harmonics and a sustained triumphant bed.
            for (int k = 0; k < notes.Length; k++)
            {
                double start = 0.16 + k * 0.105;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 45) * Math.Exp(-dt * 1.55);
                double vibrato = 1 + 0.0025 * Math.Sin(2 * Math.PI * 5.2 * dt);
                sig += (Math.Sin(2 * Math.PI * notes[k] * vibrato * dt) * 0.72 + Math.Sin(2 * Math.PI * notes[k] * 2 * dt) * 0.24) * env * 0.19;
            }
            double shimmer = Math.Exp(-t * 1.45) * (Math.Sin(2 * Math.PI * 2637 * t) + 0.55 * Math.Sin(2 * Math.PI * 3136 * t));
            sig += shimmer * (0.035 + 0.045 * Math.Pow(Math.Max(0, Math.Sin(t * 17)), 8));
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.22) * 0.88, -0.98, 0.98);
        }
        return buf;
    }
    private static float[] SynthesizeShinyChime()
    {
        double[] notes = [1046.50, 1318.51, 1567.98, 2093.00, 2637.02];
        int n = (int)(SampleRate * 1.10);
        var buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            for (int k = 0; k < notes.Length; k++)
            {
                double start = k * 0.05;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 80.0) * Math.Exp(-dt * 2.9);
                double shimmer = 1.0 + 0.18 * Math.Sin(2 * Math.PI * 14.0 * dt);
                sig += Math.Sin(2 * Math.PI * notes[k] * dt) * env * shimmer * 0.24;
            }
            buf[i] = (float)Math.Clamp(sig * 0.55, -0.98, 0.98);
        }
        return buf;
    }

    private static float[] SynthesizeFoilRing()
    {
        double[] freqs = [880.0, 1320.0, 1760.0, 2349.32];
        int n = (int)(SampleRate * 0.95);
        var buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            foreach (var f in freqs)
                sig += Math.Sin(2 * Math.PI * f * t) * Math.Exp(-t * 3.4) * 0.22;
            buf[i] = (float)Math.Clamp(sig * 0.52, -0.98, 0.98);
        }
        return buf;
    }

    private static float[] SynthesizeHoloSweep()
    {
        double[] notes = [440.0, 554.37, 659.25, 880.0, 1108.73, 1318.51];
        int n = (int)(SampleRate * 1.30);
        var buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            double bassFreq = 110.0 * Math.Exp(-t * 1.2) + 55.0;
            sig += Math.Sin(2 * Math.PI * bassFreq * t) * Math.Exp(-t * 2.1) * 0.40;
            for (int k = 0; k < notes.Length; k++)
            {
                double start = k * 0.045;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 55.0) * Math.Exp(-dt * 2.0);
                double detune = 1.0 + 0.007 * Math.Sin(2 * Math.PI * 6.5 * dt);
                sig += (Math.Sin(2 * Math.PI * notes[k] * dt) + 0.5 * Math.Sin(2 * Math.PI * notes[k] * detune * dt)) * env * 0.15;
            }
            buf[i] = (float)Math.Clamp(sig * 0.58, -0.98, 0.98);
        }
        return buf;
    }

    // METABREAK: glitch-stutter impact frames -> colossal sub-bass reality shatter -> soaring harmonic overdrive
    private static float[] SynthesizeMetaBreakShatter()
    {
        double[] notes = [164.81, 246.94, 329.63, 493.88, 659.25, 987.77, 1318.51, 1975.53, 2637.02];
        int n = (int)(SampleRate * 2.75);
        var buf = new float[n];
        var rng = new Random(999);
        double[] impactTimes = [0.30, 0.47, 0.68];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            // Stuttering digital overload, followed by three staggered sub impacts.
            if (t < 0.34)
            {
                double gate = ((int)(t * 32) % 2 == 0) ? 1.0 : 0.08;
                double pitch = 120 + ((int)(t * 53) % 7) * 310;
                double grit = rng.NextDouble() * 2 - 1;
                sig += (Math.Tanh(Math.Sin(2 * Math.PI * pitch * t) * 3) * 0.38 + grit * 0.24) * gate;
            }
            foreach (double hit in impactTimes)
            {
                double dt = t - hit;
                if (dt >= 0 && dt < 0.95)
                {
                    double sub = 34 + 125 * Math.Exp(-dt * 4.4);
                    double gain = hit == 0.30 ? 0.7 : (hit == 0.47 ? 0.42 : 0.30);
                    sig += Math.Tanh(Math.Sin(2 * Math.PI * sub * dt) * 2.2) * Math.Exp(-dt * 2.6) * gain;
                    if (dt < 0.075) sig += (rng.NextDouble() * 2 - 1) * Math.Exp(-dt * 55) * gain * 0.35;
                }
            }
            // Dissonant chromatic rise resolves into a huge, shimmering octave stack.
            for (int k = 0; k < notes.Length; k++)
            {
                double start = 0.44 + k * 0.075;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 34) * Math.Exp(-dt * 1.12);
                double vibrato = 1 + 0.009 * Math.Sin(2 * Math.PI * (7 + k * 0.3) * dt);
                sig += (Math.Sin(2 * Math.PI * notes[k] * vibrato * dt) * 0.62 + Math.Sin(2 * Math.PI * notes[k] * 1.5 * dt) * 0.22 + Math.Sin(2 * Math.PI * notes[k] * 2 * dt) * 0.16) * env * 0.13;
            }
            double electricSweep = Math.Sin(2 * Math.PI * (520 + 1650 * t) * t) * Math.Exp(-Math.Max(0, t - 0.3) * 1.0);
            sig += electricSweep * (0.08 + 0.06 * Math.Sin(2 * Math.PI * 11 * t));
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.12) * 0.88, -0.98, 0.98);
        }
        return buf;
    }

    // 1. MAGMA: volcanic tectonic rumble -> molten warhorn blast + crackling lava eruption
    private static float[] SynthesizeMagmaEruption()
    {
        int n = (int)(SampleRate * 2.9);
        var buf = new float[n];
        var rng = new Random(108);
        double lp = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double noise = rng.NextDouble() * 2 - 1;
            lp += (noise - lp) * 0.04;
            double sig = lp * Math.Exp(-t * 0.9) * 0.65; // roaring magma rumble
            // Two heavy volcanic booms
            foreach (double hit in new[] { 0.05, 0.58 })
            {
                double dt = t - hit;
                if (dt >= 0 && dt < 1.1)
                {
                    double f = 28 + 115 * Math.Exp(-dt * 4.8);
                    sig += Math.Tanh(Math.Sin(2 * Math.PI * f * dt) * 2.8) * Math.Exp(-dt * 2.2) * (hit < 0.2 ? 0.82 : 0.52);
                }
            }
            // Low molten brass warhorn (D2 + A2 + D3)
            if (t >= 0.14)
            {
                double dt = t - 0.14;
                double env = Math.Min(1.0, dt * 12) * Math.Exp(-dt * 0.95);
                sig += (Math.Tanh(Math.Sin(2 * Math.PI * 73.42 * dt) * 2.4) * 0.45
                    + Math.Sin(2 * Math.PI * 110.0 * dt) * 0.28
                    + Math.Sin(2 * Math.PI * 146.83 * dt) * 0.22) * env * 0.42;
            }
            // Lava pop crackles
            if (rng.NextDouble() < 0.004 && t < 2.2) sig += (rng.NextDouble() * 2 - 1) * 0.35;
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.25) * 0.92, -0.98, 0.98);
        }
        return buf;
    }

    // 2. FROSTBURN: razor cryogenic glacier crack -> shimmering ice-shatter cascade + searing frost-fire sub roar
    private static float[] SynthesizeFrostburnShatter()
    {
        int n = (int)(SampleRate * 2.9);
        var buf = new float[n];
        var rng = new Random(109);
        double[] iceChimes = [1567.98, 1975.53, 2349.32, 2793.83, 3135.96, 3951.07];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            // Sub-zero impact + fire boom
            foreach (double hit in new[] { 0.0, 0.42 })
            {
                double dt = t - hit;
                if (dt >= 0 && dt < 0.9)
                {
                    double sub = 32 + 135 * Math.Exp(-dt * 6.0);
                    sig += Math.Tanh(Math.Sin(2 * Math.PI * sub * dt) * 2.3) * Math.Exp(-dt * 2.5) * (hit == 0 ? 0.75 : 0.48);
                    if (dt < 0.08) sig += (rng.NextDouble() * 2 - 1) * Math.Exp(-dt * 42) * 0.45;
                }
            }
            // Crystalline ice-shard cascade
            for (int k = 0; k < iceChimes.Length; k++)
            {
                double start = 0.08 + k * 0.065;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 90) * Math.Exp(-dt * 1.85);
                sig += (Math.Sin(2 * Math.PI * iceChimes[k] * dt) + 0.4 * Math.Sin(2 * Math.PI * iceChimes[k] * 1.498 * dt)) * env * 0.16;
            }
            // Searing frost-flame hiss
            sig += (rng.NextDouble() * 2 - 1) * Math.Exp(-t * 1.7) * Math.Sin(2 * Math.PI * 19 * t) * 0.14;
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.2) * 0.92, -0.98, 0.98);
        }
        return buf;
    }

    // 3. FRACTURED: dimensional glass shatter -> pitched prism tear + resonant crystal shards
    private static float[] SynthesizeFracturedPrism()
    {
        int n = (int)(SampleRate * 3.0);
        var buf = new float[n];
        var rng = new Random(110);
        double[] shards = [587.33, 880.0, 1174.66, 1760.0, 2349.32, 3135.96, 4186.01];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            // Sharp glass crack burst at t=0, t=0.14, t=0.32
            foreach (double hit in new[] { 0.0, 0.14, 0.32 })
            {
                double dt = t - hit;
                if (dt >= 0 && dt < 0.7)
                {
                    double sub = 35 + 160 * Math.Exp(-dt * 8.0);
                    sig += Math.Tanh(Math.Sin(2 * Math.PI * sub * dt) * 2.5) * Math.Exp(-dt * 3.0) * 0.55;
                    if (dt < 0.06) sig += (rng.NextDouble() * 2 - 1) * Math.Exp(-dt * 60) * 0.50;
                }
            }
            for (int k = 0; k < shards.Length; k++)
            {
                double start = 0.05 + k * 0.055;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 110) * Math.Exp(-dt * 1.5);
                double detune = 1.0 + 0.015 * Math.Sin(2 * Math.PI * (9 + k) * dt);
                sig += (Math.Sin(2 * Math.PI * shards[k] * dt) * 0.6 + Math.Sin(2 * Math.PI * shards[k] * detune * dt) * 0.4) * env * 0.14;
            }
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.2) * 0.92, -0.98, 0.98);
        }
        return buf;
    }

    // 4. DESECRATED: abyssal cathedral doom-bell -> crushing dark sub-drop + eerie tritone choir
    private static float[] SynthesizeDesecratedDoomBell()
    {
        int n = (int)(SampleRate * 3.2);
        var buf = new float[n];
        double[] bellPartials = [110.0, 164.81, 220.0, 311.13, 466.16, 622.25];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            // Crushing abyssal sub drop
            double sub = 26 + 98 * Math.Exp(-t * 3.4);
            sig += Math.Tanh(Math.Sin(2 * Math.PI * sub * t) * 2.6) * Math.Exp(-t * 1.55) * 0.80;
            // Cathedral doom bell toll (t=0 and t=0.65)
            foreach (double toll in new[] { 0.0, 0.65 })
            {
                double dt = t - toll;
                if (dt < 0) continue;
                double gain = toll == 0 ? 0.24 : 0.16;
                for (int k = 0; k < bellPartials.Length; k++)
                {
                    double env = Math.Min(1.0, dt * 65) * Math.Exp(-dt * (0.9 + k * 0.35));
                    sig += Math.Sin(2 * Math.PI * bellPartials[k] * dt) * env * gain;
                }
            }
            // Eerie tritone choir swell (C3 + F#3)
            if (t >= 0.25)
            {
                double dt = t - 0.25;
                double env = Math.Min(1.0, dt * 3.5) * Math.Exp(-dt * 0.85);
                double vib = 1.0 + 0.008 * Math.Sin(2 * Math.PI * 5.0 * dt);
                sig += (Math.Sin(2 * Math.PI * 130.81 * vib * dt) + Math.Sin(2 * Math.PI * 185.0 * vib * dt)) * env * 0.22;
            }
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.22) * 0.93, -0.98, 0.98);
        }
        return buf;
    }

    // 5. ENLIGHTENED: celestial pipe-organ crescendo -> angelic golden fifths + radiant diamond chimes
    private static float[] SynthesizeEnlightenedOrgan()
    {
        int n = (int)(SampleRate * 3.2);
        var buf = new float[n];
        double[] organChord = [130.81, 196.0, 261.63, 329.63, 392.0, 523.25, 659.25, 783.99, 1046.50];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            double sub = 32.7 + 90 * Math.Exp(-t * 4.2);
            sig += Math.Sin(2 * Math.PI * sub * t) * Math.Exp(-t * 1.6) * 0.65;
            for (int k = 0; k < organChord.Length; k++)
            {
                double start = k * 0.055;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 16) * Math.Exp(-dt * 0.78);
                sig += (Math.Sin(2 * Math.PI * organChord[k] * dt) * 0.7 + Math.Sin(2 * Math.PI * organChord[k] * 2 * dt) * 0.3) * env * 0.14;
            }
            // Heavenly high shimmer
            sig += Math.Sin(2 * Math.PI * 2093.0 * t) * Math.Exp(-t * 1.1) * (0.06 + 0.05 * Math.Sin(2 * Math.PI * 8 * t));
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.15) * 0.92, -0.98, 0.98);
        }
        return buf;
    }

    // 6. VOID: reverse gravitational vacuum-suction -> 65ms dead silence -> colossal 26Hz black-hole singularity boom
    private static float[] SynthesizeVoidSingularity()
    {
        int n = (int)(SampleRate * 3.4);
        var buf = new float[n];
        var rng = new Random(113);
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            if (t < 0.52)
            {
                // Reverse vacuum suction rise
                double p = t / 0.52;
                double freq = 48 + 720 * p * p * p;
                sig = (Math.Sin(2 * Math.PI * freq * t) * 0.55 + (rng.NextDouble() * 2 - 1) * 0.25) * (p * p) * 0.85;
            }
            else if (t >= 0.585)
            {
                // Colossal black-hole singularity drop!
                double dt = t - 0.585;
                double sub = 25 + 140 * Math.Exp(-dt * 3.2);
                sig += Math.Tanh(Math.Sin(2 * Math.PI * sub * dt) * 3.0) * Math.Exp(-dt * 1.25) * 0.92;
                if (dt < 0.09) sig += (rng.NextDouble() * 2 - 1) * Math.Exp(-dt * 35) * 0.55;
                // Secondary event-horizon aftershock
                if (dt >= 0.52)
                {
                    double dt2 = dt - 0.52;
                    double sub2 = 28 + 90 * Math.Exp(-dt2 * 4.0);
                    sig += Math.Tanh(Math.Sin(2 * Math.PI * sub2 * dt2) * 2.4) * Math.Exp(-dt2 * 1.8) * 0.52;
                }
                // Dark hollow violet harmonics
                double env = Math.Min(1.0, dt * 10) * Math.Exp(-dt * 0.85);
                sig += (Math.Sin(2 * Math.PI * 116.54 * dt) + 0.6 * Math.Sin(2 * Math.PI * 174.61 * dt) + 0.4 * Math.Sin(2 * Math.PI * 277.18 * dt)) * env * 0.22;
            }
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.25) * 0.95, -0.98, 0.98);
        }
        return buf;
    }

    // 7. DARK: brutal distorted industrial bass-cannon -> eclipse thunderclap + metallic shadow-scrape
    private static float[] SynthesizeDarkEclipseCannon()
    {
        int n = (int)(SampleRate * 3.3);
        var buf = new float[n];
        var rng = new Random(114);
        double[] hits = [0.0, 0.36, 0.78];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            foreach (double hit in hits)
            {
                double dt = t - hit;
                if (dt >= 0 && dt < 1.1)
                {
                    double f = 27 + 120 * Math.Exp(-dt * 5.0);
                    double g = hit == 0 ? 0.90 : (hit < 0.5 ? 0.62 : 0.48);
                    sig += Math.Tanh(Math.Sin(2 * Math.PI * f * dt) * 3.8) * Math.Exp(-dt * 2.1) * g;
                    if (dt < 0.08) sig += (rng.NextDouble() * 2 - 1) * Math.Exp(-dt * 42) * g * 0.45;
                }
            }
            // Metallic eclipse scrape
            double scrape = Math.Sin(2 * Math.PI * (340 + 480 * Math.Sin(t * 9)) * t) * Math.Exp(-t * 1.15) * 0.22;
            sig += Math.Tanh(scrape * 2.8);
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.28) * 0.95, -0.98, 0.98);
        }
        return buf;
    }

    // 8. GLITCH: frantic 64Hz bitcrushed cyber-stutter -> chromatic pitch jumps -> dual sub-bass slams
    private static float[] SynthesizeGlitchOverload()
    {
        int n = (int)(SampleRate * 3.3);
        var buf = new float[n];
        var rng = new Random(115);
        double[] notes = [261.63, 392.0, 523.25, 783.99, 1046.50, 1567.98, 2093.0];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            if (t < 0.55)
            {
                double gate = ((int)(t * 58) % 2 == 0) ? 1.0 : 0.04;
                double pitch = 140 + ((int)(t * 79) % 11) * 260;
                double raw = Math.Sin(2 * Math.PI * pitch * t) + 0.5 * (rng.NextDouble() * 2 - 1);
                // Bitcrush quantize
                sig += Math.Round(raw * 4.0) / 4.0 * gate * 0.65;
            }
            foreach (double hit in new[] { 0.42, 0.68, 1.02 })
            {
                double dt = t - hit;
                if (dt >= 0 && dt < 0.95)
                {
                    double sub = 29 + 145 * Math.Exp(-dt * 4.6);
                    sig += Math.Tanh(Math.Sin(2 * Math.PI * sub * dt) * 3.2) * Math.Exp(-dt * 2.1) * (hit < 0.5 ? 0.85 : 0.52);
                }
            }
            for (int k = 0; k < notes.Length; k++)
            {
                double start = 0.45 + k * 0.06;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 60) * Math.Exp(-dt * 1.2);
                double sq = Math.Sign(Math.Sin(2 * Math.PI * notes[k] * dt)) * 0.35 + Math.Sin(2 * Math.PI * notes[k] * 2 * dt) * 0.65;
                sig += sq * env * 0.14;
            }
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.22) * 0.95, -0.98, 0.98);
        }
        return buf;
    }

    // 9. OMNIPOTENT: triple colossal tectonic sub-drops + full orchestral brass-synth fifths + celestial shimmer
    private static float[] SynthesizeOmnipotentApocalypse()
    {
        int n = (int)(SampleRate * 3.6);
        var buf = new float[n];
        var rng = new Random(116);
        double[] chord = [65.41, 98.0, 130.81, 196.0, 261.63, 392.0, 523.25, 783.99, 1046.50, 1567.98];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            foreach (double hit in new[] { 0.0, 0.46, 0.94 })
            {
                double dt = t - hit;
                if (dt >= 0 && dt < 1.25)
                {
                    double sub = 24 + 135 * Math.Exp(-dt * 3.6);
                    double g = hit == 0 ? 0.92 : (hit < 0.6 ? 0.68 : 0.55);
                    sig += Math.Tanh(Math.Sin(2 * Math.PI * sub * dt) * 3.0) * Math.Exp(-dt * 1.65) * g;
                    if (dt < 0.09) sig += (rng.NextDouble() * 2 - 1) * Math.Exp(-dt * 38) * g * 0.42;
                }
            }
            for (int k = 0; k < chord.Length; k++)
            {
                double start = 0.12 + k * 0.06;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 18) * Math.Exp(-dt * 0.72);
                double vib = 1.0 + 0.004 * Math.Sin(2 * Math.PI * 5.8 * dt);
                sig += Math.Tanh(Math.Sin(2 * Math.PI * chord[k] * vib * dt) * 1.6) * env * 0.13;
            }
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.25) * 0.96, -0.98, 0.98);
        }
        return buf;
    }

    // 10. MYTHIC (150x): hyper-mythic quad-layered sub-earthquake + soaring magenta/violet arpeggio supernova
    private static float[] SynthesizeMythicSupernova()
    {
        int n = (int)(SampleRate * 3.7);
        var buf = new float[n];
        var rng = new Random(117);
        double[] arp = [146.83, 220.0, 293.66, 369.99, 440.0, 587.33, 739.99, 880.0, 1174.66, 1479.98, 1760.0, 2349.32];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            foreach (double hit in new[] { 0.0, 0.38, 0.82, 1.32 })
            {
                double dt = t - hit;
                if (dt >= 0 && dt < 1.2)
                {
                    double sub = 25 + 140 * Math.Exp(-dt * 3.8);
                    double g = hit == 0 ? 0.92 : (hit < 0.5 ? 0.66 : 0.48);
                    sig += Math.Tanh(Math.Sin(2 * Math.PI * sub * dt) * 2.9) * Math.Exp(-dt * 1.75) * g;
                    if (dt < 0.07) sig += (rng.NextDouble() * 2 - 1) * Math.Exp(-dt * 45) * g * 0.38;
                }
            }
            for (int k = 0; k < arp.Length; k++)
            {
                double start = 0.08 + k * 0.055;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 32) * Math.Exp(-dt * 0.82);
                double det = 1.0 + 0.008 * Math.Sin(2 * Math.PI * (6.5 + k * 0.25) * dt);
                sig += (Math.Sin(2 * Math.PI * arp[k] * dt) * 0.65 + Math.Sin(2 * Math.PI * arp[k] * det * dt) * 0.35) * env * 0.13;
            }
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.25) * 0.96, -0.98, 0.98);
        }
        return buf;
    }

    // 11. PRIMORDIAL (250x): First-Flame Big Bang detonation + roaring plasma firestorm + ancient warcry
    private static float[] SynthesizePrimordialBigBang()
    {
        int n = (int)(SampleRate * 3.9);
        var buf = new float[n];
        var rng = new Random(118);
        double lp = 0;
        double[] horns = [55.0, 82.41, 110.0, 164.81, 220.0, 329.63, 440.0, 659.25];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double noise = rng.NextDouble() * 2 - 1;
            lp += (noise - lp) * 0.055;
            double sig = lp * Math.Exp(-t * 0.65) * 0.72; // roaring plasma firestorm
            foreach (double hit in new[] { 0.0, 0.44, 0.96, 1.52 })
            {
                double dt = t - hit;
                if (dt >= 0 && dt < 1.4)
                {
                    double sub = 22 + 155 * Math.Exp(-dt * 3.4);
                    double g = hit == 0 ? 0.96 : (hit < 0.6 ? 0.72 : 0.56);
                    sig += Math.Tanh(Math.Sin(2 * Math.PI * sub * dt) * 3.4) * Math.Exp(-dt * 1.45) * g;
                    if (dt < 0.11) sig += noise * Math.Exp(-dt * 30) * g * 0.52;
                }
            }
            for (int k = 0; k < horns.Length; k++)
            {
                double start = 0.10 + k * 0.07;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 14) * Math.Exp(-dt * 0.68);
                sig += Math.Tanh(Math.Sin(2 * Math.PI * horns[k] * dt) * 2.2) * env * 0.14;
            }
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.30) * 0.97, -0.98, 0.98);
        }
        return buf;
    }

    // 12. ONE ABOVE ALL (500x): Supreme Creator's Judgment — omniversal gong + sub-24Hz shockwave + radiant choir
    private static float[] SynthesizeOneAboveAllJudgment()
    {
        int n = (int)(SampleRate * 4.1);
        var buf = new float[n];
        var rng = new Random(119);
        double[] choir = [130.81, 196.0, 261.63, 329.63, 392.0, 523.25, 659.25, 783.99, 1046.50, 1318.51, 1567.98, 2093.0];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            // Omniversal gong + colossal sub shockwaves
            foreach (double hit in new[] { 0.0, 0.52, 1.12 })
            {
                double dt = t - hit;
                if (dt >= 0 && dt < 1.8)
                {
                    double sub = 23 + 148 * Math.Exp(-dt * 3.1);
                    double g = hit == 0 ? 0.96 : (hit < 0.7 ? 0.70 : 0.55);
                    sig += Math.Tanh(Math.Sin(2 * Math.PI * sub * dt) * 3.1) * Math.Exp(-dt * 1.30) * g;
                    if (dt < 0.10) sig += (rng.NextDouble() * 2 - 1) * Math.Exp(-dt * 32) * g * 0.45;
                }
            }
            // Transcendental radiant choir & blinding diamond bell chimes
            for (int k = 0; k < choir.Length; k++)
            {
                double start = 0.06 + k * 0.06;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 15) * Math.Exp(-dt * 0.62);
                double vib = 1.0 + 0.005 * Math.Sin(2 * Math.PI * 5.4 * dt);
                sig += (Math.Sin(2 * Math.PI * choir[k] * vib * dt) * 0.72 + Math.Sin(2 * Math.PI * choir[k] * 2 * dt) * 0.28) * env * 0.12;
            }
            sig += (Math.Sin(2 * Math.PI * 3135.96 * t) + 0.6 * Math.Sin(2 * Math.PI * 4186.01 * t)) * Math.Exp(-t * 0.75) * (0.05 + 0.04 * Math.Sin(2 * Math.PI * 12 * t));
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.25) * 0.97, -0.98, 0.98);
        }
        return buf;
    }

    // 13. IMAGINEDYING (1,000x): 4-hit earth-shattering crimson-void bass cannon + frantic glitch tear + boss overdrive
    private static float[] SynthesizeImagineDyingCataclysm()
    {
        int n = (int)(SampleRate * 4.3);
        var buf = new float[n];
        var rng = new Random(120);
        double[] notes = [110.0, 164.81, 220.0, 329.63, 440.0, 659.25, 880.0, 1318.51, 1760.0, 2637.02];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            // Frantic glitch-tear intro
            if (t < 0.48)
            {
                double gate = ((int)(t * 64) % 2 == 0) ? 1.0 : 0.03;
                double pitch = 95 + ((int)(t * 87) % 13) * 290;
                sig += Math.Tanh((Math.Sin(2 * Math.PI * pitch * t) * 2.5 + (rng.NextDouble() * 2 - 1) * 0.7)) * gate * 0.70;
            }
            // 4 colossal crimson-void bass-cannon impacts!
            foreach (double hit in new[] { 0.34, 0.64, 1.02, 1.56 })
            {
                double dt = t - hit;
                if (dt >= 0 && dt < 1.45)
                {
                    double sub = 22 + 165 * Math.Exp(-dt * 3.3);
                    double g = hit < 0.4 ? 0.98 : (hit < 0.8 ? 0.78 : 0.62);
                    sig += Math.Tanh(Math.Sin(2 * Math.PI * sub * dt) * 3.8) * Math.Exp(-dt * 1.45) * g;
                    if (dt < 0.10) sig += (rng.NextDouble() * 2 - 1) * Math.Exp(-dt * 34) * g * 0.55;
                }
            }
            // Soaring overdrive boss chord
            for (int k = 0; k < notes.Length; k++)
            {
                double start = 0.40 + k * 0.065;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 24) * Math.Exp(-dt * 0.65);
                double vib = 1.0 + 0.011 * Math.Sin(2 * Math.PI * (8 + k * 0.4) * dt);
                sig += Math.Tanh(Math.Sin(2 * Math.PI * notes[k] * vib * dt) * 1.9) * env * 0.13;
            }
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.32) * 0.98, -0.98, 0.98);
        }
        return buf;
    }

    // 14. GALAXY (1,500x): interstellar gravitational swell -> cosmic harp sweep -> triple sub-22Hz supernova detonations -> starfield harmonics
    private static float[] SynthesizeGalaxyBirth()
    {
        int n = (int)(SampleRate * 4.6);
        var buf = new float[n];
        var rng = new Random(121);
        double[] cosmicScale = [130.81, 146.83, 196.0, 220.0, 261.63, 293.66, 392.0, 440.0, 523.25, 587.33, 783.99, 880.0, 1046.50, 1567.98, 2093.0, 3135.96];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            // Interstellar gravitational intake (0.0 -> 0.42s)
            if (t < 0.42)
            {
                double p = t / 0.42;
                double freq = 38 + 880 * p * p * p;
                sig += Math.Sin(2 * Math.PI * freq * t) * p * p * 0.75;
            }
            // Triple colossal supernova detonations!
            foreach (double hit in new[] { 0.45, 1.05, 1.72 })
            {
                double dt = t - hit;
                if (dt >= 0 && dt < 1.85)
                {
                    double sub = 21 + 175 * Math.Exp(-dt * 2.9);
                    double g = hit < 0.6 ? 0.98 : (hit < 1.2 ? 0.78 : 0.64);
                    sig += Math.Tanh(Math.Sin(2 * Math.PI * sub * dt) * 3.5) * Math.Exp(-dt * 1.15) * g;
                    if (dt < 0.12) sig += (rng.NextDouble() * 2 - 1) * Math.Exp(-dt * 28) * g * 0.55;
                }
            }
            // Cosmic harp & nebula choir sweep
            for (int k = 0; k < cosmicScale.Length; k++)
            {
                double start = 0.46 + k * 0.055;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 28) * Math.Exp(-dt * 0.58);
                double shimmer = 1.0 + 0.007 * Math.Sin(2 * Math.PI * (6.2 + k * 0.2) * dt);
                sig += (Math.Sin(2 * Math.PI * cosmicScale[k] * shimmer * dt) * 0.68 + Math.Sin(2 * Math.PI * cosmicScale[k] * 2 * dt) * 0.32) * env * 0.105;
            }
            // Glittering starfield overtone twinkle
            if (t >= 0.55)
            {
                double dt = t - 0.55;
                double twinkle = (Math.Sin(2 * Math.PI * 2637.02 * dt) + 0.7 * Math.Sin(2 * Math.PI * 3520.0 * dt)) * Math.Exp(-dt * 0.65);
                sig += twinkle * (0.04 + 0.05 * Math.Pow(Math.Max(0, Math.Sin(dt * 14)), 6));
            }
            buf[i] = (float)Math.Clamp(Math.Tanh(sig * 1.28) * 0.98, -0.98, 0.98);
        }
        return buf;
    }
    private static float[] SynthesizeChord(double[] freqs, double duration, double gain)
    {
        int n = (int)(SampleRate * duration);
        var buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double env = Math.Min(1.0, t * 80.0) * Math.Exp(-t * 8.0);
            double sig = 0;
            foreach (var f in freqs) sig += Math.Sin(2 * Math.PI * f * t);
            buf[i] = (float)((sig / freqs.Length) * env * gain);
        }
        return buf;
    }

    private static float[] SynthesizeArpeggio(double[] freqs, double stepSec, double duration, double gain)
    {
        int n = (int)(SampleRate * duration);
        var buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            for (int k = 0; k < freqs.Length; k++)
            {
                double start = k * stepSec;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 70.0) * Math.Exp(-dt * 4.5);
                sig += Math.Sin(2 * Math.PI * freqs[k] * dt) * env * 0.35;
            }
            buf[i] = (float)Math.Clamp(sig * gain, -0.98, 0.98);
        }
        return buf;
    }

    private static byte[] WrapWavScaled(float[] pcm, double volume)
    {
        using var ms = new MemoryStream(44 + pcm.Length * 2);
        using var bw = new BinaryWriter(ms);
        int dataBytes = pcm.Length * 2;
        bw.Write("RIFF"u8);
        bw.Write(36 + dataBytes);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(SampleRate);
        bw.Write(SampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(dataBytes);
        for (int i = 0; i < pcm.Length; i++)
        {
            short s = (short)Math.Clamp(pcm[i] * volume * short.MaxValue, short.MinValue, short.MaxValue);
            bw.Write(s);
        }
        return ms.ToArray();
    }

    public void Dispose()
    {
        PlaySound(IntPtr.Zero, IntPtr.Zero, SndPurge);
        FreeBakedWavs();
    }
}
