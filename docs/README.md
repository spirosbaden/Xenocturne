# XENOCTURNE

A tower defense game for Android/iOS built with **Godot 4.7.2 (C#)**.
Visuals inspired by Another World: black silhouettes, geometric light lines,
deep bass sound design. Everything is procedural — zero art/audio asset files,
zero rights concerns.

## Features

- **150+ tracks**, procedurally generated with seeded RNG (track N is always the same).
- First **50 tracks free**; beyond that a one-time purchase unlocks the next 25
  (IAP stub ready for Google Play / Apple Store — see `scripts/Monetization.cs`).
- Adding more tracks later: just raise `GameState.TotalLevels`.
- **6 towers** inspired by Another World:
  1. **Aegis Pillar** (Barrier/Pulse Emitter) — fast pulse shots + light barriers
     that halt enemies on the path until they shatter.
  2. **Resonance Crystal** (Overcharged Beam) — slow charge, then a piercing laser line.
  3. **Silent Watcher** (Silhouette Marksman) — huge range, precise lethal plasma bolts.
  4. **Stasis Node** (Stasis/Gravity Pod) — wireframe waves that slow enemies.
  5. **Plasma Lobber** (Plasma Mortar) — lobs plasma spheres that leave burning light pools.
  6. **Resonance Spire** (Resonance Spire) — no attack; links nearby pillars with light
     lines and boosts their charge rate.
- **Growing enemy roster — 16 species**: it opens with Swarm, Stalkers, Flyers, Tanks
  and the Leviathan boss (every 10th track); Bulwark (armored), Wraith (regenerating)
  and Splitter join at sectors 13/25/37. From sector 20 on, **a new species joins every
  10 sectors**: Zephyr (20, fast flyer), Mender (30, heals allies), Phasehound (40,
  phases out and dashes), Golem (50, colossus), Broodmother (60, bursts into progeny),
  Shade (70, evasion), Overlord (80, speed/regen aura), Titan (90, apex walker).
  Adding a species = extend the `EnemyKind` enum, the `Balance` tables and the
  milestone rows in `KindAvailable`.
- **Economy / Armory**: coins collected during battle convert to armory funds at the end.
  The Armory buys *permanent* power levels per weapon (up to 5, +20% each) that also
  slightly reshape its silhouette; in-run upgrades are coin-funded and a separate axis,
  always pricing from the base tier (first upgrade = 80 for the basic tower).
- **Star rating per sector**: full lives at victory = 3 stars, half or more left = 2,
  any survival = 1; the best rating is stored in the save and drawn under each
  completed sector cell.
- **Difficulty**: gentle curve, rising gradually track by track; boss tracks every 10.
- **Twin-rift sectors**: every 5th sector from sector 8 on (8, 13, 18, …) opens a
  **second enemy source** that weaves across the field and merges into the main
  trunk — two portals, one guardian. Towers covering a single lane get flanked,
  so placement has to think in two directions; wave budgets get a small nudge up.
- **Combo & perfect-wave purse**: consecutive kills inside a 3.2s window stack a
  coin multiplier (up to +100% at ×40, banner at each milestone); a leak breaks
  the chain. Clearing a wave with zero leaks pays a perfect-wave bonus.
- **Champions**: from sector 15 one spawn per wave can roll elite — swift /
  juggernaut / hoarder affix with a pulsing ring and a 2.2-4x purse.
- **Audio**: fully synthesized at runtime (`scripts/Sfx.cs`) — bass hums, laser snaps,
  ambient drone plus **alien echoes**: distant warbling calls with decaying tails,
  deep moans, chirps and leak shrieks. Random ambient calls fire every 7-16s;
  wave starts answer with an echo, leaks shriek, and the Leviathan arrives to a moan.
  No explosion noises. Sounds are routed to two audio buses — **Voices** (alien calls,
  ambient drone) and **Weapons** (tower shots, impacts, kill ticks) — with independent
  0-100% sliders in the main-menu SETTINGS; both volumes persist in the save.
  UI taps/coins and win/lose stingers stay on Master.
- **No UI on towers**: charge/upgrade level is shown via glow color/size only.
- **Startup**: engine-level boot splash (`splash.png`, shown while the engine
  initializes) plus a one-time cinematic menu fade-in (black → stars → title →
  subtitle → buttons). Re-entering the menu (armory / level select) skips it.

## Requirements

Everything below lives at **per-machine paths** — the `<...>` placeholders stand for
whatever the current computer uses (examples from a verified setup in parentheses):

- Godot **4.7.2 (.NET edition)** — `<godot console exe>`,
  e.g. `E:\Tools\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe`
- Godot **export templates** 4.7.2 mono (see `docs/EXPORT.md`)
- .NET SDK 9 or newer
- Android SDK + JDK 17+ for APK exports (see `docs/EXPORT.md`)
- the project folder itself — `<project>`, e.g. `E:\Sources\Xenocturne`

## Run on Windows

1. Open Godot 4.7.2 (.NET) → **Import** → pick the project folder.
2. Press **F5** to play.
3. Or from a shell:

```powershell
& "<godot console exe>" --path <project>
```

## Compile

```powershell
cd <project>
dotnet build
```

The Godot editor also builds automatically when the project is open.

## Headless tests

```powershell
# validate all 160 generated tracks (paths, spots, waves, bosses, determinism)
& "<godot console exe>" --headless --path . -s res://tools/SmokeTest.cs

# scan path + scenery polygons for earcut-invalid geometry (NaN / bow-ties)
& "<godot console exe>" --headless --path . -s res://tools/PathCheck.cs

# autoplay: real gameplay with 9 debug towers (XENO_LEVEL is 1-based)
$env:XENO_AUTOPLAY="1"; $env:XENO_LEVEL="25"
& "<godot console exe>" --headless --path . res://scenes/Game.tscn --quit-after 20000
Remove-Item Env:\XENO_AUTOPLAY; Remove-Item Env:\XENO_LEVEL
```

## Testing on Windows via emulator / BlueStacks

- Export an APK (see `docs/EXPORT.md`) and install it in **BlueStacks**
  (drag & drop / Install APK) or in the Android Emulator (Device Manager).
- For fast iteration, run native on Windows (F5). Keyboard controls:
  `1-6` pick tower, `Space` summon next wave, `F` speed, `Esc` pause.

## Code layout

```
scripts/
  GameState.cs       autoload: coins, armory, progress, IAP packs, volume mix, save (user://)
  TowerData.cs       BALANCE TABLES — every tunable number lives here
  LevelGenerator.cs  seeded procedural paths / build spots / waves
  Monetization.cs    IAP stub (DebugBypass=true during development)
  Sfx.cs             procedural audio synth + Voices/Weapons bus routing
  Game.Core.cs       state, pools, wave flow (partial Game)
  Game.Combat.cs     enemies / towers / shots / damage (partial Game)
  Game.InputUi.cs    input, HUD, overlays (partial Game)
  GameDraw.cs        background / path / FX rendering (partial Game)
  GameDrawUnits.cs   towers / enemies / projectiles rendering (partial Game)
  Ui.cs              button/label helpers + TowerBar
  MainMenu.cs / LevelSelect.cs / Armory.cs
tools/
  SmokeTest.cs       headless validation
  PathCheck.cs       polygon sanity scan for path/scenery geometry
scenes/              Main / LevelSelect / Armory / Game
```

## Performance notes

- **Object pooling**: enemies, shots and sparks are struct arrays with free-lists —
  zero allocations in the gameplay loop.
- **Batched drawing**: everything is drawn inside a few `_Draw()` calls (one layer
  per category) instead of hundreds of Node2D instances — stays at 60+ FPS even on
  budget phones.
- If you ever push 500+ simultaneous enemies, the next step is a MultiMeshInstance2D
  for Swarms; the data is already in flat struct arrays, ready for it.

## Balance tuning

Everything lives in `scripts/TowerData.cs` (class `Balance`):

- `HpScale`, `SpeedScale`, `WaveBudget`, `WaveCount` — difficulty curves.
- `BuildCost` / `Range` / `Damage` / `Rate` per tower and per tier.
- `EnemyHp` / `EnemySpeed` / `EnemyLeak` / `EnemyArmor` / `EnemyRadius` / `WaveUnitCost`
  per enemy type (column order = `EnemyKind`); kill coins are computed from threat via
  `Balance.RewardFor` (hp / armor / leak / speed + mechanic bonuses, scaled by
  `RewardScale`). New-species mechanics live in the `MenderHeal*`, `Phasehound*`,
  `ShadeEvadeChance`, `Overlord*`, `BroodCount` constants.
- **Adaptive economy**: `LevelGenerator.ComputeEconomy` models a solid run's spend
  (coverage towers + one upgrade step per wave, nudged by twin rifts and sector index)
  into `LevelData.RequiredCoins`, then sets `LevelData.IncomeScale` (clamped to
  [0.25, 1]) so start coins + expected kills + clean-sweep bonuses land at 115% of it.
  Kill rewards and perfect-wave bonuses are multiplied by that scale; lean early
  sectors are never cut (scale clamps at 1).
