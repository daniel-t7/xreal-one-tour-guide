# APK verification

## Current build

- APK: `Builds/GlassGuide_v0-1-21_20261201_1419.apk`
- Size: `159989986` bytes (about `152.6 MB`)
- SHA256: `E886C5F2EF125F617ECFED4AB4853AAB4FE5C6602824382CD9B78D2CDC63D4E4`
- Fingerprint: `v0.1.21 · 89598118 · 2026-12-01T14:19:05Z`
- Android package: `com.glassguide.tour`, version code `21`, version name `0.1.21`
- Unity build: `6000.6.11f1`, result `Success`
- APK signature: `apksigner verify` passed using APK Signature Scheme v2
- Only one `GlassGuide*.apk` remains in `Builds/`.

## Startup repair included

The reported screen was Unity's default `SampleScene` skybox. The scene now has
an explicit `Bootstrap` component, and the build script checks enabled scenes
for it before building. Additionally, Android-only XREAL display-event
subscription is deferred until after the camera, UI and presenters are
initialized and protected against reflection/delegate errors. A mismatch in
that optional SDK callback can no longer abort the core app startup before the
UI is created.

The build script removes older APKs only after a successful Unity build, so a
failed build preserves the last known artifact.

## Not verified on device

No Android device was available through ADB. ADB could not connect to its local
server, so installation and startup on the physical phone are not confirmed.
GPS, TTS, compass and XREAL hardware behavior are also unverified on-device.
Unity displayed its Android warning that Active Input Handling is set to
`Both`; the build proceeded without changing that project setting.
