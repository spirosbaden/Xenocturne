using Godot;
using System;

namespace Xenocturne;

public static class Ui
{
    public static readonly Color Cyan = new(0.30f, 0.91f, 1.00f);
    public static readonly Color Amber = new(1.00f, 0.54f, 0.24f);
    public static readonly Color Dim = new(0.55f, 0.62f, 0.70f);
    public static readonly Color PanelBg = new(0.02f, 0.04f, 0.08f, 0.94f);
    public static readonly Color Bg = new(0.012f, 0.016f, 0.035f);

    public static StyleBoxFlat Box(Color border, float radius = 6f, float borderWidth = 2f, Color? bg = null)
    {
        var sb = new StyleBoxFlat
        {
            BgColor = bg ?? new Color(PanelBg.R, PanelBg.G, PanelBg.B, 0.92f),
            BorderColor = border,
        };
        sb.SetCornerRadiusAll((int)radius);
        sb.SetBorderWidthAll((int)borderWidth);
        sb.SetContentMarginAll(12);
        return sb;
    }

    public static Button MakeButton(string text, Vector2 size, int fontSize = 30, Color? accent = null)
    {
        var b = new Button
        {
            Text = text,
            CustomMinimumSize = size,
        };
        b.AddThemeFontSizeOverride("font_size", fontSize);
        b.AddThemeColorOverride("font_color", accent ?? Cyan);
        b.AddThemeColorOverride("font_hover_color", new Color(1f, 1f, 1f));
        b.AddThemeColorOverride("font_pressed_color", new Color(1f, 1f, 1f));
        b.AddThemeColorOverride("font_focus_color", new Color(1f, 1f, 1f));
        b.AddThemeStyleboxOverride("normal", Box(accent ?? Cyan));
        b.AddThemeStyleboxOverride("hover", Box(new Color(1f, 1f, 1f), bg: new Color(0.05f, 0.10f, 0.16f, 0.95f)));
        b.AddThemeStyleboxOverride("pressed", Box(accent ?? Cyan, bg: new Color(0.08f, 0.16f, 0.22f, 0.95f)));
        b.AddThemeStyleboxOverride("focus", Box(accent ?? Cyan));
        return b;
    }

    public static Label MakeLabel(string text, int fontSize, Color color,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", fontSize);
        l.AddThemeColorOverride("font_color", color);
        l.HorizontalAlignment = align;
        return l;
    }
}

/// <summary>
/// Bottom strip with the six weapon slots. Touch-friendly, zero textures.
/// </summary>
public partial class TowerBar : Control
{
    private Game _game;
    private const float SlotW = 170f;
    private const float SlotH = 118f;
    private const float Gap = 22f;

    public Func<int, bool> CanAfford;
    public Action<int> OnPick;

    public override void _Ready()
    {
        Size = new Vector2(1920f, 150f);
        Position = new Vector2(0f, 926f);
        // Pure visuals: all click handling lives in Game.HandleTap (_UnhandledInput),
        // which receives viewport-space coordinates and works identically for
        // mouse, emulated touch and real touch.
        MouseFilter = MouseFilterEnum.Ignore;
    }

    private static Vector2 SlotCenter(int i)
    {
        float totalW = 6 * SlotW + 5 * Gap;
        float x0 = (1920f - totalW) * 0.5f;
        return new Vector2(x0 + i * (SlotW + Gap) + SlotW * 0.5f, 150f * 0.5f);
    }

    public override void _Draw()
    {
        int selected = _game != null ? _game.SelectedKindPublic : -1;
        for (int i = 0; i < 6; i++)
        {
            var kind = (TowerKind)i;
            Vector2 c = SlotCenter(i);
            var rect = new Rect2(c - new Vector2(SlotW, SlotH) * 0.5f, new Vector2(SlotW, SlotH));
            bool afford = CanAfford == null || CanAfford(i);
            Color accent = TowerAccent(kind);
            float alpha = afford ? 1f : 0.35f;

            DrawRect(rect, new Color(Ui.PanelBg.R, Ui.PanelBg.G, Ui.PanelBg.B, 0.9f * alpha));
            DrawRect(rect, accent * (selected == i ? 0.95f : 0.35f) * alpha, false, selected == i ? 3f : 1.5f);

            DrawTowerIcon(this, c + new Vector2(0, -14), kind, accent, alpha, 0f);
            TowerBar_DrawIconText(c + new Vector2(0, 34), Balance.BuildCost[i].ToString(),
                afford ? Ui.Dim : accent * 0.5f, alpha);
        }
    }

    private void TowerBar_DrawIconText(Vector2 pos, string text, Color color, float alpha)
    {
        DrawString(ThemeDB.FallbackFont, pos, text, HorizontalAlignment.Center, -1f, 24,
            new Color(color.R, color.G, color.B, color.A * alpha));
    }

    public static Color TowerAccent(TowerKind kind) => kind switch
    {
        TowerKind.PulsePillar => new Color(0.30f, 0.91f, 1.00f),
        TowerKind.BeamCrystal => new Color(0.72f, 0.84f, 1.00f),
        TowerKind.Marksman => new Color(1.00f, 0.60f, 0.27f),
        TowerKind.StasisPod => new Color(0.30f, 0.95f, 0.78f),
        TowerKind.PlasmaMortar => new Color(1.00f, 0.42f, 0.24f),
        TowerKind.ResonanceSpire => new Color(1.00f, 0.84f, 0.42f),
        _ => Ui.Cyan,
    };

    /// <summary>Compact silhouette icon used by the bar and the armory.</summary>
    public static void DrawTowerIcon(CanvasItem ci, Vector2 c, TowerKind kind, Color accent, float alpha, float anim, int level = 0)
    {
        Color sil = new(0.02f, 0.03f, 0.06f, alpha);

        void Fill(Vector2[] pts) => ci.DrawColoredPolygon(pts, sil);

        void Outline(Vector2[] pts)
        {
            var closed = new Vector2[pts.Length + 1];
            System.Array.Copy(pts, closed, pts.Length);
            closed[^1] = pts[0];
            ci.DrawPolyline(closed, new Color(accent.R, accent.G, accent.B, 0.40f * alpha), 1.5f);
        }

        switch (kind)
        {
            case TowerKind.PulsePillar:
            {
                var pts = new Vector2[] {
                    c + new Vector2(-11, 34), c + new Vector2(-8, -26), c + new Vector2(0, -36),
                    c + new Vector2(8, -26), c + new Vector2(11, 34) };
                Fill(pts); Outline(pts);
                ci.DrawLine(c + new Vector2(0, -30), c + new Vector2(0, 20), accent * (0.5f + 0.5f * MathF.Sin(anim * 4f)) * alpha, 3f);
                ci.DrawCircle(c + new Vector2(0, -36), 5f + 2f * MathF.Sin(anim * 6f), accent * alpha);
                break;
            }
            case TowerKind.BeamCrystal:
            {
                var pts = new Vector2[] {
                    c + new Vector2(0, -40), c + new Vector2(16, 26), c + new Vector2(-14, 30) };
                Fill(pts); Outline(pts);
                var shard = new Vector2[] { c + new Vector2(-16, 30), c + new Vector2(-22, 2), c + new Vector2(-8, 28) };
                Fill(shard); Outline(shard);
                ci.DrawCircle(c + new Vector2(0, -6), 6f + 3f * MathF.Sin(anim * 3f), new Color(0.85f, 0.93f, 1f) * alpha);
                break;
            }
            case TowerKind.Marksman:
            {
                var rock = new Vector2[] {
                    c + new Vector2(-26, 34), c + new Vector2(-12, 16), c + new Vector2(10, 18), c + new Vector2(26, 34) };
                Fill(rock); Outline(rock);
                ci.DrawLine(c + new Vector2(0, 18), c + new Vector2(0, -12), sil, 6f);
                ci.DrawCircle(c + new Vector2(0, -20), 7f, sil);
                ci.DrawLine(c + new Vector2(0, -8), c + new Vector2(20, -16), sil, 3.5f);
                ci.DrawCircle(c + new Vector2(2, -21), 2f, accent * alpha);
                break;
            }
            case TowerKind.StasisPod:
            {
                var pts = new Vector2[6];
                for (int i = 0; i < 6; i++)
                {
                    float a = MathF.Tau * i / 6f + 0.5f;
                    pts[i] = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 24f * new Vector2(1f, 0.6f);
                }
                Fill(pts); Outline(pts);
                float r = 10f + 8f * MathF.Sin(anim * 2.5f);
                ci.DrawArc(c, 18f + r, 0, MathF.Tau, 24, accent * (0.6f - 0.4f * MathF.Abs(MathF.Sin(anim * 2.5f))) * alpha, 2f);
                break;
            }
            case TowerKind.PlasmaMortar:
            {
                var pts = new Vector2[] {
                    c + new Vector2(-20, 32), c + new Vector2(-14, 8), c + new Vector2(14, 8), c + new Vector2(20, 32) };
                Fill(pts); Outline(pts);
                ci.DrawLine(c + new Vector2(0, 12), c + new Vector2(16, -22), sil, 9f);
                ci.DrawCircle(c + new Vector2(17, -24), 5f + 2f * MathF.Sin(anim * 5f), accent * alpha);
                break;
            }
            case TowerKind.ResonanceSpire:
            {
                var pts = new Vector2[] {
                    c + new Vector2(-7, 34), c + new Vector2(-4, -34), c + new Vector2(4, -34), c + new Vector2(7, 34) };
                Fill(pts); Outline(pts);
                ci.DrawLine(c + new Vector2(0, -30), c + new Vector2(0, 26), accent * (0.4f + 0.4f * MathF.Sin(anim * 2f)) * alpha, 2f);
                ci.DrawCircle(c + new Vector2(0, -36), 4f, accent * alpha);
                break;
            }
        }

        // Armory ornaments: slight silhouette variations per persistent level.
        if (level >= 1)
        {
            ci.DrawLine(c + new Vector2(-13f, 26f), c + new Vector2(-20f, 18f), accent * (0.8f * alpha), 2f);
            ci.DrawLine(c + new Vector2(13f, 26f), c + new Vector2(20f, 18f), accent * (0.8f * alpha), 2f);
        }
        if (level >= 2)
            ci.DrawCircle(c + new Vector2(0f, -46f), 3f, accent * alpha);
        if (level >= 3)
            ci.DrawArc(c + new Vector2(0f, -30f), 24f, 0f, MathF.Tau, 32, new Color(accent.R, accent.G, accent.B, 0.45f * alpha), 1f);
        if (level >= 4)
        {
            ci.DrawLine(c + new Vector2(-9f, -6f), c + new Vector2(-17f, -14f), accent * (0.7f * alpha), 1.5f);
            ci.DrawLine(c + new Vector2(9f, -6f), c + new Vector2(17f, -14f), accent * (0.7f * alpha), 1.5f);
        }
        if (level >= 5)
        {
            ci.DrawCircle(c + new Vector2(-7f, -50f), 1.6f, accent * alpha);
            ci.DrawCircle(c + new Vector2(0f, -54f), 1.6f, accent * alpha);
            ci.DrawCircle(c + new Vector2(7f, -50f), 1.6f, accent * alpha);
        }
    }

    /// <summary>Slot rect in viewport (canvas) coordinates, for click handling in Game.</summary>
    public static Rect2 SlotRectViewport(int i)
    {
        Vector2 c = SlotCenter(i);
        return new Rect2(new Vector2(c.X - SlotW * 0.5f, 926f + c.Y - SlotH * 0.5f), new Vector2(SlotW, SlotH));
    }

    public void Bind(Game game)
    {
        _game = game;
        CanAfford = i => game.FieldCoinsPublic >= Balance.BuildCost[i];
        OnPick = i => game.ToggleKindSelection(i);
    }
}

/// <summary>
/// Row of procedural rating stars: earned stars filled, the rest outlines.
/// Purely decorative — ignores mouse so it never blocks the control beneath.
/// </summary>
public partial class StarsRow : Control
{
    public int Stars;
    public int Max = 3;
    public float Radius = 9f;
    public float Gap = 8f;
    public Color Earned = Ui.Amber;
    public Color Empty = new(0.38f, 0.44f, 0.50f, 0.85f);

    public static float Width(int count, float radius, float gap) =>
        count * radius * 2f + (count - 1) * gap;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(Width(Max, Radius, Gap), Radius * 2f);
    }

    public override void _Draw()
    {
        float x = (Size.X - Width(Max, Radius, Gap)) * 0.5f + Radius;
        for (int i = 0; i < Max; i++)
        {
            bool earned = i < Stars;
            DrawStar(this, new Vector2(x, Size.Y * 0.5f), Radius, earned ? Earned : Empty, earned);
            x += Radius * 2f + Gap;
        }
    }

    /// <summary>Five-point star: filled polygon plus outline (thin when filled, bolder when empty).</summary>
    public static void DrawStar(CanvasItem ci, Vector2 c, float r, Color col, bool fill)
    {
        var pts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = -MathF.PI * 0.5f + i * MathF.PI / 5f;
            float rr = (i & 1) == 0 ? r : r * 0.45f;
            pts[i] = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * rr;
        }
        if (fill) ci.DrawColoredPolygon(pts, col);
        var closed = new Vector2[11];
        Array.Copy(pts, closed, 10);
        closed[10] = pts[0];
        ci.DrawPolyline(closed, col, fill ? 1f : 1.6f);
    }
}
