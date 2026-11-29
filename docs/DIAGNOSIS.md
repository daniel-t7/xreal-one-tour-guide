# GlassGuide stale-APK diagnosis

Status: the stale-APK diagnosis below is historical. A real Unity
`BuildPipeline.BuildPlayer` APK was later produced and verified; see section 11.
No device test was performed.

## 1. Symptom

The installed phone app still showed:

- `Face north, press C`
- `Calibrate north (C)`
- destination `Ivan Vazov National Theatre`
- no spinner / eight-step connection screen
- no Settings or Diagnostics panels
- no mode badge or build fingerprint

A source grep at the time found none of those old strings in the editable
runtime sources except unrelated test fixtures. That mismatch means the phone
was not running the current C# assemblies.

## 2. Direct evidence the APK was stale

Filesystem evidence observed before cleanup:

- `Builds/GlassGuide.apk`
  - size `161036015` bytes
  - `LastWriteTime = 29-Nov-26 14:45:21`
- `Library/Bee/Android/Prj/IL2CPP/Gradle/launcher/build/outputs/apk/release/launcher-release.apk`
  - size `161036015` bytes
  - `LastWriteTime = 29-Nov-26 14:45:21`

Identical byte size and timestamp show the "new" APK was copied from the old
Gradle output, not produced by a fresh Unity `BuildPipeline.BuildPlayer` run.

A previous extraction of that APK showed `assets/route.json` containing
`Ivan Vazov National Theatre`. Current source `Assets/StreamingAssets/route.json`
does not contain that destination. The installed app therefore contained old
assets and old code.

Direct Gradle against `Library/Bee/Android/Prj/IL2CPP/Gradle` is not valid build
proof: it can report `BUILD SUCCESSFUL in 1s` while only repackaging existing
compiled output. It was not used as proof here and no `Library/` file was
modified.

## 3. Root cause: the current C# could not compile

Unity could not have produced new assemblies from the source as read. Evidence
from the files before they were rewritten:

- `Assets/GlassGuide/Runtime/GpsService.cs`
  - line 72: `public void StartService()`
  - line 156: `yield return null;`
  - line 168: `yield return new WaitForSecondsRealtime(5f);`
  - A non-iterator `void` method cannot contain `yield return`.
- `Assets/GlassGuide/Runtime/ConnectionProcess.cs`
  - line 434: `PlayerSettings.bundleVersion.ToString();`
  - `PlayerSettings` is an Editor API, but this file was in the runtime folder.
  - `Assets/GlassGuide/Runtime/GlassGuide.Runtime.asmdef` lines 4-9 reference UI,
    TMP, Input System and SpatialTracking only; no UnityEditor reference.
- `Assets/GlassGuide/Runtime/Bootstrap.cs`
  - line 101: `_connectionProcess = new ConnectionProcess();`
  - `ConnectionProcess.cs` line 16 declared it as `MonoBehaviour`, which cannot
    be created with `new` as a usable component.
  - line 107 referenced `_hudCanvas`, which was not declared in Bootstrap.
  - line 69 used `forceMode.ToString()` as an enum name; `forceMode` was a bool.
- `Assets/GlassGuide/Runtime/GuideHud.cs`
  - line 107 also referenced undeclared `_hudCanvas`.
  - line 186 used `_modeBadgeRectTransform`, not declared.
  - line 189 used `_modeBadgeTransform`, not declared.
  - line 294 used `PlayerSettings.bundleVersion` in runtime code.
  - line 359 called `AddComponentInChildren<TextMeshProUGUI>()`, which is not a
    Unity API.
  - lines 730 and 979 used `_toastText` / `_errorText` without declarations.
  - line 855 used `Bootstrap.CurrentMode` as if it were static.
  - line 840 decremented `_guide.CurrentIndex`, which has a private setter.

Result: Unity compilation failed, the last valid managed assemblies stayed in
the build cache, and Gradle repackaged the old game.

## 4. Build-script evidence

`Assets/GlassGuide/Editor/BuildScript.cs` as read before the fix:

- line 40 always wrote `Builds/GlassGuide.apk`.
- line 55 tried to find `Path.Combine(buildOpts.locationPathName, "GlassGuide.apk")`,
  treating the output APK path as a directory.
- It did not generate a build fingerprint, build ID, timestamp, or version code
  increment.
- It did not enforce Android APK / IL2CPP / ARM64 / Development Build OFF.
- It did not create a timestamped APK name.
- `ProjectSettings/ProjectSettings.asset`
  - line 152: `bundleVersion: 0.1.0`
  - line 186: `AndroidBundleVersionCode: 1`
  - line 273: `useCustomMainGradleTemplate: 0`
  - line 279: `AndroidTargetArchitectures: 2`

## 5. Scene, duplicate and saved-data evidence

- `ProjectSettings/EditorBuildSettings.asset` lines 8-10 enable only
  `Assets/Scenes/SampleScene.unity`.
- A grep of `Assets/Scenes` found no `Bootstrap`, `GuideHud`, `GpsService`,
  `ArrowNavigator` or `ConnectionProcess` objects. The app must create its UI
  at runtime; no saved scene object should show the old HUD.
- A class grep found exactly one runtime definition each of `Bootstrap`,
  `GuideHud`, `GpsService`, `ArrowNavigator` and `ConnectionProcess`; duplicate
  class names were not the cause.
- `Assets/GlassGuide/Runtime/RouteData.cs` lines 23-27 define an optional
  ScriptableObject route, but no authored GlassGuide Route asset was found.
- `Assets/GlassGuide/Runtime/AppSettings.cs` read an optional legacy JSON config
  from `Application.persistentDataPath`; it did not contain the old HUD or old
  route. The stale behavior came from compiled APK content, not PlayerPrefs.
- `Assets/GlassGuide/Runtime/FontProvider.cs` uses `Resources.Load`; no old
  destination data was found in Resources.

## 6. Android helper/dependency evidence

- The active helper was at the wrong path:
  `Assets/PluginsAndroid/FusedLocationProviderHelper.java`. Unity imports Java
  plugins from `Assets/Plugins/Android/`, so that copy was not a valid plugin.
- That Java file also had compile problems:
  - line 5: `import content.pm.PackageManager;` (missing `android.`)
  - line 44: `public onStatusChanged(...)` (no return type)
  - line 91: `getLastLocation(Looper.getMainLooper())` is not the
    `FusedLocationProviderClient.getLastLocation()` signature.
- The generated
  `Library/Bee/Android/Prj/IL2CPP/Gradle/unityLibrary/build.gradle` line 16
  contained `com.google.android.gms:play-services-location:21.1.0`, but the
  project setting for a custom main Gradle template was OFF. That dependency
  existed only in generated `Library/` output and would not survive a clean
  rebuild.

## 7. Dummy data evidence

- The old APK asset contained the Sofia destination described in section 2.
- Current source greps no longer contain `Ivan Vazov`, `Vazov`, or `press C`.
- `Assets/GlassGuide/Tests/EditMode/GeoMathTests.cs` contained Sofia-like
  fixture coordinates; these were changed to neutral values.
- `Assets/GlassGuide/Tests/EditMode/PoiServiceTests.cs` contained
  `Municipality of Sofia` / `Category:Buildings in Sofia`; these were changed.
- `Assets/StreamingAssets/route.json` now contains an empty waypoint list and
  `RouteData.LoadFromStreamingAssets` ignores empty/placeholder route files.
  No destination is invented by the app.

## 8. Mode detection decision

Automatic detection is based on verifiable XREAL package runtime APIs, not on
guesswork:

- `Packages/com.xreal.xr.tar.gz!package/Runtime/Scripts/XREALPlugin.cs:161-168`
  and `189-196` expose `GetDeviceType()` / `GetDeviceCategory()`; lines `368-374`
  bind them to the Android-native `libXREALXRPlugin`. The native ARM64 plugin is
  Android-enabled in
  `.../Runtime/Plugins/Android/arm64-v8a/libXREALXRPlugin.so.meta:26-31`.
- `.../XREALPlugin.cs:128-133` defines `XREALDisplayState.DISPLAY_ON/OFF`.
  `.../XREALCallbackHandler.cs:135,153,156-164,296-299` exposes the public
  `OnXREALGlassesScreenStatus` event and registers the native callback in a
  normal Android player.
- `.../Runtime/Scripts/Utility/XREALUtility.cs:51-74,97-117` exposes
  `IsLoaderActive()` and XR render-parameter checks. The XREAL loader itself
  gates on `XREALSettings.IsDeviceSupported()` at
  `.../XREALXRLoader.cs:226-242`.

Decision implemented in `Assets/GlassGuide/Runtime/Bootstrap.cs`:

- `EDITOR` badge comes only from `Application.isEditor`.
- Manual Settings `Phone` / `Glasses` always override automatic detection.
- `Auto` promotes to `GLASSES` only when XREAL category and type are not
  `INVALID` **and** the XREAL loader is active or a `DISPLAY_ON` event was seen.
  Otherwise it stays `PHONE`.

Limitation recorded from the source: the display-state event is not replayed at
startup; the loader-active check covers the startup case. USB connection alone
is not treated as presentation. No build or device test has verified this
runtime path yet.

## 9. What counts as proof from here

A new APK is proven only when all of the following are true:

1. Unity is closed for any batchmode attempt, or the build is started from
   `GlassGuide > Build Android APK` in the open Editor.
2. The Console shows a real `BuildPipeline.BuildPlayer` run, not a Gradle-only
   run.
3. The generated `Assets/GlassGuide/Runtime/BuildInfo.cs` contains a non-
   placeholder version, UTC timestamp and short BUILD ID.
4. The main screen and Diagnostics show that same fingerprint.
5. Exactly one timestamped `Builds/GlassGuide_v*_yyyyMMdd_HHmm.apk` remains.

At the time this criterion list was written, none of those conditions had been
met. Section 11 records the later build that met conditions 1, 2, 3 and 5.
Condition 4 (on-screen fingerprint on a real device) is still not verified here.

## 10. Post-fix static review (not a build)

After the source rewrite, a read-only grep/review confirmed:

- `Assets/GlassGuide/Runtime/` no longer references `PlayerSettings`,
  `AddComponentInChildren`, `_hudCanvas`, `FindOrCreateCanvas`, or the old
  `press C` / `Ivan Vazov` strings.
- `GpsService.StartService()` is no longer a `void` method containing
  `yield return`; all coroutines are separate `IEnumerator` methods.
- `ConnectionProcess` is a plain C# object instantiated with `new`, and its
  nested `GpsService.LocationQuality` reference is fully qualified.
- `Assets/StreamingAssets/route.json` contains an empty waypoint list and
  `RouteData.LoadFromStreamingAssets` ignores empty/placeholder content.
- At that point `Builds/` contained no APK files.
- At that point `Assets/GlassGuide/Runtime/BuildInfo.cs` still contained the
  placeholder `BuildId = "UNBUILT"`, which was correct until the build script ran.
  Section 11 records the later real build and its non-placeholder fingerprint.
- `Assets/GlassGuide/Runtime/Bootstrap.cs` now references only public XREAL
  APIs (`XREALPlugin`, `XREALCallbackHandler`, `XREALUtility`) behind
  `UNITY_ANDROID && !UNITY_EDITOR` guards, and the runtime asmdef references
  `Unity.XR.XREAL`.

This section was **not** compilation or build proof. Unity compilation and
Gradle output were later verified by the real build recorded in section 11.
Install behavior and phone behavior remain unverified.

## 11. Verified Unity build (later evidence)

A real batchmode build was run with the Editor closed:

- Unity `6000.6.11f1`, `-buildTarget Android`.
- Entry method: `GlassGuide.Editor.BuildScript.BuildAPKFromCommandLine`.
- Log: `C:\Users\danie\AppData\Local\Temp\opencode\glassguide-build-5.log`.
- Exit code: `0`.

Log evidence:

- line 596: `[BuildScript] Unity BuildPipeline starting. Fingerprint: v0.1.6 · 86AB9F4F · 2026-11-29T14:42:28Z`
- line 7942: `DisplayProgressNotification: Build Successful`
- line 7943: `Build Finished, Result: Success.`
- line 7959: `[BuildScript] VERIFIED Unity APK: ...\Builds\GlassGuide_v0-1-6_20261129_1442.apk (152.8 MB)`
- line 7971: `[BuildScript] Install this file only: v0.1.6 · 86AB9F4F · 2026-11-29T14:42:28Z`

Resulting file:

- `Builds/GlassGuide_v0-1-6_20261129_1442.apk`
- `160217966` bytes
- SHA256 `3C92A3BA8B85E838A0702675362494CEB62E0E4540930B77C4EDCBB714F6BC2E`
- `BuildInfo.cs` fingerprint matches the log.
- APK `assets/route.json` is the current empty route (`routeId = "none"`, no waypoints).
- Earlier APKs were deleted by the build script; only `v0.1.6` remains.

Build blockers fixed between the failed attempts and the first success:

1. `Input.compass.status` does not exist in Unity 6; replaced with heading-only checks.
2. Unused `_compassHeading` removed; calibration uses `RawHeading`.
3. Obsolete `SetScriptingBackend(BuildTargetGroup, ...)` replaced with `NamedBuildTarget.Android`.
4. Duplicate `Assets/PluginsAndroid/FusedLocationProviderHelper.java` marker removed; the active helper remains in `Assets/Plugins/Android/`.
5. `AndroidManifestPostprocessor` wrote `nr_loader.aar` before `ZipArchive` finalized it, producing `zip END header not found`; fixed by disposing the archive before writing.
6. Failure path now restores `BuildInfo.cs` and version settings so an unsuccessful build cannot leave a built-looking fingerprint.

Startup deadlock found in the first successful APK (`v0.1.4`) and fixed in `v0.1.5`:

- `Bootstrap` waited for `ConnectionProcess.IsProcessComplete`, but step 7
  (`Landmarks`) and step 8 (`RouteReady`) are only finalized after that wait.
- `IsLocationStageComplete` now ends the wait after the GPS stage.
- `RefreshElapsedTimes()` keeps step 7's visible timer moving during the
  Wikipedia geosearch request; `GuideHud` calls it while the overlay is shown.

Landmark freshness fixed in `v0.1.6`:

- The `v0.1.5` APK fetched Wikipedia results only once at startup; moving to
  another city without restarting would keep showing the old results.
- `Bootstrap.MonitorLandmarks()` re-queries when the fix moves >= 1.5 km from
  the coordinates used for the last search.
- Settings → "Re-detect location" now refreshes landmarks as well.
- A throttled search calls `onError` instead of `onCompleted` with an empty
  list, so existing landmarks are not cleared during the rate-limit window.
- The list is up to 8 nearest Wikipedia geosearch results in the chosen radius,
  not a complete city inventory; coordinates come from the phone only.

Still unverified: installation, live GPS/compass behavior, on-screen fingerprint,
and XREAL glasses behavior on a real device.
