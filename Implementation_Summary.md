# Implementation Summary — current status

Latest verified state: real Unity `BuildPipeline.BuildPlayer` build succeeded.
Phone/glasses behavior has not been tested on a device.

## Verified build

- APK: `Builds/GlassGuide_v0-1-6_20261129_1442.apk`
- Fingerprint: `v0.1.6 · 86AB9F4F · 2026-11-29T14:42:28Z`
- Log: `C:\Users\danie\AppData\Local\Temp\opencode\glassguide-build-5.log`
- `BuildInfo.cs` matches the log; only one APK remains in `Builds/`.
- APK `assets/route.json` is the current empty route; no destination is invented.

## What is implemented

- Real-location startup: permissions → location services → saved/fused fix →
  network fix → IP approximation → precise GPS → landmarks → route ready.
- Startup step 7 no longer deadlocks: `Bootstrap` waits only for the location
  stage, then runs Wikipedia geosearch and marks steps 7–8.
- Landmarks are re-queried after moving 1.5 km or more, and by Settings →
  "Re-detect location". The list is not wiped by a throttled request.
- Landmark results are up to 8 nearest Wikipedia geosearch pages within the
  selected radius; no city or destination is hardcoded.
- Visible diagnostics and Settings, including live phone heading, raw heading,
  calibrated north offset, IP fallback state and build fingerprint.
- Short fading toast messages; no keyboard prompts; all UI text in English.
- `route.json` is optional curated data; empty/placeholder content is ignored.
- Auto mode uses public XREAL runtime APIs with Phone/Glasses manual overrides;
  XREAL code stays behind `UNITY_ANDROID && !UNITY_EDITOR`.
- Build menu `GlassGuide > Build Android APK` uses Unity's build pipeline only.

## Not verified

- Installation, live GPS/compass behavior and XREAL glasses behavior on device.
- The on-screen fingerprint on a real device.
- XREAL sample scripts still emit deprecation warnings; they did not block the build.

See `FINAL_REPORT.md`, `APK_VERIFICATION.md` and `docs/DIAGNOSIS.md` for evidence.
