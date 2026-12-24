namespace Xenocturne;

// The Game class is split across partial files:
//   Game.Core.cs      - state, pools, wave flow, process loop
//   Game.Combat.cs    - enemies, towers, shots, damage
//   Game.InputUi.cs   - input, HUD, overlays
//   GameDraw.cs       - background, path, effects rendering
//   GameDrawUnits.cs  - towers, enemies, projectiles rendering
public partial class Game : Godot.Node2D
{
}
