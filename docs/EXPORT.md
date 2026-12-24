# Exporting Xenocturne (Android / iOS)

## 0. One-time setup

### Install export templates

In the Godot editor: **Editor → Manage Export Templates → Download and Install**
(~700 MB, only needed once). Or download
`Godot_v4.7.2-stable_export_templates.tpz` from the Godot GitHub releases and install it.

### Android

1. You already have the Android SDK (`%LOCALAPPDATA%\Android\Sdk`).
2. In Godot: **Editor → Editor Settings → Export → Android**:
   - Android SDK Path: `C:\Users\SpirosBaden\AppData\Local\Android\Sdk`
   - Debug keystore: already generated at `C:\Users\SpirosBaden\.godot\debug.keystore`
     (alias `androiddebugkey`, store/key pass `android`); `export_presets.cfg`
     in the project root already points to it. To regenerate:
     ```powershell
     & "C:\Program Files\Android\jdk\jdk-8.0.302.8-hotspot\jdk8u302-b08\bin\keytool.exe" -genkeypair -keystore "$env:USERPROFILE\.godot\debug.keystore" -storepass android -alias androiddebugkey -keypass android -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Android Debug,O=Android,C=US"
     ```
3. Export templates (4.7.2 stable mono) are already installed.

### iOS

Requires a Mac with Xcode for the final build/signing. On Windows you can only
prepare the Xcode project export. See Godot docs "Exporting for iOS".

## 1. Create export presets

In the Godot editor: **Project → Export… → Add… → Android** (and iOS).
Set the app name to `Xenocturne`, package name to e.g. `com.yourname.xenocturne`.

Or run headless exports once presets exist (the output folder must exist first):

```powershell
$godot = "I:\Tools\Godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
New-Item -ItemType Directory -Force -Path build | Out-Null

# Android debug APK (verified working: build/xenocturne-debug.apk, ~115 MB with .NET runtime)
& $godot --headless --path I:\Sources\Personal\Xenocturne --export-debug "Android" "build/xenocturne-debug.apk"

# Android release (needs a release keystore configured in the preset)
& $godot --headless --path I:\Sources\Personal\Xenocturne --export-release "Android" "build/xenocturne-release.apk"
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
  & "$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe" install -r build\xenocturne.apk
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
