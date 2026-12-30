using Godot;
using System;

namespace Xenocturne;

public partial class Game : Node2D
{
    private void DrawTowers()
    {
        foreach (var t in _towers)
        {
            Color accent = TowerBar.TowerAccent(t.Kind);

            // ground shadow
            DrawCircle(t.Pos + new Vector2(0, 10), 24f, new Color(0f, 0f, 0f, 0.30f));

            // tier aura: upgrade level shown as glow size, never as bars
            float tierGlow = 6f + t.Tier * 4f;
            DrawCircle(t.Pos, tierGlow + 26f, new Color(accent.R, accent.G, accent.B, 0.05f + 0.02f * t.Tier));

            TowerBar.DrawTowerIcon(this, t.Pos, t.Kind, accent, 1f, t.Anim, _gs.ArmoryLevel[(int)t.Kind]);

            // charge glow (pulse/mortar readiness)
            float period = Balance.Rate[(int)t.Kind] > 0f ? 1f / (Balance.Rate[(int)t.Kind] * Balance.RateMul(t.Tier)) : 1f;
            float charge = t.Cooldown <= 0f ? 1f : Math.Clamp(1f - t.Cooldown / period, 0f, 1f);
            if (t.Kind is TowerKind.BeamCrystal or TowerKind.PlasmaMortar)
            {
                float r = 4f + 12f * charge;
                DrawCircle(t.Pos + new Vector2(0, t.Kind == TowerKind.BeamCrystal ? -8f : -14f), r,
                    new Color(accent.R, accent.G, accent.B, 0.10f + 0.30f * charge));
            }

            // muzzle flash
            if (_time - t.LastFire < 0.07f)
            {
                Vector2 tip = t.Pos + t.Aim * 26f;
                DrawCircle(tip, 9f, new Color(1f, 0.9f, 0.7f, 0.75f));
                DrawCircle(tip, 16f, new Color(accent.R, accent.G, accent.B, 0.30f));
            }

            // stasis field rings
            if (t.Kind == TowerKind.StasisPod)
            {
                float range = Balance.Range[3] * Balance.RangeMul(t.Tier);
                DrawCircle(t.Pos, range, new Color(0.3f, 0.95f, 0.78f, 0.030f));
                for (int k = 0; k < 3; k++)
                {
                    float rr = (t.Anim * 60f + k * range / 3f) % range;
                    float a = 0.30f * (1f - rr / range);
                    DrawArc(t.Pos, rr, 0, MathF.Tau, 48, new Color(0.3f, 0.95f, 0.78f, a), 2f);
                }
            }

            // resonance links
            if (t.Kind == TowerKind.ResonanceSpire)
            {
                float aura = Balance.SpireAuraRadius * (1f + 0.05f * t.Tier);
                int li = 0;
                foreach (var t2 in _towers)
                {
                    if (t2 == t || t2.RateBuff <= 0f) continue;
                    if (t2.Pos.DistanceSquaredTo(t.Pos) > aura * aura) continue;
                    float a = 0.16f + 0.12f * MathF.Sin(_time * 3f + li * 1.7f);
                    Color c = new(1f, 0.84f, 0.42f, a);
                    DrawLine(t.Pos + new Vector2(0, -30), t2.Pos, c, 2f);
                    DrawCircle((t.Pos + t2.Pos) * 0.5f, 3f, new Color(1f, 0.84f, 0.42f, a + 0.2f));
                    li++;
                }
            }
        }
    }

    // ------------------------------------------------------------- enemies
    private void DrawEnemies()
    {
        for (int i = 0; i < _enemyHigh; i++)
        {
            ref readonly Enemy e = ref _enemies[i];
            if (!e.Active || e.S < -5f) continue;
            float r = Balance.EnemyRadius[e.Kind] * (e.Scale > 0.01f ? e.Scale : 1f);

            switch (e.Kind)
            {
                case (int)EnemyKind.Swarm: DrawSwarm(e, r); break;
                case (int)EnemyKind.Stalker: DrawStalker(e, r); break;
                case (int)EnemyKind.Flyer: DrawFlyer(e, r); break;
                case (int)EnemyKind.Tank: DrawTank(e, r); break;
                case (int)EnemyKind.Leviathan: DrawLeviathan(e, r); break;
                case (int)EnemyKind.Bulwark: DrawBulwark(e, r); break;
                case (int)EnemyKind.Wraith: DrawWraith(e, r); break;
                case (int)EnemyKind.Splitter: DrawSplitter(e, r); break;
                case (int)EnemyKind.Zephyr: DrawZephyr(e, r); break;
                case (int)EnemyKind.Mender: DrawMender(e, r); break;
                case (int)EnemyKind.Phasehound: DrawPhasehound(e, r); break;
                case (int)EnemyKind.Golem: DrawGolem(e, r); break;
                case (int)EnemyKind.Broodmother: DrawBroodmother(e, r); break;
                case (int)EnemyKind.Shade: DrawShade(e, r); break;
                case (int)EnemyKind.Overlord: DrawOverlord(e, r); break;
                case (int)EnemyKind.Titan: DrawTitan(e, r); break;
            }

            // champion ring: pulsing halo marks elite spawns (swift/juggernaut/hoarder)
            if (e.Elite != 0)
            {
                Color ec = e.Elite == 1 ? new Color(0.40f, 0.90f, 1.00f)
                         : e.Elite == 2 ? new Color(1.00f, 0.30f, 0.25f)
                         : new Color(1.00f, 0.75f, 0.30f);
                float pr = r * 1.55f + MathF.Sin(_time * 6f + e.Phase) * 2.5f;
                DrawCircle(e.Pos, pr, new Color(ec.R, ec.G, ec.B, 0.10f));
                DrawCircle(e.Pos, pr, new Color(ec.R, ec.G, ec.B, 0.55f), false, 2f);
            }

            // hit flash
            if (e.Flash > 0f)
                DrawCircle(e.Pos, r * 1.3f, new Color(1f, 1f, 1f, Math.Min(0.5f, e.Flash * 4f)));

            // minimal hp hint for the big ones (a thin fading line, no bars)
            if (e.Kind >= (int)EnemyKind.Tank && e.Hp < e.MaxHp)
            {
                float f = Math.Clamp(e.Hp / e.MaxHp, 0f, 1f);
                Vector2 top = e.Pos + new Vector2(-r, -r - 16f);
                DrawLine(top, top + new Vector2(2f * r * f, 0), new Color(1f, 0.5f, 0.25f, 0.55f), 3f);
            }
        }
    }

    private void DrawSwarm(Enemy e, float r)
    {
        var pts = new Vector2[9];
        for (int i = 0; i < 9; i++)
        {
            float a = MathF.Tau * i / 9f;
            float rr = r * (1f + 0.28f * MathF.Sin(e.Phase * 3f + i * 2.4f));
            pts[i] = e.Pos + new Vector2(MathF.Cos(a), MathF.Sin(a) * 0.8f) * rr;
        }
        // skittering legs
        for (int i = 0; i < 4; i++)
        {
            float side = i < 2 ? -1f : 1f;
            float footX = e.Pos.X + side * (r * 0.7f + (i % 2) * 6f);
            float footY = e.Pos.Y + r * 0.9f + MathF.Sin(e.Phase * 8f + i * 1.9f) * 3f;
            DrawLine(e.Pos + new Vector2(side * r * 0.4f, r * 0.2f), new Vector2(footX, footY),
                new Color(ColRim.R, ColRim.G, ColRim.B, 0.55f), 1.5f);
        }
        DrawColoredPolygon(pts, ColSil);
        DrawPolyline(AppendClose(pts), new Color(ColRim.R, ColRim.G, ColRim.B, 0.50f), 2f);
    }

    private static Vector2 Rot(Vector2 p, float ca, float sa) =>
        new(p.X * ca - p.Y * sa, p.X * sa + p.Y * ca);

    private void DrawStalker(Enemy e, float r)
    {
        Vector2 dir = LevelGenerator.DirectionAt(_level, e.PathIdx, Math.Max(0f, e.S));
        float angle = MathF.Atan2(dir.Y, dir.X);
        float ca = MathF.Cos(angle), sa = MathF.Sin(angle);
        float hop = -MathF.Abs(MathF.Sin(e.Phase * 2.4f)) * 9f;
        Vector2 o = e.Pos + new Vector2(0, hop);

        // body
        var body = new Vector2[]
        {
            new(-r * 1.3f, 0), new(-r * 0.6f, -r * 0.62f), new(r * 0.5f, -r * 0.55f),
            new(r * 1.25f, -r * 0.15f), new(r * 1.1f, r * 0.35f), new(-r * 0.4f, r * 0.5f),
        };
        for (int i = 0; i < body.Length; i++) body[i] = o + Rot(body[i], ca, sa);
        DrawColoredPolygon(body, ColSil);
        DrawPolyline(AppendClose(body), new Color(ColRim.R, ColRim.G, ColRim.B, 0.45f), 2f);

        // head + glowing red eyes
        Vector2 head = o + Rot(new Vector2(r * 1.15f, -r * 0.35f), ca, sa);
        DrawCircle(head, r * 0.34f, ColSil);
        Vector2 eye = o + Rot(new Vector2(r * 1.3f, -r * 0.42f), ca, sa);
        DrawCircle(eye, 2.6f, new Color(ColRed.R, ColRed.G, ColRed.B, 0.95f));
        DrawCircle(eye, 6f, new Color(ColRed.R, ColRed.G, ColRed.B, 0.25f));

        // four hopping legs
        for (int i = 0; i < 4; i++)
        {
            float side = i < 2 ? -1f : 1f;
            float attachX = side * r * (0.3f + (i % 2) * 0.55f);
            float footX = attachX + MathF.Sin(e.Phase * 4f + i * 1.57f) * 7f;
            Vector2 la = o + Rot(new Vector2(attachX, r * 0.3f), ca, sa);
            Vector2 lb = o + Rot(new Vector2(footX, r * 1.05f), ca, sa);
            DrawLine(la, lb, new Color(ColSil.R, ColSil.G, ColSil.B, 0.95f), 3f);
        }
    }

    private void DrawFlyer(Enemy e, float r)
    {
        float bob = MathF.Sin(e.Phase * 2f) * 5f;
        Vector2 p = e.Pos + new Vector2(0, -28f + bob);

        // translucent dome
        var dome = new Vector2[9];
        for (int i = 0; i <= 8; i++)
        {
            float a = MathF.PI + MathF.PI * i / 8f;
            dome[i] = p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r * new Vector2(1.15f, 0.85f);
        }
        dome[^1] = p + new Vector2(r * 1.15f, 4f);
        dome[0] = p + new Vector2(-r * 1.15f, 4f);
        DrawColoredPolygon(dome, new Color(0.45f, 0.78f, 0.92f, 0.22f));
        DrawPolyline(dome, new Color(0.55f, 0.88f, 1f, 0.5f), 1.5f);

        // wavy tentacles
        for (int i = 0; i < 4; i++)
        {
            float x0 = p.X + (i - 1.5f) * r * 0.5f;
            var tent = new Vector2[4];
            for (int k = 0; k < 4; k++)
            {
                float y = p.Y + 4f + k * 9f;
                tent[k] = new Vector2(x0 + MathF.Sin(e.Phase * 3f + k * 1.3f + i) * 5f, y);
            }
            DrawPolyline(tent, new Color(0.5f, 0.85f, 1f, 0.30f), 1.5f);
        }
        // shadow on the ground below
        DrawCircle(new Vector2(e.Pos.X, e.Pos.Y + 6f), r * 0.7f, new Color(0f, 0f, 0f, 0.25f));
    }

    /// <summary>Armored walker: heavy plated silhouette, rim-lit seams.</summary>
    private void DrawBulwark(Enemy e, float r)
    {
        var shell = new Vector2[7];
        for (int i = 0; i < 7; i++)
        {
            float a = MathF.Tau * i / 7f + 0.4f;
            float rr = r * (1f + 0.12f * MathF.Sin(i * 2.7f));
            shell[i] = e.Pos + new Vector2(MathF.Cos(a), MathF.Sin(a) * 0.72f) * rr;
        }
        DrawColoredPolygon(shell, ColSil);
        DrawPolyline(AppendClose(shell), new Color(ColRim.R, ColRim.G, ColRim.B, 0.60f), 2.5f);

        // plate seams — armor reads at a glance
        for (int i = 0; i < 3; i++)
        {
            float y = e.Pos.Y - r * 0.4f + i * r * 0.45f;
            DrawLine(new Vector2(e.Pos.X - r * 0.7f, y), new Vector2(e.Pos.X + r * 0.7f, y),
                new Color(ColRim.R, ColRim.G, ColRim.B, 0.35f), 1.5f);
        }
        // stubby armored legs
        for (int i = 0; i < 4; i++)
        {
            float side = i < 2 ? -1f : 1f;
            float lx = e.Pos.X + side * r * (0.45f + (i % 2) * 0.3f);
            float sway = MathF.Sin(e.Phase * 1.4f + i * 2.1f) * 3f;
            DrawLine(new Vector2(lx, e.Pos.Y + r * 0.4f), new Vector2(lx + sway, e.Pos.Y + r * 1.05f),
                new Color(ColSil.R, ColSil.G, ColSil.B, 0.95f), 5f);
        }
    }

    /// <summary>Elite flyer: shard body + regen halo while out of combat.</summary>
    private void DrawWraith(Enemy e, float r)
    {
        float bob = MathF.Sin(e.Phase * 2.6f) * 6f;
        Vector2 p = e.Pos + new Vector2(0, -26f + bob);

        // regen halo: bright pulsing ring while it heals
        if (e.NoHitT > 2.5f)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(_time * 6f);
            DrawCircle(p, r * 1.7f, new Color(0.72f, 0.55f, 1f, 0.10f + 0.08f * pulse));
            var ring = new Vector2[21];
            for (int i = 0; i <= 20; i++)
            {
                float a = MathF.Tau * i / 20f;
                ring[i] = p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r * 1.7f;
            }
            DrawPolyline(ring, new Color(0.78f, 0.62f, 1f, 0.35f + 0.25f * pulse), 2f);
        }

        // oriented shard body
        Vector2 dir = LevelGenerator.DirectionAt(_level, e.PathIdx, Math.Max(0f, e.S));
        float angle = MathF.Atan2(dir.Y, dir.X);
        float ca = MathF.Cos(angle), sa = MathF.Sin(angle);
        var body = new Vector2[]
        {
            new(r * 1.4f, 0), new(0, -r * 0.8f), new(-r * 1.1f, 0), new(0, r * 0.8f),
        };
        for (int i = 0; i < body.Length; i++) body[i] = p + Rot(body[i], ca, sa);
        DrawColoredPolygon(body, new Color(0.30f, 0.22f, 0.45f, 0.88f));
        DrawPolyline(AppendClose(body), new Color(0.78f, 0.62f, 1f, 0.60f), 2f);

        // trailing wisps
        for (int i = 0; i < 3; i++)
        {
            float x0 = p.X - r * 0.6f + i * r * 0.5f;
            DrawLine(new Vector2(x0, p.Y + r * 0.4f),
                new Vector2(x0 - 6f + MathF.Sin(e.Phase * 3f + i) * 4f, p.Y + r * 1.5f),
                new Color(0.78f, 0.62f, 1f, 0.30f), 1.5f);
        }
        DrawCircle(new Vector2(e.Pos.X, e.Pos.Y + 6f), r * 0.6f, new Color(0f, 0f, 0f, 0.25f));
    }

    /// <summary>Splitting blob with fracture seams; shards reuse the look at smaller scale.</summary>
    private void DrawSplitter(Enemy e, float r)
    {
        var pts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = MathF.Tau * i / 10f;
            float rr = r * (1f + 0.22f * MathF.Sin(e.Phase * 4f + i * 1.9f));
            pts[i] = e.Pos + new Vector2(MathF.Cos(a), MathF.Sin(a) * 0.85f) * rr;
        }
        DrawColoredPolygon(pts, ColSil);
        DrawPolyline(AppendClose(pts), new Color(ColRim.R, ColRim.G, ColRim.B, 0.55f), 2f);

        for (int i = 0; i < 3; i++)
        {
            float a = e.Phase * 0.7f + i * 2.1f;
            DrawLine(e.Pos, e.Pos + new Vector2(MathF.Cos(a), MathF.Sin(a) * 0.85f) * r * 0.8f,
                new Color(ColRim.R, ColRim.G, ColRim.B, 0.30f), 1.5f);
        }
        DrawCircle(e.Pos, r * 0.28f, new Color(ColRim.R, ColRim.G, ColRim.B, 0.5f));
    }

    // ------------------------------------------------- new species (sector 20+)

    /// <summary>Fast flyer dart with speed streaks (sector 20).</summary>
    private void DrawZephyr(Enemy e, float r)
    {
        Vector2 dir = LevelGenerator.DirectionAt(_level, e.PathIdx, Math.Max(0f, e.S));
        float angle = MathF.Atan2(dir.Y, dir.X);
        float ca = MathF.Cos(angle), sa = MathF.Sin(angle);
        Vector2 p = e.Pos + new Vector2(0, -18f + MathF.Sin(e.Phase * 4f) * 4f);

        var body = new Vector2[] { new(r * 1.5f, 0), new(-r * 0.9f, -r * 0.55f), new(-r * 0.5f, 0), new(-r * 0.9f, r * 0.55f) };
        for (int i = 0; i < body.Length; i++) body[i] = p + Rot(body[i], ca, sa);
        DrawColoredPolygon(body, new Color(0.16f, 0.30f, 0.42f, 0.92f));
        DrawPolyline(AppendClose(body), new Color(0.55f, 0.88f, 1f, 0.75f), 2f);

        // speed streaks trailing behind
        Vector2 perp = new(-dir.Y, dir.X);
        for (int i = 0; i < 3; i++)
        {
            float off = (i - 1) * r * 0.5f;
            float a = 0.25f + 0.22f * MathF.Sin(e.Phase * 6f + i * 1.7f);
            Vector2 s0 = p - dir * (r * 1.8f) + perp * off;
            Vector2 s1 = s0 - dir * (r * 1.6f + MathF.Sin(e.Phase * 5f + i) * 3f);
            DrawLine(s0, s1, new Color(0.55f, 0.88f, 1f, a), 1.5f);
        }
        DrawCircle(new Vector2(e.Pos.X, e.Pos.Y + 6f), r * 0.55f, new Color(0f, 0f, 0f, 0.22f));
    }

    /// <summary>Healer orb: soft green glow with a pulsing mend ring (sector 30).</summary>
    private void DrawMender(Enemy e, float r)
    {
        Vector2 p = e.Pos + new Vector2(0, -10f + MathF.Sin(e.Phase * 1.8f) * 3f);
        float pulse = 0.5f + 0.5f * MathF.Sin(_time * 4f);

        DrawCircle(p, r * 1.5f, new Color(0.42f, 0.95f, 0.55f, 0.05f + 0.05f * pulse));
        var ring = new Vector2[21];
        for (int i = 0; i <= 20; i++)
        {
            float a = MathF.Tau * i / 20f;
            ring[i] = p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r * 1.5f;
        }
        DrawPolyline(ring, new Color(0.42f, 0.95f, 0.55f, 0.22f + 0.20f * pulse), 1.5f);

        var pts = new Vector2[8];
        for (int i = 0; i < 8; i++)
        {
            float a = MathF.Tau * i / 8f + e.Phase * 0.3f;
            pts[i] = p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r * 0.95f;
        }
        DrawColoredPolygon(pts, ColSil);
        DrawPolyline(AppendClose(pts), new Color(0.42f, 0.95f, 0.55f, 0.65f), 2f);
        // cross seams
        Color seam = new(0.42f, 0.95f, 0.55f, 0.45f + 0.35f * pulse);
        DrawLine(p + new Vector2(-r * 0.45f, 0), p + new Vector2(r * 0.45f, 0), seam, 2f);
        DrawLine(p + new Vector2(0, -r * 0.45f), p + new Vector2(0, r * 0.45f), seam, 2f);
    }

    /// <summary>Phase hound: flickers between solid and phased (sector 40).</summary>
    private void DrawPhasehound(Enemy e, float r)
    {
        Vector2 dir = LevelGenerator.DirectionAt(_level, e.PathIdx, Math.Max(0f, e.S));
        float angle = MathF.Atan2(dir.Y, dir.X);
        float ca = MathF.Cos(angle), sa = MathF.Sin(angle);
        Vector2 o = e.Pos;
        float flick = e.Special ? 0.30f + 0.15f * MathF.Sin(_time * 20f) : 1f;

        // phased echo trailing behind
        if (e.Special)
        {
            var echo = new Vector2[] { new(-r * 1.2f, 0), new(-r * 0.3f, -r * 0.6f), new(r * 1.1f, -r * 0.2f), new(r * 0.9f, r * 0.4f), new(-r * 0.5f, r * 0.5f) };
            for (int i = 0; i < echo.Length; i++) echo[i] = o + Rot(echo[i], ca, sa) + new Vector2(12f, 0);
            DrawPolyline(AppendClose(echo), new Color(0.7f, 0.6f, 1f, 0.16f), 1.5f);
        }

        var body = new Vector2[] { new(-r * 1.2f, 0), new(-r * 0.3f, -r * 0.6f), new(r * 1.1f, -r * 0.2f), new(r * 0.9f, r * 0.4f), new(-r * 0.5f, r * 0.5f) };
        for (int i = 0; i < body.Length; i++) body[i] = o + Rot(body[i], ca, sa);
        DrawColoredPolygon(body, new Color(ColSil.R, ColSil.G, ColSil.B, 0.55f + 0.45f * flick));
        DrawPolyline(AppendClose(body), new Color(0.7f, 0.6f, 1f, 0.35f + 0.45f * flick), 2f);

        // eye
        Vector2 eye = o + Rot(new Vector2(r * 0.85f, -r * 0.25f), ca, sa);
        DrawCircle(eye, 2.4f, new Color(0.7f, 0.6f, 1f, 0.5f + 0.5f * flick));
        // legs
        for (int i = 0; i < 4; i++)
        {
            float side = i < 2 ? -1f : 1f;
            Vector2 la = o + Rot(new Vector2(side * r * 0.55f, r * 0.3f), ca, sa);
            Vector2 lb = o + Rot(new Vector2(side * r * 0.55f + MathF.Sin(e.Phase * 5f + i * 1.7f) * 5f, r * 0.95f), ca, sa);
            DrawLine(la, lb, new Color(ColSil.R, ColSil.G, ColSil.B, 0.6f + 0.4f * flick), 2.5f);
        }
    }

    /// <summary>Colossus: heavy slab torso with glowing core cracks (sector 50).</summary>
    private void DrawGolem(Enemy e, float r)
    {
        for (int i = 0; i < 4; i++)
        {
            float side = i < 2 ? -1f : 1f;
            float lx = e.Pos.X + side * r * (0.35f + (i % 2) * 0.35f);
            float sway = MathF.Sin(e.Phase * 1.1f + i * 2.4f) * 2.5f;
            DrawLine(new Vector2(lx, e.Pos.Y + r * 0.3f), new Vector2(lx + sway, e.Pos.Y + r * 0.95f),
                new Color(ColSil.R, ColSil.G, ColSil.B, 0.95f), 7f);
        }
        var slab = new Vector2[]
        {
            new(-r * 0.95f, r * 0.45f), new(-r * 0.8f, -r * 0.75f), new(-r * 0.2f, -r * 0.95f),
            new(r * 0.55f, -r * 0.8f), new(r * 0.95f, -r * 0.1f), new(r * 0.8f, r * 0.5f),
        };
        for (int i = 0; i < slab.Length; i++) slab[i] = e.Pos + slab[i];
        DrawColoredPolygon(slab, ColSil);
        DrawPolyline(AppendClose(slab), new Color(ColRim.R, ColRim.G, ColRim.B, 0.55f), 2.5f);

        float pulse = 0.5f + 0.5f * MathF.Sin(e.Phase * 2.2f);
        Color core = new(1f, 0.5f, 0.25f, 0.35f + 0.30f * pulse);
        DrawLine(e.Pos + new Vector2(-r * 0.4f, -r * 0.3f), e.Pos, core, 2f);
        DrawLine(e.Pos, e.Pos + new Vector2(r * 0.35f, -r * 0.45f), core, 2f);
        DrawLine(e.Pos, e.Pos + new Vector2(r * 0.15f, r * 0.35f), core, 2f);
        DrawCircle(e.Pos, r * 0.18f, core);
    }

    /// <summary>Broodmother: heavy blob carrying three pulsing eggs (sector 60).</summary>
    private void DrawBroodmother(Enemy e, float r)
    {
        var pts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = MathF.Tau * i / 10f;
            float rr = r * (1f + 0.18f * MathF.Sin(e.Phase * 2.6f + i * 2.2f));
            pts[i] = e.Pos + new Vector2(MathF.Cos(a), MathF.Sin(a) * 0.85f) * rr;
        }
        DrawColoredPolygon(pts, ColSil);
        DrawPolyline(AppendClose(pts), new Color(1f, 0.75f, 0.35f, 0.50f), 2f);

        for (int i = 0; i < 3; i++)
        {
            float a = e.Phase * 0.5f + i * 2.1f;
            Vector2 ep = e.Pos + new Vector2(MathF.Cos(a), MathF.Sin(a) * 0.6f) * r * 0.45f;
            float pulse = 0.5f + 0.5f * MathF.Sin(_time * 3f + i * 1.3f);
            DrawCircle(ep, r * 0.22f, new Color(1f, 0.75f, 0.35f, 0.30f + 0.35f * pulse));
        }
    }

    /// <summary>Shade: a flickering, half-seen silhouette (sector 70).</summary>
    private void DrawShade(Enemy e, float r)
    {
        float flick = 0.35f + 0.30f * MathF.Sin(e.Phase * 5f) + 0.15f * MathF.Sin(e.Phase * 11.3f);
        Vector2 p = e.Pos + new Vector2(0, -14f + MathF.Sin(e.Phase * 2f) * 4f);

        var body = new Vector2[]
        {
            new(0, -r * 1.1f), new(r * 0.75f, -r * 0.2f), new(r * 0.55f, r * 0.9f),
            new(-r * 0.55f, r * 0.9f), new(-r * 0.75f, -r * 0.2f),
        };
        for (int i = 0; i < body.Length; i++) body[i] = p + body[i];
        DrawColoredPolygon(body, new Color(0.35f, 0.38f, 0.48f, 0.22f + 0.25f * flick));
        DrawPolyline(AppendClose(body), new Color(0.65f, 0.70f, 0.85f, 0.28f + 0.30f * flick), 1.5f);
        DrawCircle(p + new Vector2(-r * 0.22f, -r * 0.35f), 1.8f, new Color(0.8f, 0.85f, 1f, 0.35f + 0.40f * flick));
        DrawCircle(p + new Vector2(r * 0.22f, -r * 0.35f), 1.8f, new Color(0.8f, 0.85f, 1f, 0.35f + 0.40f * flick));
    }

    /// <summary>Overlord: crowned banner-carrier with a faint command aura (sector 80).</summary>
    private void DrawOverlord(Enemy e, float r)
    {
        Vector2 p = e.Pos;
        float pulse = 0.5f + 0.5f * MathF.Sin(_time * 2f);
        // command aura (very faint — shows the buff radius)
        DrawCircle(p, Balance.OverlordAuraRadius, new Color(1f, 0.84f, 0.42f, 0.018f + 0.012f * pulse));

        var robe = new Vector2[]
        {
            new(-r * 0.85f, r * 0.9f), new(-r * 0.45f, -r * 0.55f), new(0, -r * 0.8f),
            new(r * 0.45f, -r * 0.55f), new(r * 0.85f, r * 0.9f),
        };
        for (int i = 0; i < robe.Length; i++) robe[i] = p + robe[i];
        DrawColoredPolygon(robe, ColSil);
        DrawPolyline(AppendClose(robe), new Color(1f, 0.84f, 0.42f, 0.55f), 2f);

        for (int i = -1; i <= 1; i++)
            DrawLine(p + new Vector2(i * r * 0.28f, -r * 0.8f), p + new Vector2(i * r * 0.34f, -r * 1.25f),
                new Color(1f, 0.84f, 0.42f, 0.7f), 2f);
        DrawCircle(p + new Vector2(0, -r * 0.45f), 2.6f, new Color(1f, 0.84f, 0.42f, 0.55f + 0.35f * pulse));
    }

    /// <summary>Titan: apex walker — angular double-plated colossus (sector 90).</summary>
    private void DrawTitan(Enemy e, float r)
    {
        for (int i = 0; i < 6; i++)
        {
            float side = i < 3 ? -1f : 1f;
            float lx = e.Pos.X + (i % 3 - 1) * r * 0.62f;
            float sway = MathF.Sin(e.Phase * 1.2f + i * 2.1f) * 3.5f;
            DrawLine(new Vector2(lx, e.Pos.Y), new Vector2(lx + side * 7f + sway, e.Pos.Y + r * 0.8f),
                new Color(ColSil.R, ColSil.G, ColSil.B, 0.95f), 6f);
        }
        var hull = new Vector2[]
        {
            new(-r * 1.05f, r * 0.35f), new(-r * 0.75f, -r * 0.6f), new(0, -r * 0.95f),
            new(r * 0.75f, -r * 0.6f), new(r * 1.05f, r * 0.35f), new(r * 0.5f, r * 0.6f), new(-r * 0.5f, r * 0.6f),
        };
        for (int i = 0; i < hull.Length; i++) hull[i] = e.Pos + hull[i];
        DrawColoredPolygon(hull, ColSil);
        DrawPolyline(AppendClose(hull), new Color(ColRim.R, ColRim.G, ColRim.B, 0.60f), 2.5f);
        DrawLine(e.Pos + new Vector2(-r * 0.6f, -r * 0.1f), e.Pos + new Vector2(r * 0.6f, -r * 0.1f),
            new Color(ColRim.R, ColRim.G, ColRim.B, 0.30f), 1.5f);
        DrawLine(e.Pos + new Vector2(-r * 0.45f, r * 0.25f), e.Pos + new Vector2(r * 0.45f, r * 0.25f),
            new Color(ColRim.R, ColRim.G, ColRim.B, 0.30f), 1.5f);
        DrawCircle(e.Pos + new Vector2(-r * 0.25f, -r * 0.45f), 3f, new Color(ColRed.R, ColRed.G, ColRed.B, 0.9f));
        DrawCircle(e.Pos + new Vector2(r * 0.25f, -r * 0.45f), 3f, new Color(ColRed.R, ColRed.G, ColRed.B, 0.9f));
        DrawCircle(e.Pos + new Vector2(0, -r * 0.45f), 10f, new Color(ColRed.R, ColRed.G, ColRed.B, 0.18f));
    }

    private void DrawTank(Enemy e, float r)
    {
        // stubby legs
        for (int i = 0; i < 6; i++)
        {
            float side = i < 3 ? -1f : 1f;
            float lx = e.Pos.X + (i % 3 - 1) * r * 0.7f;
            float sway = MathF.Sin(e.Phase * 1.6f + i * 2.1f) * 4f;
            DrawLine(new Vector2(lx, e.Pos.Y), new Vector2(lx + side * 8f + sway, e.Pos.Y + r * 0.85f),
                new Color(ColSil.R, ColSil.G, ColSil.B, 0.9f), 4f);
        }
        // carapace dome
        var pts = new Vector2[11];
        for (int i = 0; i < 11; i++)
        {
            float a = MathF.PI + MathF.PI * i / 10f;
            float rr = r * (1f + 0.10f * MathF.Sin(i * 3.3f));
            pts[i] = e.Pos + new Vector2(MathF.Cos(a) * rr * 1.25f, MathF.Sin(a) * rr * 0.95f);
        }
        pts[^1] = e.Pos + new Vector2(r * 1.25f, r * 0.5f);
        pts[0] = e.Pos + new Vector2(-r * 1.25f, r * 0.5f);
        DrawColoredPolygon(pts, ColSil);
        DrawPolyline(AppendClose(pts), new Color(ColRim.R, ColRim.G, ColRim.B, 0.42f), 2f);
        // plate ridges
        for (int i = 1; i <= 3; i++)
            DrawArc(e.Pos + new Vector2(0, r * 0.4f), r * (0.4f + i * 0.24f), MathF.PI * 1.15f, MathF.PI * 1.85f,
                16, new Color(ColRim.R, ColRim.G, ColRim.B, 0.22f), 2f);
    }

    private void DrawLeviathan(Enemy e, float r)
    {
        Vector2 dir = LevelGenerator.DirectionAt(_level, e.PathIdx, Math.Max(0f, e.S));
        float angle = MathF.Atan2(dir.Y, dir.X);
        float ca = MathF.Cos(angle), sa = MathF.Sin(angle);
        Vector2 o = e.Pos;

        var pts = new Vector2[]
        {
            new(-r * 1.7f, r * 0.1f), new(-r * 1.0f, -r * 0.5f), new(-r * 0.2f, -r * 0.62f),
            new(r * 0.7f, -r * 0.5f), new(r * 1.5f, -r * 0.12f), new(r * 1.6f, r * 0.3f),
            new(r * 0.6f, r * 0.6f), new(-r * 0.8f, r * 0.52f),
        };
        for (int i = 0; i < pts.Length; i++)
        {
            pts[i].Y += MathF.Sin(e.Phase * 1.3f + i * 0.9f) * 3f;
            pts[i] = o + Rot(pts[i], ca, sa);
        }

        // spine fins
        for (int i = 0; i < 4; i++)
        {
            float x = -r * 0.9f + i * r * 0.55f;
            var fin = new Vector2[] { new(x, -r * 0.5f), new(x + r * 0.18f, -r * 1.05f), new(x + r * 0.36f, -r * 0.48f) };
            for (int k = 0; k < fin.Length; k++) fin[k] = o + Rot(fin[k], ca, sa);
            DrawColoredPolygon(fin, ColSil);
        }
        // tail
        var tail = new Vector2[]
        {
            new(-r * 1.6f, r * 0.05f), new(-r * 2.3f, -r * 0.5f), new(-r * 2.15f, r * 0.55f),
        };
        for (int k = 0; k < tail.Length; k++) tail[k] = o + Rot(tail[k], ca, sa);
        DrawColoredPolygon(tail, ColSil);

        DrawColoredPolygon(pts, ColSil);
        DrawPolyline(AppendClose(pts), new Color(ColRim.R, ColRim.G, ColRim.B, 0.40f), 2.5f);

        // eyes
        Vector2 eye1 = o + Rot(new Vector2(r * 1.25f, -r * 0.18f), ca, sa);
        Vector2 eye2 = o + Rot(new Vector2(r * 1.05f, r * 0.05f), ca, sa);
        DrawCircle(eye1, 5f, new Color(ColRed.R, ColRed.G, ColRed.B, 0.95f));
        DrawCircle(eye1, 12f, new Color(ColRed.R, ColRed.G, ColRed.B, 0.25f));
        DrawCircle(eye2, 3.5f, new Color(ColRed.R, ColRed.G, ColRed.B, 0.8f));
    }

    // --------------------------------------------------------------- shots
    private void DrawShots()
    {
        for (int i = 0; i < _shotHigh; i++)
        {
            ref readonly Shot s = ref _shots[i];
            if (!s.Active) continue;
            float u = Math.Clamp(s.T / s.Dur, 0f, 1f);

            if (s.Kind == 0)
            {
                Vector2 pos = s.A.Lerp(s.B, u);
                Vector2 dir = (s.B - s.A).Normalized();
                DrawLine(pos - dir * 10f, pos + dir * 6f, new Color(0.4f, 0.92f, 1f, 0.9f), 3f);
                DrawCircle(pos, 5f, new Color(0.4f, 0.92f, 1f, 0.30f));
            }
            else
            {
                Vector2 basePos = s.A.Lerp(s.B, u);
                float lift = MathF.Sin(MathF.PI * u) * 150f;
                Vector2 pos = basePos + new Vector2(0, -lift);
                DrawCircle(basePos, 9f * (1f - lift / 400f), new Color(0f, 0f, 0f, 0.25f));
                Vector2 dir = (s.B - s.A).Normalized();
                DrawLine(pos - dir * 16f, pos, new Color(1f, 0.55f, 0.25f, 0.35f), 4f);
                DrawCircle(pos, 13f, new Color(1f, 0.5f, 0.2f, 0.25f));
                DrawCircle(pos, 6f, new Color(1f, 0.72f, 0.4f, 0.95f));
            }
        }

        for (int i = 0; i < _tracers.Length; i++)
        {
            ref readonly Tracer tr = ref _tracers[i];
            if (!tr.Active) continue;
            float a = tr.Ttl / tr.MaxTtl;
            DrawLine(tr.A, tr.B, new Color(1f, 0.72f, 0.4f, 0.65f * a), 2f);
        }
    }
}
