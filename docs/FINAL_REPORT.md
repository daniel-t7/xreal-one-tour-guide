# Final report — Android startup repair

## Result

The phone showed Unity's default `SampleScene` skybox instead of the tour UI.
The scene now includes an explicit `Bootstrap` component, with a build-time
check that adds one to any enabled scene missing it. The Android-only XREAL
display callback is also subscribed only after the camera and UI are ready,
and reflection/delegate errors are caught so the optional event cannot stop
startup before the app UI appears.

The Unity Android build completed successfully and produced the new APK below.
Older APKs are removed only after a successful build.

## APK

- `Builds/GlassGuide_v0-1-21_20261201_1419.apk`
- Package `com.glassguide.tour`, version `0.1.21` / code `21`
- Size `159989986` bytes
- SHA256 `E886C5F2EF125F617ECFED4AB4853AAB4FE5C6602824382CD9B78D2CDC63D4E4`
- Fingerprint `v0.1.21 · 89598118 · 2026-12-01T14:19:05Z`

Unity `6000.6.11f1` reported `Build Finished, Result: Success`. The APK
manifest was checked with `aapt`, and `apksigner verify` passed using APK
Signature Scheme v2. See `APK_VERIFICATION.md` for the artifact record.

## Remaining device check

ADB could not connect to its local server and no device was listed, so this APK
could not be installed or observed on the physical phone from this session.
The Android startup repair and APK build are confirmed; on-device UI startup,
GPS, TTS, compass and XREAL hardware behavior are not. If the new APK still
opens to the skybox, capture Android `logcat` from launch so the device-side
exception can be identified.
