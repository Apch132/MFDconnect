# Dedicated physical display controls

Reference HID assignments: GAIN 10/11, CONT 22/21 (up/down), SYM 33/32, DAY/NGT 43/44, BRT press 48, CCW 49, CW 50. Existing parser and rising-edge encoder logic unchanged. No writes to the simulator, HID output report or Windows monitor brightness.

- BRT: software luminance, 5 percentage points per detent, 10–100%. Press toggles a black display veil, without stopping navigation, telemetry or HID input. Press again to wake.
- DAY/NGT: independently adjustable day/night luminance presets (100% and 40% initially). This is a software day/night display preset, not a change of MAP basemap or a complete alternate native palette.
- CONT: software contrast reduction by blending neutral gray over the rendered scene, 65–100%; not physical contrast calibration.
- SYM: OSB labels, native page content opacity (not individual gauge primitives), MAP ownship/traffic icons and custom text symbols; HUD symbology stays untouched. 25–100%. MAP basemap/visibility/camera unchanged; symbol opacity restored after style reload.
- GAIN: HID 10/11 routes to the active RDR/TERR page only. Visual echo intensity (opacity 25–100%, step 5%, default 100%), explicitly labelled VIS GAIN. Per workspace, retained across mode/page changes until window recreation. No change to DEM heights, classification, range, data acquisition or actual sensor sensitivity. WXR/menu/other pages remain unavailable (observed only); no fabricated weather.
- State lives in the navigation endpoint of each workspace, survives page changes, resets on window recreation. No persisted display preference yet. Default keymap and projected runtime receive reference bindings only on unclaimed dedicated inputs; existing saved layout is not rewritten. Dedicated control editing/persistence through the Launcher remains to be implemented.

## Validation

Core reducer and projected keymap tests added. Build and execute locally on Windows, no CI. Verify all button directions and BRT detents, unchanged OSB navigation, OFF/ON without session loss, both modes, minimum/maximum, contrast veil and SYM in MAP and native pages, WebView2 z-order, style reload, no effect on another MFD. No claim of physical panel brightness/contrast protocol or full palette support. GAIN must affect only TERR echo intensity and matching legend swatches, not other controls, radar chrome, or data. Check both endpoints, saturation, mode changes, WXR/menu unavailability and isolation between displays.

## 017.1 — Existing installations / startup

Explicitly instantiate the authoritative Layout service before starting HID readers; the Launcher replaces the Core diagnostic service that otherwise happened to instantiate it in Core tests. A valid older Keymap artefact could remain active until the user opened Layout. Reproject from the existing saved layout, preserving explicit assignments. Runtime diagnostic entries under `MFD Controls` show the startup projection, dedicated binding count, each accepted press/detent resolution, endpoint availability and resulting display state. Regression test added for old persisted Keymap with a customized DAY assignment. Physical confirmation still required; no reset of profiles.

## Owner validation — 13 December 2026

The owner confirmed the physical display controls work after 017.1. GAIN remains intentionally deferred to a future real terrain/weather RADAR page, conditional on feasibility. Before merging, collapse MapLibre 4.7.1's initially expanded compact attribution once on initial load using its native info button; retain all source credits and links and subsequent user toggling. JS syntax and isolated disclosure test passed; new attribution appearance not verified on the physical D1 in this environment. No CI or release.

## 14 December 2026 — Contextual TERR visual gain

Owner requested GAIN wiring directly. Global display reducer still rejects GAIN; the existing navigation endpoint forwards it only to the active radar provider, without additional HID subscription or OSB slot. The terrain-only setting is presentation gain, not real radar receiver sensitivity. The WXR source remains unavailable. Added Core reducer coverage; Windows build and physical D1 validation pending.
