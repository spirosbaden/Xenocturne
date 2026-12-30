using Godot;
using System;
using System.Collections.Generic;

namespace Xenocturne;

/// <summary>
/// Per-level procedural scenery: sky palette, celestial signature, parallax
/// silhouette layers with rim light, drifting motes and a soft vignette.
/// Same visual logic as the rest of the game — seeded geometry, zero texture
/// assets, all drawn with primitive shapes. Values tuned to be vivid.
/// </summary>
public partial class Game : Node2D
{
    private struct Palette
    {
        public Color SkyTop, SkyBottom, Horizon, Rim, Glow;
    }

    private static readonly Palette[] Palettes =
    {
        // classic teal dusk (Another World amber horizon)
        new() { SkyTop = new(0.010f, 0.014f, 0.032f), SkyBottom = new(0.030f, 0.075f, 0.105f), Horizon = new(1.00f, 0.45f, 0.15f), Rim = new(0.42f, 0.62f, 0.80f), Glow = new(0.30f, 0.85f, 1.00f) },
        // violet night
        new() { SkyTop = new(0.020f, 0.010f, 0.045f), SkyBottom = new(0.075f, 0.030f, 0.110f), Horizon = new(0.80f, 0.30f, 0.95f), Rim = new(0.62f, 0.50f, 0.85f), Glow = new(0.75f, 0.55f, 1.00f) },
        // ember red
        new() { SkyTop = new(0.030f, 0.010f, 0.012f), SkyBottom = new(0.090f, 0.030f, 0.020f), Horizon = new(0.95f, 0.30f, 0.12f), Rim = new(0.80f, 0.45f, 0.35f), Glow = new(1.00f, 0.50f, 0.30f) },
        // jade deep
        new() { SkyTop = new(0.008f, 0.020f, 0.018f), SkyBottom = new(0.020f, 0.075f, 0.060f), Horizon = new(0.25f, 0.85f, 0.55f), Rim = new(0.45f, 0.75f, 0.60f), Glow = new(0.35f, 0.95f, 0.65f) },
        // ice blue
        new() { SkyTop = new(0.008f, 0.012f, 0.030f), SkyBottom = new(0.020f, 0.045f, 0.100f), Horizon = new(0.35f, 0.60f, 1.00f), Rim = new(0.45f, 0.60f, 0.85f), Glow = new(0.45f, 0.75f, 1.00f) },
        // gold dust
        new() { SkyTop = new(0.022f, 0.014f, 0.006f), SkyBottom = new(0.070f, 0.045f, 0.012f), Horizon = new(1.00f, 0.70f, 0.25f), Rim = new(0.75f, 0.60f, 0.35f), Glow = new(1.00f, 0.75f, 0.35f) },
        // abyssal teal (deep-sea night)
        new() { SkyTop = new(0.004f, 0.016f, 0.026f), SkyBottom = new(0.010f, 0.060f, 0.080f), Horizon = new(0.15f, 0.75f, 0.85f), Rim = new(0.35f, 0.70f, 0.75f), Glow = new(0.25f, 0.90f, 0.95f) },
        // rose ember dusk
        new() { SkyTop = new(0.020f, 0.006f, 0.020f), SkyBottom = new(0.070f, 0.020f, 0.045f), Horizon = new(1.00f, 0.35f, 0.45f), Rim = new(0.80f, 0.45f, 0.55f), Glow = new(1.00f, 0.45f, 0.55f) },
    };

    private bool _sceneryCached;
    private Palette _pal;
    private int _celestial;              // 0 ringed planet, 1 crescent, 2 twin suns, 3 nebula, 4 comet, 5 eclipse, 6 aurora, 7 meteor shower
    private Vector2 _celestialPos;
    private float _celestialSeed;
    private Vector2[] _farRidge, _nearRidge;
    private readonly List<Vector2[]> _midFills = new();
    private readonly List<Vector2[]> _midRims = new();
    private Vector2[] _motes;
    private float[] _moteSpd, _motePhase;

    private void EnsureScenery()
    {
        if (_sceneryCached) return;
        _sceneryCached = true;
        var rng = new RandomNumberGenerator { Seed = (uint)((ulong)_level.Index * 6151UL + 977UL) };

        _pal = Palettes[rng.RandiRange(0, Palettes.Length - 1)];

        _celestial = (int)rng.RandiRange(0, 7);
        _celestialPos = new Vector2(rng.RandfRange(260f, 1660f), rng.RandfRange(170f, 430f));
        _celestialSeed = rng.Randf() * 10f;

        // far jagged skyline ridge
        var far = new List<Vector2> { new(-60f, 1080f) };
        float y = rng.RandfRange(420f, 620f);
        for (float x = -60f; x <= 1980f; x += 96f)
        {
            y = Math.Clamp(y + rng.RandfRange(-150f, 150f), 300f, 700f);
            far.Add(new Vector2(x, y));
        }
        far.Add(new Vector2(1980f, 1080f));
        _farRidge = far.ToArray();

        // near dark ground ridge
        var near = new List<Vector2> { new(-60f, 1080f) };
        float ny = rng.RandfRange(900f, 980f);
        for (float x = -60f; x <= 1980f; x += 120f)
        {
            ny = Math.Clamp(ny + rng.RandfRange(-70f, 70f), 860f, 1010f);
            near.Add(new Vector2(x, ny));
        }
        near.Add(new Vector2(1980f, 1080f));
        _nearRidge = near.ToArray();

        // mid silhouettes: leaning slabs / crystal shards / broken arches / floating islands
        int shapes = 5 + rng.RandiRange(0, 3);
        for (int i = 0; i < shapes; i++)
        {
            float x = rng.RandfRange(-80f, 1900f);
            switch (rng.RandiRange(0, 3))
            {
                case 0: // leaning slab
                {
                    float w = rng.RandfRange(60f, 150f), h = rng.RandfRange(220f, 480f), lean = rng.RandfRange(-50f, 50f);
                    var poly = new Vector2[]
                    {
                        new(x, 1080f), new(x + lean * 0.4f, 1080f - h * 0.7f), new(x + lean, 1080f - h),
                        new(x + lean + w * 0.55f, 1080f - h * 0.92f), new(x + w + lean * 0.6f, 1080f - h * 0.35f), new(x + w, 1080f),
                    };
                    _midFills.Add(poly);
                    _midRims.Add(AppendClose(poly));
                    break;
                }
                case 1: // crystal shard cluster
                {
                    for (int s = 0; s < 3; s++)
                    {
                        float sx = x + s * rng.RandfRange(28f, 52f);
                        float sh = rng.RandfRange(140f, 360f) * (1f - s * 0.22f);
                        float sw = rng.RandfRange(26f, 54f);
                        var tri = new Vector2[] { new(sx, 1080f), new(sx + sw * 0.5f, 1080f - sh), new(sx + sw, 1080f) };
                        _midFills.Add(tri);
                        _midRims.Add(AppendClose(tri));
                    }
                    break;
                }
                case 2: // broken arch: two pillars + spanning arc (rim only)
                {
                    float pw = rng.RandfRange(26f, 44f), ph = rng.RandfRange(240f, 420f);
                    float gap = rng.RandfRange(140f, 260f);
                    var p1 = new Vector2[] { new(x, 1080f), new(x, 1080f - ph), new(x + pw, 1080f - ph * 0.96f), new(x + pw, 1080f) };
                    var p2 = new Vector2[] { new(x + gap, 1080f), new(x + gap, 1080f - ph * 0.9f), new(x + gap + pw, 1080f - ph * 0.94f), new(x + gap + pw, 1080f) };
                    _midFills.Add(p1); _midFills.Add(p2);
                    _midRims.Add(AppendClose(p1)); _midRims.Add(AppendClose(p2));
                    var arc = new List<Vector2>();
                    float cx = x + pw * 0.5f + gap * 0.5f, r = gap * 0.5f + pw * 0.5f, cy = 1080f - ph;
                    for (int a = 0; a <= 12; a++)
                    {
                        float t = MathF.PI - MathF.PI * a / 12f;
                        arc.Add(new Vector2(cx + MathF.Cos(t) * r, cy - MathF.Sin(t) * r));
                    }
                    _midRims.Add(arc.ToArray());
                    break;
                }
                default: // floating island
                {
                    float iw = rng.RandfRange(120f, 260f), ih = rng.RandfRange(18f, 30f);
                    float iy = rng.RandfRange(420f, 700f);
                    var top = new Vector2[] { new(x, iy), new(x + iw, iy), new(x + iw * 0.86f, iy + ih), new(x + iw * 0.14f, iy + ih) };
                    var cone = new Vector2[] { new(x + iw * 0.14f, iy + ih), new(x + iw * 0.86f, iy + ih), new(x + iw * 0.5f, iy + ih + rng.RandfRange(60f, 140f)) };
                    _midFills.Add(top); _midFills.Add(cone);
                    _midRims.Add(AppendClose(top)); _midRims.Add(AppendClose(cone));
                    break;
                }
            }
        }

        // drifting motes
        int motes = 70;
        _motes = new Vector2[motes];
        _moteSpd = new float[motes];
        _motePhase = new float[motes];
        for (int i = 0; i < motes; i++)
        {
            _motes[i] = new Vector2(rng.Randf() * 1920f, rng.Randf() * 1080f);
            _moteSpd[i] = rng.RandfRange(6f, 26f);
            _motePhase[i] = rng.Randf() * 10f;
        }
    }

    private void DrawScenery()
    {
        // sky gradient (eased toward the horizon, saturated bottom stop)
        const int bands = 24;
        for (int i = 0; i < bands; i++)
        {
            float t0 = i / (float)bands, t1 = (i + 1) / (float)bands;
            float f = (t0 * t0 + t1 * t1) * 0.5f;
            DrawRect(new Rect2(0, t0 * 1080f, 1920f, 1080f / bands + 1f), _pal.SkyTop.Lerp(_pal.SkyBottom * 1.25f, f));
        }

        // stars
        for (int i = 0; i < _stars.Length; i++)
        {
            float tw = 0.45f + 0.35f * MathF.Sin(_time * 1.4f + _starPhase[i]);
            DrawRect(new Rect2(_stars[i], new Vector2(3f, 3f)), new Color(0.75f, 0.85f, 1f, tw));
        }

        DrawCelestial();

        // far ridge + rim
        DrawColoredPolygon(_farRidge, _pal.SkyBottom * 0.45f + ColSil * 0.55f);
        DrawPolyline(_farRidge, new Color(_pal.Horizon.R, _pal.Horizon.G, _pal.Horizon.B, 0.12f), 2f);

        // mid silhouettes + rim light
        Color midCol = _pal.SkyBottom * 0.22f + ColSil * 0.78f;
        foreach (var poly in _midFills) DrawColoredPolygon(poly, midCol);
        Color rimCol = new(_pal.Horizon.R, _pal.Horizon.G, _pal.Horizon.B, 0.30f);
        foreach (var rim in _midRims) DrawPolyline(rim, rimCol, 2.2f);

        // horizon glow (palette tinted, vivid)
        for (int i = 0; i < 22; i++)
            DrawRect(new Rect2(0, 1080f - (22 - i) * 14f, 1920f, 14f),
                new Color(_pal.Horizon.R, _pal.Horizon.G, _pal.Horizon.B, 0.012f * (i + 1)));

        // near ridge (darkest layer) + rim
        DrawColoredPolygon(_nearRidge, new Color(ColSil.R * 1.5f, ColSil.G * 1.5f, ColSil.B * 1.5f));
        DrawPolyline(_nearRidge, new Color(_pal.Rim.R, _pal.Rim.G, _pal.Rim.B, 0.18f), 2.5f);

        // drifting motes
        for (int i = 0; i < _motes.Length; i++)
        {
            float yy = ((_motes[i].Y - _time * _moteSpd[i]) % 1080f + 1080f) % 1080f;
            float xx = _motes[i].X + MathF.Sin(_time * 0.6f + _motePhase[i]) * 14f;
            float a = 0.08f + 0.14f * (0.5f + 0.5f * MathF.Sin(_time * 2f + _motePhase[i]));
            DrawRect(new Rect2(new Vector2(xx, yy), new Vector2(3f, 3f)),
                new Color(_pal.Glow.R, _pal.Glow.G, _pal.Glow.B, a));
        }

        // soft vignette (stepped bands, no overlap)
        for (int i = 0; i < 5; i++)
        {
            float a = 0.12f - i * 0.022f;
            float w0 = i * 30f;
            DrawRect(new Rect2(w0, 0, 30f, 1080f), new Color(0f, 0f, 0f, a));
            DrawRect(new Rect2(1920f - w0 - 30f, 0, 30f, 1080f), new Color(0f, 0f, 0f, a));
        }
        for (int i = 0; i < 3; i++)
        {
            float a = 0.11f - i * 0.025f;
            float h0 = i * 34f;
            DrawRect(new Rect2(0, h0, 1920f, 34f), new Color(0f, 0f, 0f, a));
            DrawRect(new Rect2(0, 1080f - h0 - 34f, 1920f, 34f), new Color(0f, 0f, 0f, a));
        }
    }

    private void DrawCelestial()
    {
        Color h = _pal.Horizon;
        switch (_celestial)
        {
            case 0: // ringed planet
            {
                float r = 54f;
                DrawCircle(_celestialPos, r, new Color(_pal.SkyBottom.R * 1.6f + 0.02f, _pal.SkyBottom.G * 1.6f, _pal.SkyBottom.B * 1.6f, 0.9f));
                DrawCircle(_celestialPos, r * 0.98f, new Color(0f, 0f, 0f, 0.30f));
                var ring = new List<Vector2>(33);
                for (int i = 0; i <= 32; i++)
                {
                    float a = MathF.Tau * i / 32f;
                    ring.Add(_celestialPos + new Vector2(MathF.Cos(a) * r * 1.9f, MathF.Sin(a) * r * 0.5f));
                }
                DrawPolyline(ring.ToArray(), new Color(h.R, h.G, h.B, 0.55f), 2.5f);
                break;
            }
            case 1: // crescent
            {
                float r = 46f;
                DrawCircle(_celestialPos, r, new Color(h.R, h.G, h.B, 0.45f));
                DrawCircle(_celestialPos + new Vector2(r * 0.55f, -r * 0.25f), r * 0.86f,
                    new Color(_pal.SkyTop.R, _pal.SkyTop.G, _pal.SkyTop.B, 0.92f));
                break;
            }
            case 2: // twin suns
            {
                DrawCircle(_celestialPos, 20f, new Color(h.R, h.G, h.B, 0.75f));
                DrawCircle(_celestialPos, 34f, new Color(h.R, h.G, h.B, 0.22f));
                DrawCircle(_celestialPos + new Vector2(90f, 46f), 11f, new Color(1f, 0.9f, 0.75f, 0.7f));
                DrawCircle(_celestialPos + new Vector2(90f, 46f), 20f, new Color(h.R, h.G, h.B, 0.2f));
                break;
            }
            case 3: // nebula arcs
            {
                for (int i = 0; i < 4; i++)
                {
                    float rr = 70f + i * 46f;
                    float a0 = _celestialSeed + i * 1.3f;
                    DrawArc(_celestialPos, rr, a0, a0 + 2.2f, 40,
                        new Color(_pal.Rim.R, _pal.Rim.G, _pal.Rim.B, 0.10f + 0.04f * (3 - i)), 18f - i * 3f);
                }
                break;
            }
            case 5: // eclipse: dark disc swallowing a corona
            {
                float r = 40f;
                DrawCircle(_celestialPos, r * 1.6f, new Color(h.R, h.G, h.B, 0.10f));
                DrawCircle(_celestialPos, r * 1.16f, new Color(1f, 0.95f, 0.85f, 0.55f), false, 3f);
                DrawCircle(_celestialPos, r, new Color(0.010f, 0.012f, 0.022f, 0.96f));
                break;
            }
            case 6: // aurora curtains (slow animated waves)
            {
                for (int k = 0; k < 3; k++)
                {
                    var pts = new List<Vector2>();
                    float baseY = 170f + k * 70f;
                    for (float x = 0f; x <= 1920f; x += 120f)
                    {
                        float y = baseY
                            + MathF.Sin(x * 0.004f + _time * 0.5f + k * 2.1f) * 60f
                            + MathF.Sin(x * 0.011f - _time * 0.3f + k) * 24f;
                        pts.Add(new Vector2(x, y));
                    }
                    DrawPolyline(pts.ToArray(),
                        new Color(_pal.Glow.R, _pal.Glow.G, _pal.Glow.B, 0.10f - k * 0.025f), 26f - k * 6f);
                }
                break;
            }
            case 7: // meteor shower: streaks fading across the sky
            {
                for (int k = 0; k < 6; k++)
                {
                    float ph = _celestialSeed + k * 1.37f;
                    float prog = (0.10f + 0.03f * (k % 3)) * _time * 0.1f + ph;
                    prog -= MathF.Floor(prog);
                    Vector2 head = new(260f + (1500f - 260f) * (1f - prog) + k * 46f,
                        -80f + (620f + 80f) * prog);
                    float a = MathF.Sin(prog * MathF.PI);
                    DrawLine(head, head + new Vector2(150f, -75f),
                        new Color(0.85f, 0.92f, 1f, 0.45f * a), 2.5f);
                    DrawCircle(head, 3f, new Color(1f, 1f, 1f, 0.8f * a));
                }
                break;
            }
            default: // comet
            {
                DrawCircle(_celestialPos, 9f, new Color(0.95f, 0.98f, 1f, 0.95f));
                DrawCircle(_celestialPos, 18f, new Color(_pal.Glow.R, _pal.Glow.G, _pal.Glow.B, 0.30f));
                for (int i = 1; i <= 3; i++)
                    DrawLine(_celestialPos + new Vector2(10f * i, -4f * i),
                        _celestialPos + new Vector2(10f * i + 60f, -4f * i - 26f),
                        new Color(_pal.Glow.R, _pal.Glow.G, _pal.Glow.B, 0.40f - i * 0.10f), 2.5f);
                break;
            }
        }
    }
}