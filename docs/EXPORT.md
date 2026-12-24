# Exporting Xenocturne (Android / iOS)

## 0. One-time setup

### Install export templates

In the Godot editor: **Editor → Manage Export Templates → Download and Install**
(only needed once). Or download `Godot_v4.7.2-stable_mono_export_templates.tpz` from
the Godot GitHub releases and unpack it into
`%APPDATA%\Godot\export_templates\4.7.2.stable.mono\` — the template files sit directly
in that folder, not in a `templates/` subfolder.

### Android

All paths below are **per machine** — `<...>` placeholders take whatever the current
computer uses (examples from a verified setup in parentheses).

1. Android SDK (`<android sdk>`, e.g. `C:\Program Files (x86)\Android\android-sdk`
   or `%LOCALAPPDATA%\Android\Sdk`).
2. JDK 17 or newer (`<jdk>`, e.g. `C:\Program Files (x86)\Android\openjdk\jdk-17.0.21.1`).
3. In Godot: **Editor → Editor Settings → Export → Android** (these settings live per
   machine in `%APPDATA%\Godot\editor_settings-4.x.tres`):
   - Android SDK Path: `<android sdk>`
   - Java SDK Path: `<jdk>`
   - Debug keystore: `<keystore>` — any keystore with alias `androiddebugkey` and
     store/key pass `android`. Generate one per machine, e.g. at
     `E:\Tools\Xenocturne\debug.keystore`:
     ```powershell
     & "<jdk>\bin\keytool.exe" -genkeypair -keystore <keystore> -storepass android -alias androiddebugkey -keypass android -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Android Debug,O=Android,C=US"
     ```
4. Export templates (4.7.2 stable mono) installed — see "One-time setup" above.

### iOS

Requires a Mac with Xcode for the final build/signing. On Windows you can only
prepare the Xcode project export. See Godot docs "Exporting for iOS".

## 1. Create export presets

In the Godot editor: **Project → Export… → Add… → Android** (and iOS).
Set the app name to `Xenocturne`, package name to e.g. `com.yourname.xenocturne`.

Or run headless exports once presets exist (the output folder must exist first):

```powershell
# Per-machine paths — fill these in on whatever computer runs the export:
$godot = "<godot console exe>"   # e.g. E:\Tools\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe
$proj  = "<project>"             # e.g. E:\Sources\Xenocturne
New-Item -ItemType Directory -Force -Path build | Out-Null

# Android debug APK (verified working: build/xenocturne-debug.apk, ~360 MB with .NET runtime)
& $godot --headless --path $proj --export-debug "Android" "build/xenocturne-debug.apk"

# Android release (needs a release keystore configured in the preset)
& $godot --headless --path $proj --export-release "Android" "build/xenocturne-release.apk"
```

Notes:
- The trailing `EditorSettings not instantiated yet` warning in headless exports is harmless.
- Debug APK is large because it bundles the .NET runtime for all 4 ABIs. To slim it,
  disable unused architectures in the preset (`architectures/x86=false` etc.).
- The project targets `net9.0` (required by the 4.7.2 Android export templates).

## 2. Test on Windows

- **BlueStacks**: open BlueStacks → install the APK (drag & drop it in, or use
  the Install APK icon). The game is landscape; enable landscape rotation in
  BlueStacks settings if needed.
- **Android Emulator**: Android Studio → Device Manager → create/launch an AVD
  (any phone system image you already have), then:
  ```powershell
  & "<android sdk>\platform-tools\adb.exe" install -r build\xenocturne.apk
  ```

## 3. Monetization (before shipping)

`scripts/Monetization.cs` currently grants unlocks via `DebugBypass`.
To ship:

1. Set up Google Play Console app + in-app product `unlock_pack_25`.
2. Integrate a billing plugin (e.g. `godot-google-play-billing` via GDExtension,
   or write a small Android plugin) and replace the body of `RequestUnlockPack`.
3. Set `DebugBypass = false`.
4. iOS: same flow with StoreKit 2 via a native plugin; product id
   `unlock_pack_25`.

## 4. Versioning / future tracks

- `GameState.TotalLevels = 150` controls how many tracks exist.
- `GameState.PackSize = 25` controls how many tracks one purchase unlocks.
- New content later: raise `TotalLevels`, or add handcrafted level overrides in
  `LevelGenerator.Generate` (check `index < X` and return custom data).
