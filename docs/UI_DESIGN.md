# GlassGuide UI design system

This document describes the runtime UI system introduced for the visual refactor. It is intentionally short and implementation-facing: every value named here lives in code, not in a scene or Inspector.

## Source of truth

`Assets/GlassGuide/Runtime/UiTheme.cs` is the single source of truth.

- **Colour roles** (`UiTint`): accent, primary/secondary/meta text, card and modal fill/border, scrim, toast, button states, success/warning/error, divider, and map colours.
- **Type roles** (`UiTypeRole`): hero, title, section, body, caption, meta, button, badge. Hero/title use bold; smaller roles keep the user's text-size setting.
- **Spacing**: `UiTheme.Space(n)` is an 8-unit grid. All margins, gaps and label offsets use it.
- **Radii and borders**: `UiMeasure.CardRadius`, `ChipRadius`, `BorderWidth`, `CardPadding`.
- **Touch targets**: `TouchTarget` is 144 units in phone mode and 168 in glasses mode at the 1080×1920 reference resolution.
- **Motion**: fast/normal/slide/toast/pulse durations, arrow damping, pulse scale and spinner speed are constants. `UiTheme.Fade()` shortens fades when reduce motion is on.
- **Layout**: `UiTheme.Layout` owns card, modal, hero, map, toast, arrow and minimap sizes, the bottom action stack, info/arrival card positions and modal height scales; screens do not carry their own screen-specific dimensions.
- **Aspect fit**: every canvas scaler matches the shorter screen axis so the bottom stack is not clipped in phone simulators or Game view.
- **Mode switching**: `UiTheme.SetMode()` and `SetReduceMotion()` restyle every registered `UiThemeBinder` without rebuilding the UI.

Phone colours use dark, translucent fills so hierarchy comes from depth and borders. Glasses mode uses fully transparent fills and bright cyan/white outlines; black is treated as transparent on optical see-through displays.

## Reusable components

`Assets/GlassGuide/Runtime/UiFactory.cs` builds all components at runtime:

- `UiCard` — bordered, rounded container with a themed content inset.
- `CreatePanel` / `CreateLabel` — themed fill or text block.
- `CreateButton` — primary, secondary, icon and quiet variants with colour-tint press feedback and optional generated icon.
- `CreateChip` — compact status badge; `UiChip.SetTint()` changes semantic colour.
- `CreateListItem` — icon + title + wrapping subtitle + trailing chip, used for landmarks.
- `CreateToast` / `UiToast` — non-blocking timed message with fade and reduced-motion support.
- `CreateSpinner` — themed arc; rotation is owned by the startup view.
- `CreateSectionHeader` — bold section label with divider.
- `CreateScrollView` — clamped vertical list viewport.
- `CreateIcon` / `UiIconGraphic` — vector-like icons drawn as uGUI meshes; no imported assets.
- `CreateArrow` / `ArrowGraphic` — code-generated navigation arrow.

All generated sprites (`GetRoundedSprite`, `GetCircleSprite`) are created in memory from code. There are no external or paid art assets.

## Canvases and safe area

`GuideHud` creates four `ScreenSpaceOverlay` canvases:

1. **HUD** (sort 20) — header, compass card, bottom actions and error chip.
2. **Live** (sort 21) — navigation hero, minimap, landmark info card and arrival card.
3. **Modal** (sort 30) — startup, settings, diagnostics and landmark list, with scrim and raycast target.
4. **Toast** (sort 40) — non-blocking messages.

Each canvas has a `SafeArea` root updated when the resolution or safe area changes, so notches and landscape insets apply to every layer. Every canvas has a `GraphicRaycaster`, while labels, chips and icons keep `raycastTarget = false`, so live text changes cannot steal touches. The Diagnostics report includes an EventSystem/input-module check, raycaster count, active screen and safe-area values for on-device UI verification.

## Screen layouts

### Startup / loading
A centered card replaces the old raw step dump. It has a brand icon, large title, one-line subtitle, version chip, animated spinner and eight compact step rows. Each row shows a state icon, label + detail, and a small `Done/Active/Failed/Skipped · Ns` chip. Failure replaces the spinner with a plain-language message plus "Retry" and "Open settings" actions; retry restarts the location checks without rebuilding the app. The modal closes as soon as the location stage finishes; Wikipedia landmark loading continues in the background and cannot block Settings or Diagnostics.

### Navigation
The phone navigation view uses a compact next-stop card, a large live route view, and a persistent tour-guide card. The directional arrow follows the user's heading, the map view keeps the user centered and plots the destination direction, and a progress bar tracks the current leg. Turn hints are derived from the compass bearing. This is direct-to-destination guidance; it does not calculate street routes or show third-party map tiles. At arrival, the guide card shows the short English Wikipedia extract and starts Android text-to-speech. The user can replay it or mute it. Glasses show destination, distance, current-leg progress and direction in the HUD; the same landmark text appears in the world-space `InfoPanel`. Android navigation audio uses the active device audio route.

### Landmarks
A bottom sheet on phones, left-anchored on glasses. Each row is a real touch target with a pin icon, title, wrapped one-to-two-line extract and a distance chip. A curated `route.json` route appears as the first row when present. The empty state offers "Increase radius" and "Re-detect location" instead of inventing destinations.

### Settings
A scrollable card grouped by section headers: Display mode, Distance units, Text size, Arrow size, Audio, Motion, Landmark radius, plus action buttons. The Motion row is the new reduce-motion switch. The current values are mirrored in one meta line so the active state is always legible without reading every chip.

### Diagnostics
Diagnostics is hidden behind a quiet button and a Settings action. Inside, the report uses meta type in a scroll view with Copy report and Close actions. It is refreshed at `UiTheme.DurationDiagnosticsRefresh` only while open, and identical reports do not rebuild the text mesh.

### Empty / error states
No landmarks, no location fix, missing heading and startup failures all use the same chip/list language. Messages explain the next user action; nothing is fabricated.

## Glasses mode

`UiTheme.IsGlasses` changes the world-space HUD. The hero and the four bottom actions move to the lower-left field of view, the minimap and compass card are hidden, and `InfoPanel` becomes a sparse world-space landmark card in front of and slightly to the side of the user. It has a bright outline, no filled background, large title, auto-sized body text and a short footer. The interactive UITK screens remain available in both device modes and keep the same actions; glasses mode uses its own landscape layout profile.

### Phone and glasses interaction layouts

`GlassGuidePhone.uxml` is shared so screen structure, button names and `UiAction` behavior stay in sync. `GlassGuidePhone.uss` controls the 390×844 portrait profile. In glasses mode the same view selects `GlassGuideGlasses.uss` and a 1920×1080 reference resolution, so landscape sizing can be tuned independently for the Unity Glasses Preview and XREAL display. The world-space `GlassesUiView` HUD remains a separate surface.

## Motion

- Buttons use short colour-tint transitions.
- The navigation arrow uses exponential damping (`ArrowDamping`) instead of snapping.
- The startup spinner rotates continuously; only state changes pulse the arrow.
- Toasts fade and slide out slightly.
- With reduce motion enabled: no slide, no pulse, no spinner rotation, and arrow/compass changes are immediate.

## Fonts and text

`FontProvider.GetFont()` first tries an optional custom TMP font at `Resources/GlassGuideFont`, then falls back to the bundled `LiberationSans SDF` resource, which has full Latin coverage. Every label reads its size, bold/normal style and line spacing from a `UiTypeRole`. Body and caption text wraps; long landmark text uses ellipsis rather than pushing layout off-screen. The existing Text size setting scales body/caption/meta/button/badge roles without shrinking the hero readout.

## What to check by eye

This system has not been verified on a phone or XREAL device. In Game view and on-device, check: startup step legibility, that the overlay disappears after the location fix while landmarks still load, that Settings/Diagnostics are tappable during that time, bold title/body distinction, bottom action spacing in portrait and landscape, that no control overlaps the hero, that the minimap sits below the compass card, that a phone arrival card appears at a waypoint, long Latin landmark extracts, selected option colours, reduce-motion behavior, toast placement with notches, and that glasses mode contains no bright filled panels or center-screen clutter.
