using Godot;
using System;

namespace Xenocturne;

/// <summary>
/// Headless validation: godot --headless --path . -s res://tools/SmokeTest.cs
/// Verifies procedural generation for all shipped levels (and beyond).
/// </summary>
public partial class SmokeTest : SceneTree
{
    public override void _Initialize()
    {
        int failures = 0;
        for (int idx = 0; idx < 160; idx++)
        {
            var lvl = LevelGenerator.Generate(idx);
            if (lvl.Path.Length < 10 || lvl.Length < 1000f)
            { GD.PrintErr($"level {idx}: bad path (points={lvl.Path.Length}, len={lvl.Length:F0})"); failures++; }
            if (lvl.Spots.Count < 8)
            { GD.PrintErr($"level {idx}: only {lvl.Spots.Count} build spots"); failures++; }
            if (lvl.Waves.Count < 6)
            { GD.PrintErr($"level {idx}: waves={lvl.Waves.Count}"); failures++; }

            // twin-rift sectors: second source must merge into the main trunk
            bool twin = LevelGenerator.IsTwinRift(idx);
            if (twin != lvl.IsTwinRift)
            { GD.PrintErr($"level {idx}: twin-rift flag mismatch"); failures++; }
            if (twin)
            {
                if (lvl.Branches[0].Length < 10 || lvl.BranchLengths[0] < 400f)
                { GD.PrintErr($"level {idx}: bad branch (points={lvl.Branches[0].Length}, len={lvl.BranchLengths[0]:F0})"); failures++; }
                if (!lvl.Branches[0][^1].IsEqualApprox(lvl.Path[^1]))
                { GD.PrintErr($"level {idx}: branch does not share the main trunk end"); failures++; }
            }
            else if (lvl.PathCount != 1)
            { GD.PrintErr($"level {idx}: unexpected extra paths"); failures++; }

            // adaptive economy: income scale inside the clamped band, rewards accumulated
            if (lvl.IncomeScale < 0.25f || lvl.IncomeScale > 1f)
            { GD.PrintErr($"level {idx}: IncomeScale out of range ({lvl.IncomeScale:F2})"); failures++; }
            if (lvl.RawKillReward <= 0f)
            { GD.PrintErr($"level {idx}: RawKillReward not accumulated"); failures++; }
            if (lvl.RequiredCoins <= lvl.StartCoins * 0.5f)
            { GD.PrintErr($"level {idx}: required model degenerate ({lvl.RequiredCoins:F0} vs start {lvl.StartCoins})"); failures++; }

            int totalEnemies = 0;
            foreach (var w in lvl.Waves)
                foreach (var g in w.Groups)
                    totalEnemies += g.Count;
            if (totalEnemies < 20)
            { GD.PrintErr($"level {idx}: too few enemies ({totalEnemies})"); failures++; }

            // determinism: same seed => same track
            var lvl2 = LevelGenerator.Generate(idx);
            if (Math.Abs(lvl2.Length - lvl.Length) > 0.001f)
            { GD.PrintErr($"level {idx}: generation not deterministic"); failures++; }

            // routes must differ from the previous level (no repeated maps)
            if (idx > 0)
            {
                var prev = LevelGenerator.Generate(idx - 1);
                float maxDiff = 0f;
                for (int s = 1; s <= 6; s++)
                {
                    float f = s / 7f;
                    Vector2 a = LevelGenerator.PointAt(lvl, f * lvl.Length);
                    Vector2 b = LevelGenerator.PointAt(prev, f * prev.Length);
                    maxDiff = Math.Max(maxDiff, a.DistanceTo(b));
                }
                if (maxDiff < 100f)
                { GD.PrintErr($"level {idx}: route too similar to level {idx - 1} (maxDiff={maxDiff:F0})"); failures++; }
            }

            foreach (var s in lvl.Spots)
            {
                if (s.X < 0 || s.X > 1920 || s.Y < 100 || s.Y > 950)
                { GD.PrintErr($"level {idx}: spot out of bounds {s}"); failures++; }
                // build spots must never sit on the route ribbon
                float dPath = LevelGenerator.DistanceToPath(lvl, s);
                if (dPath < LevelGenerator.SpotPathMin)
                { GD.PrintErr($"level {idx}: spot on path (dist={dPath:F1})"); failures++; }
            }

            // roster gating: new species unlock at their announced sectors
            bool bw = Balance.KindAvailable(EnemyKind.Bulwark, idx);
            bool wr = Balance.KindAvailable(EnemyKind.Wraith, idx);
            bool sp = Balance.KindAvailable(EnemyKind.Splitter, idx);
            if (bw != (idx >= 12) || wr != (idx >= 24) || sp != (idx >= 36))
            { GD.PrintErr($"level {idx}: enemy roster gating wrong (bulwark={bw}, wraith={wr}, splitter={sp})"); failures++; }

            // milestone species: one new kind every 10 sectors from sector 20
            var milestones = new (EnemyKind Kind, int FirstSector)[]
            {
                (EnemyKind.Zephyr, 20), (EnemyKind.Mender, 30), (EnemyKind.Phasehound, 40),
                (EnemyKind.Golem, 50), (EnemyKind.Broodmother, 60), (EnemyKind.Shade, 70),
                (EnemyKind.Overlord, 80), (EnemyKind.Titan, 90),
            };
            foreach (var (kind, sector) in milestones)
            {
                bool avail = Balance.KindAvailable(kind, idx);
                if (avail != (idx >= sector - 1))
                { GD.PrintErr($"level {idx}: {kind} gating wrong (available={avail}, expected from sector {sector})"); failures++; }
            }

            // boss levels every 10 must contain a leviathan
            if ((idx + 1) % 10 == 0)
            {
                bool hasBoss = false;
                foreach (var w in lvl.Waves)
                    foreach (var g in w.Groups)
                        if (g.Kind == EnemyKind.Leviathan) hasBoss = true;
                if (!hasBoss) { GD.PrintErr($"level {idx}: boss level without leviathan"); failures++; }
            }
        }

        // sequential unlock gating (fresh state: nothing completed yet)
        var gs = new GameState();
        if (!gs.IsLevelUnlocked(0)) { GD.PrintErr("unlock: sector 1 must be playable"); failures++; }
        if (gs.IsLevelUnlocked(1)) { GD.PrintErr("unlock: sector 2 must stay locked until 1 is cleared"); failures++; }
        gs.HighestCompleted = 2;
        if (!gs.IsLevelUnlocked(0)) { GD.PrintErr("unlock: cleared sectors must stay replayable"); failures++; }
        if (!gs.IsLevelUnlocked(3)) { GD.PrintErr("unlock: sector 4 must open after sector 3 is cleared"); failures++; }
        if (gs.IsLevelUnlocked(4)) { GD.PrintErr("unlock: sector 5 must stay locked until 4 is cleared"); failures++; }
        if (gs.IsLevelPayGated(0)) { GD.PrintErr("unlock: free sector must not be pay-gated"); failures++; }
        if (!gs.IsLevelPayGated(60)) { GD.PrintErr("unlock: sector 61 must be pay-gated with zero packs"); failures++; }

        if (failures == 0) GD.Print("SMOKE OK: 160 levels validated (paths, spots, waves, bosses, determinism, route variety, unlock gating)");
        else GD.PrintErr($"SMOKE FAILED: {failures} issue(s)");
        Quit(failures == 0 ? 0 : 1);
    }
}
