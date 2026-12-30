using Godot;
using System;
using System.Collections.Generic;

namespace Xenocturne;

public partial class Game : Node2D
{
    // ------------------------------------------------------------- enemies
    private void UpdateEnemies(float dt)
    {
        for (int i = 0; i < _enemyHigh; i++)
        {
            ref Enemy e = ref _enemies[i];
            if (!e.Active) continue;

            e.Flash = Math.Max(0f, e.Flash - dt);
            e.NoHitT += dt;
            e.Phase += dt * (1.5f + e.Speed * 0.02f);
            e.Pos = LevelGenerator.PointAt(_level, e.PathIdx, Math.Max(0f, e.S));

            // Wraith: regenerates unless kept under fire — burst windows matter.
            if (e.Kind == (int)EnemyKind.Wraith && e.NoHitT > 2.5f && e.Hp < e.MaxHp)
                e.Hp = Math.Min(e.MaxHp, e.Hp + e.MaxHp * 0.07f * dt);

            // Mender: pulse-mends wounded allies around it.
            if (e.Kind == (int)EnemyKind.Mender)
            {
                float hr2 = Balance.MenderHealRadius * Balance.MenderHealRadius;
                float heal = e.MaxHp * Balance.MenderHealPct * dt;
                for (int j = 0; j < _enemyHigh; j++)
                {
                    if (j == i) continue;
                    ref Enemy a = ref _enemies[j];
                    if (!a.Active || a.Hp >= a.MaxHp) continue;
                    if (a.Pos.DistanceSquaredTo(e.Pos) <= hr2)
                        a.Hp = MathF.Min(a.MaxHp, a.Hp + heal);
                }
            }

            // stasis slow
            float slow = 1f;
            foreach (var t in _towers)
            {
                if (t.Kind != TowerKind.StasisPod) continue;
                float r = Balance.Range[3] * Balance.RangeMul(t.Tier);
                if (e.Pos.DistanceSquaredTo(t.Pos) <= r * r)
                    slow = Math.Min(slow, Balance.StasisSlow[t.Tier] * Balance.ArmoryStasisSlowMul(_gs.ArmoryLevel[(int)t.Kind]));
            }

            float spd = e.Speed * slow;

            // Overlord aura: nearby allies surge forward and knit back together.
            float ar2 = Balance.OverlordAuraRadius * Balance.OverlordAuraRadius;
            for (int j = 0; j < _enemyHigh; j++)
            {
                if (j == i) continue;
                ref Enemy o = ref _enemies[j];
                if (!o.Active || o.Kind != (int)EnemyKind.Overlord) continue;
                if (o.Pos.DistanceSquaredTo(e.Pos) > ar2) continue;
                spd *= 1f + Balance.OverlordSpeedBuff;
                if (e.Hp < e.MaxHp)
                    e.Hp = MathF.Min(e.MaxHp, e.Hp + o.MaxHp * Balance.OverlordRegenPct * dt);
            }

            // Phasehound: phase windows — untargetable and much faster while phased.
            if (e.Kind == (int)EnemyKind.Phasehound)
            {
                e.Tmr -= dt;
                if (e.Tmr <= 0f)
                {
                    e.Special = !e.Special;
                    e.Tmr = e.Special ? Balance.PhasehoundPhaseTime : Balance.PhasehoundRevealTime;
                }
                if (e.Special) spd *= Balance.PhasehoundPhaseSpeedMul;
            }

            if (e.Kind == (int)EnemyKind.Stalker)
            {
                float hop = MathF.Max(0f, MathF.Sin(e.Phase * 2.4f));
                spd *= 0.35f + 1.5f * hop * hop;
            }

            if (Balance.IsFlyer(e.Kind))
            {
                e.S += spd * dt;
            }
            else
            {
                // barrier blocking
                float standoff = float.MaxValue;
                int blockerIdx = -1;
                for (int bi = 0; bi < _barriers.Length; bi++)
                {
                    ref Barrier cand = ref _barriers[bi];
                    if (!cand.Active) continue;
                    if (cand.S > e.S - 2f && cand.S < standoff)
                    {
                        standoff = cand.S;
                        blockerIdx = bi;
                    }
                }

                float want = e.S + spd * dt;
                float limit = blockerIdx >= 0 ? standoff - 16f - Balance.EnemyRadius[e.Kind] * 0.4f + e.Lane * 0.2f : float.MaxValue;
                if (blockerIdx >= 0 && want >= limit && e.S >= limit - 2f)
                {
                    // held: attack the barrier
                    e.S = Math.Min(e.S + spd * dt, limit);
                    e.AtkCd -= dt;
                    if (e.AtkCd <= 0f)
                    {
                        e.AtkCd = 0.55f;
                        _barriers[blockerIdx].Hp -= 14f + e.MaxHp * 0.05f;
                        EmitSparks(e.Pos, 2, 0);
                    }
                }
                else
                {
                    e.S += spd * dt;
                }
            }

            if (e.S >= _level.LengthAt(e.PathIdx))
            {
                _lives -= Balance.EnemyLeak[e.Kind];
                _waveLeaks++;
                _combo = 0; // a leak breaks the chain — risk stays real
                _comboT = 0f;
                _leakFlash = 1f;
                Sfx.Play("shatter", -8f, 0.6f);
                Sfx.Play("shriek", -12f, 1f); // alien screech as it gets through
                KillEnemy(i, rewarded: false);
                if (_lives <= 0) { _lives = 0; Defeat(); return; }
                continue;
            }
        }

        // barriers expire / shatter
        for (int bi = 0; bi < _barriers.Length; bi++)
        {
            ref Barrier b = ref _barriers[bi];
            if (!b.Active) continue;
            b.Ttl -= dt;
            if (b.Hp <= 0f || b.Ttl <= 0f)
            {
                b.Active = false;
                if (b.Hp <= 0f)
                {
                    Sfx.Play("shatter", -6f);
                    EmitSparks(b.Pos, 8, 0);
                }
            }
        }
    }

    // -------------------------------------------------------------- towers
    private void RecalcBuffs()
    {
        foreach (var t in _towers) t.RateBuff = 0f;
        foreach (var s in _towers)
        {
            if (s.Kind != TowerKind.ResonanceSpire) continue;
            float aura = Balance.SpireAuraRadius * (1f + 0.05f * s.Tier);
            foreach (var t in _towers)
            {
                if (t.Kind is not (TowerKind.PulsePillar or TowerKind.BeamCrystal or TowerKind.PlasmaMortar))
                    continue;
                if (t.Pos.DistanceSquaredTo(s.Pos) <= aura * aura)
                    t.RateBuff = Math.Max(t.RateBuff, Balance.SpireRateBuff[s.Tier] * Balance.ArmorySpireBuffMul(_gs.ArmoryLevel[(int)s.Kind]));
            }
        }
    }

    private static float Period(TowerKind kind, int tier) =>
        1f / (Balance.Rate[(int)kind] * Balance.RateMul(tier));

    private float RangeOf(TowerKind kind, int tier) =>
        Balance.Range[(int)kind] * Balance.RangeMul(tier);

    /// <summary>Phased phasehounds cannot be hit by anything.</summary>
    private static bool Targetable(Enemy e) =>
        !(e.Kind == (int)EnemyKind.Phasehound && e.Special);

    private int FindTarget(Vector2 pos, float range)
    {
        int best = -1;
        float bestS = float.MinValue;
        float r2 = range * range;
        for (int i = 0; i < _enemyHigh; i++)
        {
            ref Enemy e = ref _enemies[i];
            if (!e.Active || e.S < 0f) continue;
            if (!Targetable(e)) continue;
            if (e.Pos.DistanceSquaredTo(pos) > r2) continue;
            if (e.S > bestS) { bestS = e.S; best = i; }
        }
        return best;
    }

    private void DamageEnemy(int slot, float dmg)
    {
        ref Enemy e = ref _enemies[slot];
        if (!e.Active) return;
        // Shade: some incoming fire slips right through the silhouette.
        if (e.Kind == (int)EnemyKind.Shade && _rand.NextDouble() < Balance.ShadeEvadeChance)
        {
            EmitSparks(e.Pos, 2, 0);
            return;
        }
        e.NoHitT = 0f;
        // Armor soaks flat damage but never fully nullifies a hit (min 25%).
        e.Hp -= MathF.Max(dmg * 0.25f, dmg - Balance.EnemyArmor[e.Kind]);
        e.Flash = 0.09f;
        if (e.Hp <= 0f) KillEnemy(slot);
    }

    private void DamageArea(Vector2 pos, float radius, float dmg, bool groundOnly)
    {
        float r2 = radius * radius;
        for (int i = 0; i < _enemyHigh; i++)
        {
            ref Enemy e = ref _enemies[i];
            if (!e.Active) continue;
            if (!Targetable(e)) continue;
            if (groundOnly && Balance.IsFlyer(e.Kind)) continue;
            if (e.Pos.DistanceSquaredTo(pos) <= r2) DamageEnemy(i, dmg);
        }
    }

    private void UpdateTowers(float dt)
    {
        foreach (var t in _towers)
        {
            t.Anim += dt;
            t.Cooldown -= dt * (1f + t.RateBuff);

            switch (t.Kind)
            {
                case TowerKind.PulsePillar:
                    UpdatePulse(t, dt);
                    break;
                case TowerKind.BeamCrystal:
                    UpdateBeam(t);
                    break;
                case TowerKind.Marksman:
                    UpdateMarksman(t);
                    break;
                case TowerKind.PlasmaMortar:
                    UpdateMortar(t);
                    break;
            }
        }
    }

    private void UpdatePulse(Tower t, float dt)
    {
        float range = RangeOf(t.Kind, t.Tier);

        // periodic barrier
        t.BarrierTimer -= dt * (1f + t.RateBuff * 0.5f);
        if (t.BarrierTimer <= 0f)
        {
            t.BarrierTimer = Balance.BarrierPeriod;
            float bs = t.PathS + 120f;
            if (bs < _level.LengthAt(t.Path) - 80f)
            {
                bool blocked = false;
                foreach (var b in _barriers)
                    if (b.Active && Math.Abs(b.S - bs) < 160f) { blocked = true; break; }
                if (!blocked)
                {
                    for (int bi = 0; bi < _barriers.Length; bi++)
                    {
                        ref Barrier b = ref _barriers[bi];
                        if (b.Active) continue;
                        b = default;
                        b.Active = true;
                        b.S = bs;
                        b.Pos = LevelGenerator.PointAt(_level, t.Path, bs);
                        b.Dir = LevelGenerator.DirectionAt(_level, t.Path, bs);
                        b.MaxHp = b.Hp = Balance.BarrierHp[t.Tier] * Balance.ArmoryPowerMul(_gs.ArmoryLevel[(int)t.Kind]);
                        b.Ttl = Balance.BarrierLife;
                        break;
                    }
                    Sfx.Play("barrier", -8f, 0.9f + t.Tier * 0.05f);
                }
            }
        }

        // pulse shots
        if (t.Cooldown <= 0f)
        {
            int target = FindTarget(t.Pos, range);
            if (target >= 0)
            {
                t.Cooldown = Period(t.Kind, t.Tier);
                t.LastFire = _time;
                t.Aim = (_enemies[target].Pos - t.Pos).Normalized();
                ref Enemy en = ref _enemies[target];
                int slot = AllocShot();
                ref Shot s = ref _shots[slot];
                s = default;
                s.Active = true;
                s.Kind = 0;
                s.A = t.Pos;
                s.B = en.Pos;
                s.Dur = Math.Max(0.05f, t.Pos.DistanceTo(en.Pos) / 950f);
                s.Damage = Balance.Damage[0] * Balance.DamageMul(t.Tier) * Balance.ArmoryPowerMul(_gs.ArmoryLevel[(int)t.Kind]);
                Sfx.Play("pulse", -10f, 1f + t.Tier * 0.03f);
            }
            else t.Cooldown = 0f;
        }
    }

    private void UpdateBeam(Tower t)
    {
        float range = RangeOf(t.Kind, t.Tier);
        float period = Period(t.Kind, t.Tier);

        if (t.Cooldown <= 0f)
        {
            int target = FindTarget(t.Pos, range);
            if (target < 0) { t.Cooldown = 0f; t.ChargeSfxPlayed = false; return; }

            t.Cooldown = period;
            t.LastFire = _time;
            t.ChargeSfxPlayed = false;
            ref Enemy en = ref _enemies[target];
            Vector2 dir = (en.Pos - t.Pos).Normalized();
            t.Aim = dir;
            float len = range * 1.35f;
            Vector2 a = t.Pos, b = a + dir * len;
            float dmg = Balance.Damage[1] * Balance.DamageMul(t.Tier) * Balance.ArmoryPowerMul(_gs.ArmoryLevel[(int)t.Kind]);

            for (int i = 0; i < _enemyHigh; i++)
            {
                ref Enemy e = ref _enemies[i];
                if (!e.Active || !Targetable(e)) continue;
                Vector2 toE = e.Pos - a;
                float proj = toE.Dot(dir);
                if (proj < 0f || proj > len) continue;
                float perp = MathF.Abs(toE.X * dir.Y - toE.Y * dir.X);
                if (perp < 22f + Balance.EnemyRadius[e.Kind] * 0.6f) DamageEnemy(i, dmg);
            }

            for (int bi = 0; bi < _beams.Length; bi++)
            {
                ref BeamFx fx = ref _beams[bi];
                if (fx.Active) continue;
                fx = default;
                fx.Active = true;
                fx.A = a;
                fx.B = b;
                fx.MaxTtl = fx.Ttl = 0.18f;
                break;
            }
            EmitSparks(en.Pos, 4, 0);
            Sfx.Play("beam", -6f, 1f + t.Tier * 0.04f);
        }
        else
        {
            float charge = 1f - t.Cooldown / period;
            if (charge > 0.7f && !t.ChargeSfxPlayed)
            {
                t.ChargeSfxPlayed = true;
                Sfx.Play("charge", -14f, 1f + t.Tier * 0.05f);
            }
        }
    }

    private void UpdateMarksman(Tower t)
    {
        if (t.Cooldown > 0f) return;
        float range = RangeOf(t.Kind, t.Tier);
        int target = FindTarget(t.Pos, range);
        if (target < 0) { t.Cooldown = 0f; return; }

        t.Cooldown = Period(t.Kind, t.Tier);
        t.LastFire = _time;
        ref Enemy en = ref _enemies[target];
        t.Aim = (en.Pos - t.Pos).Normalized();
        DamageEnemy(target, Balance.Damage[2] * Balance.DamageMul(t.Tier) * Balance.ArmoryPowerMul(_gs.ArmoryLevel[(int)t.Kind]));

        for (int bi = 0; bi < _tracers.Length; bi++)
        {
            ref Tracer tr = ref _tracers[bi];
            if (tr.Active) continue;
            tr = default;
            tr.Active = true;
            tr.A = t.Pos + t.Aim * 26f;
            tr.B = en.Pos;
            tr.MaxTtl = tr.Ttl = 0.09f;
            tr.Kind = 0;
            break;
        }
        Sfx.Play("snipe", -8f, 1f + t.Tier * 0.03f);
    }

    private void UpdateMortar(Tower t)
    {
        if (t.Cooldown > 0f) return;
        float range = RangeOf(t.Kind, t.Tier);
        int target = FindTarget(t.Pos, range);
        if (target < 0) { t.Cooldown = 0f; return; }

        t.Cooldown = Period(t.Kind, t.Tier);
        t.LastFire = _time;
        ref Enemy en = ref _enemies[target];
        t.Aim = (en.Pos - t.Pos).Normalized();

        float flight = 1.05f;
        float impactS = Math.Min(_level.LengthAt(en.PathIdx) - 10f, en.S + en.Speed * flight * 0.9f);
        Vector2 impact = LevelGenerator.PointAt(_level, en.PathIdx, Math.Max(0f, impactS));

        int slot = AllocShot();
        ref Shot s = ref _shots[slot];
        s = default;
        s.Active = true;
        s.Kind = 1;
        s.A = t.Pos;
        s.B = impact;
        s.Dur = flight;
        s.Damage = Balance.Damage[4] * Balance.DamageMul(t.Tier) * Balance.ArmoryPowerMul(_gs.ArmoryLevel[(int)t.Kind]);
        s.Tier = t.Tier;
        Sfx.Play("lob", -10f, 1f + t.Tier * 0.03f);
    }

    // --------------------------------------------------------------- shots
    private void UpdateShots(float dt)
    {
        for (int i = 0; i < _shotHigh; i++)
        {
            ref Shot s = ref _shots[i];
            if (!s.Active) continue;
            s.T += dt;
            if (s.T < s.Dur) continue;

            s.Active = false;
            _shotFree.Push(i);

            if (s.Kind == 0)
            {
                // pulse bolt: hit nearest enemy near impact point
                int best = -1;
                float bestD = 40f * 40f;
                for (int j = 0; j < _enemyHigh; j++)
                {
                    ref Enemy e = ref _enemies[j];
                    if (!e.Active || !Targetable(e)) continue;
                    float d = e.Pos.DistanceSquaredTo(s.B);
                    if (d < bestD) { bestD = d; best = j; }
                }
                if (best >= 0)
                {
                    DamageEnemy(best, s.Damage);
                    EmitSparks(s.B, 2, 0);
                }
            }
            else
            {
                // mortar shell: splash + plasma pool
                DamageArea(s.B, 70f, s.Damage, groundOnly: false);
                for (int bi = 0; bi < _pools.Length; bi++)
                {
                    ref PoolFx p = ref _pools[bi];
                    if (p.Active) continue;
                    p = default;
                    p.Active = true;
                    p.Pos = s.B;
                    p.Radius = Balance.PoolRadius * (1f + 0.06f * s.Tier);
                    p.Dps = Balance.PoolDps[s.Tier] * Balance.ArmoryPowerMul(_gs.ArmoryLevel[(int)TowerKind.PlasmaMortar]);
                    p.MaxTtl = p.Ttl = Balance.PoolLife;
                    p.Seed = (float)_rand.NextDouble() * 10f;
                    break;
                }
                EmitSparks(s.B, 6, 1);
                Sfx.Play("pool", -10f);
            }
        }
    }

    // ------------------------------------------------------------- effects
    private void UpdateEffects(float dt)
    {
        for (int i = 0; i < _pools.Length; i++)
        {
            ref PoolFx p = ref _pools[i];
            if (!p.Active) continue;
            p.Ttl -= dt;
            if (p.Ttl <= 0f) { p.Active = false; continue; }
            DamageArea(p.Pos, p.Radius, p.Dps * dt, groundOnly: true);
        }
        for (int i = 0; i < _beams.Length; i++)
        {
            ref BeamFx b = ref _beams[i];
            if (b.Active && (b.Ttl -= dt) <= 0f) b.Active = false;
        }
        for (int i = 0; i < _tracers.Length; i++)
        {
            ref Tracer tr = ref _tracers[i];
            if (tr.Active && (tr.Ttl -= dt) <= 0f) tr.Active = false;
        }
        for (int i = 0; i < _sparkHigh; i++)
        {
            ref Spark s = ref _sparks[i];
            if (!s.Active) continue;
            s.Ttl -= dt;
            if (s.Ttl <= 0f) { s.Active = false; _sparkFree.Push(i); continue; }
            s.Pos += s.Vel * dt;
            s.Vel *= 1f - 3f * dt;
        }
    }
}
