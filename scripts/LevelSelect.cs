using Godot;
using System;
using System.Collections.Generic;

namespace Xenocturne;

public partial class LevelSelect : Control
{
    private GameState _gs;
    private GridContainer _grid;
    private Label _walletLabel, _progressLabel;
    private readonly List<Button> _cells = new();

    public override void _Ready()
    {
        _gs = GetNode<GameState>("/root/GameState");
        MouseFilter = MouseFilterEnum.Pass;

        var back = Ui.MakeButton("< BACK", new Vector2(150f, 60f), 26);
        back.Position = new Vector2(30f, 26f);
        back.Pressed += () => GetTree().ChangeSceneToFile("res://scenes/Main.tscn");
        AddChild(back);

        var title = Ui.MakeLabel("SELECT SECTOR", 44, Ui.Cyan, HorizontalAlignment.Center);
        title.Position = new Vector2(0, 30f);
        title.Size = new Vector2(1920f, 60f);
        AddChild(title);

        _walletLabel = Ui.MakeLabel("", 28, Ui.Amber);
        _walletLabel.Position = new Vector2(1920f - 420f, 38f);
        _walletLabel.Size = new Vector2(390f, 40f);
        _walletLabel.HorizontalAlignment = HorizontalAlignment.Right;
        AddChild(_walletLabel);

        _progressLabel = Ui.MakeLabel("", 24, Ui.Dim);
        _progressLabel.Position = new Vector2(0, 96f);
        _progressLabel.Size = new Vector2(1920f, 36f);
        _progressLabel.HorizontalAlignment = HorizontalAlignment.Center;
        AddChild(_progressLabel);

        var scroll = new ScrollContainer
        {
            Position = new Vector2(140f, 150f),
            Size = new Vector2(1640f, 880f),
        };
        AddChild(scroll);

        _grid = new GridContainer { Columns = 10 };
        _grid.AddThemeConstantOverride("h_separation", 14);
        _grid.AddThemeConstantOverride("v_separation", 14);
        scroll.AddChild(_grid);

        Rebuild();
    }

    public override void _Process(double delta)
    {
        ShotUtil.Tick(this, "levelselect");
    }

    private void Rebuild()
    {
        foreach (Node c in _grid.GetChildren()) c.QueueFree();
        _cells.Clear();

        int completed = _gs.HighestCompleted + 1;
        int limit = _gs.UnlockedLimit;

        for (int i = 0; i < GameState.TotalLevels; i++)
        {
            int idx = i;
            var cell = new Control { CustomMinimumSize = new Vector2(140f, 92f) };
            cell.MouseFilter = MouseFilterEnum.Ignore; // clicks belong to the button inside
            var b = new Button { CustomMinimumSize = new Vector2(140f, 92f) };
            b.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            b.AddThemeFontSizeOverride("font_size", 30);
            bool unlocked = _gs.IsLevelUnlocked(idx);
            bool done = _gs.IsLevelCompleted(idx);
            bool boss = (idx + 1) % 10 == 0;

            if (done)
            {
                b.Text = boss ? $"{idx + 1}*" : $"{idx + 1}";
                ApplyStyle(b, Ui.Cyan, new Color(0.03f, 0.10f, 0.13f, 0.95f));
            }
            else if (unlocked)
            {
                b.Text = boss ? $"{idx + 1}*" : $"{idx + 1}";
                ApplyStyle(b, new Color(Ui.Dim.R, Ui.Dim.G, Ui.Dim.B, 0.8f), Ui.PanelBg);
            }
            else
            {
                b.Text = $"{idx + 1}  x";
                ApplyStyle(b, new Color(0.5f, 0.25f, 0.2f, 0.8f), new Color(0.05f, 0.03f, 0.04f, 0.9f));
                b.AddThemeColorOverride("font_color", new Color(0.55f, 0.35f, 0.3f));
            }
            if (boss) b.AddThemeColorOverride("font_color", Ui.Amber);

            b.Pressed += () => OnCellPressed(idx, unlocked);
            cell.AddChild(b);
            if (done)
            {
                var row = new StarsRow { Stars = _gs.Stars[idx], Radius = 7f, Gap = 6f };
                row.Size = new Vector2(StarsRow.Width(3, 7f, 6f), 7f * 2f);
                row.Position = new Vector2((140f - row.Size.X) * 0.5f, 92f - row.Size.Y - 8f);
                cell.AddChild(row);
            }
            _grid.AddChild(cell);
            _cells.Add(b);
        }

        int totalStars = 0;
        for (int i = 0; i < GameState.TotalLevels; i++) totalStars += _gs.Stars[i];
        _walletLabel.Text = $"ARMORY FUNDS  ◆ {_gs.Coins}";
        _progressLabel.Text = $"completed {Math.Max(0, completed)} / {GameState.TotalLevels}    |    stars {totalStars}/{GameState.TotalLevels * Balance.MaxStars}    |    free sectors: 1-{GameState.FreeLevels}    |    * leviathan sector";
    }

    private static void ApplyStyle(Button b, Color border, Color bg)
    {
        b.AddThemeStyleboxOverride("normal", Ui.Box(border, 6, 2, bg));
        b.AddThemeStyleboxOverride("hover", Ui.Box(new Color(1f, 1f, 1f), 6, 2, new Color(0.06f, 0.12f, 0.18f, 0.95f)));
        b.AddThemeStyleboxOverride("pressed", Ui.Box(border, 6, 2, new Color(0.08f, 0.16f, 0.22f, 0.95f)));
        b.AddThemeStyleboxOverride("focus", Ui.Box(border, 6, 2, bg));
    }

    private void OnCellPressed(int idx, bool unlocked)
    {
        Sfx.Play("tap");
        if (unlocked)
        {
            Game.RequestedLevelIndex = idx;
            GetTree().ChangeSceneToFile("res://scenes/Game.tscn");
            return;
        }
        // Different reasons to be locked need different explanations.
        if (_gs.IsLevelPayGated(idx)) ShowStoreDialog(idx);
        else ShowSequenceDialog(idx);
    }

    private Panel _seqDialog;

    private void ShowSequenceDialog(int idx)
    {
        if (_seqDialog != null && IsInstanceValid(_seqDialog)) _seqDialog.QueueFree();

        _seqDialog = new Panel();
        _seqDialog.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Dim, 10, 2));
        _seqDialog.Size = new Vector2(660f, 250f);
        _seqDialog.Position = (new Vector2(1920f, 1080f) - _seqDialog.Size) * 0.5f;
        AddChild(_seqDialog);

        var box = new VBoxContainer();
        box.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        box.OffsetLeft = 30; box.OffsetTop = 26; box.OffsetRight = -30; box.OffsetBottom = -26;
        box.AddThemeConstantOverride("separation", 18);
        _seqDialog.AddChild(box);

        box.AddChild(Ui.MakeLabel($"SECTOR {idx + 1} IS LOCKED", 36, Ui.Cyan, HorizontalAlignment.Center));
        box.AddChild(Ui.MakeLabel(
            $"Routes open one by one: clear sector {idx} first.",
            24, Ui.Dim, HorizontalAlignment.Center));

        var row = new HBoxContainer();
        row.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddChild(row);
        var close = Ui.MakeButton("CLOSE", new Vector2(160f, 64f), 26);
        close.Pressed += () => { _seqDialog.QueueFree(); _seqDialog = null; Sfx.Play("tap"); };
        row.AddChild(close);
    }

    private Panel _storeDialog;

    private void ShowStoreDialog(int idx)
    {
        if (_storeDialog != null && IsInstanceValid(_storeDialog)) _storeDialog.QueueFree();

        _storeDialog = new Panel();
        _storeDialog.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Amber, 10, 2));
        _storeDialog.Size = new Vector2(760f, 330f);
        _storeDialog.Position = (new Vector2(1920f, 1080f) - _storeDialog.Size) * 0.5f;
        AddChild(_storeDialog);

        var box = new VBoxContainer();
        box.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        box.OffsetLeft = 30; box.OffsetTop = 26; box.OffsetRight = -30; box.OffsetBottom = -26;
        box.AddThemeConstantOverride("separation", 16);
        _storeDialog.AddChild(box);

        box.AddChild(Ui.MakeLabel($"SECTOR {idx + 1} IS LOCKED", 36, Ui.Amber, HorizontalAlignment.Center));
        box.AddChild(Ui.MakeLabel(
            $"Unlock the next {GameState.PackSize} sectors with a one-time purchase.\n" +
            $"You currently own {_gs.PacksOwned} pack(s).",
            24, Ui.Dim, HorizontalAlignment.Center));

        var row = new HBoxContainer();
        row.Alignment = BoxContainer.AlignmentMode.Center;
        row.AddThemeConstantOverride("separation", 16);
        box.AddChild(row);

        var buy = Ui.MakeButton($"UNLOCK {GameState.PackSize} SECTORS", new Vector2(0, 70f), 26, Ui.Amber);
        buy.Pressed += () =>
        {
            Monetization.RequestUnlockPack(ok =>
            {
                CallDeferred(nameof(ApplyPurchase), ok);
            });
        };
        row.AddChild(buy);

        var close = Ui.MakeButton("CLOSE", new Vector2(160f, 70f), 26);
        close.Pressed += () => { _storeDialog.QueueFree(); _storeDialog = null; Sfx.Play("tap"); };
        row.AddChild(close);
    }

    private void ApplyPurchase(bool ok)
    {
        if (ok)
        {
            _gs.PurchasePack();
            Sfx.Play("win", -6f);
        }
        else
        {
            Sfx.Play("deny", -4f);
        }
        if (_storeDialog != null && IsInstanceValid(_storeDialog)) { _storeDialog.QueueFree(); _storeDialog = null; }
        Rebuild();
    }
}
