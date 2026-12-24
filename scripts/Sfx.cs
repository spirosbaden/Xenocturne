using Godot;
using System;
using System.Collections.Generic;

namespace Xenocturne;

/// <summary>
/// Fully procedural sound design: deep bass hums, electric drones, sharp laser
/// snaps. Every sound is synthesized at runtime into an AudioStreamWav, so the
/// project ships zero audio assets. Quiet, atmospheric, no explosions.
/// </summary>
public partial class Sfx : Node
{
    public static Sfx Instance { get; private set; }

    private const int Rate = 22050;
    private AudioStreamPlayer[] _players;
    private AudioStreamPlayer _drone;
    private readonly Dictionary<string, AudioStreamWav> _cache = new();
    private readonly Random _rand = new();
    private int _next;
    private float _lastKill;

    public override void _Ready()
    {
        Instance = this;
        _players = new AudioStreamPlayer[14];
        for (int i = 0; i < _players.Length; i++)
        {
            _players[i] = new AudioStreamPlayer();
            AddChild(_players[i]);
        }

        BuildAll();
        StartDrone();
    }

    // ---------------------------------------------------------------- synth

    private static AudioStreamWav ToWav(float[] samples, bool loop = false)
    {
        var data = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short s = (short)(Math.Clamp(samples[i], -1f, 1f) * 32767f);
            data[i * 2] = (byte)(s & 0xFF);
            data[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
        }
        var wav = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = Rate,
            Stereo = false,
            Data = data,
        };
        if (loop)
        {
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopEnd = data.Length;
        }
        return wav;
    }

    private float[] Render(float duration, Func<float, float, float> fn)
    {
        int n = (int)(duration * Rate);
        var buf = new float[n];
        for (int i = 0; i < n; i++)
            buf[i] = fn((float)i / Rate, (float)i / n);
        return buf;
    }

    // simple deterministic noise
    private static float HashNoise(int i, int seed)
    {
        uint x = (uint)(i * 2654435761 + seed * 97);
        x ^= x >> 13; x *= 1274126177; x ^= x >> 16;
        return (x & 0xFFFF) / 32768f - 1f;
    }

    private static float SweepPhase(float t, float f0, float f1) =>
        2f * (float)Math.PI * (f0 * t + (f1 - f0) * t * t * 0.5f);

    private void BuildAll()
    {
        // Pulse shot: short electric snap, fast downward chirp.
        _cache["pulse"] = ToWav(Render(0.09f, (t, u) =>
            (float)Math.Sin(SweepPhase(t, 1100f, 320f)) * (1f - u) * (1f - u) * 0.5f));

        // Beam charge: rising hum.
        _cache["charge"] = ToWav(Render(0.5f, (t, u) =>
            (float)Math.Sin(SweepPhase(t, 140f, 520f)) * u * u * 0.22f
            + (float)Math.Sin(SweepPhase(t, 141.5f, 523f)) * u * u * 0.12f));

        // Beam fire: bright zap + noise crack.
        _cache["beam"] = ToWav(Render(0.28f, (t, u) =>
            ((float)Math.Sin(SweepPhase(t, 1600f, 240f)) * 0.5f
            + HashNoise((int)(t * Rate), 7) * (1f - u) * 0.35f)
            * Math.Min(1f, u * 12f) * (1f - u)));

        // Marksman shot: sharp crack.
        _cache["snipe"] = ToWav(Render(0.11f, (t, u) =>
            ((float)Math.Sin(SweepPhase(t, 2100f, 500f)) * 0.55f
            + HashNoise((int)(t * Rate), 3) * 0.25f) * (1f - u) * (1f - u)));

        // Barrier raise: deep resonant hum.
        _cache["barrier"] = ToWav(Render(0.45f, (t, u) =>
            ((float)Math.Sin(SweepPhase(t, 62f, 58f)) * 0.55f
            + (float)Math.Sin(SweepPhase(t, 124f, 116f)) * 0.25f
            + (float)Math.Sin(SweepPhase(t, 186f, 174f)) * 0.1f)
            * Math.Min(1f, u * 6f) * (1f - u * 0.6f)));

        // Barrier shatter: filtered noise burst.
        _cache["shatter"] = ToWav(Render(0.22f, (t, u) =>
            HashNoise((int)(t * Rate), 11) * (1f - u) * (1f - u) * 0.4f
            + (float)Math.Sin(SweepPhase(t, 220f, 90f)) * (1f - u) * 0.2f));

        // Mortar lob: soft deep thump.
        _cache["lob"] = ToWav(Render(0.18f, (t, u) =>
            (float)Math.Sin(SweepPhase(t, 150f, 55f)) * (1f - u) * 0.6f));

        // Plasma pool: glistening low shimmer.
        _cache["pool"] = ToWav(Render(0.35f, (t, u) =>
            ((float)Math.Sin(2f * (float)Math.PI * 320f * t + (float)Math.Sin(2f * (float)Math.PI * 7f * t) * 2f) * 0.18f
            + HashNoise((int)(t * Rate), 5) * 0.06f) * Math.Min(1f, u * 8f) * (1f - u)));

        // Stasis field: airy detuned shimmer.
        _cache["stasis"] = ToWav(Render(0.6f, (t, u) =>
            ((float)Math.Sin(2f * (float)Math.PI * 610f * t) + (float)Math.Sin(2f * (float)Math.PI * 615f * t)) * 0.5f
            * Math.Min(1f, u * 4f) * (1f - u) * 0.16f));

        // Kill tick: tiny click.
        _cache["kill"] = ToWav(Render(0.05f, (t, u) =>
            HashNoise((int)(t * Rate), 13) * (1f - u) * 0.25f));

        // Coin / reward blip.
        _cache["coin"] = ToWav(Render(0.09f, (t, u) =>
            (float)Math.Sin(SweepPhase(t, 880f, 1420f)) * (1f - u) * 0.22f));

        // Tower placed: solid thunk.
        _cache["place"] = ToWav(Render(0.12f, (t, u) =>
            (float)Math.Sin(SweepPhase(t, 240f, 110f)) * (1f - u) * (1f - u) * 0.5f
            + HashNoise((int)(t * Rate), 17) * (1f - u) * 0.1f));

        // Denied: low buzz.
        _cache["deny"] = ToWav(Render(0.16f, (t, u) =>
            (float)Math.Sin(2f * (float)Math.PI * 96f * t) * (1f - u) * 0.3f));

        // UI tap.
        _cache["tap"] = ToWav(Render(0.04f, (t, u) =>
            (float)Math.Sin(2f * (float)Math.PI * 660f * t) * (1f - u) * 0.15f));

        // Victory: slow ascending fifth pad.
        _cache["win"] = ToWav(Render(1.2f, (t, u) =>
            ((float)Math.Sin(2f * (float)Math.PI * 220f * t) * 0.3f
            + (float)Math.Sin(2f * (float)Math.PI * 330f * t) * 0.2f * u
            + (float)Math.Sin(2f * (float)Math.PI * 440f * t) * 0.15f * u * u)
            * Math.Min(1f, u * 5f) * (1f - u * 0.7f)));

        // Defeat: descending drone.
        _cache["lose"] = ToWav(Render(1.4f, (t, u) =>
            ((float)Math.Sin(SweepPhase(t, 180f, 60f)) * 0.4f
            + (float)Math.Sin(SweepPhase(t, 90.7f, 30.5f)) * 0.3f)
            * Math.Min(1f, u * 4f) * (1f - u)));
    }

    private void StartDrone()
    {
        // Seamless 4s ambient loop: integer cycle counts => perfect loop.
        var buf = Render(4f, (t, u) =>
        {
            float lfo = (float)Math.Sin(2f * (float)Math.PI * 0.25f * t);
            return ((float)Math.Sin(2f * (float)Math.PI * 55f * t) * 0.5f
                  + (float)Math.Sin(2f * (float)Math.PI * 110f * t) * 0.22f * (0.6f + 0.4f * lfo)
                  + (float)Math.Sin(2f * (float)Math.PI * 165f * t) * 0.08f * (0.6f - 0.4f * lfo)) * 0.16f;
        });
        _drone = new AudioStreamPlayer { VolumeDb = -14f };
        _drone.Stream = ToWav(buf, loop: true);
        AddChild(_drone);
        _drone.Play();
    }

    // ------------------------------------------------------------- playback

    public static void Play(string name, float volumeDb = 0f, float pitch = 1f)
    {
        Instance?.PlayInternal(name, volumeDb, pitch);
    }

    public static void KillThrottled()
    {
        var inst = Instance;
        if (inst == null) return;
        float now = (float)Engine.GetProcessFrames() * 0.016f;
        if (now - inst._lastKill < 0.06f) return;
        inst._lastKill = now;
        inst.PlayInternal("kill", -6f, 1f);
    }

    private void PlayInternal(string name, float volumeDb, float pitch)
    {
        if (!_cache.TryGetValue(name, out var wav)) return;
        var p = _players[_next];
        _next = (_next + 1) % _players.Length;
        p.Stream = wav;
        p.VolumeDb = volumeDb;
        p.PitchScale = pitch * (1f + (float)(_rand.NextDouble() - 0.5) * 0.08f);
        p.Play();
    }
}
