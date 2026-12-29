using Godot;
using System;
using System.Text.Json;

namespace Xenocturne;

/// <summary>
/// Global persistent state: coins, tower upgrade tiers, level progress, IAP packs.
/// Saved to user://xenocturne_save.json
/// </summary>
public partial class GameState : Node
{
    public const int FreeLevels = 50;
    public const int PackSize = 25;
    public const int TotalLevels = 150; // raise this (or add content hooks) to ship more tracks later
    public const int MaxTier = 4;       // tiers 0..4 => power levels 1..5
    public const int StartingCoins = 100; // fresh-save wallet so the player can immediately afford a weapon

    public int Coins { get; private set; } = 0;
    /// <summary>Persistent armory level per weapon (0..MaxArmoryLevel): the between-run
    /// power axis. In-run coin tiers are separate and always start from the base tier.</summary>
    public int[] ArmoryLevel { get; } = new int[(int)TowerKind.Count];
    public int HighestCompleted { get; set; } = -1; // -1 = nothing completed yet (settable for tests/debug)
    public int PacksOwned { get; private set; } = 0;
    /// <summary>Best star rating (0..3) per sector, earned by clearing with lives left.</summary>
    public int[] Stars { get; } = new int[TotalLevels];
    /// <summary>Alien-voices channel volume (0..1): echoes, moans, chirps, shrieks
    /// and the ambient drone. Adjusted from the main-menu settings.</summary>
    public float VolumeVoices { get; set; } = 1f;
    /// <summary>Weapons channel volume (0..1): tower shots, impacts and kill ticks.</summary>
    public float VolumeWeapons { get; set; } = 1f;

    private const string SavePath = "user://xenocturne_save.json";

    [Serializable]
    private class SaveData
    {
        public int Coins;
        public int[] ArmoryLevel = new int[(int)TowerKind.Count];
        public int[] TowerTier; // legacy saves (pre armory rework), migrated on load
        public int HighestCompleted = -1;
        public int PacksOwned = 0;
        public int[] Stars = new int[TotalLevels];
        // Old saves without these fields deserialize with the 1f initializers.
        public float VolumeVoices = 1f;
        public float VolumeWeapons = 1f;
    }

    public override void _Ready()
    {
        LoadSave();
    }

    private void LoadSave()
    {
        try
        {
            if (!FileAccess.FileExists(SavePath))
            {
                Coins = StartingCoins; // first launch: give the player a starting fund
                return;
            }
            using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
            if (f == null) return;
            var data = JsonSerializer.Deserialize<SaveData>(f.GetAsText(), new JsonSerializerOptions { IncludeFields = true });
            if (data == null) return;
            Coins = Math.Max(0, data.Coins);
            int[] legacy = data.ArmoryLevel != null ? data.ArmoryLevel : data.TowerTier;
            for (int i = 0; i < ArmoryLevel.Length; i++)
                ArmoryLevel[i] = Clamp(legacy != null && i < legacy.Length ? legacy[i] : 0, 0, Balance.MaxArmoryLevel);
            HighestCompleted = data.HighestCompleted;
            PacksOwned = Math.Max(0, data.PacksOwned);
            if (data.Stars != null)
                for (int i = 0; i < Math.Min(Stars.Length, data.Stars.Length); i++)
                    Stars[i] = Clamp(data.Stars[i], 0, Balance.MaxStars);
            VolumeVoices = Clamp(data.VolumeVoices, 0f, 1f);
            VolumeWeapons = Clamp(data.VolumeWeapons, 0f, 1f);
        }
        catch (Exception e)
        {
            GD.PrintErr("Save load failed, starting fresh: " + e.Message);
        }
    }

    public void Save()
    {
        // Headless autoplay runs (XENO_AUTOPLAY) are a test harness: they must
        // never mutate the player's real save, so persistence is skipped there.
        if (System.Environment.GetEnvironmentVariable("XENO_AUTOPLAY") == "1")
            return;
        try
        {
            var data = new SaveData
            {
                Coins = Coins,
                ArmoryLevel = (int[])ArmoryLevel.Clone(),
                HighestCompleted = HighestCompleted,
                PacksOwned = PacksOwned,
                Stars = (int[])Stars.Clone(),
                VolumeVoices = VolumeVoices,
                VolumeWeapons = VolumeWeapons,
            };
            using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
            if (f == null)
            {
                GD.PrintErr("Save failed: " + FileAccess.GetOpenError());
                return;
            }
            f.StoreString(JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true, IncludeFields = true }));
        }
        catch (Exception e)
        {
            GD.PrintErr("Save failed: " + e.Message);
        }
    }

    public static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
    public static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);

    // ---------- coins ----------

    public void AddCoins(int amount)
    {
        Coins = Math.Max(0, Coins + amount);
        Save();
    }

    public bool TrySpendCoins(int amount)
    {
        if (Coins < amount) return false;
        Coins -= amount;
        Save();
        return true;
    }

    // ---------- progression ----------

    /// <summary>Levels the player may enter right now (0-based index).</summary>
    public bool IsLevelUnlocked(int index)
    {
        if (index < 0 || index >= TotalLevels) return false;
        // Sequential gate: only the sector right after the last completed one is
        // playable (completed sectors stay replayable); the free/paid zone only
        // decides WHERE the wall stops, not whether you can skip ahead of it.
        if (index > HighestCompleted + 1) return false;
        if (index < FreeLevels) return true;
        return index < FreeLevels + PacksOwned * PackSize;
    }

    /// <summary>True when a locked level is locked by purchase rather than by sequence.</summary>
    public bool IsLevelPayGated(int index) =>
        index >= FreeLevels && index >= FreeLevels + PacksOwned * PackSize;

    public int UnlockedLimit => Math.Min(TotalLevels, FreeLevels + PacksOwned * PackSize);

    public void ReportLevelCompleted(int index)
    {
        if (index > HighestCompleted)
        {
            HighestCompleted = index;
            Save();
        }
    }

    public bool IsLevelCompleted(int index) => index <= HighestCompleted;

    /// <summary>Records a victory: keeps the best star rating per sector and
    /// advances the completion frontier. Saves only when something changed.</summary>
    public void ReportVictory(int index, int stars)
    {
        if (index < 0 || index >= TotalLevels) return;
        int s = Clamp(stars, 0, Balance.MaxStars);
        bool changed = false;
        if (s > Stars[index]) { Stars[index] = s; changed = true; }
        if (index > HighestCompleted) { HighestCompleted = index; changed = true; }
        if (changed) Save();
    }

    /// <summary>Wipes the save: wallet, tower tiers, sector progress. The player
    /// starts again from sector 1 with the starting fund. (A production build with
    /// real IAP should keep PacksOwned instead of erasing purchased packs.)</summary>
    public void ResetProgress()
    {
        Coins = StartingCoins;
        for (int i = 0; i < ArmoryLevel.Length; i++) ArmoryLevel[i] = 0;
        HighestCompleted = -1;
        PacksOwned = 0;
        Array.Clear(Stars, 0, Stars.Length);
        Save();
    }

    public void PurchasePack()
    {
        PacksOwned++;
        Save();
    }

    // ---------- armory (persistent between-run power axis) ----------

    /// <summary>Wallet cost of the next armory level for a weapon (-1 when maxed).</summary>
    public int UpgradeCost(TowerKind kind)
    {
        int level = ArmoryLevel[(int)kind];
        if (level >= Balance.MaxArmoryLevel) return -1;
        return Balance.ArmoryUpgradeCost(kind, level);
    }

    public bool CanUpgrade(TowerKind kind) => ArmoryLevel[(int)kind] < Balance.MaxArmoryLevel;

    public bool TryUpgrade(TowerKind kind)
    {
        int cost = UpgradeCost(kind);
        if (cost < 0) return false;
        if (!TrySpendCoins(cost)) return false;
        ArmoryLevel[(int)kind]++;
        Save();
        return true;
    }
}
