using Godot;
using System;
using System.Collections.Generic;

namespace Xenocturne;

public partial class Game : Node2D
{
    // ------------------------------------------------------------- palette
    private static readonly Color ColPath = new(0.045f, 0.065f, 0.105f);
    private static readonly Color ColEdge = new(0.20f, 0.62f, 0.72f);
    private static readonly Color ColSil = new(0.012f, 0.016f, 0.03f);
    private static readonly Color ColRim = new(0.42f, 0.62f, 0.80f);
    private static readonly Color ColRed = new(1.00f, 0.18f, 0.12f);

    // cached geometry
    private Vector2[][] _pathEdgesL, _pathEdgesR;
    private readonly List<Vector2[]> _pathQuads = new();
    private bool _geoCached;
    private Vector2[] _stars;
    private float[] _starPhase;

    private void EnsureGeometry()
    {
        if (_geoCached) return;
        _geoCached = true;

        // path edges + canyon-floor quads for EVERY route (twin rifts included)
        _pathEdgesL = new Vector2[_level.PathCount][];
        _pathEdgesR = new Vector2[_level.PathCount][];
        _pathQuads.Clear();
        for (int path = 0; path < _level.PathCount; path++)
        {
            var pts = _level.PointsAt(path);
            int n = pts.Length;
            var left = new List<Vector2>(n);
            var right = new List<Vector2>(n);
            var nor = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 dir = i < n - 1
                    ? (pts[i + 1] - pts[i]).Normalized()
                    : (pts[i] - pts[i - 1]).Normalized();
                nor[i] = new(-dir.Y, dir.X);
                left.Add(pts[i] + nor[i] * LevelGenerator.PathWidth * 0.5f);
                right.Add(pts[i] - nor[i] * LevelGenerator.PathWidth * 0.5f);
            }
            _pathEdgesL[path] = left.ToArray();
            _pathEdgesR[path] = right.ToArray();

            // quads pre-filtered once: at sharp corners a segment quad can twist
            // into a bow-tie (or collapse on duplicate points) and earcut rejects
            // it every frame. Neighbours already cover those points.
            for (int i = 0; i < n - 1; i++)
            {
                if ((pts[i + 1] - pts[i]).LengthSquared() < 0.0001f) continue;
                var quad = new Vector2[]
                {
                    pts[i] + nor[i] * LevelGenerator.PathWidth * 0.5f,
                    pts[i + 1] + nor[i + 1] * LevelGenerator.PathWidth * 0.5f,
                    pts[i + 1] - nor[i + 1] * LevelGenerator.PathWidth * 0.5f,
                    pts[i] - nor[i] * LevelGenerator.PathWidth * 0.5f,
                };
                if (QuadIsSimple(quad)) _pathQuads.Add(quad);
            }
        }

        // stars (fixed seed, same starfield mood every level)
        var rng = new RandomNumberGenerator { Seed = 20261223 };
        _stars = new Vector2[110];
        _starPhase = new float[110];
        for (int i = 0; i < 110; i++)
        {
            _stars[i] = new Vector2(rng.Randf() * 1920f, rng.Randf() * 700f);
            _starPhase[i] = rng.Randf() * 10f;
        }
    }

    // ---------------------------------------------------------------- draw
    public override void _Draw()
    {
        if (_level == null) return;
        EnsureGeometry();

        DrawBackground();
        DrawPath();
        DrawSpots();
        DrawSelectionRange();
        DrawPools();
        DrawBarriers();
        DrawTowers();
        DrawEnemies();
        DrawGuardian();
        DrawShots();
        DrawBeams();
        DrawSparks();
        DrawComboAndBanner();

        if (_leakFlash > 0f)
            DrawRect(new Rect2(0, 0, 1920f, 1080f), new Color(0.9f, 0.1f, 0.05f, _leakFlash * 0.16f));
    }

    private void DrawBackground()
    {
        EnsureScenery();
        DrawScenery();
    }

    private void DrawPath()
    {
        // canyon floor: pre-filtered segment quads (see EnsureGeometry)
        foreach (var quad in _pathQuads)
            DrawColoredPolygon(quad, ColPath);

        // glowing edges (soft + core) per route
        for (int path = 0; path < _level.PathCount; path++)
        {
            DrawPolyline(_pathEdgesL[path], new Color(ColEdge.R, ColEdge.G, ColEdge.B, 0.10f), 8f);
            DrawPolyline(_pathEdgesR[path], new Color(ColEdge.R, ColEdge.G, ColEdge.B, 0.10f), 8f);
            DrawPolyline(_pathEdgesL[path], new Color(ColEdge.R, ColEdge.G, ColEdge.B, 0.55f), 2f);
            DrawPolyline(_pathEdgesR[path], new Color(ColEdge.R, ColEdge.G, ColEdge.B, 0.55f), 2f);
        }

        // spawn portals: one per source (twin rifts show both rifts opening)
        for (int path = 0; path < _level.PathCount; path++)
        {
            Vector2 start = LevelGenerator.PointAt(_level, path, 24f);
            DrawCircle(start, 16f, new Color(ColEdge.R, ColEdge.G, ColEdge.B, 0.5f));
            DrawCircle(start, 24f, new Color(ColEdge.R, ColEdge.G, ColEdge.B, 0.12f));
            float rot = _time * 1.1f + path * 0.7f;
            DrawArc(start, 30f, rot, rot + 1.7f, 24, new Color(ColEdge.R, ColEdge.G, ColEdge.B, 0.60f), 2.5f);
            DrawArc(start, 30f, rot + MathF.PI, rot + MathF.PI + 1.7f, 24, new Color(ColEdge.R, ColEdge.G, ColEdge.B, 0.42f), 2.5f);
        }

        // exit portal (pulsing amber) — shared trunk end
        Vector2 exit = LevelGenerator.PointAt(_level, _level.Length - 40f);
        float pulse = 0.7f + 0.3f * MathF.Sin(_time * 3f);
        DrawCircle(exit, 20f, new Color(1f, 0.5f, 0.2f, 0.55f * pulse));
        DrawCircle(exit, 34f, new Color(1f, 0.5f, 0.2f, 0.14f * pulse));
        DrawCircle(exit, 52f, new Color(1f, 0.5f, 0.2f, 0.06f * pulse));

        // rotating portal rings (exit amber)
        float rot2 = -_time * 0.9f;
        DrawArc(exit, 40f, rot2, rot2 + 1.5f, 24, new Color(1f, 0.55f, 0.25f, 0.55f * pulse), 2.5f);
        DrawArc(exit, 40f, rot2 + MathF.PI, rot2 + MathF.PI + 1.5f, 24, new Color(1f, 0.55f, 0.25f, 0.38f * pulse), 2.5f);

        // energy flow along every route (shows travel direction)
        const int flow = 12;
        for (int path = 0; path < _level.PathCount; path++)
        {
            float plen = _level.LengthAt(path);
            for (int k = 0; k < flow; k++)
            {
                float s = (_time * 110f + k * plen / flow) % plen;
                Vector2 fp = LevelGenerator.PointAt(_level, path, s);
                float tw = 0.5f + 0.5f * MathF.Sin(_time * 4f + k * 1.7f);
                DrawCircle(fp, 4f, new Color(_pal.Glow.R, _pal.Glow.G, _pal.Glow.B, 0.12f + 0.16f * tw));
            }
        }

        // next-wave hint
        if (!_waveActive && !_finished && _waveIndex < _level.Waves.Count - 1)
        {
            Vector2 start0 = LevelGenerator.PointAt(_level, 24f);
            float r = 20f + 10f * MathF.Sin(_time * 5f);
            DrawCircle(start0, r + 8f, new Color(1f, 0.6f, 0.25f, 0.10f));
        }
    }

    // ------------------------------------------------------- combo + banners
    private void DrawComboAndBanner()
    {
        if (_bannerT > 0f && _bannerText.Length > 0)
        {
            float a = Math.Clamp(_bannerT / 0.5f, 0f, 1f) * Math.Clamp((2.4f - _bannerT) / 0.25f, 0f, 1f);
            DrawString(ThemeDB.FallbackFont, new Vector2(960f, 148f), _bannerText,
                HorizontalAlignment.Center, -1f, 42,
                new Color(_bannerColor.R, _bannerColor.G, _bannerColor.B, a));
        }
        if (_combo >= 5)
        {
            float a = Math.Clamp(_comboT / 0.6f, 0f, 1f);
            int size = (int)(30f * (1f + 0.05f * MathF.Sin(_time * 10f)));
            DrawString(ThemeDB.FallbackFont, new Vector2(960f, 208f),
                $"COMBO ×{_combo}   COINS +{Math.Min(_combo, 40) * 2.5f:F0}%",
                HorizontalAlignment.Center, -1f, size,
                new Color(0.30f, 0.91f, 1.00f, 0.85f * a));
        }
    }

    private void DrawSpots()
    {
        for (int i = 0; i < _level.Spots.Count; i++)
        {
            if (IsSpotOccupied(i)) continue;
            Vector2 p = _level.Spots[i];
            float a = 0.30f;
            if (_selectedKind >= 0)
                a = 0.45f + 0.25f * MathF.Sin(_time * 6f + i);
            var diamond = new Vector2[]
            {
                p + new Vector2(0, -14), p + new Vector2(14, 0), p + new Vector2(0, 14), p + new Vector2(-14, 0),
            };
            DrawColoredPolygon(diamond, new Color(0.1f, 0.3f, 0.4f, 0.35f));
            DrawPolyline(AppendClose(diamond), new Color(ColEdge.R, ColEdge.G, ColEdge.B, a), 2f);

            // range preview when hovering a free spot with a kind selected
            if (_selectedKind >= 0 && p.DistanceSquaredTo(_mouse) < 70f * 70f)
            {
                float r = Balance.Range[_selectedKind] * Balance.RangeMul(0);
                DrawCircle(p, r, new Color(ColEdge.R, ColEdge.G, ColEdge.B, 0.04f));
                DrawArc(p, r, 0, MathF.Tau, 64, new Color(ColEdge.R, ColEdge.G, ColEdge.B, 0.35f), 2f);
            }
        }
    }

    private void DrawSelectionRange()
    {
        if (_selectedTower == null) return;
        var t = _selectedTower;
        float r = Balance.Range[(int)t.Kind] * Balance.RangeMul(t.Tier);
        if (t.Kind == TowerKind.ResonanceSpire)
            r = Balance.SpireAuraRadius * (1f + 0.05f * t.Tier);
        Color c = TowerBar.TowerAccent(t.Kind);
        DrawCircle(t.Pos, r, new Color(c.R, c.G, c.B, 0.045f));
        DrawArc(t.Pos, r, 0, MathF.Tau, 72, new Color(c.R, c.G, c.B, 0.4f), 2f);
    }

    private static Vector2[] AppendClose(Vector2[] pts)
    {
        var closed = new Vector2[pts.Length + 1];
        Array.Copy(pts, closed, pts.Length);
        closed[^1] = pts[0];
        return closed;
    }

    /// <summary>True when a quad's edges do not cross (earcut-safe).</summary>
    private static bool QuadIsSimple(Vector2[] q) =>
        !SegmentsCross(q[0], q[1], q[2], q[3]) && !SegmentsCross(q[1], q[2], q[3], q[0]);

    private static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float o1 = Cross(a, b, c), o2 = Cross(a, b, d);
        float o3 = Cross(c, d, a), o4 = Cross(c, d, b);
        return ((o1 > 0 && o2 < 0) || (o1 < 0 && o2 > 0))
            && ((o3 > 0 && o4 < 0) || (o3 < 0 && o4 > 0));
    }

    private static float Cross(Vector2 a, Vector2 b, Vector2 c) =>
        (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    // ------------------------------------------------------------ effects
    private void DrawPools()
    {
        for (int pi = 0; pi < _pools.Length; pi++)
        {
            ref readonly PoolFx p = ref _pools[pi];
            if (!p.Active) continue;
            float age = p.MaxTtl - p.Ttl;
            float fade = Math.Min(1f, age * 5f) * Math.Min(1f, p.Ttl * 1.2f);
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = MathF.Tau * i / 10f;
                float r = p.Radius * (0.78f + 0.22f * MathF.Sin(p.Seed + i * 2.7f + _time * 2f));
                pts[i] = p.Pos + new Vector2(MathF.Cos(a), MathF.Sin(a) * 0.62f) * r;
            }
            DrawColoredPolygon(pts, new Color(1f, 0.45f, 0.18f, 0.20f * fade));
            DrawPolyline(AppendClose(pts), new Color(1f, 0.6f, 0.3f, 0.55f * fade), 2f);
            DrawCircle(p.Pos, p.Radius * 0.35f * (1f + 0.1f * MathF.Sin(_time * 7f + p.Seed)),
                new Color(1f, 0.75f, 0.45f, 0.25f * fade));
        }
    }

    private void DrawBarriers()
    {
        for (int bi = 0; bi < _barriers.Length; bi++)
        {
            ref readonly Barrier b = ref _barriers[bi];
            if (!b.Active) continue;
            float hpF = Math.Clamp(b.Hp / b.MaxHp, 0f, 1f);
            float flick = hpF < 0.35f ? 0.55f + 0.45f * MathF.Abs(MathF.Sin(_time * 30f)) : 1f;
            Vector2 n = new(-b.Dir.Y, b.Dir.X);
            float half = LevelGenerator.PathWidth * 0.95f;
            Vector2 a = b.Pos + n * half, c = b.Pos - n * half;

            DrawLine(a, c, new Color(0.3f, 0.9f, 1f, 0.16f * hpF * flick), 14f);
            DrawLine(a, c, new Color(0.55f, 0.95f, 1f, 0.55f * hpF * flick), 4f);
            DrawLine(a, c, new Color(0.9f, 1f, 1f, 0.85f * hpF * flick), 1.5f);
            // energy ticks
            for (int i = -1; i <= 1; i++)
            {
                Vector2 tp = b.Pos + b.Dir * (i * 12f);
                DrawLine(tp + n * 6f, tp - n * 6f, new Color(0.7f, 0.97f, 1f, 0.5f * hpF * flick), 2f);
            }
        }
    }

    private void DrawBeams()
    {
        for (int bi = 0; bi < _beams.Length; bi++)
        {
            ref readonly BeamFx b = ref _beams[bi];
            if (!b.Active) continue;
            float a = b.Ttl / b.MaxTtl;
            Color c = new(0.62f, 0.85f, 1f);
            DrawLine(b.A, b.B, new Color(c.R, c.G, c.B, 0.10f * a), 20f);
            DrawLine(b.A, b.B, new Color(c.R, c.G, c.B, 0.40f * a), 8f);
            DrawLine(b.A, b.B, new Color(0.95f, 0.99f, 1f, 0.95f * a), 2.5f);
            DrawCircle(b.A, 10f * a, new Color(0.8f, 0.92f, 1f, 0.5f * a));
        }
    }

    private void DrawSparks()
    {
        for (int i = 0; i < _sparkHigh; i++)
        {
            ref readonly Spark s = ref _sparks[i];
            if (!s.Active) continue;
            Color c = s.Kind == 0 ? new Color(0.4f, 0.9f, 1f) : new Color(1f, 0.6f, 0.3f);
            float a = Math.Clamp(s.Ttl * 2.5f, 0f, 1f);
            DrawRect(new Rect2(s.Pos - new Vector2(2f, 2f), new Vector2(4f, 4f)), new Color(c.R, c.G, c.B, a));
        }
    }
}
