# MFDConnect — display and interaction guidelines

Current design principles for contributors. MFDConnect is an aircraft-agnostic simulator instrument, not a reproduction of one aircraft's avionics.

- The Launcher is a Windows configuration application with three presentations (MFD, Tactical Kneeboard, Classic). All share services, settings and session controls. The operational MFD is a separate display.
- Normal in-flight interaction uses the physical MFD controls and contextual OSB bindings. Do not require touch input on D1. Preserve HOME/BACK semantics and each instance's configured bindings.
- Keep essential content inside the 768 × 768 visible area; see [MFD design](mfd-design.md) and [OSB geometry](../osb-layout.md).
- Maintain a black avionics background, readable instrumentation and consistent state semantics. Cyan identifies navigation, green normal/active, amber caution, red warning/fault, magenta flight-plan information. Do not rely on color alone.
- Show unavailable or stale data honestly. Do not fabricate values, alerts or animations. Do not infer sensor availability from a plausible zero.
- UI consumes shared presentation contracts. Simulator and HID acquisition belong outside page controls. Reuse shared components, keep renderer work independent of telemetry callbacks and dispose subscriptions when they are no longer required.
- Preserve the existing [HUD symbology](hud.md), [avionics tokens](avionics-design-system.md) and [animated-systems.md](animated-systems.md) principles. Current implementation and physical observations take precedence over old layout proposals.

Check display geometry, readability, navigation, preferences, availability transitions and physical controls after changes. See [validation](../validation.md).
