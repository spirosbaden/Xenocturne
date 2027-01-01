using Godot;
using System;
using System.Collections.Generic;

namespace Xenocturne;

public partial class Game : Node2D
{
    // ---------------------------------------------------------------- state
    public static int RequestedLevelIndex = 0;

    private LevelData _level;
    private GameState _gs;

    private int _fieldCoins;
    private int _lives;
    private int _waveIndex = -1;
    private float _waveTimer;
    private bool _waveActive;
    private float _waveTime;
    private readonly List<(float t, EnemyKind kind, int lane, int elite)> _spawnQueue = new();
    private int _spawnCursor;
    private float _timeScale = 1f;
    private bool _finished;
    private bool _paused;
    private float _time;
    private float _leakFlash;

    // ------------------------------------------------------------ entities
    public struct Enemy
    {
        public bool Active;
        public int Kind;
        public int PathIdx;        // which route lane this enemy walks (twin rifts)
        public int Elite;          // 0 none, 1 swift, 2 juggernaut, 3 hoarder
        public float S;          // distance along path
        public float Hp, MaxHp;
        public float Speed;
        public float Reward;
        public float Phase;      // animation phase
        public float Lane;       // lateral offset so enemies don't stack
        public float AtkCd;
        public float Flash;
        public float NoHitT;      // time since last damage (gates wraith regen)
        public float Scale;      // splitter shards render smaller (set on spawn)
        public bool Child;        // shards never split again
        public float Tmr;         // generic mechanic timer (phasehound phase cycle)
        public bool Special;      // generic mechanic state (phasehound phased)
        public Vector2 Pos;
    }

    private Enemy[] _enemies = new Enemy[64];
    private int _enemyHigh;
    private int _activeEnemies;
    private readonly Stack<int> _enemyFree = new();

    public struct Shot
    {
        public bool Active;
        public int Kind;         // 0 = pulse bolt, 1 = mortar shell
        public Vector2 A, B;
        public float T, Dur;
        public float Damage;
        public int Tier;
    }

    private Shot[] _shots = new Shot[192];
    private int _shotHigh;
    private readonly Stack<int> _shotFree = new();

    public struct Barrier
    {
        public bool Active;
        public float S, Hp, MaxHp, Ttl;
        public Vector2 Pos, Dir;
    }

    private readonly Barrier[] _barriers = new Barrier[12];

    public struct PoolFx
    {
        public bool Active;
        public Vector2 Pos;
        public float Radius, Dps, Ttl, MaxTtl, Seed;
    }

    private readonly PoolFx[] _pools = new PoolFx[20];

    public struct BeamFx { public bool Active; public Vector2 A, B; public float Ttl, MaxTtl; }
    private readonly BeamFx[] _beams = new BeamFx[10];

    public struct Tracer { public bool Active; public Vector2 A, B; public float Ttl, MaxTtl; public int Kind; }
    private readonly Tracer[] _tracers = new Tracer[24];

    public struct Spark { public bool Active; public Vector2 Pos, Vel; public float Ttl; public int Kind; }
    private Spark[] _sparks = new Spark[160];    private int _sparkHigh;
    private readonly Stack<int> _sparkFree = new();

    public sealed class Tower
    {
        public TowerKind Kind;
        public int Tier;
        public int SpotIndex;
        public Vector2 Pos;
        public float Cooldown;
        public float BarrierTimer = Balance.BarrierPeriod;
        public float RateBuff;
        public float PathS;
        public int Path;          // route lane this tower guards (twin rifts)
        public float Invested;
        public float Anim;
        public float LastFire = -10f;
        public bool ChargeSfxPlayed;
        public Vector2 Aim = Vector2.Right;
    }

    private readonly List<Tower> _towers = new();
    private readonly Random _rand = new();

    // ----------------------------------------------------------------- ui
    private Label _coinsLabel, _livesLabel, _waveLabel, _timerButton;
    private Button _summonBtn, _speedBtn, _pauseBtn, _exitBtn;
    private TowerBar _towerBar;
    private Panel _selectPanel;
    private Label _selectName, _selectStats;
    private Button _upgradeBtn, _sellBtn, _closeBtn;
    private float _selectGraceUntil; // select-panel buttons ignore input briefly after opening
    private ColorRect _overlayDim;
    private VBoxContainer _overlayBox;
    private VBoxContainer _overlayInner;
    private Label _overlayTitle, _overlayInfo;
    private StarsRow _overlayStars;
    private HBoxContainer _overlayButtons;
    private int _selectedKind = -1;
    private Tower _selectedTower;
    private Vector2 _mouse = new(-9999, -9999);

    // ------------------------------------------------- retention juice state
    private int _combo;            // consecutive kills inside the combo window
    private float _comboT;         // seconds left in the combo window
    private int _waveLeaks;        // leaks this wave (gates the perfect bonus)
    private bool _eliteSeen;       // first champion of this sector already announced
    private string _bannerText = "";
    private Color _bannerColor;
    private float _bannerT;        // banner ttl

    private void SetBanner(string text, Color color)
    {
        _bannerText = text;
        _bannerColor = color;
        _bannerT = 2.4f;
    }

    // -------------------------------------------------------------- setup
    public override void _Ready()
    {
        _gs = GetNode<GameState>("/root/GameState");
        if (_autoPlayEnvCheck()) { }
        _level = LevelGenerator.Generate(RequestedLevelIndex);
        _fieldCoins = (int)_level.StartCoins;
        _lives = _level.Lives;
        _waveTimer = 6f;
        BuildUi();
        if (_level.IsTwinRift)
            SetBanner("TWIN RIFTS — TWO SOURCES CONVERGE", Ui.Cyan);

        if (_autoPlay)
        {
            _timeScale = 3f;
            _waveTimer = 0.5f; // get combat going fast for headless tests
            CallDeferred(nameof(AutoBuildDebug));
            GD.Print($"[AUTOPLAY] sector {RequestedLevelIndex + 1}: required={_level.RequiredCoins:F0} " +
                     $"rawKill={_level.RawKillReward:F0} incomeScale={_level.IncomeScale:F2} start={_fieldCoins}");
        }
        if (System.Environment.GetEnvironmentVariable("XENO_INPUTTEST") == "1")
            CallDeferred(nameof(RunInputTest));
    }

    // ------------------------------------------- headless input chain test (dev only)
    private async void RunInputTest()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        // Note: PushInput coordinates are unreliable under headless (dummy 64x64 window
        // vs 1920x1080 viewport), so exercise the game-side tap logic directly with
        // design-space coordinates — the same space _UnhandledInput delivers on real
        // Windows/Android windows after the viewport's stretch back-transform.
        HandleTap(TowerBar.SlotRectViewport(0).GetCenter());
        GD.Print($"[INPUTTEST] selected kind after slot tap: {_selectedKind} (expect 0)");

        HandleTap(_level.Spots[0]);
        GD.Print($"[INPUTTEST] towers after spot tap: {_towers.Count} coins={_fieldCoins} (expect 1 / 200)");

        // second tap on the same slot must toggle it off (and duplicates must debounce)
        HandleTap(TowerBar.SlotRectViewport(0).GetCenter());
        GD.Print($"[INPUTTEST] selected kind after second slot tap: {_selectedKind} (expect 0, debounce)");
        GetTree().Quit();
    }

    private bool _autoPlay;
    private long _dbgNextFrame;

    private bool _autoPlayEnvCheck()
    {
        if (_autoPlay) return true;
        if (System.Environment.GetEnvironmentVariable("XENO_AUTOPLAY") != "1") return false;
        _autoPlay = true;
        if (int.TryParse(System.Environment.GetEnvironmentVariable("XENO_LEVEL"), out int lvl))
            RequestedLevelIndex = Math.Clamp(lvl - 1, 0, 10000); // XENO_LEVEL is 1-based
        return true;
    }

    private void AutoBuildDebug()
    {
        int spot = 0;
        TowerKind[] plan =
        {
            TowerKind.Marksman, TowerKind.PulsePillar, TowerKind.BeamCrystal,
            TowerKind.PlasmaMortar, TowerKind.StasisPod, TowerKind.ResonanceSpire,
            TowerKind.Marksman, TowerKind.BeamCrystal, TowerKind.PulsePillar,
        };
        foreach (var kind in plan)
        {
            while (spot < _level.Spots.Count && IsSpotOccupied(spot)) spot++;
            if (spot >= _level.Spots.Count) break;
            _fieldCoins += 500; // debug funds
            _selectedKind = (int)kind;
            TryBuild(spot);
            Deselect();
            spot++;
        }
        GD.Print($"[AUTOPLAY] level {RequestedLevelIndex + 1}: built {_towers.Count} towers");
    }

    private int AllocEnemy()
    {
        if (_enemyFree.Count > 0) return _enemyFree.Pop();
        if (_enemyHigh >= _enemies.Length) Array.Resize(ref _enemies, _enemies.Length * 2);
        _enemies[_enemyHigh] = default;
        return _enemyHigh++;
    }

    private int AllocShot()
    {
        if (_shotFree.Count > 0) return _shotFree.Pop();
        if (_shotHigh >= _shots.Length) Array.Resize(ref _shots, _shots.Length * 2);
        _shots[_shotHigh] = default;
        return _shotHigh++;
    }

    private int AllocSpark()
    {
        if (_sparkFree.Count > 0) return _sparkFree.Pop();
        if (_sparkHigh >= _sparks.Length) Array.Resize(ref _sparks, _sparks.Length * 2);
        _sparks[_sparkHigh] = default;
        return _sparkHigh++;
    }

    private void SpawnEnemy(EnemyKind kind, int lane, int elite)
    {
        int slot = AllocEnemy();
        ref Enemy e = ref _enemies[slot];
        e = default;
        e.Active = true;
        e.Kind = (int)kind;
        e.PathIdx = lane;
        e.Elite = elite;
        e.Scale = 1f; // `default` zeroes Scale; shards set their own below
        float hpMul = Balance.HpScale(_level.Index) * (1f + Math.Max(0, _waveIndex) * 0.05f);
        e.MaxHp = e.Hp = Balance.EnemyHp[(int)kind] * hpMul;
        e.Speed = Balance.EnemySpeed[(int)kind] * Balance.SpeedScale(_level.Index);
        e.Reward = Balance.RewardFor((int)kind) * (1f + _level.Index * 0.004f) * _level.IncomeScale;
        // champion affixes: trade a handicap for a fatter purse
        switch (elite)
        {
            case 1: e.Speed *= 1.45f; e.Reward *= 2.2f; break;                       // swift
            case 2: e.MaxHp *= 2.4f; e.Hp = e.MaxHp; e.Speed *= 0.85f; e.Reward *= 3f; break; // juggernaut
            case 3: e.Reward *= 4f; break;                                           // hoarder
        }
        e.Phase = (float)_rand.NextDouble() * 10f;
        e.Lane = ((float)_rand.NextDouble() - 0.5f) * 18f;
        e.S = -_rand.NextSingle() * 30f;
        e.Tmr = Balance.PhasehoundRevealTime;
        e.Pos = LevelGenerator.PointAt(_level, lane, Math.Max(0, e.S));
        if (kind == EnemyKind.Leviathan) Sfx.Play("moan", -7f, 0.9f); // the boss arrives
        _activeEnemies++;
    }

    private void KillEnemy(int slot, bool rewarded = true)
    {
        ref Enemy e = ref _enemies[slot];
        if (!e.Active) return;
        e.Active = false;
        _activeEnemies--;
        _enemyFree.Push(slot);
        if (rewarded)
        {
            _kills++;
            // combo chain: consecutive kills inside the window stack a coin
            // multiplier (up to +100% at 40) — keeps aggressive play rewarding
            _combo++;
            _comboT = 3.2f;
            if (_combo is 10 or 20 or 30 or 40)
                SetBanner($"COMBO ×{_combo} — COINS +{_combo * 2.5f:F0}%", Ui.Cyan);
            float comboMul = 1f + Math.Min(_combo, 40) * 0.025f;
            _fieldCoins += (int)(e.Reward * comboMul);
            EmitSparks(e.Pos, 6, e.Kind);
            Sfx.KillThrottled();
            if (!e.Child && e.Kind == (int)EnemyKind.Splitter) SplitShards(e);
            if (!e.Child && e.Kind == (int)EnemyKind.Broodmother) SpawnBrood(e);
        }
    }

    /// <summary>Splitter death burst: two smaller shards inherit the lane.</summary>
    private void SplitShards(Enemy parent)
    {
        float hpMul = Balance.HpScale(_level.Index) * (1f + Math.Max(0, _waveIndex) * 0.05f);
        for (int i = 0; i < 2; i++)
        {
            int slot = AllocEnemy();
            ref Enemy c = ref _enemies[slot];
            c = default;
            c.Active = true;
            c.Kind = parent.Kind;
            c.Child = true;
            c.PathIdx = parent.PathIdx;
            c.Scale = 0.55f;
            c.S = parent.S + (i == 0 ? -14f : 14f);
            c.MaxHp = c.Hp = Balance.EnemyHp[parent.Kind] * hpMul * 0.45f;
            c.Speed = parent.Speed * 1.15f;
            c.Reward = parent.Reward * 0.5f;
            c.Phase = (float)_rand.NextDouble() * 10f;
            c.Lane = parent.Lane + (i == 0 ? -8f : 8f);
            c.Pos = LevelGenerator.PointAt(_level, c.PathIdx, Math.Max(0, c.S));
            _activeEnemies++;
        }
    }

    /// <summary>Broodmother death burst: fast zephyr progeny inherit the lane.</summary>
    private void SpawnBrood(Enemy parent)
    {
        float hpMul = Balance.HpScale(_level.Index) * (1f + Math.Max(0, _waveIndex) * 0.05f);
        for (int i = 0; i < Balance.BroodCount; i++)
        {
            int slot = AllocEnemy();
            ref Enemy c = ref _enemies[slot];
            c = default;
            c.Active = true;
            c.Kind = (int)EnemyKind.Zephyr;
            c.Child = true;
            c.PathIdx = parent.PathIdx;
            c.Scale = 0.6f;
            c.S = parent.S + (i - 1) * 16f;
            c.MaxHp = c.Hp = Balance.EnemyHp[(int)EnemyKind.Zephyr] * hpMul * 0.5f;
            c.Speed = parent.Speed * 1.3f;
            c.Reward = parent.Reward * 0.35f;
            c.Tmr = Balance.PhasehoundRevealTime;
            c.Phase = (float)_rand.NextDouble() * 10f;
            c.Lane = parent.Lane + (i - 1) * 10f;
            c.Pos = LevelGenerator.PointAt(_level, c.PathIdx, Math.Max(0, c.S));
            _activeEnemies++;
        }
    }

    private int _kills;

    private void EmitSparks(Vector2 pos, int count, int kind)
    {
        for (int i = 0; i < count; i++)
        {
            int slot = AllocSpark();
            ref Spark s = ref _sparks[slot];
            s = default;
            float a = (float)_rand.NextDouble() * MathF.Tau;
            float v = 60f + (float)_rand.NextSingle() * 160f;
            s.Active = true;
            s.Pos = pos;
            s.Vel = new Vector2(MathF.Cos(a), MathF.Sin(a)) * v;
            s.Ttl = 0.35f + (float)_rand.NextSingle() * 0.25f;
            s.Kind = kind == (int)EnemyKind.Stalker || kind == (int)EnemyKind.Leviathan ? 1 : 0;
        }
    }

    // ------------------------------------------------------------- process
    public override void _Process(double delta)
    {
        ShotUtil.Tick(this, "game");
        float dt = (float)delta;
        if (_autoPlay) dt = (1f / 60f) * 8f; // fixed fast-forward for headless tests
        _time += dt;
        _leakFlash = Math.Max(0f, _leakFlash - dt * 2f);
        _mouse = GetViewport().GetMousePosition();
        UpdateHud();

        if (_finished || _paused)
        {
            QueueRedraw();
            return;
        }
        dt *= _timeScale;

        if (_autoPlay)
        {
            long frames = (long)Engine.GetProcessFrames();
            if (frames >= _dbgNextFrame)
            {
                _dbgNextFrame = frames + 600;
                GD.Print($"[AUTOPLAY] wave {_waveIndex + 1}/{_level.Waves.Count} active={_waveActive} enemies={_activeEnemies} kills={_kills} lives={_lives} coins={_fieldCoins}");
            }
        }

        UpdateWaves(dt);
        UpdateEnemies(dt);
        UpdateTowers(dt);
        UpdateShots(dt);
        UpdateEffects(dt);

        // combo window decay + banner ttl
        if (_comboT > 0f)
        {
            _comboT -= dt;
            if (_comboT <= 0f) _combo = 0;
        }
        if (_bannerT > 0f) _bannerT -= dt;
        QueueRedraw();
    }

    private void UpdateWaves(float dt)
    {
        if (_finished) return;
        if (!_waveActive)
        {
            _waveTimer -= dt;
            if (_waveTimer <= 0f) StartNextWave();
            return;
        }

        _waveTime += dt;
        while (_spawnCursor < _spawnQueue.Count && _spawnQueue[_spawnCursor].t <= _waveTime)
        {
            SpawnEnemy(_spawnQueue[_spawnCursor].kind, _spawnQueue[_spawnCursor].lane, _spawnQueue[_spawnCursor].elite);
            _spawnCursor++;
        }

        if (_spawnCursor >= _spawnQueue.Count && _activeEnemies == 0)
        {
            if (_waveIndex >= _level.Waves.Count - 1) Victory();
            else
            {
                _waveActive = false;
                _waveTimer = 9f;
                // clean-sweep bonus: no leak all wave = extra purse + banner
                if (_waveLeaks == 0 && _waveIndex > 0)
                {
                    int bonus = (int)((20 + _waveIndex * 6) * _level.IncomeScale);
                    _fieldCoins += bonus;
                    SetBanner($"PERFECT WAVE  +{bonus}", Ui.Amber);
                    Sfx.Play("coin", -3f, 1.15f);
                }
                _waveLeaks = 0;
            }
        }
    }

    private void StartNextWave(bool early = false)
    {
        if (early && !_waveActive && _waveTimer > 0f)
        {
            int bonus = (int)(_waveTimer * 1.5f); // early-summon bonus, mid-tier
            if (bonus > 0)
            {
                _fieldCoins += bonus;
                Sfx.Play("coin", -4f);
            }
        }
        _waveIndex++;
        if (_waveIndex >= _level.Waves.Count) return;
        if (_autoPlay) GD.Print($"[AUTOPLAY] wave {_waveIndex + 1} started (enemies budget waves={_level.Waves.Count})");

        _spawnQueue.Clear();
        _spawnCursor = 0;
        _waveActive = true;
        _waveTime = 0f;
        _waveLeaks = 0;
        Sfx.Play("echo", -9f, 0.8f); // the swarm answers from afar
        float t = 0f;
        int block = 0; // twin-rift lane pattern: blocks of 4 alternate sources
        foreach (var g in _level.Waves[_waveIndex].Groups)
        {
            for (int i = 0; i < g.Count; i++)
            {
                int lane = 0;
                if (_level.PathCount > 1 && g.Kind != EnemyKind.Leviathan)
                    lane = (block++ / 4) % _level.PathCount;
                _spawnQueue.Add((t, g.Kind, lane, 0));
                t += g.Interval;
            }
            t += 1.1f;
        }

        // Champions: from sector 15 one spawn per wave rolls elite (fatter purse,
        // visible ring). Announced once per sector so the first one lands as a beat.
        if (_level.Index >= 14 && _spawnQueue.Count > 0 &&
            _rand.NextDouble() < 0.30 + _level.Index * 0.004)
        {
            int pick = _rand.Next(_spawnQueue.Count);
            if (_spawnQueue[pick].kind != EnemyKind.Leviathan)
            {
                int affix = 1 + _rand.Next(3);
                _spawnQueue[pick] = (_spawnQueue[pick].t, _spawnQueue[pick].kind, _spawnQueue[pick].lane, affix);
                if (!_eliteSeen)
                {
                    _eliteSeen = true;
                    SetBanner("A CHAMPION WALKS AMONG THEM", new Color(1f, 0.35f, 0.3f));
                }
            }
        }
        Sfx.Play("barrier", -10f, 0.7f);
    }

    private void Victory()
    {
        _finished = true;
        int stars = Balance.StarsForLives(_lives, _level.Lives);
        GD.Print($"[AUTOPLAY] VICTORY kills={_kills} lives={_lives} stars={stars}");
        _gs.ReportVictory(_level.Index, stars);
        // Unspent field coins flow to the armory fund at a mid-tier share.
        int walletGain = (int)((_fieldCoins * 0.45f) + Balance.ClearBonus(_level.Index));
        _gs.AddCoins(walletGain);
        Sfx.Play("win", -2f);
        int next = _level.Index + 1;
        var buttons = new List<(string, Action)>
        {
            ("REPLAY", () => { Game.RequestedLevelIndex = _level.Index; GetTree().ReloadCurrentScene(); }),
            ("MENU", () => GetTree().ChangeSceneToFile("res://scenes/LevelSelect.tscn")),
        };
        if (next < GameState.TotalLevels && next < _gs.UnlockedLimit)
            buttons.Insert(0, ("NEXT SECTOR", () => { Game.RequestedLevelIndex = next; GetTree().ReloadCurrentScene(); }));
        else if (next < GameState.TotalLevels)
            buttons.Insert(0, ("LOCKED — STORE", () => GetTree().ChangeSceneToFile("res://scenes/LevelSelect.tscn")));
        ShowOverlay("SECTOR CLEAR",
            $"Lives left: {_lives}/{_level.Lives}\nField coins harvested: {_fieldCoins}\nAdded to armory fund: +{walletGain}",
            buttons, stars);
    }

    private void Defeat()
    {
        _finished = true;
        GD.Print("[AUTOPLAY] DEFEAT");
        Sfx.Play("lose", -2f);
        ShowOverlay("CORE BREACH",
            "The swarm broke through.\nUpgrade your weapons in the Armory and try again.",
            new List<(string, Action)>
            {
                ("RETRY", () => { Game.RequestedLevelIndex = _level.Index; GetTree().ReloadCurrentScene(); }),
                ("MENU", () => GetTree().ChangeSceneToFile("res://scenes/LevelSelect.tscn")),
            });
    }
}
