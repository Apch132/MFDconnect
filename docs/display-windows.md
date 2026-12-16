# Windows displays & D1 placement (004.5 · 008.6D · 008.6F)

## APIs retained

| API | Role |
| --- | ---- |
| `EnumDisplayMonitors` / `GetMonitorInfo` (user32) | Enumerate monitors, bounds, work area, device name |
| `GetDpiForMonitor` (Shcore) | Effective DPI → scale factor (stored; layout uses `XamlRoot.RasterizationScale`) |
| WinUI `AppWindow.MoveAndResize` + borderless / desktop `OverlappedPresenter` | PhysicalD1 fullscreen or DesktopFallback resizable window |

No VID/PID/EDID is invented. Confirmed D1 classification is therefore not emitted in this module.

## Windows display numbers

Numbers are parsed from device names `\\.\DISPLAYn` when present, otherwise assigned by enumeration order (primary first). This approximates the Windows Settings list but is **not** a guaranteed 1:1 mapping across all drivers/reorders. Persist `ExternalId` (device name), not the number alone.

## Display modes (008.6F)

Per-instance explicit mode — **not** inferred solely from monitor size at render time.

| Mode | Window | Content |
| --- | --- | --- |
| **PhysicalD1** | Borderless fullscreen on associated monitor | Calibrated viewport `768×768 @ (0, 256)` — behaviour validated in 008.6D |
| **DesktopFallback** | Normal chrome, resizable, default ~900×900 (clamped), centered on monitor | Square 1:1 content centered + scaled to client; **no** OffsetY=256 |

- Persist `displayMode` on each instance in `launcher-configuration.json`.
- First association seeds mode from target expected geometry (D1 sizes → PhysicalD1, else DesktopFallback).
- Displays page can force either mode; no silent flip after Save.
- Multiple instances may use different modes.

## Coordinates & DPI (008.6D / PhysicalD1)

- Bounds come from `MONITORINFO` in **physical pixels** of the virtual desktop (negative X/Y supported).
- `AppWindow.MoveAndResize` uses those physical bounds **directly** — window covers the full monitor (no desktop gap, no centering).
- XAML lays out in **DIPs**. Physical viewport calibration is converted **once** via `D1DipConverter` + `XamlRoot.RasterizationScale`.
- Never multiply by monitor DPI a second time on top of rasterization scale.
- Nominal viewport: **768 × 768 @ (0, 256)** inside a **768 × 1024** physical frame (when the monitor is nominal D1).

## Runtime host

| Item | PhysicalD1 | DesktopFallback |
| --- | --- | --- |
| Content | `MfdRuntimeHostView` Stretch, calibrated Top-Left viewport | Same host · centered square scaled to window |
| Presenter | Borderless, not user-resizable | Title bar + resizable / maximizable |
| Placement | Monitor origin + full monitor size | Centered square ≤900 px |
| Status | Same `RuntimeStateSnapshot` via `MfdRuntimeStateHub` | Same |

The Launcher remains a normal desktop window.

## Calibration

Persistable per instance via `ILauncherConfigurationService.SetCalibration` / JSON `calibration`.

| Field | Nominal |
| --- | --- |
| OffsetX | 0 |
| OffsetY | 256 |
| Width | 768 |
| Height | 768 |
| SafeInset | 8 (optional lateral guide) |

Displays page: nudge fine (±1) / coarse (±8), Apply (live hub), Save, Restore nominal, Toggle mire.

Calibration is for **fine physical fit** on PhysicalD1 after fullscreen/DPI are correct — not applied as D1 offset in DesktopFallback.

## Classification

| Level | Meaning |
| --- | --- |
| Confirmed | Reserved for strong multi-signal evidence (EDID/etc.) — unused without real proof |
| Probable | Portrait `768 × 1024` (± orientation/name hints) |
| Generic | Any other usable screen (manual association → seeds DesktopFallback) |
| Unsupported | Unavailable |

## Association

1. Persisted `ExternalId`
2. Manual Windows display number
3. Unique Confirmed (future)
4. Unique Probable
5. Otherwise unresolved (no arbitrary first-screen pick)

### Auto-setup (008.6A–C / 008.6F)

At Launcher startup / Displays refresh / Hardware refresh / `DevicesChanged`, `LauncherPhysicalSetupService`:

- normalizes duplicate `displayTargets` / `hardwareTargets` by `ExternalId`;
- renames legacy `Demo MFD (simulated)` → `MFD 1`;
- when **exactly one** Probable/Confirmed D1 is observed → upserts an Automatic display target, binds the primary enabled instance, sets **PhysicalD1**;
- when **exactly one physical MFD unit** is observed → upserts hardware target and binds;
- never promotes Probable → Confirmed / invents unsupported MFDs;
- never silently replaces a valid Manual association pointing elsewhere.

Manual association remains the fallback. Displays and Hardware pages expose **Disassociate** / **Remove**. Upserts are idempotent (no duplicate ExternalId rows).

## Hot-plug

Topology changes refresh observed state and set `HasPendingDisplayChange`. Open windows are **not** relocated live — Stop / Start reapplies placement. Live calibration nudges update open runtime viewports via `MfdRuntimeCalibrationHub`. Auto-setup re-runs on display change but respects Manual associations.

## Visible before Ready (010.2B)

Symptom fixed: session `Running` + instance `Ready` while no MFD window was on screen.

| Rule | Detail |
| --- | --- |
| Ready gate | `LifecycleState.Ready` only after `WindowCreated` + HWND + `AppWindow.IsVisible` |
| Activation order | `Activate` → `MoveAndResize` → `Show` → `Activate` → re-`MoveAndResize` (secondary monitors) |
| Placement | `WindowPlacementValidator` requires ≥64×64 px intersection with an active display |
| Fallback | Explicit `DesktopFallback` on primary/work area when requested rect is off-screen; `PlacementFallbackUsed=true` in diagnostics |
| Start order | MFD windows created **before** telemetry/SimConnect shared resources |
| SimConnect | Connecting / Faulted / Disconnected must not block or tear down visible windows |
| Lifetime | Strong `Window` ref on `WinUiMfdRuntimeInstance` + orchestrator `_instances`; `Closed` syncs snapshot |

Diagnostics per instance: `WindowCreated`, `Hwnd`, `AppWindowId`, `DispatcherThreadId`, `TargetDisplay`, `RequestedBounds`, `AppliedBounds`, `IsVisible`, `IsClosed`, `LastWindowTransition`, `LastWindowError`, `PlacementFallbackUsed` (also mirrored in session diagnostics lines).

## Smoke checklist

**PhysicalD1:** unique D1 + CarrierAce → Launchable → Start → full D1 coverage, calibrated viewport, coherent runtime status → Stop.

**DesktopFallback:** associate generic display (or force mode) → Start → resizable square window, centered content, no tiny top-left viewport → Stop.

**Without D1:** associate a generic display manually → DesktopFallback → Start → usable desktop window → Stop.
