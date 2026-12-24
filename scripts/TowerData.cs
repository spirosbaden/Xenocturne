using Godot;
using System;

namespace Xenocturne;

public enum TowerKind
{
    PulsePillar = 0,   // Barrier / Pulse Emitter
    BeamCrystal = 1,   // Overcharged Beam / Rail
    Marksman = 2,      // Silhouette Marksman
    StasisPod = 3,     // Stasis / Gravity Pod
    PlasmaMortar = 4,  // Plasma Mortar
    ResonanceSpire = 5,// Resonance Spire (support)
    Count
}

public enum EnemyKind
{
    Swarm = 0,
    Stalker = 1,
    Flyer = 2,
    Tank = 3,
    Leviathan = 4,
    Count
}

/// <summary>
/// Central balance tables. Every tunable number lives here.
/// </summary>
public static class Balance
{
    // ---- Towers: [kind] = (buildCost, range, damage, shotsPerSecond) ----
    public static readonly int[] BuildCost = { 100, 180, 140, 90, 160, 120 };
    public static readonly float[] Range = { 250f, 360f, 480f, 175f, 310f, 230f };
    public static readonly float[] Damage = { 13f, 95f, 58f, 0f, 42f, 0f };
    public static readonly float[] Rate = { 2.4f, 0.42f, 0.85f, 0f, 0.55f, 0f };

    // Pulse barrier: hp, lifetime, period between barriers
    public static readonly float[] BarrierHp = { 70f, 110f, 160f, 230f, 320f, 430f }; // indexed by tier
    public const float BarrierLife = 7f;
    public const float BarrierPeriod = 5f;

    // Beam charge visuals
    public const float BeamChargeTime = 1f / 0.42f; // full charge ~= 1/rate

    // Stasis slow factor per tier (lower = stronger)
    public static readonly float[] StasisSlow = { 0.55f, 0.50f, 0.45f, 0.40f, 0.34f, 0.30f };

    // Mortar pool
    public const float PoolRadius = 78f;
    public const float PoolLife = 4.0f;
    public static readonly float[] PoolDps = { 22f, 30f, 40f, 52f, 68f, 86f };

    // Resonance spire aura
    public const float SpireAuraRadius = 240f;
    public static readonly float[] SpireRateBuff = { 0.25f, 0.32f, 0.40f, 0.48f, 0.58f, 0.70f };

    // Per-tier multipliers
    public static float DamageMul(int tier) => 1f + 0.32f * tier;
    public static float RateMul(int tier) => 1f + 0.15f * tier;
    public static float RangeMul(int tier) => 1f + 0.05f * tier;

    public static int UpgradeCost(TowerKind kind, int currentTier)
    {
        // 0.8x build cost, growing curve
        double c = BuildCost[(int)kind] * 0.8 * Math.Pow(currentTier + 1, 1.5);
        return (int)(Math.Round(c / 10.0) * 10);
    }

    public static float SellRefund(int invested) => (int)(invested * 0.7f);

    // ---- Enemies: hp, speed, reward, leak damage, radius ----
    public static readonly float[] EnemyHp = { 22f, 72f, 46f, 330f, 2700f };
    public static readonly float[] EnemySpeed = { 95f, 128f, 108f, 44f, 30f };
    public static readonly float[] EnemyReward = { 4f, 9f, 8f, 24f, 180f };
    public static readonly int[] EnemyLeak = { 1, 2, 1, 4, 10 };
    public static readonly float[] EnemyRadius = { 12f, 16f, 14f, 26f, 46f };

    // ---- Level difficulty curves (index = 0-based level) ----

    /// <summary>Enemy HP multiplier. Gentle early, steeper late.</summary>
    public static float HpScale(int idx) =>
        1f + idx * 0.14f + (float)Math.Pow(Math.Max(0, idx - 40) / 55.0, 2.1) * 1.35f;

    public static float SpeedScale(int idx) =>
        Math.Min(1.5f, 1f + idx * 0.003f);

    public static int WaveCount(int idx) =>
        6 + Math.Min(8, idx / 15);

    public static float StartCoins(int idx) => 300 + idx * 2;
    public const int Lives = 20;
    public static int ClearBonus(int idx) => 40 + idx * 3;

    // Wave "budget" of spawn points
    public static float WaveBudget(int idx, int wave) =>
        (9f + wave * 4.2f) * (1f + idx * 0.055f);

    // Unit prices inside a wave budget
    public static readonly float[] WaveUnitCost = { 1f, 2.4f, 2.1f, 7.5f, 30f };

    // Enemy kinds unlocked by level index
    public static bool KindAvailable(EnemyKind kind, int idx) => kind switch
    {
        EnemyKind.Swarm => true,
        EnemyKind.Stalker => idx >= 2,
        EnemyKind.Flyer => idx >= 6,
        EnemyKind.Tank => idx >= 10,
        _ => false, // Leviathan only on boss waves (every 10th level)
    };

    public static string TowerName(TowerKind k) => k switch
    {
        TowerKind.PulsePillar => "AEGIS PILLAR",
        TowerKind.BeamCrystal => "RESONANCE CRYSTAL",
        TowerKind.Marksman => "SILENT WATCHER",
        TowerKind.StasisPod => "STASIS NODE",
        TowerKind.PlasmaMortar => "PLASMA LOBBER",
        TowerKind.ResonanceSpire => "RESONANCE SPIRE",
        _ => "?",
    };

    public static string TowerDesc(TowerKind k) => k switch
    {
        TowerKind.PulsePillar => "Fast pulse shots. Raises light barriers on the path that halt enemies until they shatter.",
        TowerKind.BeamCrystal => "Slow charge, then a piercing beam that burns everything in a straight line.",
        TowerKind.Marksman => "A silhouette watcher on the rocks. Huge range, precise lethal plasma bolts.",
        TowerKind.StasisPod => "Emits wireframe stasis waves. Slows every enemy caught in the field.",
        TowerKind.PlasmaMortar => "Lobs plasma spheres that leave a burning pool of light on the ground.",
        TowerKind.ResonanceSpire => "No attack. Links nearby pillars with light lines, boosting their charge rate.",
        _ => "",
    };
}
