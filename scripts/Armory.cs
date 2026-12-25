using Godot;
using System;

namespace Xenocturne;

/// <summary>Animated silhouette icon for the armory rows.</summary>
public partial class IconControl : Control
{
    private TowerKind _kind;
    private int _level;
    private float _t;

    public IconControl(TowerKind kind, int level)
    {
        _kind = kind;
        _level = level;
        CustomMinimumSize = new Vector2(110f, 100f);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        TowerBar.DrawTowerIcon(this, new Vector2(55f, 50f), _kind, TowerBar.TowerAccent(_kind), 1f, _t, _level);
    }
}

public partial class Armory : Control
{
    private GameState _gs;
    private Label _walletLabel;
    private VBoxContainer _rows;

    public override void _Ready()
    {
        _gs = GetNode<GameState>("/root/GameState");

        var back = Ui.MakeButton("< BACK", new Vector2(150f, 60f), 26);
        back.Position = new Vector2(30f, 26f);
        back.Pressed += () => GetTree().ChangeSceneToFile("res://scenes/Main.tscn");
        AddChild(back);

        var title = Ui.MakeLabel("ARMORY", 44, Ui.Amber, HorizontalAlignment.Center);
        title.Position = new Vector2(0, 30f);
        title.Size = new Vector2(1920f, 60f);
        AddChild(title);

        _walletLabel = Ui.MakeLabel("", 28, Ui.Cyan);
        _walletLabel.Position = new Vector2(1920f - 420f, 38f);
        _walletLabel.Size = new Vector2(390f, 40f);
        _walletLabel.HorizontalAlignment = HorizontalAlignment.Right;
        AddChild(_walletLabel);

        var scroll = new ScrollContainer { Position = new Vector2(160f, 120f), Size = new Vector2(1600f, 920f) };
        AddChild(scroll);

        _rows = new VBoxContainer();
        _rows.AddThemeConstantOverride("separation", 16);
        _rows.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        scroll.AddChild(_rows);

        for (int i = 0; i < (int)TowerKind.Count; i++)
            _rows.AddChild(BuildRow((TowerKind)i));

        UpdateWallet();
    }

    public override void _Process(double delta)
    {
        ShotUtil.Tick(this, "armory");
    }

    private Control BuildRow(TowerKind kind)
    {
        var panel = new Panel();
        panel.CustomMinimumSize = new Vector2(0, 132f);
        panel.AddThemeStyleboxOverride("panel", Ui.Box(new Color(TowerBar.TowerAccent(kind).R,
            TowerBar.TowerAccent(kind).G, TowerBar.TowerAccent(kind).B, 0.35f), 8, 2));

        var row = new HBoxContainer();
        row.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        row.OffsetLeft = 20; row.OffsetTop = 12; row.OffsetRight = -20; row.OffsetBottom = -12;
        row.AddThemeConstantOverride("separation", 22);
        panel.AddChild(row);

        int aLvl = _gs.ArmoryLevel[(int)kind];
        row.AddChild(new IconControl(kind, aLvl));

        var info = new VBoxContainer();
        info.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        info.AddThemeConstantOverride("separation", 6);
        row.AddChild(info);

        var name = Ui.MakeLabel($"{Balance.TowerName(kind)}   —   ARMORY Lv {aLvl}/{Balance.MaxArmoryLevel}   (+{aLvl * 20}% power)", 30, TowerBar.TowerAccent(kind));
        name.Name = "NameLabel";
        info.AddChild(name);

        var desc = Ui.MakeLabel(Balance.TowerDesc(kind), 22, Ui.Dim);
        desc.AutowrapMode = TextServer.AutowrapMode.Word;
        desc.CustomMinimumSize = new Vector2(900f, 0);
        info.AddChild(desc);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 10);
        row.AddChild(col);

        string btnText = aLvl >= Balance.MaxArmoryLevel ? "MAX LEVEL" : $"UPGRADE  ◆ {_gs.UpgradeCost(kind)}";
        var up = Ui.MakeButton(btnText, new Vector2(280f, 64f), 26, Ui.Amber);
        up.Disabled = aLvl >= Balance.MaxArmoryLevel;
        up.Pressed += () =>
        {
            if (_gs.TryUpgrade(kind))
            {
                Sfx.Play("place", -2f, 1.2f);
                RefreshAll();
            }
            else Sfx.Play("deny", -4f);
        };
        col.AddChild(up);

        return panel;
    }

    private void UpdateWallet()
    {
        _walletLabel.Text = $"◆ {_gs.Coins}";
    }

    private void RefreshAll()
    {
        foreach (Node c in _rows.GetChildren()) c.QueueFree();
        for (int i = 0; i < (int)TowerKind.Count; i++)
            _rows.AddChild(BuildRow((TowerKind)i));
        UpdateWallet();
    }
}
