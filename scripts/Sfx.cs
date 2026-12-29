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

    // Sound categories routed to their own audio bus so the settings screen can
    // mix them independently: alien voices vs tower weapons. Everything else
    // (UI taps, coins, victory/defeat stingers) stays on Master.
    private static readonly HashSet<string> VoiceSounds = new()
    {
        "echo", "moan", "chirp", "shriek",
    };
    private static readonly HashSet<string> WeaponSounds = new()
    {
        "pulse", "charge", "beam", "snipe", "barrier", "shatter",
        "lob", "pool", "stasis", "kill", "place",
    };

    public override void _Ready()
    {
        Instance = this;
        _players = new AudioStreamPlayer[14];
        for (int i = 0; i < _players.Length; i++)
        {
            _players[i] = new AudioStreamPlayer();
            AddChild(_players[i]);
        }

        EnsureBus("Voices");
        EnsureBus("Weapons");

        BuildAll();
        StartDrone();

        // Restore the saved mix (GameState is an earlier autoload, already ready).
        var gs = GetNodeOrNull<GameState>("/root/GameState");
        if (gs != null) ApplyVolumes(gs.VolumeVoices, gs.VolumeWeapons);
    }

    // ---------------------------------------------------------- volume mix

    /// <summary>Creates an audio bus if missing (new buses automatically feed Master).</summary>
    private static int EnsureBus(string name)
    {
        int i = AudioServer.GetBusIndex(name);
        if (i < 0)
        {
            AudioServer.AddBus();
            i = AudioServer.BusCount - 1;
            AudioServer.SetBusName(i, name);
        }
        return i;
    }

    /// <summary>Sets the two mix channels from linear 0..1 volumes.</summary>
    public static void ApplyVolumes(float voices, float weapons)
    {
        SetBusLinear("Voices", voices);
        SetBusLinear("Weapons", weapons);
    }

    private static void SetBusLinear(string busName, float linear)
    {
        int i = AudioServer.GetBusIndex(busName);
        if (i < 0) return;
        AudioServer.SetBusVolumeDb(i, linear > 0.001f ? Mathf.LinearToDb(linear) : -80f);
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

    /// <summary>Mixes decaying delayed copies of the buffer into itself —
    /// a cheap canyon/alien echo tail.</summary>
    private static float[] AddEchoes(float[] buf, float delaySec, float decay, int repeats)
    {
        int d = (int)(delaySec * Rate);
        var outBuf = new float[buf.Length + d * repeats];
        Array.Copy(buf, outBuf, buf.Length);
        float gain = 1f;
        for (int r = 1; r <= repeats; r++)
        {
            gain *= decay;
            for (int i = 0; i < buf.Length; i++)
                outBuf[r * d + i] += buf[i] * gain;
        }
        return outBuf;
    }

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

        // ---- Alien echoes: distant otherworldly calls ----

        // Echo call: warbling descent with decaying repetitions.
        _cache["echo"] = ToWav(AddEchoes(Render(0.55f, (t, u) =>
        {
            float ph = 2f * (float)Math.PI * (540f * t - 240f * t * t)
                     + (float)Math.Sin(2f * (float)Math.PI * 8.5f * t) * 1.3f;
            return (float)Math.Sin(ph) * Math.Min(1f, u * 10f) * (1f - u) * 0.4f;
        }), 0.17f, 0.42f, 3));

        // Deep moan: detuned low wail with vibrato and a long tail.
        _cache["moan"] = ToWav(AddEchoes(Render(1.5f, (t, u) =>
        {
            float vib = (float)Math.Sin(2f * (float)Math.PI * 5f * t) * 3f;
            return ((float)Math.Sin(2f * (float)Math.PI * (66f + vib) * t) * 0.5f
                  + (float)Math.Sin(2f * (float)Math.PI * (66.8f - vib) * t) * 0.4f
                  + (float)Math.Sin(2f * (float)Math.PI * 132.5f * t) * 0.12f)
                  * Math.Min(1f, u * 3f) * (1f - u) * 0.34f;
        }), 0.24f, 0.5f, 2));

        // Chirp: pair of quick upward blips.
        _cache["chirp"] = ToWav(Render(0.2f, (t, u) =>
        {
            float env1 = t < 0.07f ? MathF.Sin(MathF.PI * t / 0.07f) : 0f;
            float env2 = t >= 0.09f && t < 0.17f ? MathF.Sin(MathF.PI * (t - 0.09f) / 0.08f) : 0f;
            float f1 = 900f + 900f * Math.Min(1f, t / 0.07f);
            float f2 = 1250f + 1100f * Math.Min(1f, (t - 0.09f) / 0.08f);
            return ((float)Math.Sin(2f * (float)Math.PI * f1 * t) * env1
                  + (float)Math.Sin(2f * (float)Math.PI * f2 * t) * env2) * 0.22f;
        }));

        // Shriek: sudden high screech with an echoing tail (enemy leak).
        _cache["shriek"] = ToWav(AddEchoes(Render(0.3f, (t, u) =>
        {
            float f = t < 0.12f ? 1300f + 9000f * t : 2380f - 9000f * (t - 0.12f);
            return ((float)Math.Sin(2f * (float)Math.PI * f * t) * 0.4f
                  + HashNoise((int)(t * Rate), 23) * 0.15f)
                  * Math.Min(1f, u * 14f) * (1f - u);
        }), 0.11f, 0.38f, 2));
    }

    // ------------------------------------------------------- ambient echoes

    private double _ambientIn = 5; // first distant call arrives soon after load

    public override void _Process(double delta)
    {
        _ambientIn -= delta;
        if (_ambientIn > 0) return;
        _ambientIn = 7 + _rand.NextDouble() * 9; // every 7-16 seconds
        string[] pool = { "echo", "chirp", "echo", "moan" };
        PlayInternal(pool[_rand.Next(pool.Length)],
            -15f - (float)_rand.NextDouble() * 5f,
            0.85f + (float)_rand.NextDouble() * 0.3f);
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
        _drone = new AudioStreamPlayer { VolumeDb = -14f, Bus = "Voices" }; // ambient hum belongs to the alien-voices channel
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
        p.Bus = VoiceSounds.Contains(name) ? "Voices"
              : WeaponSounds.Contains(name) ? "Weapons"
              : "Master";
        p.PitchScale = pitch * (1f + (float)(_rand.NextDouble() - 0.5) * 0.08f);
        p.Play();
    }
}
