using Godot;

namespace Xenocturne;

/// <summary>
/// Dev helper: set XENO_SHOT=1 and run a scene; after 90 frames (or the
/// XENO_SHOTFRAME override) it saves a viewport screenshot to
/// user://shot_&lt;name&gt;.png and quits.
/// Used to visually verify rendering headlessly-from-window.
/// </summary>
public static class ShotUtil
{
    public static bool Enabled => System.Environment.GetEnvironmentVariable("XENO_SHOT") == "1";
    private static int _frame;
    private static string _name = "scene";
    private static int _targetFrame = 90;

    public static void Tick(Node n, string name)
    {
        if (!Enabled) return;
        if (_name != name)
        {
            _name = name;
            _frame = 0;
            // XENO_SHOTFRAME lets dev pick the capture moment (default 90),
            // e.g. to land mid-wave instead of between waves.
            if (int.TryParse(System.Environment.GetEnvironmentVariable("XENO_SHOTFRAME"), out int f) && f > 0)
                _targetFrame = f;
        }
        _frame++;
        if (_frame == _targetFrame)
        {
            var tex = n.GetViewport().GetTexture();
            if (tex != null)
            {
                var img = tex.GetImage();
                string path = $"user://shot_{name}.png";
                img.SavePng(path);
                GD.Print($"[SHOT] saved {ProjectSettings.GlobalizePath(path)}");
            }
            n.GetTree().Quit();
        }
    }
}
