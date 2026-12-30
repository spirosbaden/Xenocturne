using Godot;
using System;
using System.Collections.Generic;

namespace Xenocturne;

public partial class Game : Node2D
{
    public int FieldCoinsPublic => _fieldCoins;
    public int SelectedKindPublic => _selectedKind;
    public LevelData LevelPublic => _level;
    public float TimePublic => _time;

    // --------------------------------------------------------------- hud
    private void BuildUi()
    {
        var top = new HBoxContainer();
        top.Position = new Vector2(30f, 24f);
        top.AddThemeConstantOverride("separation", 46);
        AddChild(top);

        _coinsLabel = Ui.MakeLabel("", 34, Ui.Amber);
        _livesLabel = Ui.MakeLabel("", 34, Ui.Cyan);
        _waveLabel = Ui.MakeLabel("", 34, Ui.Dim);
        top.AddChild(_coinsLabel);
        top.AddChild(_livesLabel);
        top.AddChild(_waveLabel);

        var right = new HBoxContainer();
        right.Position = new Vector2(1920f - 30f - 560f, 24f);
        right.Size = new Vector2(560f, 70f);
        right.Alignment = BoxContainer.AlignmentMode.End;
        right.AddThemeConstantOverride("separation", 14);
        AddChild(right);

        _summonBtn = Ui.MakeButton("NEXT WAVE", new Vector2(210f, 64f), 26, Ui.Amber);
        _summonBtn.Pressed += () => { if (!_waveActive && !_finished) { Sfx.Play("tap"); StartNextWave(early: true); } };
        _speedBtn = Ui.MakeButton("SPEED x1", new Vector2(160f, 64f), 26);
        _speedBtn.Pressed += CycleSpeed;
        _pauseBtn = Ui.MakeButton("II", new Vector2(70f, 64f), 26);
        _pauseBtn.Pressed += TogglePause;
        _exitBtn = Ui.MakeButton("EXIT", new Vector2(100f, 64f), 26, new Color(0.9f, 0.4f, 0.4f));
        _exitBtn.Pressed += () => GetTree().ChangeSceneToFile("res://scenes/LevelSelect.tscn");
        right.AddChild(_summonBtn);
        right.AddChild(_speedBtn);
        right.AddChild(_pauseBtn);
        right.AddChild(_exitBtn);

        _towerBar = new TowerBar();
        _towerBar.Bind(this);
        AddChild(_towerBar);

        BuildSelectPanel();
        BuildOverlay();
        UpdateHud();
    }

    private void BuildSelectPanel()
    {
        _selectPanel = new Panel();
        // Tall enough for: name (14..50) + stats up to two wrapped lines (58..124)
        // + button row (132..186). The stats line grows with armory/resonance
        // suffixes, so it gets the full panel width and room to wrap safely.
        _selectPanel.Size = new Vector2(760f, 214f);
        _selectPanel.Position = new Vector2((1920f - 760f) * 0.5f, 906f - 214f);
        _selectPanel.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Cyan, 8, 2));
        _selectPanel.Visible = false;
        AddChild(_selectPanel);

        _selectName = Ui.MakeLabel("", 30, Ui.Cyan);
        _selectName.Position = new Vector2(24f, 14f);
        _selectPanel.AddChild(_selectName);

        _selectStats = Ui.MakeLabel("", 24, Ui.Dim);
        _selectStats.Position = new Vector2(24f, 58f);
        _selectStats.Size = new Vector2(712f, 66f);
        _selectStats.AutowrapMode = TextServer.AutowrapMode.Word;
        _selectPanel.AddChild(_selectStats);

        var row = new HBoxContainer();
        row.Position = new Vector2(24f, 132f);
        row.AddThemeConstantOverride("separation", 12);
        _selectPanel.AddChild(row);

        _upgradeBtn = Ui.MakeButton("UPGRADE", new Vector2(220f, 54f), 24, Ui.Amber);
        _upgradeBtn.Pressed += TryUpgradeSelected;
        row.AddChild(_upgradeBtn);

        _sellBtn = Ui.MakeButton("SELL", new Vector2(120f, 54f), 24, new Color(0.9f, 0.4f, 0.4f));
        _sellBtn.Pressed += TrySellSelected;
        row.AddChild(_sellBtn);

        _closeBtn = Ui.MakeButton("X", new Vector2(60f, 54f), 24);
        _closeBtn.Pressed += Deselect;
        row.AddChild(_closeBtn);
    }

    /// <summary>Buttons swallow (or pass through) mouse input — used for the
    /// post-open grace period so the tap that selected the tower can never
    /// fire SELL by accident.</summary>
    private void SetSelectButtonsMouseOff(bool off)
    {
        var f = off ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
        _upgradeBtn.MouseFilter = f;
        _sellBtn.MouseFilter = f;
        _closeBtn.MouseFilter = f;
    }

    private void BuildOverlay()
    {
        _overlayDim = new ColorRect { Color = new Color(0f, 0f, 0f, 0.72f), Visible = false };
        _overlayDim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_overlayDim);

        _overlayBox = new VBoxContainer();
        _overlayBox.Visible = false;
        AddChild(_overlayBox);

        var panel = new Panel();
        panel.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Cyan, 10, 2));
        _overlayBox.AddChild(panel);

        _overlayInner = new VBoxContainer();
        _overlayInner.AddThemeConstantOverride("separation", 22);
        _overlayInner.CustomMinimumSize = new Vector2(680f, 0);
        panel.AddChild(_overlayInner);

        _overlayTitle = Ui.MakeLabel("", 52, Ui.Cyan, HorizontalAlignment.Center);
        _overlayInner.AddChild(_overlayTitle);
        _overlayStars = new StarsRow { Radius = 20f, Gap = 14f };
        _overlayStars.Visible = false;
        _overlayInner.AddChild(_overlayStars);
        _overlayInfo = Ui.MakeLabel("", 28, Ui.Dim, HorizontalAlignment.Center);
        _overlayInner.AddChild(_overlayInfo);

        _overlayButtons = new HBoxContainer();
        _overlayButtons.Alignment = BoxContainer.AlignmentMode.Center;
        _overlayButtons.AddThemeConstantOverride("separation", 18);
        _overlayInner.AddChild(_overlayButtons);
    }

    public void ShowOverlay(string title, string info, List<(string text, Action action)> buttons, int stars = -1)
    {
        _overlayTitle.Text = title;
        _overlayInfo.Text = info;
        _overlayStars.Visible = stars >= 0;
        if (stars >= 0) _overlayStars.Stars = stars;
        foreach (Node child in _overlayButtons.GetChildren()) child.QueueFree();
        foreach (var (text, action) in buttons)
        {
            var b = Ui.MakeButton(text, new Vector2(0, 74f), 28);
            Action local = action;
            b.Pressed += () => local();
            _overlayButtons.AddChild(b);
        }
        _overlayDim.Visible = true;
        _overlayBox.Visible = true;
        // center the box after layout settles
        _overlayBox.ResetSize();
        CallDeferred(nameof(CenterOverlay));
    }

    private void CenterOverlay()
    {
        if (_overlayBox == null || !IsInstanceValid(_overlayBox)) return;
        Vector2 size = _overlayBox.GetCombinedMinimumSize();
        _overlayBox.Position = (new Vector2(1920f, 1080f) - size) * 0.5f;
        _overlayBox.Size = size;
    }

    private void HideOverlay()
    {
        _overlayDim.Visible = false;
        _overlayBox.Visible = false;
    }

    private void UpdateHud()
    {
        if (_coinsLabel == null) return;
        _coinsLabel.Text = $"COINS {_fieldCoins}";
        _livesLabel.Text = $"LIVES {_lives}";
        int shown = Math.Min(_waveIndex + 1, _level.Waves.Count);
        _waveLabel.Text = _waveActive
            ? $"WAVE {Math.Max(1, shown)}/{_level.Waves.Count}"
            : (_waveIndex >= _level.Waves.Count - 1 ? "FINAL WAVE INCOMING" : $"NEXT WAVE IN {Math.Ceiling(Math.Max(0f, _waveTimer))}s");
        _summonBtn.Disabled = _waveActive || _finished;
        _summonBtn.Modulate = _waveActive ? new Color(1, 1, 1, 0.35f) : new Color(1f, 1f, 1f);

        // Keep the selected tower's panel live: upgrade affordability changes
        // as kill coins arrive mid-wave, and the resonance suffix shifts when
        // spires are built or sold — the player never has to re-select the
        // tower just to see the UPGRADE button light up.
        if (_selectedTower != null && _selectPanel != null && _selectPanel.Visible)
            RefreshSelectPanel();

        // re-arm the select-panel buttons once the grace period elapsed
        if (_selectGraceUntil > 0f && _time >= _selectGraceUntil)
        {
            _selectGraceUntil = 0f;
            if (_sellBtn != null) SetSelectButtonsMouseOff(false);
        }
    }

    // ------------------------------------------------------------- input
    public override void _UnhandledInput(InputEvent @event)
    {
        bool dbg = System.Environment.GetEnvironmentVariable("XENO_INPUTTEST") == "1";
        if (dbg && @event is InputEventMouse mm) GD.Print($"[INPUTDBG] unhandled mouse: pos={mm.Position}");
        else if (dbg && @event is InputEventScreenTouch st0) GD.Print($"[INPUTDBG] unhandled touch: pos={st0.Position} pressed={st0.Pressed}");

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            switch (key.Keycode)
            {
                case Key.Space:
                    if (!_waveActive && !_finished && !_paused) StartNextWave(early: true);
                    GetViewport().SetInputAsHandled();
                    return;
                case Key.Escape:
                    TogglePause();
                    GetViewport().SetInputAsHandled();
                    return;
                case Key.F:
                    CycleSpeed();
                    return;
            }
            if (key.Keycode >= Key.Key1 && key.Keycode <= Key.Key6)
            {
                ToggleKindSelection((int)key.Keycode - (int)Key.Key1);
                return;
            }
        }

        if (_finished || _paused) return;

        Vector2? pos = null;
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left) pos = mb.Position;
        else if (@event is InputEventScreenTouch st && st.Pressed) pos = st.Position;
        if (pos == null) return;

        HandleTap(pos.Value);
    }

    private float _lastTapTime = -10f;

    private void HandleTap(Vector2 pos)
    {
        if (System.Environment.GetEnvironmentVariable("XENO_INPUTTEST") == "1")
            GD.Print($"[INPUTDBG] HandleTap pos={pos} kind={_selectedKind} paused={_paused} finished={_finished}");

        // weapon bar area: pick a slot (TowerBar is visual-only; MouseFilter.Ignore)
        if (pos.Y >= 926f)
        {
            for (int i = 0; i < 6; i++)
            {
                if (TowerBar.SlotRectViewport(i).HasPoint(pos))
                {
                    ToggleKindSelection(i);
                    return;
                }
            }
            return;
        }
        // ignore taps over the top HUD strip
        if (pos.Y < 100f) return;
        // debounce duplicated touch-from-mouse events
        if (_time - _lastTapTime < 0.15f) return;
        _lastTapTime = _time;

        // 1) select an existing tower
        Tower hit = null;
        float bestD = 64f * 64f;
        foreach (var t in _towers)
        {
            float d = t.Pos.DistanceSquaredTo(pos);
            if (d < bestD) { bestD = d; hit = t; }
        }
        if (hit != null)
        {
            SelectTower(hit);
            return;
        }

        // 2) build on a free spot
        if (_selectedKind >= 0)
        {
            for (int i = 0; i < _level.Spots.Count; i++)
            {
                if (IsSpotOccupied(i)) continue;
                if (_level.Spots[i].DistanceSquaredTo(pos) < 70f * 70f)
                {
                    TryBuild(i);
                    return;
                }
            }
        }

        Deselect();
    }

    private bool IsSpotOccupied(int i)
    {
        foreach (var t in _towers)
            if (t.SpotIndex == i) return true;
        return false;
    }

    private void TryBuild(int spotIndex)
    {
        var kind = (TowerKind)_selectedKind;
        int cost = Balance.BuildCost[(int)kind];
        if (_fieldCoins < cost)
        {
            Sfx.Play("deny", -6f);
            return;
        }
        _fieldCoins -= cost;
        var t = new Tower
        {
            Kind = kind,
            Tier = 0, // in-run coin tiers always start at the base tier; armory power is a separate axis
            SpotIndex = spotIndex,
            Pos = _level.Spots[spotIndex],
            Invested = cost,
            PathS = LevelGenerator.NearestPathDist(_level, _level.Spots[spotIndex], out int path),
            Path = path,
            Cooldown = 0.3f,
        };
        _towers.Add(t);
        RecalcBuffs();
        Sfx.Play("place", -4f);
        EmitSparks(t.Pos, 8, 0);
        // NOTE: no SelectTower here on purpose — the upgrade/sell panel must only
        // open when the player clicks an already-placed tower.
    }

    private void SelectTower(Tower t)
    {
        _selectedTower = t;
        _selectedKind = -1;

        // Keep the panel clear of the selected tower: when the tower sits low,
        // float the panel above it so UPGRADE/SELL never land under the cursor
        // (a follow-up tap there used to fire SELL and destroy the tower).
        float panelH = _selectPanel.Size.Y;
        float panelY = 906f - panelH;
        if (t.Pos.Y > panelY - 40f)
            panelY = Math.Clamp(t.Pos.Y - 40f - panelH, 110f, panelY);
        _selectPanel.Position = new Vector2(_selectPanel.Position.X, panelY);

        // Grace period: the buttons ignore input briefly after the panel opens.
        _selectGraceUntil = _time + 0.35f;
        SetSelectButtonsMouseOff(true);

        _selectPanel.Visible = true;
        RefreshSelectPanel();
        Sfx.Play("tap", -8f);
    }

    private void RefreshSelectPanel()
    {
        var t = _selectedTower;
        if (t == null) return;
        int aLvl = _gs.ArmoryLevel[(int)t.Kind];
        _selectName.Text = $"{Balance.TowerName(t.Kind)}   TIER {t.Tier + 1}/{GameState.MaxTier + 1}   ARMORY Lv {aLvl}/{Balance.MaxArmoryLevel}";
        string stats;
        switch (t.Kind)
        {
            case TowerKind.PulsePillar:
                stats = $"DMG {Balance.Damage[0] * Balance.DamageMul(t.Tier):F0}  |  BARRIER HP {Balance.BarrierHp[t.Tier]:F0}";
                break;
            case TowerKind.BeamCrystal:
                stats = $"BEAM DMG {Balance.Damage[1] * Balance.DamageMul(t.Tier):F0}  |  PIERCING";
                break;
            case TowerKind.Marksman:
                stats = $"DMG {Balance.Damage[2] * Balance.DamageMul(t.Tier):F0}  |  RANGE {RangeOf(t.Kind, t.Tier):F0}";
                break;
            case TowerKind.StasisPod:
                stats = $"SLOW {100 - Balance.StasisSlow[t.Tier] * 100:F0}%";
                break;
            case TowerKind.PlasmaMortar:
                stats = $"SPLASH {Balance.Damage[4] * Balance.DamageMul(t.Tier):F0}  |  POOL {Balance.PoolDps[t.Tier]:F0}/s";
                break;
            default:
                stats = $"RATE AURA +{Balance.SpireRateBuff[t.Tier] * 100:F0}%";
                break;
        }
        if (aLvl > 0) stats += $"   |  ARMORY +{aLvl * 20}%";
        if (t.RateBuff > 0f) stats += $"   |  RESONANCE +{t.RateBuff * 100:F0}%";
        _selectStats.Text = stats;

        int cost = Balance.UpgradeCost(t.Kind, t.Tier);
        if (cost < 0)
        {
            _upgradeBtn.Text = "MAX TIER";
            _upgradeBtn.Disabled = true;
        }
        else
        {
            _upgradeBtn.Text = $"UPGRADE  ◆{cost}";
            _upgradeBtn.Disabled = _fieldCoins < cost;
        }
    }

    private void TryUpgradeSelected()
    {
        var t = _selectedTower;
        if (t == null) return;
        int cost = Balance.UpgradeCost(t.Kind, t.Tier);
        if (cost < 0 || _fieldCoins < cost)
        {
            Sfx.Play("deny", -6f);
            return;
        }
        _fieldCoins -= cost;
        t.Invested += cost;
        t.Tier++;
        RecalcBuffs();
        Sfx.Play("place", -2f, 1.2f);
        EmitSparks(t.Pos, 10, 0);
        RefreshSelectPanel();
    }

    private void TrySellSelected()
    {
        var t = _selectedTower;
        if (t == null) return;
        _fieldCoins += (int)Balance.SellRefund((int)t.Invested);
        _towers.Remove(t);
        RecalcBuffs();
        Sfx.Play("coin", -4f);
        Deselect();
    }

    public void Deselect()
    {
        _selectedTower = null;
        if (_selectPanel != null) _selectPanel.Visible = false;
    }

    private float _lastPickTime = -10f;

    public void ToggleKindSelection(int kindIndex)
    {
        if (System.Environment.GetEnvironmentVariable("XENO_INPUTTEST") == "1")
            GD.Print($"[INPUTDBG] ToggleKindSelection({kindIndex}) t={_time:F3} last={_lastPickTime:F3}");
        // debounce: touch-from-mouse emulation can deliver the click twice
        if (_time - _lastPickTime < 0.15f) return;
        _lastPickTime = _time;
        _selectedTower = null;
        if (_selectPanel != null) _selectPanel.Visible = false;
        _selectedKind = _selectedKind == kindIndex ? -1 : kindIndex;
        Sfx.Play("tap", -8f);
    }

    private void CycleSpeed()
    {
        _timeScale = _timeScale >= 3f ? 1f : _timeScale + 1f;
        _speedBtn.Text = $"SPEED x{_timeScale:F0}";
        Sfx.Play("tap", -10f);
    }

    private void TogglePause()
    {
        if (_finished) return;
        _paused = !_paused;
        if (_paused)
        {
            ShowOverlay("PAUSED", "", new List<(string, Action)>
            {
                ("RESUME", () => TogglePause()),
                ("MENU", () => GetTree().ChangeSceneToFile("res://scenes/LevelSelect.tscn")),
            });
        }
        else HideOverlay();
    }
}
