/*
Όλες οι ρυθμίσεις ισορροπίας ζουν σε ένα αρχείο: scripts/TowerData.cs (class Balance) — «every tunable number lives here». Οι μοχλοί για να_make the game_ λίγο πιο εύκολο, με τρέχουσες τιμές:

Μοχλός	Θέση	Τώρα	Εφέ μείωσης/αύξησης
Lives	τ. 103	20	ζωές-αντοχή· αυξησέ το (π.χ. 25–30) για πιοWithMany περιθώριο λαθών. Τα αστέρια μένουν σχετικά (πλήρεις ζωές = 3)
HpScale(idx)	τ. 90-91	1 + idx*0.16 + late-term*1.5	ρύθμιση HP εχθρών ανά τομέα· μείωσε το 0.16f (π.χ. 0.13) και το late-term 1.5f (π.χ. 1.0) για ηπιότερη καμπύλη
WaveBudget(idx, wave)	τ. 118-119	(10 + wave*4.8) * (1 + idx*0.08)	πλήθος εχθρών ανά wave· μείωσε το 4.8f (π.χ. 4.4) ή το 0.08f (π.χ. 0.06) για λιγότερους εχθρούς
EnemyLeak	τ. 81	{1,2,1,4,10,4,2,2}	ζωές που χάνεις ανά leak· μείωσε (π.χ. Leviathan 10→6)
StartCoins(idx)	τ. 102	250 + idx*2	κεφάλαια έναρξης in-level· αύξησε (π.χ. 300) για περισσότερους πύργους από την αρχή
SpeedScale(idx)	τ. 93-94	cap 1.6f	ταχύτητα εχθρών late· μείωσε το cap (π.χ. 1.35)
Damage / BuildCost	τ. 36-39	—	δυνάμεις/κόστος πύργων· αύξησε damage ή μείωσε κόστος
Συνδυασμός που πρότεινα για «λίγο πιο εύκολο» (μινιμάλ, ohne να σπάσει τη σχεδίαση):

Lives 20 → 25
HpScale: 0.16f → 0.13f
WaveBudget: 4.8f → 4.4f
StartCoins: 250 → 300
*/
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
    Bulwark = 5,    // armored walker: shrugs off rapid weak hits
    Wraith = 6,     // elite flyer: regenerates unless kept under fire
    Splitter = 7,   // bursts into two shards when killed
    // ---- New species join the roster every 10 sectors (see KindAvailable) ----
    Zephyr = 8,     // sector 20: ultra-fast flyer skirmisher, ignores barriers
    Mender = 9,     // sector 30: healer, pulse-mends wounded allies around it
    Phasehound = 10,// sector 40: periodically phases out (untargetable) and dashes
    Golem = 11,     // sector 50: slow colossus, huge hp and thick armor
    Broodmother = 12, // sector 60: bursts into zephyr progeny when killed
    Shade = 13,     // sector 70: slips out of incoming fire (evasion)
    Overlord = 14,  // sector 80: aura speeds up and regenerates nearby allies
    Titan = 15,     // sector 90: apex walker, massive hp and leak damage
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

    // ---- Armory: persistent between-run upgrades ----
    // Each armory level strengthens the weapon (damage / barriers / pools / utility)
    // and adds a slight silhouette variation (see DrawTowerIcon's level parameter).
    // In-run coin tiers stay a separate axis and always price from the base tier.
    public const int MaxArmoryLevel = 5;
    public static float ArmoryPowerMul(int level) => 1f + 0.20f * level;
    // Multiplies StasisSlow (lower = stronger slow) and SpireRateBuff respectively.
    public static float ArmoryStasisSlowMul(int level) => 1f - 0.06f * level;
    public static float ArmorySpireBuffMul(int level) => 1f + 0.12f * level;
    public static int ArmoryUpgradeCost(TowerKind kind, int level) =>
        (int)(Math.Round(BuildCost[(int)kind] * (1.5 + 0.9 * level) / 10.0) * 10);

    // ---- Enemies: hp, speed, reward, leak damage, radius, armor ----
    // Column order = EnemyKind: Swarm, Stalker, Flyer, Tank, Leviathan, Bulwark,
    // Wraith, Splitter, Zephyr, Mender, Phasehound, Golem, Broodmother, Shade,
    // Overlord, Titan.
    public static readonly float[] EnemyHp = { 26f, 84f, 54f, 380f, 2700f, 560f, 130f, 150f, 70f, 230f, 170f, 950f, 430f, 200f, 680f, 1700f };
    public static readonly float[] EnemySpeed = { 95f, 128f, 108f, 44f, 30f, 36f, 132f, 104f, 190f, 52f, 120f, 24f, 58f, 112f, 38f, 32f };
    // Kill reward is computed from the enemy's real threat (hp, armor, leak damage,
    // speed) plus bonuses for special mechanics, so harder enemies pay more.
    // Weights below are the tunables; the old flat EnemyReward table is gone.
    private const float RewardHpW = 0.045f;
    private const float RewardArmorW = 0.5f;
    private const float RewardLeakW = 2.0f;
    private const float RewardSpeedW = 0.02f;
    // Global income trim: scales every kill reward (weights + bonuses together),
    // so harder enemies still pay proportionally more but the whole economy runs leaner.
    public const float RewardScale = 0.85f;

    public static float RewardFor(int kind)
    {
        float r = EnemyHp[kind] * RewardHpW
                + EnemyArmor[kind] * RewardArmorW
                + EnemyLeak[kind] * RewardLeakW
                + EnemySpeed[kind] * RewardSpeedW;
        if (IsFlyer(kind)) r += 2f;                     // ignores barriers
        if (kind == (int)EnemyKind.Wraith) r += 4f;     // regen keeps it alive under fire
        if (kind == (int)EnemyKind.Splitter) r += 3f;   // bursts into two shards
        if (kind == (int)EnemyKind.Leviathan) r += 30f; // boss presence
        if (kind == (int)EnemyKind.Mender) r += 5f;     // keeps the pack alive
        if (kind == (int)EnemyKind.Phasehound) r += 4f; // untargetable windows
        if (kind == (int)EnemyKind.Golem) r += 6f;      // walking fortress
        if (kind == (int)EnemyKind.Broodmother) r += 5f; // bursts into progeny
        if (kind == (int)EnemyKind.Shade) r += 4f;      // slips out of incoming fire
        if (kind == (int)EnemyKind.Overlord) r += 8f;   // buffs the whole pack
        if (kind == (int)EnemyKind.Titan) r += 14f;     // apex threat
        return r * RewardScale;
    }

    /// <summary>Flyers ignore ground barriers and ground-only splash.</summary>
    public static bool IsFlyer(int kind) =>
        kind == (int)EnemyKind.Flyer || kind == (int)EnemyKind.Zephyr;

    public static readonly int[] EnemyLeak = { 1, 2, 1, 4, 10, 4, 2, 2, 1, 3, 2, 6, 3, 2, 5, 8 };
    public static readonly float[] EnemyRadius = { 12f, 16f, 14f, 26f, 46f, 24f, 15f, 18f, 11f, 20f, 15f, 32f, 24f, 14f, 26f, 36f };
    // Flat damage soak per hit; at least 25% of every hit still lands, so
    // armor pressures tower choice (heavy single shots vs rapid weak ones).
    public static readonly float[] EnemyArmor = { 0f, 0f, 0f, 0f, 0f, 8f, 0f, 0f, 0f, 2f, 0f, 10f, 3f, 0f, 4f, 6f };

    // ---- New-species mechanics (the every-10-sectors roster additions) ----
    public const float MenderHealRadius = 150f;
    public const float MenderHealPct = 0.05f;        // of mender max hp per second, to allies
    public const float PhasehoundPhaseTime = 1.1f;   // untargetable window
    public const float PhasehoundRevealTime = 3.2f;  // visible window between phases
    public const float PhasehoundPhaseSpeedMul = 2.1f;
    public const float ShadeEvadeChance = 0.45f;     // chance a hit slips right through
    public const float OverlordAuraRadius = 210f;
    public const float OverlordSpeedBuff = 0.35f;    // +35% speed to allies in aura
    public const float OverlordRegenPct = 0.04f;     // of overlord max hp per second
    public const int BroodCount = 3;                 // zephyr progeny per broodmother death

    // ---- Level difficulty curves (index = 0-based level) ----

    /// <summary>Enemy HP multiplier. Gentle early, steeper late.</summary>
    public static float HpScale(int idx) =>
        1f + idx * 0.13f + (float)Math.Pow(Math.Max(0, idx - 40) / 55.0, 2.1) * 1.5f;

    public static float SpeedScale(int idx) =>
        Math.Min(1.6f, 1f + idx * 0.004f);

    // Waves grow from the very first sectors: +1 every 6 levels, capped at 12.
    // (Level 10 already runs 7 waves instead of the old flat 6.)
    public static int WaveCount(int idx) =>
        6 + Math.Min(6, idx / 6);

    // In-level opening fund: ~4 basic towers.
    public static float StartCoins(int idx) => 400 + idx * 2;
    public const int Lives = 25;
    public static int ClearBonus(int idx) => 35 + idx * 2;

    // Sector rating: stars earned on victory scale with the lives still standing.
    // No leaks (full lives) = 3 stars, half or more left = 2, any survival = 1.
    public const int MaxStars = 3;
    public static int StarsForLives(int livesLeft, int maxLives)
    {
        if (maxLives <= 0 || livesLeft <= 0) return 0;
        if (livesLeft >= maxLives) return 3;
        if (livesLeft * 2 >= maxLives) return 2;
        return 1;
    }

    // Wave "budget" of spawn points
    public static float WaveBudget(int idx, int wave) =>
        (10f + wave * 4.4f) * (1f + idx * 0.06f);

    // Unit prices inside a wave budget
    public static readonly float[] WaveUnitCost = { 1f, 2.4f, 2.1f, 7.5f, 30f, 9f, 4.5f, 5f, 2f, 8f, 5.5f, 15f, 11f, 6f, 16f, 22f };

    // Sector at which each roster addition joins: a new species every 10 sectors
    // from sector 20 onward (Zephyr 20, Mender 30, ... Titan 90). Add more by
    // extending the enum + tables and appending a milestone here.
    public const int NewSpeciesEverySectors = 10;
    public const int FirstNewSpeciesSector = 20;

    // Enemy kinds unlocked by level index (0-based)
    public static bool KindAvailable(EnemyKind kind, int idx) => kind switch
    {
        EnemyKind.Swarm => true,
        EnemyKind.Stalker => idx >= 2,
        EnemyKind.Flyer => idx >= 6,
        EnemyKind.Tank => idx >= 10,
        // Mid-roster species join every few sectors so tracks demand
        // upgrades and deliberate tower choices (armor / regen / splitting).
        EnemyKind.Bulwark => idx >= 12,
        EnemyKind.Wraith => idx >= 24,
        EnemyKind.Splitter => idx >= 36,
        // Every-10-sectors milestone species.
        EnemyKind.Zephyr => idx >= 19,       // sector 20
        EnemyKind.Mender => idx >= 29,       // sector 30
        EnemyKind.Phasehound => idx >= 39,   // sector 40
        EnemyKind.Golem => idx >= 49,        // sector 50
        EnemyKind.Broodmother => idx >= 59,  // sector 60
        EnemyKind.Shade => idx >= 69,        // sector 70
        EnemyKind.Overlord => idx >= 79,     // sector 80
        EnemyKind.Titan => idx >= 89,        // sector 90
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
