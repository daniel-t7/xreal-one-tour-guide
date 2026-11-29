# FINAL REPORT — Unity APK verified

Status: a real Unity `BuildPipeline.BuildPlayer` build succeeded in batchmode.
Phone/glasses runtime behavior was **not** tested here.

## Build evidence

- Unity: `6000.6.11f1`, batchmode, Android target, Editor closed.
- Entry method: `GlassGuide.Editor.BuildScript.BuildAPKFromCommandLine`.
- Log: `C:\Users\danie\AppData\Local\Temp\opencode\glassguide-build-4.log`.
- Key lines:
  - `[BuildScript] Unity BuildPipeline starting. Fingerprint: v0.1.5 · 3874BF63 · 2026-11-29T14:30:55Z`
  - `DisplayProgressNotification: Build Successful`
  - `Build Finished, Result: Success.`
  - `[BuildScript] VERIFIED Unity APK: ...\Builds\GlassGuide_v0-1-5_20261129_1430.apk (152.8 MB)`
  - `[BuildScript] Install this file only: v0.1.5 · 3874BF63 · 2026-11-29T14:30:55Z`
- Unity process exit code: `0`.

## APK

- Path: `Builds/GlassGuide_v0-1-5_20261129_1430.apk`
- Size: `160215802` bytes
- SHA256: `126AE1F3FB4CC2C5A12A4D458F1005861CFCF6D911901E16715A78052B3EEBCA`
- `Assets/GlassGuide/Runtime/BuildInfo.cs` matches the build fingerprint:
  `v0.1.5 · 3874BF63 · 2026-11-29T14:30:55Z`.
- APK contains the current `assets/route.json`: `routeId = "none"` and an empty waypoint list. No curated destination is invented.
- Exactly one APK is present in `Builds/`. The previous `v0.1.4` file was deleted by the build script.

## Fixes that made the build possible

- `GuideHud.cs`: restored `ShowToast(string, float)` with fade-out; heading/offset diagnostics added.
- `GpsService.cs`: removed invalid `Input.compass.status`; applied calibrated `_northOffset` to `TrueHeading`; removed unused `_compassHeading`; one-shot IP fallback gate.
- `BuildScript.cs`: `NamedBuildTarget.Android` scripting backend; failed builds now restore the `UNBUILT` fingerprint and previous version values.
- `AndroidManifestPostprocessor.cs`: fixed corrupted `nr_loader.aar` rewrite (the ZIP was written before `ZipArchive` finalized its END header).
- Removed the stale `Assets/PluginsAndroid/FusedLocationProviderHelper.java` marker that collided with the active Android plugin.

## Fix after the first successful build

The `v0.1.4` APK had a startup deadlock: `Bootstrap` waited for
`ConnectionProcess.IsProcessComplete`, but step 7 (`Landmarks`) and step 8
(`RouteReady`) are only marked after that wait. Step 7 therefore stayed
`InProgress` indefinitely. Fixed in `v0.1.5`:

- `ConnectionProcess.IsLocationStageComplete` lets startup continue after the GPS stage.
- `ConnectionProcess.RefreshElapsedTimes()` keeps the visible step timer moving.
- `GuideHud` calls that refresh while the connection overlay is visible.
- `Bootstrap` now waits only for the location stage before running the landmark search and marking route ready.

## Not verified

- No device install, phone location/compass test, or XREAL glasses test was performed.
- No adb/logcat was used.
- Deprecation warnings in XREAL sample scripts remain; they did not block this build.
