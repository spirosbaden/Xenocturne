using Godot;
using System;

namespace Xenocturne;

public partial class MainMenu : Node2D
{
    private float _time;
    private Vector2[] _stars;
    private ColorRect _settings;

    // One-time startup intro: fade from black, then title / subtitle / buttons
    // shimmer into view. Skipped when re-entering the menu (armory, level select).
    private static bool _introPlayed;
    private float _introT;
    private Control _introTitle, _introSub, _introPlay, _introArmory, _introFoot, _introGear;

    public override void _Ready()
    {
        var rng = new RandomNumberGenerator { Seed = 777 };
        _stars = new Vector2[130];
        for (int i = 0; i < 130; i++)
            _stars[i] = new Vector2(rng.Randf() * 1920f, rng.Randf() * 1080f);

        var box = new VBoxContainer();
        box.Position = new Vector2(0, 330f);
        box.Size = new Vector2(1920f, 0);
        box.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddThemeConstantOverride("separation", 26);
        AddChild(box);

        var title = Ui.MakeLabel("X E N O C T U R N E", 110, Ui.Cyan, HorizontalAlignment.Center);
        _introTitle = title;
        box.AddChild(title);

        var sub = Ui.MakeLabel("a vector-silhouette tower defense", 30, Ui.Dim, HorizontalAlignment.Center);
        _introSub = sub;
        box.AddChild(sub);

        var spacer = new Control { CustomMinimumSize = new Vector2(0, 40) };
        box.AddChild(spacer);

        var play = Ui.MakeButton("PLAY", new Vector2(360f, 86f), 40);
        play.Pressed += () => { Sfx.Play("tap"); GetTree().ChangeSceneToFile("res://scenes/LevelSelect.tscn"); };
        var playHolder = new CenterContainer();
        playHolder.AddChild(play);
        box.AddChild(playHolder);
        _introPlay = playHolder;

        var armory = Ui.MakeButton("ARMORY", new Vector2(360f, 86f), 40, Ui.Amber);
        armory.Pressed += () => { Sfx.Play("tap"); GetTree().ChangeSceneToFile("res://scenes/Armory.tscn"); };
        var armoryHolder = new CenterContainer();
        armoryHolder.AddChild(armory);
        box.AddChild(armoryHolder);
        _introArmory = armoryHolder;

        var foot = Ui.MakeLabel("first 50 sectors are free — unlock more from the store", 22,
            new Color(Ui.Dim.R, Ui.Dim.G, Ui.Dim.B, 0.6f), HorizontalAlignment.Center);
        box.AddChild(foot);
        _introFoot = foot;

        BuildSettingsSubmenu();
    }

    /// <summary>Top-right SETTINGS submenu: holds the destructive RESET PROGRESS
    /// action behind a confirmation dialog so a stray tap can never wipe a save.</summary>
    private void BuildSettingsSubmenu()
    {
        var gear = Ui.MakeButton("SETTINGS", new Vector2(210f, 54f), 24, Ui.Dim);
        gear.Position = new Vector2(1920f - 234f, 22f);
        gear.Pressed += () => { Sfx.Play("tap"); _settings.Visible = !_settings.Visible; };
        AddChild(gear);
        _introGear = gear;

        _settings = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.62f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            Visible = false,
        };
        _settings.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_settings);

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _settings.AddChild(center);

        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Dim));
        card.CustomMinimumSize = new Vector2(700f, 560f);
        center.AddChild(card);

        var cv = new VBoxContainer();
        cv.AddThemeConstantOverride("separation", 20);
        card.AddChild(cv);

        cv.AddChild(Ui.MakeLabel("SETTINGS", 44, Ui.Cyan, HorizontalAlignment.Center));
        cv.AddChild(Ui.MakeLabel("reset progress erases sectors, coins and weapon upgrades", 22,
            Ui.Dim, HorizontalAlignment.Center));

        // ---- volume mix: alien voices vs weapon fire, persisted in the save ----
        var gs = GetNode<GameState>("/root/GameState");
        void ApplyMix()
        {
            Sfx.ApplyVolumes(gs.VolumeVoices, gs.VolumeWeapons);
            gs.Save();
        }
        cv.AddChild(MakeVolumeRow("VOICES", "alien calls & ambience", gs.VolumeVoices,
            v => { gs.VolumeVoices = v; ApplyMix(); }));
        cv.AddChild(MakeVolumeRow("WEAPONS", "tower shots & impacts", gs.VolumeWeapons,
            v => { gs.VolumeWeapons = v; ApplyMix(); }));

        var reset = Ui.MakeButton("RESET PROGRESS", new Vector2(380f, 72f), 30, new Color(0.95f, 0.30f, 0.25f));
        var resetHolder = new CenterContainer();
        resetHolder.AddChild(reset);
        cv.AddChild(resetHolder);

        var back = Ui.MakeButton("BACK", new Vector2(200f, 58f), 26, Ui.Dim);
        back.Pressed += () => { Sfx.Play("tap"); _settings.Visible = false; };
        var backHolder = new CenterContainer();
        backHolder.AddChild(back);
        cv.AddChild(backHolder);

        var confirm = new ConfirmationDialog();
        confirm.Title = "RESET PROGRESS";
        confirm.DialogText = "Erase ALL progress?\nSectors, coins and weapon upgrades\nwill be reset to a fresh save.";
        confirm.OkButtonText = "ERASE";
        confirm.CancelButtonText = "CANCEL";
        AddChild(confirm);

        reset.Pressed += () => { Sfx.Play("tap"); confirm.PopupCentered(); };
        confirm.Confirmed += () =>
        {
            GetNode<GameState>("/root/GameState").ResetProgress();
            _settings.Visible = false;
            Sfx.Play("shatter", -6f);
        };
    }

    /// <summary>One settings row: category label + slider + live percent readout.
    /// Dragging previews the category once with a representative sound, so the
    /// player hears exactly what the slider mutes/boosts.</summary>
    private Control MakeVolumeRow(string title, string hint, float value, Action<float> apply)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);

        var names = new VBoxContainer();
        names.CustomMinimumSize = new Vector2(250f, 0);
        names.AddChild(Ui.MakeLabel(title, 26, Ui.Cyan));
        names.AddChild(Ui.MakeLabel(hint, 18, Ui.Dim));
        row.AddChild(names);

        var slider = new HSlider
        {
            MinValue = 0f,
            MaxValue = 1f,
            Step = 0.05f,
            Value = value,
            CustomMinimumSize = new Vector2(310f, 30f),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        slider.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var grabber = new StyleBoxFlat { BgColor = Ui.Cyan };
        grabber.SetCornerRadiusAll(4);
        slider.AddThemeStyleboxOverride("grabber", grabber);
        var grabberHot = new StyleBoxFlat { BgColor = new Color(1f, 1f, 1f) };
        grabberHot.SetCornerRadiusAll(4);
        slider.AddThemeStyleboxOverride("grabber_highlight", grabberHot);
        row.AddChild(slider);

        var pct = Ui.MakeLabel($"{(int)Math.Round(value * 100f)}%", 24, Ui.Dim);
        pct.CustomMinimumSize = new Vector2(74f, 0);
        row.AddChild(pct);

        string preview = title == "VOICES" ? "chirp" : "pulse";
        slider.DragStarted += () => Sfx.Play(preview, -6f);
        slider.ValueChanged += v =>
        {
            pct.Text = $"{(int)Math.Round(v * 100.0)}%";
            apply((float)v);
        };
        return row;
    }

    public override void _Process(double delta)
    {
        ShotUtil.Tick(this, "menu");
        _time += (float)delta;
        if (!_introPlayed && _introT < 3f)
        {
            _introT += (float)delta;
            IntroAlpha(_introTitle, 0.35f, 1.25f);
            IntroAlpha(_introSub, 0.95f, 1.75f);
            IntroAlpha(_introPlay, 1.35f, 2.05f);
            IntroAlpha(_introArmory, 1.55f, 2.25f);
            IntroAlpha(_introFoot, 1.85f, 2.55f);
            IntroAlpha(_introGear, 2.05f, 2.75f);
            if (_introT >= 3f) _introPlayed = true;
        }
        QueueRedraw();
    }

    private void IntroAlpha(Control c, float t0, float t1)
    {
        if (c == null) return;
        c.Modulate = new Color(1f, 1f, 1f, Math.Clamp((_introT - t0) / (t1 - t0), 0f, 1f));
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, 1920f, 1080f), new Color(0.012f, 0.016f, 0.035f));

        for (int i = 0; i < _stars.Length; i++)
        {
            float tw = 0.3f + 0.3f * MathF.Sin(_time * 1.2f + i);
            DrawRect(new Rect2(_stars[i], new Vector2(2.5f, 2.5f)), new Color(0.75f, 0.85f, 1f, tw));
        }

        // horizon glow (smooth band stack)
        for (int i = 0; i < 22; i++)
            DrawRect(new Rect2(0, 1080f - (22 - i) * 14f, 1920f, 14f), new Color(1f, 0.45f, 0.15f, 0.007f * (i + 1)));

        // distant monoliths
        DrawColoredPolygon(new Vector2[] { new(140, 1080), new(200, 640), new(260, 620), new(330, 1080) },
            new Color(0.03f, 0.045f, 0.075f));
        DrawColoredPolygon(new Vector2[] { new(1600, 1080), new(1690, 560), new(1760, 590), new(1830, 1080) },
            new Color(0.03f, 0.045f, 0.075f));

        // the watcher: a lone silhouette on the left monolith, amber eye glowing
        Vector2 rock = new(230f, 630f);
        DrawColoredPolygon(new Vector2[]
        {
            rock + new Vector2(-150, 60), rock + new Vector2(-90, -10), rock + new Vector2(60, -24),
            rock + new Vector2(150, 60),
        }, new Color(0.01f, 0.013f, 0.025f));

        Vector2 fig = rock + new Vector2(-20f, -24f);
        Color sil = new(0.008f, 0.01f, 0.02f);
        DrawLine(fig + new Vector2(-8, 0), fig + new Vector2(-12, -52), sil, 7f);   // legs
        DrawLine(fig + new Vector2(8, 0), fig + new Vector2(4, -52), sil, 7f);
        DrawColoredPolygon(new Vector2[] {
            fig + new Vector2(-14, -50), fig + new Vector2(-10, -108), fig + new Vector2(10, -112),
            fig + new Vector2(16, -50),
        }, sil);                                                                       // torso
        DrawCircle(fig + new Vector2(2, -126), 13f, sil);                             // head
        DrawLine(fig + new Vector2(10, -96), fig + new Vector2(46, -78), sil, 5f);    // arm
        float glow = 0.6f + 0.4f * MathF.Sin(_time * 2.2f);
        DrawCircle(fig + new Vector2(8, -128), 3f, new Color(1f, 0.6f, 0.25f, glow));
        DrawCircle(fig + new Vector2(8, -128), 9f, new Color(1f, 0.6f, 0.25f, glow * 0.25f));

        // startup fade from black (first visit only)
        if (!_introPlayed)
        {
            float fade = 1f - _introT / 0.9f;
            if (fade > 0f)
                DrawRect(new Rect2(0, 0, 1920f, 1080f), new Color(0f, 0f, 0f, Math.Clamp(fade, 0f, 1f)));
        }
    }
}
