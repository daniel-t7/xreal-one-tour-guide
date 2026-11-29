# GlassGuide

GlassGuide is a Unity Android tour-guide prototype that runs as a phone navigation app and as a sparse XREAL glasses HUD. It finds **real** nearby places with Wikipedia GeoSearch, lets the user pick one, and guides them with a head/compass-relative arrow, minimap, text and TTS narration. No destination or landmark is invented.

> Status: the UI and build pipeline are implemented and a real Unity `BuildPipeline.BuildPlayer` build was verified. Installation, live GPS/compass, TTS and XREAL glasses behavior have **not** been verified on a device by the maintainer. See `docs/UI_DIAGNOSTIC.md`, `docs/FINAL_REPORT.md` and `docs/APK_VERIFICATION.md` for diagnostic and build evidence.

## Requirements

- Unity `6000.6.11f1` with the Android build support module.
- Android SDK/JDK installed and configured in Unity.
- A local copy of the XREAL SDK tarball at `Packages/com.xreal.xr.tar.gz`. It is deliberately ignored by git because of its size.
- Internet access on the device for Wikipedia GeoSearch, reverse geocoding and the IP location fallback. No API key is required.
- `Active Input Handling` is set to **Both** in `ProjectSettings/ProjectSettings.asset`. This is required: the UI uses `InputSystemUIInputModule` (new Input System), while `GpsService` uses `Input.location` / `Input.compass` (legacy APIs).

## Open and run

1. Clone the repository and place the XREAL SDK tarball in `Packages/`.
2. Open the project root in Unity `6000.6.11f1`. Keep the Input Handling setting on **Both**.
3. Open `Assets/Scenes/SampleScene.unity` and press **Play**.
4. In the Game view, use the bottom bar:
   - **Places** opens the landmark picker at any time.
   - **North** calibrates the compass offset.
   - **Settings** changes mode, units, text size, arrow size, radius, audio and motion.
   - **Debug** opens Diagnostics, including startup steps and recent events.
5. Pick a real landmark row (or the hero **Choose a place** button) to start navigation.

Phone and glasses layouts are selected automatically in `Auto` mode from public XREAL runtime APIs, and can be forced in Settings. XREAL calls are compiled only under `UNITY_ANDROID && !UNITY_EDITOR`.

## Startup flow

The visible connection screen tracks eight steps:

1. Permissions
2. Location services
3. Last known location
4. Network fix
5. IP approximate
6. Precise GPS
7. Landmarks
8. Route ready

Any real position (including approximate city-level) unlocks the app; the landmark query continues in the background. When it finishes, the nearby-place picker opens with up to eight real Wikipedia results sorted by distance, each with a short summary. If nothing is found near the default 5 km radius, the app retries once at 10 km. An empty or failed result shows a clear message with **Retry search**, **Use 10 km radius** and **Re-detect location** — never a blank screen. The list is refreshed when the user moves about 1.5 km, when the position becomes precise, or via the refresh action in Settings.

## Curated routes (optional)

`Assets/StreamingAssets/route.json` may contain a real curated route. Empty or placeholder content is ignored and no destination is fabricated. With a valid file, its route appears as an extra row in the landmark picker.

## Build an Android APK

The **only** supported build path is `GlassGuide/Build Android APK` in the Unity menu. Command line:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe" `
  -batchmode -quit -nographics -buildTarget Android `
  -projectPath "<project root>" `
  -executeMethod GlassGuide.Editor.BuildScript.BuildAPKFromCommandLine `
  -logFile "<log path>"
```

- Close the Unity Editor before a batchmode build.
- The script uses `BuildPipeline.BuildPlayer` with IL2CPP, ARM64 and a single APK. Do **not** invoke Gradle directly under `Library/Bee`; it does not recompile C#.
- Successful builds are written to `Builds/` (ignored by git). Older `GlassGuide*.apk` files there are removed.
- On success, `Assets/GlassGuide/Runtime/BuildInfo.cs` is regenerated with a fingerprint such as `v0.1.12 · 4EE88E7F · 2026-11-29T16:08:58Z`. On failure it is restored to `UNBUILT`; never treat a failed-build APK or a mismatched fingerprint as valid.

## Project layout

- `Assets/GlassGuide/Runtime/Bootstrap.cs` — runtime composition root; creates services, EventSystem and UI; no Inspector wiring.
- `Assets/GlassGuide/Runtime/GuideHud.cs` — one-screen-at-a-time HUD, modal panels, diagnostics.
- `Assets/GlassGuide/Runtime/UiFactory.cs`, `UiTheme.cs`, `UiIconGraphic.cs`, `UiSpinnerGraphic.cs` — tokenized, code-generated UI components and icons.
- `Assets/GlassGuide/Runtime/GpsService.cs`, `PoiService.cs`, `GeoMath.cs` — real location, Wikipedia GeoSearch and distance/bearing math.
- `Assets/GlassGuide/Runtime/ArrowNavigator.cs`, `MiniMap.cs`, `InfoPanel.cs` — live navigation views.
- `Assets/GlassGuide/Runtime/ConnectionProcess.cs` — visible startup step state machine.
- `Assets/GlassGuide/Editor/BuildScript.cs` — the supported APK build entry point.
- `docs/UI_DESIGN.md` — visual system notes.
- `docs/UI_DIAGNOSTIC.md` — UI findings, fixes and device verification checklist.

Local secrets/device overrides (`glassguide.llm.json`, `glassguide.config.json`), APKs, Unity-generated folders and the XREAL SDK tarball are intentionally gitignored.

## Known limitations

- No device install, adb/logcat capture, live GPS/compass session or XREAL glasses session has been performed here. Visual quality and touch comfort must be checked by eye in the Game view and on hardware.
- The XREAL sample scripts still emit deprecation warnings; they did not block the verified build.
- LLM assistance is optional and only runs when its local configuration is present.
