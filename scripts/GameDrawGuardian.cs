using Godot;
using System;

namespace Xenocturne;

/// <summary>
/// The one you are saving: a lone silhouette standing at the route's end,
/// waving for help. Sways gently while calm; as enemies close in the halo
/// shifts cyan -> amber -> red, the sway quickens and the body flinches on
/// every leak. On victory the figure raises both arms. Same procedural
/// silhouette logic as the rest of the game — zero texture assets.
/// </summary>
public partial class Game : Node2D
{
    private void DrawGuardian()
    {
        // Stand just inside the screen edge where the route ends.
        Vector2 exit = LevelGenerator.PointAt(_level, _level.Length - 40f);
        Vector2 pos = new(
            Math.Clamp(exit.X, 90f, LevelGenerator.ViewW - 90f),
            Math.Clamp(exit.Y, LevelGenerator.FieldTop + 60f, LevelGenerator.FieldBottom + 40f));

        // Threat level: closest enemy's remaining distance to the end.
        float closest = float.MaxValue;
        for (int i = 0; i < _enemyHigh; i++)
        {
            ref Enemy e = ref _enemies[i];
            if (!e.Active || e.S < 0f) continue;
            closest = Math.Min(closest, _level.LengthAt(e.PathIdx) - e.S);
        }
        float threat = closest < float.MaxValue ? Math.Clamp(1f - closest / 500f, 0f, 1f) : 0f;
        bool won = _finished && _lives > 0;
        float panic = won ? 0f : Math.Max(threat, _leakFlash);

        // Face the incoming swarm (opposite of route travel direction).
        Vector2 dir = LevelGenerator.DirectionAt(_level, _level.Length - 40f);
        float face = dir.X >= 0f ? -1f : 1f;

        float sway = MathF.Sin(_time * (2f + panic * 6f)) * (2f + panic * 5f);
        float jump = _leakFlash * 10f;
        Vector2 o = pos + new Vector2(sway * 0.4f, -jump);
        Color halo = new Color(0.35f, 0.85f, 1f).Lerp(new Color(1f, 0.35f, 0.25f), panic);
        if (won) halo = new Color(0.45f, 1f, 0.65f);
        float pulse = 0.6f + 0.4f * MathF.Sin(_time * (2.2f + panic * 5f));

        // protective halo + ground ring + faint signal beacon
        DrawCircle(o + new Vector2(0, -30), 36f + panic * 8f, new Color(halo.R, halo.G, halo.B, 0.06f + 0.05f * pulse + (won ? 0.06f : 0f)));
        DrawCircle(o + new Vector2(0, -30), 21f, new Color(halo.R, halo.G, halo.B, 0.10f + 0.08f * pulse));
        DrawCircle(new Vector2(pos.X, pos.Y + 4f), 16f, new Color(halo.R, halo.G, halo.B, 0.12f));
        DrawLine(o + new Vector2(0, -74), o + new Vector2(0, -150), new Color(halo.R, halo.G, halo.B, 0.05f + 0.03f * pulse), 6f);

        // silhouette body (same construction language as the menu watcher)
        Color sil = new(0.01f, 0.013f, 0.028f);
        DrawLine(o + new Vector2(-6, 0), o + new Vector2(-8, -26), sil, 5f);  // legs
        DrawLine(o + new Vector2(6, 0), o + new Vector2(8, -26), sil, 5f);
        DrawColoredPolygon(new Vector2[]
        {
            o + new Vector2(-10, -24), o + new Vector2(-7, -52), o + new Vector2(7, -54), o + new Vector2(10, -24),
        }, sil);                                                               // torso
        DrawCircle(o + new Vector2(0, -62), 9f, sil);                          // head

        if (won)
        {
            // both arms raised in triumph
            DrawLine(o + new Vector2(8, -46), o + new Vector2(20, -66), sil, 4f);
            DrawLine(o + new Vector2(-8, -46), o + new Vector2(-20, -66), sil, 4f);
        }
        else
        {
            // waving arm toward the swarm + other arm held close
            float wave = MathF.Sin(_time * (4f + panic * 8f)) * (0.5f + panic * 0.5f);
            DrawLine(o + new Vector2(face * 8, -44), o + new Vector2(face * (20 + wave * 5), -58 - panic * 6), sil, 4f);
            DrawLine(o + new Vector2(-face * 8, -42), o + new Vector2(-face * 14, -34), sil, 4f);
        }
        // eye glow facing the threat
        DrawCircle(o + new Vector2(face * 4, -63), 2.2f, new Color(halo.R, halo.G, halo.B, 0.85f));
        DrawCircle(o + new Vector2(face * 4, -63), 6f, new Color(halo.R, halo.G, halo.B, 0.25f));
    }
}