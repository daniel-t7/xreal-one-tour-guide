# GlassGuide - Manual Verification Steps

Unity Version: 6000.6.11f1  
Target Platform: Android (IL2CPP, ARM64)  
Device: XREAL One glasses + compatible Android phone (API 29+)

---

## 1. Editor Setup Verification

### 1.1 Package Resolution
1. Open project in Unity Editor.
2. Wait for package resolution (bottom-right spinner).
3. **Verify**: No red compile errors in Console (`Window > General > Console`).
4. **Verify**: `Window > Package Manager` shows:
   - `AR Foundation` `6.1.1`
   - `XR Interaction Toolkit` `3.0.11`
   - `XR Legacy Input Helpers` `3.0.1`
   - `XREAL XR Plugin` `3.1.0` (local tarball)

### 1.2 TMP Essentials
1. After first domain reload, check `Assets/TextMesh Pro/Resources/TMP Settings.asset` exists.
2. **Verify**: No "TMP Settings not found" warnings in Console.

### 1.3 Project Settings
1. `Edit > Project Settings > Player > Android`:
   - **Minimum API Level**: `Android 10.0 (API Level 29)` ✓
   - **Scripting Backend**: `IL2CPP` ✓
   - **Target Architectures**: `ARM64` ✓
   - **Package Name**: `com.glassguide.tour` ✓
   - **Default Orientation**: `Portrait` (or Auto Rotation) ✓
   - **Graphics APIs**: `OpenGLES3` ✓

2. `Edit > Project Settings > XR Plug-in Management > Android`:
   - **XREAL** checked ✓
   - **Initialize XR on Startup** checked ✓

3. `Assets/XR/Settings/XREALSettings.asset`:
   - **Initial Tracking Type**: `3DOF (1)` ✓
   - **Stereo Rendering**: `Single Pass Instanced (2)` ✓
   - **License Asset**: (may be null for basic 3DOF; set if required) ⚠

---

## 2. Editor Play Mode Test (Mock GPS)

### 2.1 Enter Play Mode
1. Open `Assets/Scenes/SampleScene.unity` (or any scene).
2. Press **Play**.
3. **Verify**: No compile errors in Console.
4. **Verify**: "GlassGuide" GameObject appears in Hierarchy with:
   - `Bootstrap`
   - `GpsService`
   - `TtsService`
   - `GuideController`
   - `GlassGuide Camera` (with `TrackedPoseDriver`, `AudioListener`)
   - `GlassGuide EventSystem` (with `InputSystemUIInputModule`)
   - `GlassGuide HUD` (Canvas, ScreenSpaceCamera with `GlassGuide Camera` at plane distance 1.5 m)
   - `GlassGuide Info Panel` (Canvas, WorldSpace)

### 2.1.1 No GPS and explicit demo data
1. In Unity Editor, enter Play mode without setting an Editor mock position.
2. Wait for the location check to finish. IP-based city estimates must not be used for place search.
3. **Verify**: a `GPS location not found` dialog appears with a `View test data` button.
4. Click `View test data`.
5. **Verify**: five Stara Zagora sample places appear, each labeled `DEMO DATA`; the UI identifies the location as simulated.
6. Select a sample place and verify that the navigation arrow and distance use its simulated coordinates.
7. Retry startup or restart Play mode to clear the demo location. With real device GPS, the dialog should not appear and the list should contain up to five nearest fetched places.

### 2.2 HUD and UI
1. **Game view** shows:
   - Top-left: Status panel (MOCK, GPS fix ±3 m, Heading, TTS ready).
   - Top-right: MiniMap (circular, user-centered, rotates with heading).
   - Bottom-center: Arrow navigator (ring + arrow pointing to waypoint).
   - Bottom-right: "Next" button (hidden while Navigating).
   - Bottom-left: "Calibrate north (C)" button.
   - World-space: Dark semi-transparent Info Panel (hidden until arrival).

### 2.3 Mock Walk Simulation
1. **Verify**: Status shows "MOCK walking route".
2. **Verify**: Arrow points toward first waypoint (Народен театър).
3. **Verify**: MiniMap shows three dots; target highlighted orange.
4. **Wait** ~60 s simulated walk:
   - Distance decreases in status and arrow readout.
   - At geofence (≤25 m), state changes to **AtLandmark**.
   - Info Panel appears with waypoint name and text.
   - TTS logs narration in Console (`[TTS/Editor] ...`).
   - "Next" button becomes visible.
5. **Press Space** or click **Next**:
   - Panel hides, tour advances to waypoint 2.
   - State returns to **Navigating**.

### 2.4 Keyboard Controls
| Key | Action |
|-----|--------|
| Space / Enter | Advance (AtLandmark/Completed) or toast "Follow the arrow..." |
| C | Calibrate north (sets current head yaw as 0°) |
| A / D (hold RMB) | Editor head-look yaw (EditorHeadLook) |

### 2.5 EditMode Tests
1. `Window > General > Test Runner > EditMode`.
2. Run **GlassGuide.Tests.EditMode**.
3. **Verify**: All `GeoMathTests` and `RouteDataTests` pass.

---

## 3. Android Build & Device Test

### 3.1 Build APK
1. `File > Build Settings > Android > Build`.
2. Save as `GlassGuide.apk`.
3. **Verify**: Build succeeds with no errors.

### 3.2 Install on Phone
```bash
adb install -r GlassGuide.apk
```

### 3.3 Phone Permissions
1. Launch app from phone launcher (not from glasses yet).
2. **Grant**: "Allow GlassGuide to access this device's location?" → **Allow all the time** or **While using the app**.
3. **Verify**: App shows "GPS started" then "GPS fix" in status.

### 3.4 Connect XREAL One Glasses
1. Plug glasses into phone USB-C.
2. If prompted, allow "XREAL" app to access USB device.
3. Launch **XREAL Launcher** on glasses, then launch **GlassGuide** from the glasses app list.
   - Alternatively, the app may auto-launch on glasses when USB connected.

### 3.5 On-Glasses Verification
| Check | Expected |
|-------|----------|
| 3DOF head tracking | Arrow, minimap, and info panel rotate with head yaw. |
| Arrow direction | Points toward current waypoint (calibrated north). |
| MiniMap rotation | Map content rotates opposite to head so "N" stays north. |
| Info Panel position | Fixed ~1.4 m in front, slightly right of gaze. |
| TTS | Narration plays on arrival (English by default; falls back to system locale). |
| Geofence arrival | At ≤ radius meters, state → AtLandmark, panel shows, TTS queues. |
| Next button | Visible only at landmark; tap/click advances. |
| Calibrate | Face real north, press "Calibrate north (C)" or C key; arrow aligns. |

### 3.6 Logcat Checks
```bash
adb logcat -s GlassGuide Unity XREAL XRPluginManager
```
Look for:
- `XREALXRLoader Init` → display/camera/input subsystems started.
- No `AndroidJavaException` from GPS/TTS.
- `Location permission granted` / `GPS started`.
- `TTS init status: 0` → `TTS ready`.
- No continuous `GC.Alloc` spam in steady state.

---

## 4. Known Risks / Open Items

| Item | Status |
|------|--------|
| XREAL LicenseAsset | Null in settings; verify if 3DOF works without license. |
| XREAL One 6DOF | Requires XREAL Eye + firmware; this app uses 3DOF. |
| Phone compass vs glasses gaze | Calibration required; may drift. |
| Bulgarian TTS voice | Not guaranteed on all phones; falls back to default locale. |
| Route reachability | Assumes waypoints are physically reachable on foot. |
| `SupportMultiResume` | XREAL default removes launcher intent-filter; verify app appears in XREAL launcher. |

---

## 5. Regression Checklist (After Each Change)

1. Editor compiles with zero errors/warnings from `Assets/GlassGuide/**`.
2. EditMode tests pass (`GeoMathTests`, `RouteDataTests`).
3. Enter Play Mode → no NullReferenceExceptions in first 10 seconds.
4. Mock walk completes 3 waypoints → tour completes → Restart works.
5. Android build succeeds (IL2CPP/ARM64).
6. `git status` shows only intended changes; no `.meta` deletions.

---

*Last updated: 2026-11-28*
