using System.IO;
using System.Runtime.InteropServices;
using PoE2Companion.Core.Models;

namespace PoE2Companion.App.Services;

/// <summary>
/// Zero-dependency procedural CS:GO-style case sound engine.
/// Synthesizes crisp 44.1kHz 16-bit PCM WAV buffers in memory and plays them asynchronously via Win32 PlaySound.
/// </summary>
public sealed class CaseAudioService : IDisposable
{
    private const int SampleRate = 44100;
    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndMemory = 0x0004;

    [DllImport("winmm.dll", SetLastError = false)]
    private static extern bool PlaySound(IntPtr pszSound, IntPtr hmod, uint fdwSound);

    private readonly Dictionary<string, (byte[] Data, GCHandle Handle)> _clips = new();
    private DateTime _lastTickUtc = DateTime.MinValue;

    public bool IsEnabled { get; set; } = true;

    public CaseAudioService()
    {
        Register("unlock", SynthesizeUnlockClack());
        Register("tick", SynthesizeReelTick());
        Register("reveal_common", SynthesizeChord([523.25, 659.25], 0.28, 0.24));
        Register("reveal_rare", SynthesizeArpeggio([523.25, 659.25, 783.99, 1046.50], 0.06, 0.42, 0.28));
        Register("reveal_gold", SynthesizeGoldFanfare());
        Register("reveal_shiny", SynthesizeShinyChime());
        Register("reveal_holo", SynthesizeHoloSweep());
    }

    public void PlayUnlock() => PlayClip("unlock");

    public void PlayReelTick()
    {
        // Throttle ticks slightly so multi-spin doesn't spam faster than 38ms
        var now = DateTime.UtcNow;
        if ((now - _lastTickUtc).TotalMilliseconds < 38)
            return;
        _lastTickUtc = now;
        PlayClip("tick");
    }

    public void PlayReveal(CaseItemRarity rarity, CaseItemVariant variant)
    {
        if (variant == CaseItemVariant.Holographic)
            PlayClip("reveal_holo");
        else if (variant == CaseItemVariant.Shiny)
            PlayClip("reveal_shiny");
        else if (rarity == CaseItemRarity.ExceedinglyRare)
            PlayClip("reveal_gold");
        else if (rarity is CaseItemRarity.Covert or CaseItemRarity.Classified)
            PlayClip("reveal_rare");
        else
            PlayClip("reveal_common");
    }

    private void PlayClip(string key)
    {
        if (!IsEnabled || !_clips.TryGetValue(key, out var clip))
            return;
        try
        {
            PlaySound(clip.Handle.AddrOfPinnedObject(), IntPtr.Zero, SndMemory | SndAsync | SndNoDefault);
        }
        catch { }
    }

    private void Register(string key, byte[] wav)
    {
        var handle = GCHandle.Alloc(wav, GCHandleType.Pinned);
        _clips[key] = (wav, handle);
    }

    // Crisp CS:GO metallic case-latch unlock double-clack
    private static byte[] SynthesizeUnlockClack()
    {
        int samples = (int)(SampleRate * 0.16);
        var buf = new short[samples];
        var rng = new Random(42);
        for (int i = 0; i < samples; i++)
        {
            double t = (double)i / SampleRate;
            double s = 0;
            // First metallic click (0..45ms)
            if (t < 0.045)
            {
                double env = Math.Exp(-t * 95.0);
                double freq = 1400 - t * 9000;
                s += (Math.Sin(2 * Math.PI * Math.Max(300, freq) * t) * 0.65 + (rng.NextDouble() * 2 - 1) * 0.35) * env;
            }
            // Second lock snap (65..140ms)
            if (t >= 0.065)
            {
                double dt = t - 0.065;
                double env = Math.Exp(-dt * 65.0);
                s += (Math.Sin(2 * Math.PI * 920 * dt) * 0.6 + Math.Sin(2 * Math.PI * 2250 * dt) * 0.4) * env;
            }
            buf[i] = ClampPcm(s * 0.42);
        }
        return WrapWav(buf);
    }

    // Iconic CS:GO roulette card-crossing tick (short crisp 26ms wooden-plastic click)
    private static byte[] SynthesizeReelTick()
    {
        int samples = (int)(SampleRate * 0.026);
        var buf = new short[samples];
        for (int i = 0; i < samples; i++)
        {
            double t = (double)i / SampleRate;
            double env = Math.Exp(-t * 190.0);
            double freq = 1850.0 * Math.Exp(-t * 48.0) + 420.0;
            double sig = (Math.Sin(2 * Math.PI * freq * t) * 0.75 + Math.Sin(2 * Math.PI * freq * 2.1 * t) * 0.25) * env;
            buf[i] = ClampPcm(sig * 0.34);
        }
        return WrapWav(buf);
    }

    // Triumphant CS:GO Gold Drop fanfare chord
    private static byte[] SynthesizeGoldFanfare()
    {
        double[] notes = [523.25, 659.25, 783.99, 1046.50, 1318.51]; // C5-E5-G5-C6-E6
        int samples = (int)(SampleRate * 1.15);
        var buf = new short[samples];
        for (int i = 0; i < samples; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            // Warm sub-bass punch
            sig += Math.Sin(2 * Math.PI * 130.81 * t) * Math.Exp(-t * 3.2) * 0.32;
            for (int n = 0; n < notes.Length; n++)
            {
                double start = n * 0.065;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 60.0) * Math.Exp(-dt * 2.4);
                sig += (Math.Sin(2 * Math.PI * notes[n] * dt) * 0.7 + Math.Sin(2 * Math.PI * notes[n] * 2.0 * dt) * 0.25) * env * 0.22;
            }
            buf[i] = ClampPcm(sig * 0.52);
        }
        return WrapWav(buf);
    }

    // Crystalline high-octave Shiny diamond chime
    private static byte[] SynthesizeShinyChime()
    {
        double[] notes = [1046.50, 1318.51, 1567.98, 2093.00, 2637.02]; // High sparkle C6..E7
        int samples = (int)(SampleRate * 1.05);
        var buf = new short[samples];
        for (int i = 0; i < samples; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            for (int n = 0; n < notes.Length; n++)
            {
                double start = n * 0.055;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 80.0) * Math.Exp(-dt * 3.1);
                double shimmer = 1.0 + 0.18 * Math.Sin(2 * Math.PI * 14.0 * dt);
                sig += Math.Sin(2 * Math.PI * notes[n] * dt) * env * shimmer * 0.22;
            }
            buf[i] = ClampPcm(sig * 0.46);
        }
        return WrapWav(buf);
    }

    // Futuristic iridescent Holographic synth sweep + sub-bass drop
    private static byte[] SynthesizeHoloSweep()
    {
        double[] notes = [440.0, 554.37, 659.25, 880.0, 1108.73, 1318.51]; // A major shimmer
        int samples = (int)(SampleRate * 1.25);
        var buf = new short[samples];
        for (int i = 0; i < samples; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            // Deep prism bass drop
            double bassFreq = 110.0 * Math.Exp(-t * 1.1) + 55.0;
            sig += Math.Sin(2 * Math.PI * bassFreq * t) * Math.Exp(-t * 2.2) * 0.36;
            // Sweeping prismatic chord
            for (int n = 0; n < notes.Length; n++)
            {
                double start = n * 0.045;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 50.0) * Math.Exp(-dt * 2.1);
                double detune = 1.0 + 0.006 * Math.Sin(2 * Math.PI * 6.5 * dt);
                sig += (Math.Sin(2 * Math.PI * notes[n] * dt) + 0.5 * Math.Sin(2 * Math.PI * notes[n] * detune * dt)) * env * 0.14;
            }
            buf[i] = ClampPcm(sig * 0.50);
        }
        return WrapWav(buf);
    }

    private static byte[] SynthesizeChord(double[] freqs, double duration, double gain)
    {
        int samples = (int)(SampleRate * duration);
        var buf = new short[samples];
        for (int i = 0; i < samples; i++)
        {
            double t = (double)i / SampleRate;
            double env = Math.Min(1.0, t * 80.0) * Math.Exp(-t * 8.0);
            double sig = 0;
            foreach (var f in freqs) sig += Math.Sin(2 * Math.PI * f * t);
            buf[i] = ClampPcm((sig / freqs.Length) * env * gain);
        }
        return WrapWav(buf);
    }

    private static byte[] SynthesizeArpeggio(double[] freqs, double stepSec, double duration, double gain)
    {
        int samples = (int)(SampleRate * duration);
        var buf = new short[samples];
        for (int i = 0; i < samples; i++)
        {
            double t = (double)i / SampleRate;
            double sig = 0;
            for (int n = 0; n < freqs.Length; n++)
            {
                double start = n * stepSec;
                if (t < start) continue;
                double dt = t - start;
                double env = Math.Min(1.0, dt * 70.0) * Math.Exp(-dt * 5.5);
                sig += Math.Sin(2 * Math.PI * freqs[n] * dt) * env * 0.35;
            }
            buf[i] = ClampPcm(sig * gain);
        }
        return WrapWav(buf);
    }

    private static short ClampPcm(double sample) =>
        (short)Math.Clamp(sample * short.MaxValue, short.MinValue, short.MaxValue);

    private static byte[] WrapWav(short[] pcm)
    {
        using var ms = new MemoryStream(44 + pcm.Length * 2);
        using var bw = new BinaryWriter(ms);
        int dataBytes = pcm.Length * 2;
        bw.Write("RIFF"u8);
        bw.Write(36 + dataBytes);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)1); // Mono
        bw.Write(SampleRate);
        bw.Write(SampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(dataBytes);
        foreach (var s in pcm) bw.Write(s);
        return ms.ToArray();
    }

    public void Dispose()
    {
        foreach (var clip in _clips.Values)
        {
            if (clip.Handle.IsAllocated)
                clip.Handle.Free();
        }
        _clips.Clear();
    }
}
