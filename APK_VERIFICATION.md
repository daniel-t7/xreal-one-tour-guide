# APK VERIFICATION — verified build

The previous contents of this file identified a repackaged stale APK as "new".
That claim was withdrawn. The stale APK was deleted and no validity was claimed
for direct Gradle output under `Library/Bee`.

## Current verified APK

- File: `Builds/GlassGuide_v0-1-5_20261129_1430.apk`
- Size: `160215802` bytes (`152.8 MB`)
- SHA256: `126AE1F3FB4CC2C5A12A4D458F1005861CFCF6D911901E16715A78052B3EEBCA`
- Fingerprint: `v0.1.5 · 3874BF63 · 2026-11-29T14:30:55Z`
- `Assets/GlassGuide/Runtime/BuildInfo.cs` contains the same fingerprint.
- APK contains `assets/route.json` with `routeId = "none"` and `waypoints: []`.
- This build also contains the startup step-7 deadlock fix. The earlier
  `v0.1.4` APK was superseded and deleted by the build script.

## Proof of origin

Command-line Unity build with the Editor closed:

```
Unity.exe -batchmode -quit -nographics -buildTarget Android \
  -projectPath <project> \
  -executeMethod GlassGuide.Editor.BuildScript.BuildAPKFromCommandLine \
  -logFile <temp log>
```

Real log: `C:\Users\danie\AppData\Local\Temp\opencode\glassguide-build-4.log`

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
