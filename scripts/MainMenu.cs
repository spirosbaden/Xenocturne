using Godot;
using System;

namespace Xenocturne;

public partial class MainMenu : Node2D
{
    private float _time;
    private Vector2[] _stars;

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
        box.AddChild(title);

        var sub = Ui.MakeLabel("a vector-silhouette tower defense", 30, Ui.Dim, HorizontalAlignment.Center);
        box.AddChild(sub);

        var spacer = new Control { CustomMinimumSize = new Vector2(0, 40) };
        box.AddChild(spacer);

        var play = Ui.MakeButton("PLAY", new Vector2(360f, 86f), 40);
        play.Pressed += () => { Sfx.Play("tap"); GetTree().ChangeSceneToFile("res://scenes/LevelSelect.tscn"); };
        var playHolder = new CenterContainer();
        playHolder.AddChild(play);
        box.AddChild(playHolder);

        var armory = Ui.MakeButton("ARMORY", new Vector2(360f, 86f), 40, Ui.Amber);
        armory.Pressed += () => { Sfx.Play("tap"); GetTree().ChangeSceneToFile("res://scenes/Armory.tscn"); };
        var armoryHolder = new CenterContainer();
        armoryHolder.AddChild(armory);
        box.AddChild(armoryHolder);

        var foot = Ui.MakeLabel("first 50 sectors are free — unlock more from the store", 22,
            new Color(Ui.Dim.R, Ui.Dim.G, Ui.Dim.B, 0.6f), HorizontalAlignment.Center);
        box.AddChild(foot);
    }

    public override void _Process(double delta)
    {
        ShotUtil.Tick(this, "menu");
        _time += (float)delta;
        QueueRedraw();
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
    }
}
