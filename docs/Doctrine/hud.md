# HUD symbology and measured attitude conventions

The HUD is an aircraft-agnostic, full-bleed native page with an absolute black background (`#000000`). Its physical OSB bindings remain active without painting OSB flags. HOME remains the navigation root. Display values depend on actual available aircraft state.

## SimConnect sign conventions

These conventions were established during physical HUD testing and are implemented in `HudAttitudeConventions` and `HudSymbologyProjector` in Shared.

- Raw `PLANE PITCH DEGREES` > 0 means nose down; raw `PLANE BANK DEGREES` > 0 means left wing down.
- Screen +Y is downward; WinUI positive rotation is clockwise. The aircraft symbol is fixed. The horizon and its pitch ladder move together.
- Horizon Y = −rawPitch × pixelsPerDegree; rotation = rawBank. A positive pilot pitch-ladder mark is above the horizon (−mark × pixelsPerDegree).
- Flight-path marker: positive AoA moves the marker down relative to the fixed boresight, not relative to the horizon. Approximate raw air-path pitch is rawPitch + AoA. This is a longitudinal air-relative approximation, not a full ground velocity vector (no wind/sideslip projection). The corrected formula replaces the earlier pitch-minus-AoA rule.
- The altitude tape uses indicated altitude; radio altitude and AGL remain separate quantities.

## Telemetry and presentation

Use the shared native acquisition described in [SimConnect](../simconnect.md). No independent HUD polling loop or competing connection. Render from shared state, interpolate presentation only and never invent missing values. Preserve the existing symbol layout, aircraft reference and attitude signs.

## Validation

Compare with simulator instruments in level flight, climb/descent, left/right roll, turns, heading wrap and data-loss transitions. Check full-bleed D1 geometry. Historical tests of grouped polling and push/fallback informed the current native acquisition; they no longer describe the active transport. See [validation](../validation.md).
