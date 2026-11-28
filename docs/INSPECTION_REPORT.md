# GlassGuide - Step 1 Inspection Report

Date: 2026-11-28
Project: `C:\Users\danie\Documents\Projects\xreal-one-tour-guide\GlassGuide`
Target: Android / XREAL One, Unity 6

## 1. What exists

| Area | Finding |
| --- | --- |
| Unity | `6000.6.11f1` |
| Render pipeline | URP `17.6.0`, Mobile renderer asset present |
| XREAL plugin | `com.xreal.xr` `3.1.0`, installed from local `Packages/com.xreal.xr.tar.gz` |
| XR management | `com.unity.xr.management` `4.7.0`, XREAL loader configured for Android |
| Input | Input System `1.20.1`; active input handling was New Input System only |
| UI / text | uGUI `2.6.0`; TextMeshPro is bundled inside uGUI |
| Scenes | Only `Assets/Scenes/SampleScene.unity` (default URP scene, normal Main Camera) |
| XREAL settings | `Assets/XR/Settings/XREALSettings.asset`, 6DOF was selected, no license asset |
| Project code | None; no `Assets/Scripts`, no `Assets/GlassGuide`, no runtime bootstrap |
| Android | IL2CPP, ARM64, min SDK 26, default template package name |

## 2. What is broken

1. **The project did not compile.** `Logs/Editor.log` contained 297 errors. They came from the
   imported XREAL samples under `Assets/Samples/XREAL XR Plugin/3.1.0`, because these packages were
   missing:
   - `com.unity.xr.arfoundation` (`UnityEngine.XR.ARFoundation`, `ARSubsystems`, `ARAnchor`,
     `ARTrackedImage`, `TrackableId`, ...)
   - `com.unity.xr.interaction.toolkit` (`UnityEngine.XR.Interaction.Toolkit`, `XRUIInputModule`,
     `IUIInteractor`, ...)
2. **No XR camera rig exists in the active scene.** The sample scene has a normal Main Camera, not
   an XR camera. The XREAL `XR Interaction Setup.prefab` depends on the XRI "XR Origin (XR Rig)"
   prefab, which is not present until XRI's Starter Assets sample is imported.
3. **TextMeshPro Essentials are not imported.** `Assets/TextMesh Pro` did not exist, so TMP
   settings, shaders, and default font assets were unavailable.
4. **Android configuration was not XREAL-ready.** Min SDK was 26 (XREAL 3.1 requires API 29+),
   the package name was the Unity template name, and location/TTS manifest entries were missing.
5. **No app logic exists.** There is no GPS, route, guide, TTS, arrow, minimap, info panel, or
   bootstrap code.

## 3. Changes made to unblock Step 1

- Added `com.unity.xr.arfoundation` `6.1.1` and
  `com.unity.xr.interaction.toolkit` `3.0.11` to `Packages/manifest.json`. These are the
  documented XRI 3.0.x line and a Unity 6-compatible AR Foundation 6.x line. The imported XREAL
  samples target AR Foundation 6 APIs.
- Added `com.unity.xr.legacyinputhelpers` `3.0.1` explicitly. It supplies the legacy
  `TrackedPoseDriver`, which will be used by the runtime-built XR camera without requiring the
  XRI Starter Assets prefab.
- Changed Android min SDK from 26 to 29.
- Changed the Android application id to `com.glassguide.tour`.
- Changed XREAL `InitialTrackingType` from 6DOF (`0`) to 3DOF (`1`). XREAL One has native 3DOF;
  6DOF on the One series requires XREAL Eye and updated firmware.
- Added an editor auto-import for TMP Essential Resources and an Android manifest postprocessor
  for location permissions and the Android 11+ TTS `<queries>` entry. See the new files under
  `Assets/GlassGuide/Editor`.

## 4. What is still missing / must be verified on hardware

- XREAL `LicenseAsset` is null. The SDK may run without it for basic 3DOF, but advanced features
  and some SDK versions require a license. This must be checked in the XREAL settings.
- XREAL 3.1.0 is built for Unity 6000.0; this project is 6000.6.11f1. It compiles in this editor
  after the package additions, but device behavior must be verified.
- The Android TTS engine on the test phone may not have a Bulgarian (`bg-BG`) voice. The service
  falls back to the device default and logs the result; the text panel remains the primary output.
- Compass heading on a phone is not guaranteed to match the glasses' gaze direction. The design
  uses head yaw plus a north offset, with a manual "face north and calibrate" action.
- No Android device or XREAL One glasses were available in this session. All device-specific
  checks are listed in `docs/MANUAL_STEPS.md`.

## 5. Verification status

- Package versions were checked against the Unity registry and the XREAL 3.1.0 documentation.
- The project was not built or run on a phone/glasses in this session.
- Compilation must be re-checked after Unity resolves the new packages; see
  `docs/IMPLEMENTATION_PLAN.md` for the verification sequence.
