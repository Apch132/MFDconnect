# MFDConnect documentation

Current version: `2.0.0`. MFDConnect is a native Windows application for Microsoft Flight Simulator 2024 and compatible WINWING / WINCTRL MFD hardware with the D1 display. This index separates current user/developer references from reproducible technical investigations. Historical measurements and probe results are not release-wide guarantees.

## User and developer guides

- [Launcher and configuration](launcher.md) — MFD, Tactical Kneeboard and Classic presentations, session controls, display association and settings.
- [Civil avionics](civil-avionics.md) / [avionique civile](civil-avionics.fr.md) — MIL/CIV switch, PFD, SVS, FPL, NEAREST, civil systems and synthetic FLIR.
- [MFD pages](mfd-pages.md), [ENGINE](engine.md), [map](map.md), [radar](radar.md), [traffic](traffic.md), [navigation aids](navaids.md).
- [Hardware](hardware.md), [CarrierAce HID mapping](CARRIERACE-MFD-C-HID.md), [OSB layout](osb-layout.md), [physical controls](physical-controls.md), [display windows](display-windows.md).
- [Changelog](../CHANGELOG.md), [2.0.0 patch notes](release/PATCH-NOTES-2.0.0.md), [French README](../README.fr.md).
- [Layout builder](mfd-layout-builder.md), [keymap builder](keymap-builder.md), [builder](builder.md).
- [SimConnect](simconnect.md), [telemetry catalogue](telemetry-catalog.csv), [physical acquisition](simconnect-physical.md), [aircraft state](aircraft-state.md).
- [EFB Community bridge](efb-bridge.md), [aircraft icons](aircraft-icons.md).
- [Windows installer](../tools/Installer/README.md) — prerequisites, setup, updates and removal.
- [Diagnostics](diagnostics.md), [validation](validation.md), [shared components](shared-components.md).

## Current design and engineering reference

- [Design guidelines](Doctrine/design-guidelines.md)
- [MFD design](Doctrine/mfd-design.md) — 768 × 768 useful display area within the D1's 768 × 1024 display.
- [Avionics design system](Doctrine/avionics-design-system.md) — separate avionics and launcher tokens.
- [HUD](Doctrine/hud.md) — symbology and measured attitude conventions.
- [Animated systems](Doctrine/animated-systems.md) — real-data presentation, no invented indications.

The Launcher configures hardware, display targets and bindings; the MFD runtime is separate. A single SimConnect acquisition serves independent runtime consumers. Core projects telemetry into shared presentation contracts; UI controls consume shared values, without direct simulator or hardware dependencies.

## MAP packaging

The executable map host lives in `src/MFDConnect.UI/Assets/Map/`. It must be copied to the application output as `Assets/Map/map.html` with its scripts and accompanying resources. `MapBridge.ResolveDefaultHostHtmlPath()` also supports the referenced-project output path. MapLibre custom styles with text labels require a valid glyphs URL. Preserve attribution and third-party notices.

## Research and reproducibility

The HID report layout and mappings, SimConnect ABI and performance investigation, TFC range and origin limitations, NAVAID facility parsing, WXR export experiments and EFB bridge protocol are retained for independent developers. See the hardware and acquisition guides above. Experimental measurements are identified as such.

## Validation

Use the Windows x64 commands in the [README](../README.md) and the [validation guide](validation.md). Automated tests do not establish physical display geometry, live simulator data correctness or redistribution rights. Weather radar has no verified external native weather return source; WXR and MAP WX remain unavailable. Optional EFB and artwork distribution must follow their documented terms. See [third-party notices](../THIRD-PARTY-NOTICES.md).
