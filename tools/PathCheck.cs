using Godot;
using System;

namespace Xenocturne;

/// <summary>
/// Diagnostic: scans every level's path segment quads (the exact geometry
/// DrawPath feeds to DrawColoredPolygon) for NaN, zero-area and
/// self-intersecting polygons — the cases earcut rejects.
/// Run: godot --headless --path . -s res://tools/PathCheck.cs
/// </summary>
public partial class PathCheck : SceneTree
{
    public override void _Initialize()
    {
        int bad = 0;
        for (int idx = 0; idx < 160; idx++)
        {
            var lvl = LevelGenerator.Generate(idx);
            int count = lvl.Path.Length;
            var nor = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                Vector2 dir = i < count - 1
                    ? (lvl.Path[i + 1] - lvl.Path[i]).Normalized()
                    : (lvl.Path[i] - lvl.Path[i - 1]).Normalized();
                nor[i] = new Vector2(-dir.Y, dir.X) * LevelGenerator.PathWidth * 0.5f;
            }
            for (int i = 0; i < count - 1; i++)
            {
                var quad = new Vector2[]
                {
                    lvl.Path[i] + nor[i], lvl.Path[i + 1] + nor[i + 1],
                    lvl.Path[i + 1] - nor[i + 1], lvl.Path[i] - nor[i],
                };
                string? reason = Classify(quad);
                if (reason != null)
                {
                    GD.PrintErr($"level {idx + 1:000} seg {i}: {reason}  pts=[{quad[0]} {quad[1]} {quad[2]} {quad[3]}]");
                    bad++;
                }
            }

            // scenery: replicate EnsureScenery's seeded generation and classify
            // every polygon it feeds to DrawColoredPolygon.
            var rng = new RandomNumberGenerator { Seed = (uint)((ulong)idx * 6151UL + 977UL) };
            _ = rng.RandiRange(0, 5); // palette
            _ = (int)rng.RandiRange(0, 4); // celestial kind
            _ = rng.RandfRange(260f, 1660f); _ = rng.RandfRange(170f, 430f); _ = rng.Randf() * 10f;

            var far = new System.Collections.Generic.List<Vector2> { new(-60f, 1080f) };
            float fy = rng.RandfRange(420f, 620f);
            for (float x = -60f; x <= 1980f; x += 96f)
            {
                fy = Math.Clamp(fy + rng.RandfRange(-150f, 150f), 300f, 700f);
                far.Add(new Vector2(x, fy));
            }
            far.Add(new Vector2(1980f, 1080f));
            CheckPoly(far.ToArray(), $"level {idx + 1:000} farRidge", ref bad);

            var near = new System.Collections.Generic.List<Vector2> { new(-60f, 1080f) };
            float ny = rng.RandfRange(900f, 980f);
            for (float x = -60f; x <= 1980f; x += 120f)
            {
                ny = Math.Clamp(ny + rng.RandfRange(-70f, 70f), 860f, 1010f);
                near.Add(new Vector2(x, ny));
            }
            near.Add(new Vector2(1980f, 1080f));
            CheckPoly(near.ToArray(), $"level {idx + 1:000} nearRidge", ref bad);

            int shapes = 5 + rng.RandiRange(0, 3);
            for (int s = 0; s < shapes; s++)
            {
                float x = rng.RandfRange(-80f, 1900f);
                switch (rng.RandiRange(0, 3))
                {
                    case 0:
                    {
                        float w = rng.RandfRange(60f, 150f), h = rng.RandfRange(220f, 480f), lean = rng.RandfRange(-50f, 50f);
                        CheckPoly(new Vector2[]
                        {
                            new(x, 1080f), new(x + lean * 0.4f, 1080f - h * 0.7f), new(x + lean, 1080f - h),
                            new(x + lean + w * 0.55f, 1080f - h * 0.92f), new(x + w + lean * 0.6f, 1080f - h * 0.35f), new(x + w, 1080f),
                        }, $"level {idx + 1:000} slab#{s}", ref bad);
                        break;
                    }
                    case 1:
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            float sx = x + k * rng.RandfRange(28f, 52f);
                            float sh = rng.RandfRange(140f, 360f) * (1f - k * 0.22f);
                            float sw = rng.RandfRange(26f, 54f);
                            CheckPoly(new Vector2[] { new(sx, 1080f), new(sx + sw * 0.5f, 1080f - sh), new(sx + sw, 1080f) },
                                $"level {idx + 1:000} shard#{s}.{k}", ref bad);
                        }
                        break;
                    }
                    case 2:
                    {
                        float pw = rng.RandfRange(26f, 44f), ph = rng.RandfRange(240f, 420f);
                        float gap = rng.RandfRange(140f, 260f);
                        CheckPoly(new Vector2[] { new(x, 1080f), new(x, 1080f - ph), new(x + pw, 1080f - ph * 0.96f), new(x + pw, 1080f) },
                            $"level {idx + 1:000} pillar1#{s}", ref bad);
                        CheckPoly(new Vector2[] { new(x + gap, 1080f), new(x + gap, 1080f - ph * 0.9f), new(x + gap + pw, 1080f - ph * 0.94f), new(x + gap + pw, 1080f) },
                            $"level {idx + 1:000} pillar2#{s}", ref bad);
                        break;
                    }
                    default:
                    {
                        float iw = rng.RandfRange(120f, 260f), ih = rng.RandfRange(18f, 30f);
                        float iy = rng.RandfRange(420f, 700f);
                        CheckPoly(new Vector2[] { new(x, iy), new(x + iw, iy), new(x + iw * 0.86f, iy + ih), new(x + iw * 0.14f, iy + ih) },
                            $"level {idx + 1:000} islandTop#{s}", ref bad);
                        CheckPoly(new Vector2[] { new(x + iw * 0.14f, iy + ih), new(x + iw * 0.86f, iy + ih), new(x + iw * 0.5f, iy + ih + rng.RandfRange(60f, 140f)) },
                            $"level {idx + 1:000} islandCone#{s}", ref bad);
                        break;
                    }
                }
            }
        }
        GD.Print(bad == 0 ? "PATHCHECK OK: all 160 levels have clean path + scenery polygons" : $"PATHCHECK: {bad} bad polygons");
        Quit(0);
    }

    private static void CheckPoly(Vector2[] poly, string label, ref int bad)
    {
        // general polygon: NaN, >=3 pts, simple (no self-intersection among non-adjacent edges)
        for (int i = 0; i < poly.Length; i++)
            if (float.IsNaN(poly[i].X) || float.IsNaN(poly[i].Y) || float.IsInfinity(poly[i].X) || float.IsInfinity(poly[i].Y))
            { GD.PrintErr($"{label}: NaN/Inf point"); bad++; return; }
        if (poly.Length < 3) { GD.PrintErr($"{label}: fewer than 3 points"); bad++; return; }
        int n = poly.Length;
        for (int a = 0; a < n; a++)
        {
            for (int b = a + 1; b < n; b++)
            {
                // skip adjacent edges (they share a vertex)
                if (b == a + 1 || (a == 0 && b == n - 1)) continue;
                if (SegmentsCross(poly[a], poly[(a + 1) % n], poly[b], poly[(b + 1) % n]))
                { GD.PrintErr($"{label}: self-intersecting (edges {a},{b})"); bad++; return; }
            }
        }
    }

    private static string? Classify(Vector2[] q)
    {
        for (int i = 0; i < 4; i++)
        {
            if (float.IsNaN(q[i].X) || float.IsNaN(q[i].Y) || float.IsInfinity(q[i].X) || float.IsInfinity(q[i].Y))
                return "NaN/Inf point";
        }
        float area = 0f;
        for (int i = 0; i < 4; i++)
        {
            Vector2 a = q[i], b = q[(i + 1) % 4];
            area += a.X * b.Y - b.X * a.Y;
        }
        area *= 0.5f;
        if (MathF.Abs(area) < 0.01f) return $"zero area ({area:F4})";
        // non-adjacent edge pairs of a quad: (0,1)x(2,3) and (1,2)x(3,0)
        if (SegmentsCross(q[0], q[1], q[2], q[3]) || SegmentsCross(q[1], q[2], q[3], q[0]))
            return "self-intersecting";
        return null;
    }

    /// <summary>Orientation cross product of (b-a) x (c-a).</summary>
    private static float Cross(Vector2 a, Vector2 b, Vector2 c) =>
        (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    private static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float o1 = Cross(a, b, c), o2 = Cross(a, b, d);
        float o3 = Cross(c, d, a), o4 = Cross(c, d, b);
        if (((o1 > 0 && o2 < 0) || (o1 < 0 && o2 > 0)) && ((o3 > 0 && o4 < 0) || (o3 < 0 && o4 > 0)))
            return true;
        return false;
    }
}
