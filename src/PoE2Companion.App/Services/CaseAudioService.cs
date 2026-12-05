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
        _clips["unlock"] = SynthesizeUnlockClack();
        _clips["tick"] = SynthesizeReelTick();
        _clips["peg"] = SynthesizePlinkoPeg();
        _clips["reveal_common"] = SynthesizeChord([523.25, 659.25], 0.26, 0.25);
        _clips["reveal_rare"] = SynthesizeArpeggio([523.25, 659.25, 783.99, 1046.50], 0.055, 0.45, 0.32);
        _clips["reveal_gold"] = SynthesizeGoldImpactFanfare();
        _clips["reveal_glitter"] = SynthesizeArpeggio([1318.51, 1567.98, 1760.0, 2093.0, 2637.02], 0.045, 0.72, 0.36);
        _clips["reveal_shiny"] = SynthesizeShinyChime();
        _clips["reveal_foil"] = SynthesizeFoilRing();
        _clips["reveal_pearl"] = SynthesizeArpeggio([587.33, 739.99, 880.0, 1174.66, 1479.98], 0.065, 0.95, 0.38);
        _clips["reveal_holo"] = SynthesizeHoloSweep();
        _clips["reveal_metabreak"] = SynthesizeMetaBreakShatter();
        _clips["slot_win"] = SynthesizeArpeggio([659.25, 783.99, 1046.50, 1318.51, 1567.98], 0.05, 0.65, 0.40);
        _clips["forge_charge"] = SynthesizeForgeCharge();
        _clips["singularity_impact"] = SynthesizeArpeggio([65.4, 98.0, 146.8, 220.0, 440.0, 880.0, 1760.0], 0.12, 1.25, 0.58);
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
            CaseItemVariant.MetaBreak => "reveal_metabreak",
            CaseItemVariant.Holographic => "reveal_holo",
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
        if (!IsEnabled || vol <= 0.005 || !_clips.TryGetValue(key, out var samples))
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
