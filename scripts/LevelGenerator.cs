using Godot;
using System;
using System.Collections.Generic;

namespace Xenocturne;

public struct SpawnGroup
{
    public EnemyKind Kind;
    public int Count;
    public float Interval;
}

public class WaveData
{
    public List<SpawnGroup> Groups = new();
}

public class LevelData
{
    public int Index;              // 0-based
    public Vector2[] Path;
    public float[] Cumulative = Array.Empty<float>(); // cumulative length at each point
    public float Length;
    // Twin rifts: extra branch polylines with their own sources. Each branch
    // merges back into the main trunk near its end, so both sources end at the
    // same guardian while forcing the player to cover two lanes. PathCount is
    // 1 on ordinary sectors, 2 on twin-rift sectors (see IsTwinRift).
    public Vector2[][] Branches = Array.Empty<Vector2[]>();
    public float[][] BranchCum = Array.Empty<float[]>();
    public float[] BranchLengths = Array.Empty<float>();
    public List<Vector2> Spots = new();               // tower build spots
    public List<WaveData> Waves = new();
    public float StartCoins;
    public int Lives;
    // Adaptive economy: RawKillReward is the summed base kill reward of the whole
    // sector; IncomeScale trims live inflow so total income lands at ~115% of the
    // modelled spend of a solid run (RequiredCoins) — see LevelGenerator.ComputeEconomy.
    public float RawKillReward;
    public float IncomeScale = 1f;
    public float RequiredCoins;
    public string Title => $"SECTOR {Index + 1:000}";

    public int PathCount => 1 + Branches.Length;
    public bool IsTwinRift => Branches.Length > 0;
    public Vector2[] PointsAt(int p) => p == 0 ? Path : Branches[p - 1];
    public float[] CumAt(int p) => p == 0 ? Cumulative : BranchCum[p - 1];
    public float LengthAt(int p) => p == 0 ? Length : BranchLengths[p - 1];
}

/// <summary>
/// Deterministic procedural level generation. The same level index always
/// produces the same track, so "150+ tracks" costs nothing to store, and new
/// tracks appear automatically by raising GameState.TotalLevels or seeding
/// extra content here.
/// </summary>
public static class LevelGenerator
{
    // Design space
    public const float ViewW = 1920f;
    public const float ViewH = 1080f;
    public const float FieldTop = 170f;
    public const float FieldBottom = 900f;
    public const float PathWidth = 46f;
    public const float SpotMinDist = 95f;
    public const float SpotPathMin = 62f;

    /// <summary>Twin-rift sectors: a second enemy source joins the main route and
    /// merges back into one trunk. Every 5th sector from sector 8 on (1-based),
    /// so the double-lane pressure arrives as a rhythm, not a wall.</summary>
    public static bool IsTwinRift(int idx) => idx >= 7 && idx % 5 == 2;

    public static LevelData Generate(int index)
    {
        var rng = new RandomNumberGenerator();
        rng.Seed = (uint)((ulong)index * 7919UL + 104729UL);

        var level = new LevelData { Index = index };

        BuildPath(level, rng, index);
        if (IsTwinRift(index)) BuildBranch(level, rng);
        BuildSpots(level, rng, index);
        BuildWaves(level, rng, index);

        level.StartCoins = Balance.StartCoins(index);
        level.Lives = Balance.Lives;
        ComputeEconomy(level);
        return level;
    }

    /// <summary>Adaptive economy. A solid run spends roughly an opening build of
    /// coverage towers plus one upgrade step per wave. We model that spend, aim
    /// the total inflow (start coins + expected kills incl. combo/elite expectation
    /// + assumed clean sweeps) at 115% of it, and normalise kill rewards by the
    /// resulting scale — late tracks stop drowning the player in surplus while
    /// lean early tracks are never cut (the scale clamps at 1).</summary>
    private static void ComputeEconomy(LevelData level)
    {
        int idx = level.Index;
        float twinMul = level.IsTwinRift ? 1.2f : 1f;
        int towers = Math.Clamp((int)Math.Ceiling(level.Length / 500f) + (level.IsTwinRift ? 2 : 0), 4, 10) + idx / 50;
        float required = towers * Balance.BuildCost[0];
        for (int w = 1; w < level.Waves.Count; w++)
            required += (100f + 40f * w) * (1f + idx * 0.012f) * twinMul;
        level.RequiredCoins = required;

        float killIncome = level.RawKillReward * 1.15f * 1.08f; // combo average + elite expectation
        float sweepIncome = 0f;
        for (int w = 1; w < level.Waves.Count; w++)
            sweepIncome += (20f + 6f * w) * 0.6f;               // assume 60% clean waves
        float target = required * 1.15f;
        float scale = (target - level.StartCoins) / Math.Max(1f, killIncome + sweepIncome);
        level.IncomeScale = Math.Clamp(scale, 0.25f, 1f);
    }

    private static void BuildPath(LevelData level, RandomNumberGenerator rng, int index)
    {
        // Pick a topology family per level so consecutive tracks read as clearly
        // different routes (snake / switchback / hairpin / vertical / organic),
        // not recoloured variants of one horizontal zigzag. The family is derived
        // from the index (never the same two neighbours in a row); randomness then
        // shapes each route inside its family.
        var pts = new List<Vector2>();
        int topo = (index + index / 5) % 5;
        switch (topo)
        {
            case 0: PathMeander(pts, rng, index); break;
            case 1: PathSwitchback(pts, rng, index); break;
            case 2: PathHairpin(pts, rng, index); break;
            case 3: PathVertical(pts, rng, index); break;
            default: PathWaypoints(pts, rng, index); break;
        }

        // Add midpoint jitter for organic curves, then smooth with a few passes.
        var dense = new List<Vector2>();
        for (int i = 0; i < pts.Count - 1; i++)
        {
            dense.Add(pts[i]);
            Vector2 mid = (pts[i] + pts[i + 1]) * 0.5f;
            mid += new Vector2(rng.RandfRange(-30f, 30f), rng.RandfRange(-46f, 46f));
            mid.X = Math.Clamp(mid.X, 40f, ViewW - 40f);
            mid.Y = Math.Clamp(mid.Y, FieldTop + 40f, FieldBottom - 40f);
            dense.Add(mid);
        }
        dense.Add(pts[^1]);

        // Chaikin-style smoothing (2 passes) for flowing curves.
        for (int pass = 0; pass < 2; pass++)
        {
            var smoothed = new List<Vector2> { dense[0] };
            for (int i = 0; i < dense.Count - 1; i++)
            {
                Vector2 a = dense[i], b = dense[i + 1];
                smoothed.Add(a * 0.75f + b * 0.25f);
                smoothed.Add(a * 0.25f + b * 0.75f);
            }
            smoothed.Add(dense[^1]);
            dense = smoothed;
        }
        // Keep endpoints pinned outside the screen.
        dense[0] = pts[0];
        dense[^1] = pts[^1];

        level.Path = dense.ToArray();
        level.Cumulative = Cumulate(level.Path);
        level.Length = level.Cumulative[^1];
    }

    private static float[] Cumulate(Vector2[] pts)
    {
        float total = 0f;
        var cum = new List<float> { 0f };
        for (int i = 1; i < pts.Length; i++)
        {
            total += pts[i].DistanceTo(pts[i - 1]);
            cum.Add(total);
        }
        return cum.ToArray();
    }

    /// <summary>Second source for twin-rift sectors: enters from the screen edge
    /// farthest from the main source, weaves through the field and merges into
    /// the main trunk at ~62-78% of its length, sharing the tail after that.</summary>
    private static void BuildBranch(LevelData level, RandomNumberGenerator rng)
    {
        Vector2[] main = level.Path;
        int merge = Math.Clamp((int)Math.Round(main.Length * rng.RandfRange(0.62f, 0.78f)), 8, main.Length - 4);
        Vector2 join = main[merge];
        Vector2 src = main[0];

        var candidates = new[]
        {
            new Vector2(OffL, rng.RandfRange(FieldTop + 60f, FieldBottom - 60f)),
            new Vector2(OffR, rng.RandfRange(FieldTop + 60f, FieldBottom - 60f)),
            new Vector2(rng.RandfRange(240f, ViewW - 240f), OffT),
            new Vector2(rng.RandfRange(240f, ViewW - 240f), OffB),
        };
        Vector2 start = candidates[0];
        float best = -1f;
        foreach (var c in candidates)
        {
            float d = c.DistanceTo(src);
            if (d > best) { best = d; start = c; }
        }

        var ctrl = new List<Vector2> { start };
        int wps = 2 + rng.RandiRange(0, 2);
        for (int i = 0; i < wps; i++)
        {
            float t = (i + 1f) / (wps + 1f);
            Vector2 p = start.Lerp(join, t) + new Vector2(rng.RandfRange(-220f, 220f), rng.RandfRange(-160f, 160f));
            p.X = Math.Clamp(p.X, 60f, ViewW - 60f);
            p.Y = Math.Clamp(p.Y, FieldTop + 40f, FieldBottom - 40f);
            ctrl.Add(p);
        }
        ctrl.Add(join);

        // same organic curve treatment as the main path
        var dense = new List<Vector2>();
        for (int i = 0; i < ctrl.Count - 1; i++)
        {
            dense.Add(ctrl[i]);
            Vector2 mid = (ctrl[i] + ctrl[i + 1]) * 0.5f;
            mid += new Vector2(rng.RandfRange(-26f, 26f), rng.RandfRange(-40f, 40f));
            mid.X = Math.Clamp(mid.X, 40f, ViewW - 40f);
            mid.Y = Math.Clamp(mid.Y, FieldTop + 40f, FieldBottom - 40f);
            dense.Add(mid);
        }
        dense.Add(ctrl[^1]);
        for (int pass = 0; pass < 2; pass++)
        {
            var smoothed = new List<Vector2> { dense[0] };
            for (int i = 0; i < dense.Count - 1; i++)
            {
                Vector2 a = dense[i], b = dense[i + 1];
                smoothed.Add(a * 0.75f + b * 0.25f);
                smoothed.Add(a * 0.25f + b * 0.75f);
            }
            smoothed.Add(dense[^1]);
            dense = smoothed;
        }
        dense[0] = ctrl[0];
        dense[^1] = join;

        // shared trunk after the merge point
        var pts = new List<Vector2>(dense);
        for (int i = merge + 1; i < main.Length; i++) pts.Add(main[i]);
        var arr = pts.ToArray();

        level.Branches = new[] { arr };
        level.BranchCum = new[] { Cumulate(arr) };
        level.BranchLengths = new[] { level.BranchCum[0][^1] };
    }

    // ------------------------------------------------------------ path families
    private const float OffL = -80f;
    private const float OffR = ViewW + 80f;
    private const float OffT = -80f;
    private const float OffB = ViewH + 80f;

    /// <summary>Horizontal snake across the screen with alternating top/bottom bands.</summary>
    private static void PathMeander(List<Vector2> pts, RandomNumberGenerator rng, int index)
    {
        // Turns grow with progress: +1 bend every 5 sectors, capped at +5,
        // so early tracks run 4-7 turns and late tracks up to 12.
        int bends = 4 + (int)rng.RandiRange(0, 3) + Math.Min(5, index / 5);
        float yMin = FieldTop + 90f, yMax = FieldBottom - 90f;
        pts.Add(new Vector2(OffL, rng.RandfRange((yMin + yMax) * 0.5f - 140f, (yMin + yMax) * 0.5f + 140f)));
        float step = (OffR - OffL) / (bends + 1f);
        bool upward = rng.Randf() < 0.5f;
        for (int i = 1; i <= bends; i++)
        {
            float x = OffL + step * i + rng.RandfRange(-step * 0.18f, step * 0.18f);
            float y = upward
                ? rng.RandfRange(yMin, yMin + (yMax - yMin) * 0.45f)
                : rng.RandfRange(yMax - (yMax - yMin) * 0.45f, yMax);
            pts.Add(new Vector2(x, y));
            upward = !upward;
        }
        pts.Add(new Vector2(OffR, rng.RandfRange((yMin + yMax) * 0.5f - 140f, (yMin + yMax) * 0.5f + 140f)));
    }

    /// <summary>Lawn-mower: horizontal lanes joined by vertical connectors at the edges.</summary>
    private static void PathSwitchback(List<Vector2> pts, RandomNumberGenerator rng, int index)
    {
        int lanes = 3 + (int)rng.RandiRange(0, 2) + Math.Min(2, index / 5); // 3..7, +1 lane per 5 sectors
        bool enterLeft = rng.Randf() < 0.5f;
        float xLo = rng.RandfRange(170f, 420f);
        float xHi = rng.RandfRange(ViewW - 420f, ViewW - 170f);
        float yMin = FieldTop + 80f, yMax = FieldBottom - 80f;
        var ys = new List<float>();
        float span = (yMax - yMin) / lanes;
        for (int i = 0; i < lanes; i++)
            ys.Add(Math.Clamp(yMin + span * (i + 0.5f) + rng.RandfRange(-span * 0.22f, span * 0.22f), yMin, yMax));
        if (rng.Randf() < 0.5f) ys.Reverse();

        pts.Add(new Vector2(enterLeft ? OffL : OffR, ys[0]));
        for (int i = 0; i < lanes; i++)
        {
            bool farTurn = i % 2 == 0; // first turn happens on the far side
            float xTurn = farTurn ? (enterLeft ? xHi : xLo) : (enterLeft ? xLo : xHi);
            bool last = i == lanes - 1;
            float xEnd = last
                ? (farTurn ? (enterLeft ? OffR : OffL) : (enterLeft ? OffL : OffR))
                : xTurn;
            pts.Add(new Vector2(xEnd, ys[i]));
            if (!last) pts.Add(new Vector2(xEnd, ys[i + 1])); // vertical connector
        }
    }

    /// <summary>U-turn: in on one side, fold back across the field, out again.
    /// Extra horizontal folds are added every few sectors so the route grows turns.</summary>
    private static void PathHairpin(List<Vector2> pts, RandomNumberGenerator rng, int index)
    {
        bool fromLeft = rng.Randf() < 0.5f;
        float yMin = FieldTop + 90f, yMax = FieldBottom - 90f;
        int lanes = 2 + (int)Math.Min(3, index / 10); // 2..5 horizontal passes (folds)
        var ys = new List<float> { rng.RandfRange(yMin, yMax) };
        int guard = 0;
        while (ys.Count < lanes && guard++ < 40)
        {
            float y = rng.RandfRange(yMin, yMax);
            bool ok = true;
            foreach (var q in ys)
                if (Math.Abs(y - q) < (yMax - yMin) * 0.28f) { ok = false; break; }
            if (ok) ys.Add(y);
        }
        float xA = fromLeft ? rng.RandfRange(ViewW * 0.55f, ViewW - 160f) : rng.RandfRange(160f, ViewW * 0.45f);
        float xB = fromLeft ? rng.RandfRange(160f, ViewW * 0.45f) : rng.RandfRange(ViewW * 0.55f, ViewW - 160f);

        pts.Add(new Vector2(fromLeft ? OffL : OffR, ys[0]));
        for (int i = 0; i < ys.Count; i++)
        {
            float xTurn = (i % 2 == 0) ? xA : xB;
            pts.Add(new Vector2(xTurn, ys[i]));                         // turn point of this pass
            if (i < ys.Count - 1) pts.Add(new Vector2(xTurn, ys[i + 1])); // vertical connector
        }
        // exit: extend past the last turn point, or dive out through the bottom
        float xLast = ((ys.Count - 1) % 2 == 0) ? xA : xB;
        if (rng.Randf() < 0.3f) pts.Add(new Vector2(xLast, OffB));
        else pts.Add(new Vector2(fromLeft ? (xLast == xA ? OffR : OffL) : (xLast == xA ? OffL : OffR), ys[^1]));
    }

    /// <summary>Vertical snake: top/bottom entry with alternating left/right bands.</summary>
    private static void PathVertical(List<Vector2> pts, RandomNumberGenerator rng, int index)
    {
        int bends = 4 + (int)rng.RandiRange(0, 2) + Math.Min(5, index / 5);
        bool fromTop = rng.Randf() < 0.5f;
        float xMin = 240f, xMax = ViewW - 240f;
        float startY = fromTop ? OffT : OffB;
        float endY = fromTop ? OffB : OffT;
        pts.Add(new Vector2(rng.RandfRange(xMin, xMax), startY));
        float step = (endY - startY) / (bends + 1f);
        bool rightward = rng.Randf() < 0.5f;
        for (int i = 1; i <= bends; i++)
        {
            float y = startY + step * i + rng.RandfRange(-step * 0.18f, step * 0.18f);
            float x = rightward
                ? rng.RandfRange(xMax - (xMax - xMin) * 0.45f, xMax)
                : rng.RandfRange(xMin, xMin + (xMax - xMin) * 0.45f);
            pts.Add(new Vector2(x, y));
            rightward = !rightward;
        }
        pts.Add(new Vector2(rng.RandfRange(xMin, xMax), endY));
    }

    /// <summary>Organic route: edge entry, scattered interior waypoints, edge exit.</summary>
    private static void PathWaypoints(List<Vector2> pts, RandomNumberGenerator rng, int index)
    {
        Vector2 Entry(bool top) => top
            ? new Vector2(rng.RandfRange(240f, ViewW - 240f), OffT)
            : new Vector2(rng.RandfRange(240f, ViewW - 240f), OffB);
        Vector2 Side(bool left) => left
            ? new Vector2(OffL, rng.RandfRange(FieldTop + 90f, FieldBottom - 90f))
            : new Vector2(OffR, rng.RandfRange(FieldTop + 90f, FieldBottom - 90f));

        Vector2 start, end;
        if (rng.Randf() < 0.5f) { start = Side(rng.Randf() < 0.5f); end = Side(rng.Randf() < 0.5f); }
        else { start = Entry(rng.Randf() < 0.5f); end = Entry(rng.Randf() < 0.5f); }
        pts.Add(start);

        int waypoints = 4 + (int)rng.RandiRange(0, 3) + Math.Min(5, index / 5); // 4..12 interior bends
        var placed = new List<Vector2>();
        int guard = 0;
        while (placed.Count < waypoints && guard++ < 300)
        {
            var p = new Vector2(rng.RandfRange(180f, ViewW - 180f), rng.RandfRange(FieldTop + 70f, FieldBottom - 70f));
            bool ok = true;
            foreach (var q in placed)
                if (p.DistanceTo(q) < 250f) { ok = false; break; }
            if (ok) placed.Add(p);
        }
        // connect in a shuffled-ish order for variety, keeping start->end flow
        foreach (var p in placed) pts.Add(p);
        pts.Add(end);
    }

    private static void BuildSpots(LevelData level, RandomNumberGenerator rng, int index)
    {
        int targetSpots = 14 + Math.Min(6, index / 25);
        int attempts = 0;
        // Generous attempt budget: with exact path rejection (no more proxy skips)
        // candidates that fall on parallel lanes get filtered out more often.
        // Spots are sampled along EVERY path so twin-rift branches get coverage.
        while (level.Spots.Count < targetSpots && attempts < 1400)
        {
            attempts++;
            int path = level.PathCount > 1 ? rng.RandiRange(0, level.PathCount - 1) : 0;
            float plen = level.LengthAt(path);
            float t = rng.RandfRange(0.08f, 0.94f) * plen;
            Vector2 p = PointAt(level, path, t);
            Vector2 dir = DirectionAt(level, path, t);
            Vector2 normal = new Vector2(-dir.Y, dir.X).Normalized();
            float side = rng.Randf() < 0.5f ? -1f : 1f;
            float dist = rng.RandfRange(PathWidth * 1.5f, PathWidth * 3.4f);
            Vector2 spot = p + normal * side * dist;

            if (spot.X < 70f || spot.X > ViewW - 70f) continue;
            if (spot.Y < FieldTop + 40f || spot.Y > FieldBottom - 30f) continue;

            bool ok = true;
            foreach (var s in level.Spots)
            {
                if (s.DistanceTo(spot) < SpotMinDist) { ok = false; break; }
            }
            if (ok && DistanceToPath(level, spot) < SpotPathMin) ok = false;
            if (ok) level.Spots.Add(spot);
        }
    }

    public static Vector2 PointAt(LevelData level, float dist) => PointAt(level, 0, dist);

    public static Vector2 PointAt(LevelData level, int path, float dist)
    {
        var cum = level.CumAt(path);
        dist = Math.Clamp(dist, 0f, level.LengthAt(path) - 0.01f);
        // binary search
        int lo = 0, hi = cum.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (cum[mid] < dist) lo = mid + 1; else hi = mid;
        }
        int i = Math.Max(1, lo);
        float segLen = cum[i] - cum[i - 1];
        float f = segLen <= 0.0001f ? 0f : (dist - cum[i - 1]) / segLen;
        var pts = level.PointsAt(path);
        return pts[i - 1].Lerp(pts[i], f);
    }

    public static Vector2 DirectionAt(LevelData level, float dist) => DirectionAt(level, 0, dist);

    public static Vector2 DirectionAt(LevelData level, int path, float dist)
    {
        float len = level.LengthAt(path);
        dist = Math.Clamp(dist, 0f, len - 0.01f);
        Vector2 a = PointAt(level, path, Math.Max(0f, dist - 6f));
        Vector2 b = PointAt(level, path, Math.Min(len, dist + 6f));
        return (b - a).Normalized();
    }

    public static float DistanceToPath(LevelData level, Vector2 p)
    {
        // Exact minimum distance to the polyline of EVERY path (twin rifts
        // included). A endpoint-average proxy is NOT safe here: on long
        // segments (horizontal lanes) the proxy stays large even when p sits
        // right on the segment, which let build spots land on the path.
        float best = float.MaxValue;
        for (int path = 0; path < level.PathCount; path++)
        {
            var pts = level.PointsAt(path);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1];
                Vector2 ab = b - a;
                float len2 = ab.LengthSquared();
                float t = len2 <= 0.0001f ? 0f : Math.Clamp((p - a).Dot(ab) / len2, 0f, 1f);
                float d = (a + ab * t).DistanceTo(p);
                if (d < best) best = d;
            }
        }
        return best;
    }

    /// <summary>Distance along path of the closest point to p (for barrier
    /// placement); also reports WHICH path was closest so barriers land on the
    /// lane the tower actually guards.</summary>
    public static float NearestPathDist(LevelData level, Vector2 p, out int path)
    {
        float bestDist = float.MaxValue;
        float bestS = 0f;
        path = 0;
        for (int pi = 0; pi < level.PathCount; pi++)
        {
            var pts = level.PointsAt(pi);
            var cum = level.CumAt(pi);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1];
                Vector2 ab = b - a;
                float len2 = ab.LengthSquared();
                float t = len2 <= 0.0001f ? 0f : Math.Clamp((p - a).Dot(ab) / len2, 0f, 1f);
                Vector2 proj = a + ab * t;
                float d = proj.DistanceTo(p);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestS = cum[i] + ab.Length() * t;
                    path = pi;
                }
            }
        }
        return bestS;
    }

    /// <summary>Intra-kind difficulty order: easy kinds open a sector, the
    /// nasty ones (armored, regenerating, splitting) ramp in later waves.</summary>
    private static int DifficultyRank(EnemyKind kind) => kind switch
    {
        EnemyKind.Swarm => 0,
        EnemyKind.Stalker => 1,
        EnemyKind.Flyer => 2,
        EnemyKind.Zephyr => 3,
        EnemyKind.Bulwark => 4,
        EnemyKind.Tank => 5,
        EnemyKind.Shade => 6,
        EnemyKind.Phasehound => 7,
        EnemyKind.Splitter => 8,
        EnemyKind.Broodmother => 9,
        EnemyKind.Mender => 10,
        EnemyKind.Overlord => 11,
        EnemyKind.Golem => 12,
        EnemyKind.Titan => 13,
        _ => 99, // Leviathan (boss waves only)
    };

    private static void BuildWaves(LevelData level, RandomNumberGenerator rng, int index)
    {
        int waveCount = Balance.WaveCount(index);
        bool bossWave = (index + 1) % 10 == 0;

        var available = new List<EnemyKind>();
        for (int k = 0; k < (int)EnemyKind.Count; k++)
        {
            var kind = (EnemyKind)k;
            if (kind == EnemyKind.Leviathan) continue;
            if (Balance.KindAvailable(kind, index)) available.Add(kind);
        }
        // Order by difficulty so easy kinds open the sector and hard ones ramp in.
        available.Sort((a, b) => DifficultyRank(a).CompareTo(DifficultyRank(b)));

        for (int w = 0; w < waveCount; w++)
        {
            float budget = Balance.WaveBudget(index, w);
            // Later waves in a level get a bigger share.
            budget *= 1f + w * 0.12f;
            // Twin rifts split the swarm across two sources: nudge the budget up
            // so the double lane reads as pressure, not as free halves.
            if (IsTwinRift(index)) budget *= 1.15f;

            var wave = new WaveData();
            float remaining = budget;

            // Boss appears alone-ish at the end of boss levels.
            if (bossWave && w == waveCount - 1)
            {
                int leviathans = 1 + Math.Max(0, index / 60);
                wave.Groups.Add(new SpawnGroup { Kind = EnemyKind.Leviathan, Count = leviathans, Interval = 6f });
                // plus a modest escort
                if (available.Count > 0)
                {
                    var escort = available[(int)rng.RandiRange(0, available.Count - 1)];
                    wave.Groups.Add(new SpawnGroup { Kind = escort, Count = 6 + index / 12, Interval = 0.8f });
                    level.RawKillReward += (6 + index / 12) * Balance.RewardFor((int)escort) * (1f + index * 0.004f);
                }
                level.RawKillReward += leviathans * Balance.RewardFor((int)EnemyKind.Leviathan) * (1f + index * 0.004f);
                level.Waves.Add(wave);
                continue;
            }

            // Easiest available kinds first; harder kinds ramp in with wave
            // progress inside the sector. The freshest unlock keeps a minority
            // share so introductions read gradual instead of spiking.
            float progress = waveCount > 1 ? (float)w / (waveCount - 1) : 1f;
            int poolSize = Math.Max(1, (int)Math.Round(progress * (available.Count - 1)) + 1);
            var pool = available.GetRange(0, poolSize);

            int guard = 0;
            while (remaining > 0.5f && guard < 60)
            {
                guard++;
                float freshW = pool.Count > 1 ? 0.5f : 1f;
                float roll = rng.Randf() * (pool.Count - 1 + freshW);
                EnemyKind kind = pool.Count > 1 && roll >= freshW
                    ? pool[(int)(roll - freshW)]
                    : pool[^1];

                float unit = Balance.WaveUnitCost[(int)kind];
                if (unit > remaining * 1.6f)
                {
                    kind = pool[0];
                    unit = Balance.WaveUnitCost[(int)kind];
                }
                int count = Math.Max(1, (int)(remaining / unit));
                count = Math.Min(count, 60);
                float pace = kind is EnemyKind.Tank or EnemyKind.Golem or EnemyKind.Titan ? 1.7f
                    : kind is EnemyKind.Bulwark or EnemyKind.Mender or EnemyKind.Overlord ? 1.4f
                    : 1f;
                float interval = Math.Max(0.28f, 0.62f - w * 0.015f) * pace;
                wave.Groups.Add(new SpawnGroup { Kind = kind, Count = count, Interval = interval });
                remaining -= count * unit;
                level.RawKillReward += count * Balance.RewardFor((int)kind) * (1f + index * 0.004f);
            }
            level.Waves.Add(wave);
        }
    }
}
