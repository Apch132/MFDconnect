# Native animated systems pages

Current principles for ENGINE and other native systems instruments. The actual ENGINE layouts, simulator-variable matrix, actions and limitations are documented in [ENGINE](../engine.md).

- Visualize the appropriate equipment (Jet, Turboprop, Piston, Helicopter) using the aircraft's real capabilities and measurements. Do not animate an unknown state as normal operation.
- Keep separate engine selection, page state and contextual OSB actions per MFD. Distinguish real measured, derived, unavailable and stale values.
- Keep acquisition, shared domain projection and renderer cadence independent. UI interpolation is presentation-only; do not smooth or mutate aircraft state to hide missing data.
- The current renderer uses `EngineCanvas`, `EngineMechanism`, `EngineSceneKit` and family-specific layouts (such as `JetEngineLayout` and `HelicopterEngineLayout`) under `Controls/Avionics/Systems/`. Consume `EngineMonitor` presentation data, not direct simulator requests.
- Reuse native mechanisms and gauges; preserve resource lifetime and stop render work when the page is inactive. See `SystemsRenderLoop` for the shared systems rendering loop.
- Treat fire, failures, combustion, starter and related alerts as separate observed states. Do not equate absence of combustion with a confirmed failure. Preserve actual SDK units and index conventions.

Check all four propulsion families, independent engine selection, MAIN/SYS and data availability, including reconnect and aircraft change. The original component proposals and wireframes have been superseded by the native implementation.
