# X E N O C T U R N E

*A vector-silhouette tower defense in the spirit of Another World — every pixel drawn in code.*

Xenocturne is a mobile-first tower defense game (Godot 4.7.2, C# / .NET 9) where **there are no texture assets at all**: silhouettes, skies, particles, icons and even the soundtrack are generated procedurally at runtime from seeded geometry and synthesized audio. The look borrows the mood of classic vector-silhouette platformers — dark figures, rim light, neon glows — without using any rights-encumbered material.

## Features

- **150 procedural sectors** — deterministic seeded tracks in 5 topology families (meander, switchback, hairpin, vertical, organic) that rotate so consecutive levels never repeat a layout; turns and waves grow with progress (+1 turn every 5 sectors, +1 wave every 6, capped).
- **Per-level scenery** — each sector gets its own sky palette (8 now) and celestial
  signature (ringed planet, crescent, twin suns, nebula, comet, **eclipse, aurora
  curtains, meteor shower**), parallax silhouette layers with rim light, drifting
  motes and a soft vignette.
- **6 tower systems** — Aegis Pillar (pulse + light barriers), Resonance Crystal (piercing beam), Silent Watcher (long-range marksman), Stasis Node (slow field), Plasma Lobber (splash + burning pools), Resonance Spire (support aura).
- **16 enemy species with real mechanics** — the core roster (Swarm, Stalker, Flyer, Tank, Leviathan boss, armored **Bulwark**, regenerating **Wraith**, splitting **Splitter**) plus **a new species every 10 sectors from sector 20**: **Zephyr** (fast flyer), **Mender** (heals allies), **Phasehound** (phases out, untargetable), **Golem** (colossus), **Broodmother** (bursts into progeny), **Shade** (evasion), **Overlord** (speed/regen aura) and **Titan** (apex walker). Deeper tracks demand upgrades and deliberate tower composition.
- **The guardian at the goal** — a lone silhouette stands where the route ends, waving for help: calm halo when safe, panic and flinch as enemies close in, arms raised on victory. You are saving someone.
- **Sector star rating** — clear a sector with every life intact for 3 stars (at least half the lives left = 2, any survival = 1); the best rating per sector is saved and drawn under each completed cell on the sector grid.
- **Economy with teeth** — lean coin income in-level (scarce enough that placement and upgrades are decisions), sequential sector unlock plus free/paid zone beyond sector 50. Each sector's inflow is normalised by `LevelGenerator.ComputeEconomy` to ≈115% of the modelled spend of a solid run (opening build + one upgrade step per wave), so late tracks no longer end with a coin surplus.
- **Armory = permanent power** — wallet upgrades between runs stack up to 5 levels per weapon (+20% power each) and slightly reshape its silhouette; in-run upgrades stay coin-funded and separate, always pricing from the base tier (first upgrade = 80 for the basic tower). Enemy scaling grows so armory investment becomes mandatory deeper into the game.
- **Built for phones** — object pooling, batched primitive drawing, `gl_compatibility` renderer, 1920×1080 landscape, touch-first input with debounce.
- **Adjustable mix** — main-menu SETTINGS has independent volume sliders for **alien voices** (calls, ambience) and **weapon fire** (shots, impacts); both persist in the save.
- **Cinematic start** — engine-level boot splash plus a one-time menu fade-in (black → stars → title → buttons); no default engine screen at launch.
- **Hooks that keep you playing** — twin-rift sectors (two sources converging), combo coin chains, perfect-wave bonuses and champion elites with fatter purses.

## Tech

| | |
|---|---|
| Engine | Godot 4.7.2 stable mono (Windows / Android) |
| Language | C# targeting net9.0 |
| Renderer | `gl_compatibility`, 1920×1080 landscape |
| Assets | **zero** — procedural geometry + synthesized audio only |
| Save | `user://xenocturne_save.json` (coins, armory, progress, packs, volume mix) |

## Run it

- **Windows:** double-click `RUN-XENOCTURNE.bat`, or
  `Godot_v4.7.2-stable_mono_win64.exe --path .`
- **Android export:** `build/xenocturne-debug.apk` via
  `godot_console --headless --path . --export-debug "Android" build/xenocturne-debug.apk`
  (the `.sln` must be present or the .NET step is silently skipped).

## Dev tools

- `tools/SmokeTest.cs` — headless validation of 160 levels: path/spot/wave/boss sanity, determinism, route variety, roster gating, spot-vs-path clearance (`godot --headless -s res://tools/SmokeTest.cs`).
- `tools/PathCheck.cs` — scans path/scenery polygons for earcut-invalid geometry (NaN / bow-ties).
- Headless hooks: `XENO_AUTOPLAY=1`, `XENO_LEVEL=<n>`, `XENO_SHOT=1`, `XENO_SHOTFRAME=<n>`, `XENO_INPUTTEST=1`.

## Layout

```
scripts/     gameplay + procedural rendering (Game.*.cs partials, LevelGenerator, Balance tables)
scenes/      Main, LevelSelect, Armory, Game
tools/       SmokeTest, PathCheck, ShotUtil (dev-only headless helpers)
docs/        export notes
```

*Inspired by the aesthetics of classic vector-silhouette adventure games; all artwork here is original and generated in code.*