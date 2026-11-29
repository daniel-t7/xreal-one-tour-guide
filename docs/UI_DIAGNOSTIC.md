# UI diagnostic — 2026-11-29

Scope: static review of the runtime UI plus a real Unity Android batchmode build. No phone or XREAL device was connected, so visual appearance and touch behavior on hardware remain unverified.

## Verification performed

- Unity compile-only batchmode, exit code `0`, no `error CS`:
  `C:\Users\danie\AppData\Local\Temp\opencode\glassguide-ui-diagnostic-compile3.log`.
- Unity `BuildPipeline.BuildPlayer` Android build, exit code `0`, `Build Finished, Result: Success.`:
  `C:\Users\danie\AppData\Local\Temp\opencode\glassguide-ui-diagnostic-final-build.log`.
- APK: `Builds/GlassGuide_v0-1-14_20261129_1857.apk`.
- Size: `160261226` bytes.
- SHA256: `8D2975E438183BE129547A1D32C91DC87209ED98610B79180C62503EC51D0623`.
- Fingerprint: `v0.1.14 · 39368225 · 2026-11-29T18:57:18Z`; `BuildInfo.cs` matches.

## Findings fixed in this pass

1. **Settings option buttons all selected the last value.** The `for` loop variable was captured by the click lambdas in `AddOptionRow`, so every row invoked the final index. Each button now captures its own index.
2. **Startup failure was a dead end.** The failure overlay showed no recovery action for non-permission failures, and the startup coroutine had already stopped. The overlay now always offers `Retry` and `Open settings`; retry resets the eight steps, restarts `GpsService`, and re-enters the location wait loop.
3. **Text size did not affect auto-sized labels.** TMP clamps `fontSize` to `fontSizeMin/Max`, which were fixed at creation time. Theme binders now recompute that range from the current text-size role, including button and chip labels.
4. **Diagnostics report was clipped.** The report label and `ScrollRect` content had a fixed height, so the tail of long reports was unreachable. Content height now follows `TMP_Text.preferredHeight` on every refresh.
5. **Re-detect used stale coordinates.** It requested a location refresh and immediately searched POIs at the old fix. Re-detect now waits for a new fix (moved ≥5 m, quality improvement, or a 20 s timeout) before refreshing landmarks.
6. **Widening to 10 km was not persisted.** A successful 10 km fallback is saved as the effective radius and mirrored in Settings, so later refreshes cannot shrink back and wipe visible landmarks.
7. **Distance-unit changes did not refresh landmark rows.** Changing km/miles now rebuilds the picker list with the new distance labels.
8. **Pending landmark picker could be stranded.** If landmarks arrived while Settings or Diagnostics was open, the pending auto-open now fires when returning to Navigation.
9. **Selected settings chips lost their accent after a theme refresh.** Settings status is re-applied after mode/visual changes.
10. **Safe area was only checked on resolution change.** It is now also re-applied when `Screen.safeArea` changes.
11. **Transient duplicate `AudioListener` at startup.** Pre-existing cameras and their listeners are disabled before deferred destruction and before the new listener is added.
12. **In-app Diagnostics now reports UI health:** EventSystem name, active input module, raycaster count, active screen, and safe-area rect.

Verified as already correct: `activeInputHandler: 2` ("Both"), `InputSystemUIInputModule` guarded by `ENABLE_INPUT_SYSTEM`, four `GraphicRaycaster`s, scrim/raycast blockers, modal sorting orders, one-primary-screen state machine, button callback wiring, duplicate-bootstrap and duplicate-HUD guards, and font fallback.

## Remaining verification on device

- Tap every option in all seven Settings rows and confirm the highlighted value is the value that was tapped.
- Force a startup failure (location services OFF), then use `Retry` and `Open settings` to recover.
- Change text size and confirm chips, button labels, landmark rows and the world-space landmark card all scale.
- Open Diagnostics and scroll to the last `RECENT EVENTS` line; check the new `UI` section.
- Use `Re-detect` after moving and confirm landmark distances come from the new position.
- Check phone and glasses layouts for overlap and notch/cutout safe-area behavior.
