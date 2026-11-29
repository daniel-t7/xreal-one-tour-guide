# APK VERIFICATION — verified build

The previous contents of this file identified a repackaged stale APK as "new".
That claim was withdrawn. The stale APK was deleted and no validity was claimed
for direct Gradle output under `Library/Bee`.

## Current verified APK

- File: `Builds/GlassGuide_v0-1-10_20261129_1544.apk`
- Size: `160247426` bytes (`152.8 MB`)
- SHA256: `3390E32D23619A76B3734FDCA11F030BA87A17A946CC99E0CB6B31665753EB77`
- Fingerprint: `v0.1.10 · 9D73F868 · 2026-11-29T15:44:31Z`
- `Assets/GlassGuide/Runtime/BuildInfo.cs` contains the same fingerprint.
- APK contains `assets/route.json` with `routeId = "none"` and `waypoints: []`.
- This build contains the UI layout fixes: startup overlay releases the HUD after
  the location stage, the bottom stack no longer overlaps the hero, the minimap
  sits below the compass card, an arrival card exists on phones, and diagnostics
  caches its report. Earlier APKs were superseded and deleted by the build script.

## Proof of origin

Command-line Unity build with the Editor closed:

```
Unity.exe -batchmode -quit -nographics -buildTarget Android \
  -projectPath <project> \
  -executeMethod GlassGuide.Editor.BuildScript.BuildAPKFromCommandLine \
  -logFile <temp log>
```

Real log: `C:\Users\danie\AppData\Local\Temp\opencode\glassguide-layout-fix-2.log`

Evidence in that log:

- `BuildPipeline starting` with the fingerprint above.
- `Build Finished, Result: Success.`
- `DisplayProgressNotification: Build Successful`.
- `[BuildScript] VERIFIED Unity APK` naming this exact file.
- Unity exit code `0`.

## Scope of verification

This proves the APK was produced by `BuildPipeline.BuildPlayer` from this
workspace at the recorded fingerprint. It does **not** prove installation,
location behavior, compass behavior, or XREAL glasses behavior on a device.
Those remain untested.
