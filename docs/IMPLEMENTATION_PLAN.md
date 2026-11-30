# GlassGuide Implementation Plan

Target: Unity 6 Android app for XREAL One, using GPS and head-tracked UI.

## Principles

- Keep all new project code under `Assets/GlassGuide/`.
- Do not edit `Packages/` or imported samples.
- Do not delete `.meta` files.
- Build the scene hierarchy at runtime from `Bootstrap.cs`; no required Inspector drag-and-drop.
- No API keys in source or tracked config. Network services activate only when local credentials exist.
- No per-frame heap allocations in `Update`/`LateUpdate`.
- Mock GPS is Editor-only (`#if UNITY_EDITOR`); IP city estimates never count as a GPS fix for place search.
- There is no built-in fallback route. Device builds load only `StreamingAssets/route.json`.

## Phase 0 - Project unblock [Done]

Files:
- `Packages/manifest.json`
- `ProjectSettings/ProjectSettings.asset`
- `Assets/XR/Settings/XREALSettings.asset`
- `Assets/GlassGuide/Editor/TmpEssentialsAutoImport.cs`
- `Assets/GlassGuide/Editor/AndroidManifestPostprocessor.cs`
- `Assets/GlassGuide/Editor/GlassGuide.Editor.asmdef`

Work:
1. [x] Add AR Foundation 6.x, XRI 3.x, and legacy input helpers 3.0.1.
2. [x] Set Android min SDK 29 and a unique application id (`com.glassguide.tour`).
3. [x] Set XREAL tracking to 3DOF for XREAL One.
4. [x] Auto-import TMP Essentials on first editor load.
5. [x] Inject location permissions and the Android 11+ TTS service query into the Gradle manifest.

Verification:
- [x] Unity resolves packages with no compile errors.
- [x] `Assets/TextMesh Pro/Resources/TMP Settings.asset` exists.
- [x] Console has no `error CS` entries.

## Phase 1 - Core tour guide [Done]

Files (runtime, in this order):
1. `GeoMath.cs` - Haversine distance, initial bearing, local east/north offsets,
   destination point, heading normalization.
2. `RouteData.cs` - waypoint model, JSON loader from StreamingAssets, validation.
   No built-in sample route: a missing or invalid `route.json` is surfaced in the HUD.
3. `AppSettings.cs` - runtime defaults; optional JSON overrides from persistent data.
   Mock GPS flags are forced off in player builds and mocked only in the Editor.
4. `GpsService.cs` - granular permission flow, Unity `Input.location` startup that waits
   for `LocationServiceStatus.Running`, `Input.compass` heading, Editor mock modes,
   and separate device-location vs IP-estimate status,
   heading calibration, and explicit Denied/Failed states for the HUD.
5. `TtsService.cs` - Android TTS queue, no interruption, English default,
   Editor log-only fallback.
6. `GuideController.cs` - Idle/Navigating/AtLandmark/Completed state machine,
   geofence, visited set, cooldown, manual/auto advance.
7. `ArrowNavigator.cs` - bearing/distance to current waypoint, arrow relative
   to head yaw, distance label.
8. `MiniMap.cs` - user-centered rotating map, waypoint dots, target highlight.
9. `InfoPanel.cs` - world-space uGUI canvas, TMP title/body, dark panel,
   follows the head at a comfortable distance.
10. `GuideHud.cs` - status panel with GPS status, lat/lon, accuracy, heading, and
    distance to the next waypoint; persistent error banner; Next and Calibrate buttons.
11. `Bootstrap.cs` - runtime camera, XR TrackedPoseDriver, EventSystem, services,
    route load, UI construction, app start.
12. `UiFactory.cs`, `ArrowGraphic.cs`, `FontProvider.cs` - shared UI helpers.
13. `PoiService.cs`, `GuideLLM.cs` - English Wikipedia landmark discovery and optional OpenRouter summaries.

Assets:
- `Assets/StreamingAssets/route.json` - user-authored landmark route (template only in Git).
- `Assets/GlassGuide/Tests/EditMode/GeoMathTests.cs`
- `Assets/GlassGuide/Tests/EditMode/RouteDataTests.cs`
- `Assets/GlassGuide/Tests/EditMode/PoiServiceTests.cs`
- `Assets/GlassGuide/Tests/EditMode/GlassGuide.Tests.EditMode.asmdef`
- `Assets/GlassGuide/Runtime/GlassGuide.Runtime.asmdef`

Verification:
- [x] EditMode tests pass for distance, bearing, offsets, heading normalization, route JSON,
  and POI landmark filtering.
- [ ] Editor Play Mode shows the HUD, world info panel, and mock walk (manual check in Editor).
- [x] No compile errors or warnings from project code.
- [x] No per-frame allocations in steady-state `Update` loops.

## Phase 2 - Landmark enrichment and narration [Wired]

- [x] Wikipedia GeoSearch behind `IPoiService`, defaulting to `en.wikipedia.org`, filtered
  to landmark-like titles, sorted by distance, limited to five, and throttled to at most one request every `MinIntervalSeconds`.
- [x] Live place search requires a current fused/device GPS location; IP city estimates are not used as the user's position.
- [x] In Editor, missing GPS or a failed/empty live search shows an explicit `View test data` dialog. It loads five labeled Stara Zagora demo places only after the user taps it.
- [x] `IGuideLlm` calls OpenRouter Chat Completions with a free model and summarizes the Wikipedia extract only.
- [x] Unity Editor reads ignored project-root `.env`; Android builds can use a locally provisioned `glassguide.llm.json` in `Application.persistentDataPath`.
- [x] The same final fact text is shown in phone/glasses UI and narrated once; Wikipedia text is the fallback.
- [x] Never place keys in source or StreamingAssets committed to the repo. Use a server-side proxy for production builds.

Verification:
- Without OpenRouter credentials, Wikipedia text is displayed and narrated directly.
- If OpenRouter fails or returns empty text, the Wikipedia text remains the fallback and navigation continues.

## Phase 3 - Device validation

- Build Android APK with IL2CPP/ARM64.
- Fill `Assets/StreamingAssets/route.json` with real landmark coordinates and text.
- Install on the supported phone, connect XREAL One, launch from the glasses app.
- Grant location permission.
- Verify the debug panel shows GPS status, lat/lon, accuracy, and next-waypoint distance.
- Verify 3DOF head tracking, arrow direction, minimap rotation, geofence arrival,
  TTS queue behavior, and screen readability.
- Check `adb logcat` for XREAL initialization, permission, and TTS errors.

Current hardware verification: no Android device was attached during the latest code review, so physical phone/XREAL audio playback remains to be confirmed. See `docs/OPENROUTER_AND_AUDIO.md`.

## Manual verification sequence

See `docs/MANUAL_STEPS.md` for exact Unity menu paths and phone/glasses checks.

## Risks / open questions

- XREAL license asset is empty.
- XREAL One 6DOF requires XREAL Eye; this app uses 3DOF.
- Phone compass may not align with glasses gaze; calibration is required.
- English TTS voice availability varies by phone.
- The app currently assumes the route's coordinates are reachable and uses a
  geofence radius per waypoint.
- `PoiService` is optional and off by default; it needs network access and only helps
  discover nearby places, it does not create the tour route.
