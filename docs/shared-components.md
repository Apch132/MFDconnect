# Shared UI components — WinUI reference

Reusable UI controls live in MFDConnect.UI, not in the dependency-free MFDConnect.Shared contracts project. This component catalogue describes the underlying desktop component library; avionics-specific controls and tokens are documented in [avionics design system](Doctrine/avionics-design-system.md). Use actual XAML resources and source for current details.

## 1. Role

Provide the **official reusable UI component library** for MFDConnect: visual and interaction primitives that every future MFD page (HUD, ENGINE, RADIO, CHECKLIST, …) and, where appropriate, Launcher surfaces compose — without embedding business logic, SimConnect, or Aircraft State.

```text
Aircraft State / session / config (007 · Core · Shared contracts)
    → Page / feature ViewModels (009–010+)
    → Shared Components (008 · MFDConnect.UI.Controls)
    → XAML composition on D1 / Launcher
```

No domain screen is built in module 008. Components receive **injected** presentation data (bindings / dependency properties / ViewModel properties) only.

---

## 2. Audit summary (008.0)

| Existing asset | Role today | Reuse in 008 |
| -------------- | ---------- | ------------ |
| `MFDConnect.UI` | WinUI library: Shell MFD + Launcher pages | **Home** of Shared Components |
| `Themes/DarkTacticalTheme.xaml` | Product visual identity (phosphor, caution/warning, shell styles) | **Extend** — tokens + control styles; do not fork a second theme |
| `Views/ShellView.xaml` | MFD chrome placeholders (HOME · HUD · …) | Consumer later; not a shared control catalogue yet |
| `Views/Launcher/**` | Configurator pages | May consume a subset (Status, Value, Containers); not the design source |
| `design-guidelines.md` §6 | Mandatory UX components | **Authoritative catalogue** for behaviour |
| UI architecture | `UI` → Pages · **Controls** · ViewModels | Formalize `Controls/` here |
| Modules 006 / 007 | Telemetry + domain aircraft state | **Data sources for ViewModels only** — never referenced by controls |
| HTML `prototype/` | Historical UX validation | Reference only — **do not** port HTML patterns as product controls |

### Boundary clarification (audit)

| Concept | Module / project | Is |
| ------- | ---------------- | -- |
| `MFDConnect.Shared` | Contracts / DTOs | Not UI |
| Shared Components (008) | `MFDConnect.UI.Controls` | Reusable WinUI controls + control-level VMs if needed |
| Page ViewModels / pages | 009–010+ | Compose controls; own domain bindings |
| Navigation routing (HOME / BACK / Action·Selection) | **009** | Not 008 |
| Dense HUD symbology renderer (Win2D / Composition / Controls) | Open at the time of this architecture review | Decide by measurement; gauges may start as WinUI Controls |

### Inconsistencies noted (resolved in 008.1 where applicable)

- **008.1** introduced `Controls/Layout` and `Controls/Containers`.
- UI project references **Core** for Launcher/Shell composition; Shared Components code must still treat Core / Aircraft State / SimConnect as **forbidden imports** (see §5). Enforced by structural tests.
- Flow diagram in 007.5 still said “ViewModels / Pages (008+)” — corrected: **008 = components**; pages = **010+**, routing = **009**.

### Dependency matrix (target for component code)

| From | May reference |
| ---- | ------------- |
| Shared Components (controls) | WinUI / Windows App SDK · CommunityToolkit.Mvvm (control VMs) · `MFDConnect.UI` theme resources · `MFDConnect.Shared` geometry/constants · optionally thin presentation types colocated in UI |
| Shared Components | **Must not** reference Core · SimConnect · Hardware · Integrations · Persistence · Configuration · Launcher · MSFS SDK |
| Page ViewModels | Core / Shared contracts as today · compose Shared Components |
| `MFDConnect.Shared` (project) | Remains non-UI — no XAML controls here |

**Forbidden:** control code that calls `IAircraftStateService`, `ITelemetryProvider`, SimConnect types, HID, or invents avionics values.

---

## 4. Layer responsibilities

| Project | Owns (008) | Must not |
| ------- | ---------- | -------- |
| **`MFDConnect.UI`** | Controls, control styles, optional control ViewModels, theme extensions for catalogue | Domain rules; SimConnect; Aircraft State APIs inside controls |
| **`MFDConnect.Shared`** | Unchanged contracts/DTOs consumed by page VMs | XAML / controls |
| **`MFDConnect.Core`** | Unchanged domain / session | UI controls |
| **Launcher** | Composition root only; may host controls later via existing UI refs | Own a parallel component library |
| **SimConnect / Hardware / …** | Unchanged | UI |

### Separation (mandatory)

```text
Shared Components (visual / interaction shell)
    ≠  Page ViewModels (domain binding / commands)
    ≠  AircraftState / IAircraftStateService (007)
    ≠  AircraftStateSnapshot / ITelemetryProvider (006)
    ≠  Navigation router (009)
    ≠  MFDConnect.Shared project (DTOs)
```

---

## 5. Invariants (frozen)

1. Shared Components live in **`MFDConnect.UI`** — **no new csproj** for 008.
2. Physical home: folder **`Controls/`** (and subfolders per family) — matches the UI architecture.
3. Components are **UI-only**: no references to Core, SimConnect, Aircraft State, Launcher, Hardware, Integrations, Persistence, Configuration, or MSFS SDK from control code.
4. All domain data is **injected** by consuming ViewModels (bindings / DPs / methods). Controls never fetch telemetry or domain state.
5. **No domain logic** inside controls (no unit conversion policy beyond display formatting helpers that are pure/presentation; no AP laws; no SimVar writes).
6. Default visual identity is **Dark Tactical** — extend `DarkTacticalTheme.xaml` (and related dictionaries); do not invent a second product theme for MFD chrome.
7. Interaction doctrine: **non-touch**; focus, selection, and commit are driven by physical commands via page VMs — controls expose clear focus/selection visuals, not mouse-first UX.
8. Mandatory doctrine catalogue (`UI_DOCTRINE` §6) is **in** scope: Numeric editor · List · Status · Gauge · Value/unit · Confirmation.
9. Status semantics follow doctrine levels; **never color-only** for critical state.
10. Unavailable / unsupported / not-implemented states are **honest** — never fake a gauge or numeric value.
11. Prefer **composition** of small primitives over one-off page-local XAML copies.
12. Naming convention: `{Name}View` for reusable views/controls (e.g. `NumericEditorView`, `StatusBadgeView`, `VerticalGaugeView`).
13. Performance: avoid full visual-tree rebuild on every telemetry tick; bind to stable templates; no SimConnect/domain work on UI thread inside controls.
14. Accessibility: text + iconography + placement reinforce color; readable at MFD viewing distance (acceptance: doctrine §31).
15. Module **006** and **007** stay **unchanged** by 008.
16. **No domain screens** in any 008.x step.

---

## 6. Component families (catalogue)

Families group physical folders and namespaces. **Doctrine-mandatory** items are marked ★.

### 6.1 Layout — **008.1 delivered**

| Component | Role |
| --------- | ---- |
| `PageLayoutView` | Page structure: optional header + body |
| `HeaderBarView` | Structural title / subtitle / trailing strip (not 008.5 `PageTitleView`) |
| `SectionContainerView` | Titled section host (SectionHeader + body) |
| `ContentPanelView` | Padded content host |
| `MfdContentFrameView` | D1 physical frame: hidden band + `768×768 @ y=256` viewport + safe padding |
| `GridBandView` | Two-column band / SplitPane presentation helper |

**Not retained:** `FooterBar` as a shared control — Launcher footer remains page-local chrome.

### 6.2 Navigation chrome *(not module 009 routing)* — **008.5** ✅

| Component | Role |
| --------- | ---- |
| `NavigationBarView` | Horizontal softkey / page cue strip (LEFT/RIGHT) |
| `BreadcrumbView` | Path segments chrome |
| `TabStripView` | Horizontal tab strip (LEFT/RIGHT) |
| `PageTitleView` | Page identity + mode cue |
| `SectionHeaderView` | Standalone section header (title / subtitle / trailing) |

Routing, BACK/HOME stack, and Action vs Selection policy remain **009**.

### 6.3 Indicators ★ — **008.2 progress/level/trend · 008.3 flags/modes delivered**

| Component | Role | Step |
| --------- | ---- | ---- |
| `ProgressBarView` | Horizontal normalized bar | **008.2** |
| `ProgressBarVerticalView` | Vertical normalized bar | **008.2** |
| `LevelIndicatorView` | Discrete segmented level | **008.2** |
| `TrendIndicatorView` | Rising / falling / flat cue | **008.2** |
| `FlagIndicatorView` | Discrete OFF / ON / ARMED / LATCHED flags | **008.3** |
| `ModeIndicatorView` | Mode text pill (not color-only) | **008.3** |
| `AnnunciatorView` | Lit caption with severity | **008.3** |
| `BooleanFlagView` | Simple boolean ON/OFF with caption | **008.3** |

Deferred catalogue extras: `ActivityBeacon`.

### 6.4 Gauges ★ — **008.3 delivered**

| Component | Role |
| --------- | ---- |
| `LinearGaugeView` | Horizontal bar with thresholds, label/value/unit, ticks |
| `ArcGaugeView` | Arc / tape-style with zones |
| `CircularGaugeView` | Circular gauge with needle + zones |
| `TickScaleView` | Graduation / tick strip (composable) |

Deferred catalogue extras: `VerticalGaugeView` · `NumericBarGaugeView` · `DualGaugeView`.

Presentation inputs: value, min/max, thresholds (caution/warning), quality/availability — all injected.

### 6.5 Value displays ★ — **008.2 delivered**

| Component | Role |
| --------- | ---- |
| `ValueDisplayView` | Raw value text with honest unavailable |
| `ValueWithUnitView` | `245 kt`, `8 500 ft`, … |
| `LabeledValueView` | Label + value + unit row |
| `DigitalReadoutView` | Monospace phosphor digital digits |

### 6.6 Status ★ — **008.2 delivered**

| Component | Role |
| --------- | ---- |
| `StatusBadgeView` | Semantic level + text (+ optional glyph) |
| `ConnectionIndicatorView` | Connection state dot + label |
| `StateIndicatorView` | Discrete ON/OFF (or custom) with caption |
| `SeverityIndicatorView` | Severity glyph + label |

Levels (doctrine): `NORMAL` · `INFORMATION` · `CAUTION` · `WARNING` · `FAILED` · `UNAVAILABLE` · `NOT IMPLEMENTED`.

### 6.7 Containers — **008.1 delivered**

| Component | Role |
| --------- | ---- |
| `PanelCardView` *(Card)* | Group related readouts when grouping aids scan — avoid decorative cards |
| `GroupBoxView` | Labeled group with phosphor-dim border |
| `BorderedPanelView` | Simple bordered surface |
| `ScrollRegionView` *(ScrollContainer)* | Predictable scroll host; D1-aware padding; programmatic offset for physical UP/DOWN |

### 6.8 Overlays — **008.5** ✅

| Component | Role |
| --------- | ---- |
| `ModalOverlayHost` | Dimmed host for confirmation / blocking prompts (`Body` ContentProperty) |
| `LoadingOverlayView` | Full-surface loading message |
| `BusyIndicatorView` | Compact busy cue (glyph + label) |
| `BlockingMessageView` | Blocking message — physical VALIDATE acknowledge |

Optional later: `ToastCue` — only if doctrine-compatible; default prefer Status.

### 6.9 Diagnostics *(UI primitives)* — **008.5** ✅

| Component | Role |
| --------- | ---- |
| `DiagnosticBannerView` | Full-width diagnostic banner (level + text + glyph) |
| `DiagnosticCardView` | Title / detail / level card (VM injects strings/enums — never Core types) |
| `EmptyStateView` | Empty list / no-data message |
| `ErrorStateView` | Error state surface |
| `OfflineStateView` | Offline / disconnected state |

### 6.10 Common controls ★ — **008.4** ✅

| Component | Role |
| --------- | ---- |
| `NumericEditorView` | Shared numeric editing (LEFT/RIGHT field, UP/DOWN, VALIDATE/BACK) |
| `StepperControlView` | Coarse/fine stepper chrome (UP/DOWN) |
| `SelectableListView` | Shared selection list (checklist, FPL, settings, …) |
| `MenuListView` | Menu-oriented list (header + chevrons) |
| `ListItemView` | Stable-height list / menu row |
| `ConfirmationDialogView` | Destructive / significant confirm — physical-button operable |
| `ActionPromptView` | Compact VALIDATE / BACK prompt |

---

## 7. Principles

### 7.1 Purely visual components

- No services, no DI in the control itself.
- Dependency properties / `x:Bind` inputs only.
- Examples: `ValueWithUnitView`, `LinearGaugeView`, `StatusBadgeView` (when level+text are bound).

### 7.2 ViewModel-driven components

- Complex interaction (numeric editor, list, confirmation) may use a **control-level** ViewModel or code-behind state machine that is still **presentation-only**.
- Page ViewModel owns domain values, ranges, commit commands, and OSB mapping.
- Control VM never references Aircraft State / telemetry.

### 7.3 Reuse

- One numeric editor behaviour for all numeric families (COM, HDG, ALT, …) — doctrine §6.1.
- One list behaviour for all selection lists — doctrine §6.2.
- Page-local duplicates of these patterns are **rejected** in review.

### 7.4 Composition

- Pages assemble gauges + values + status + chrome; pages do not re-implement gauge drawing.
- Prefer small primitives composed into denser blocks over mega-controls tied to one page.

### 7.5 Dark Tactical

- Phosphor / caution / warning / OK / error / disabled tokens come from the shared theme.
- Controls consume theme resources; no hard-coded one-off colors per page without theme keys.

### 7.6 Performance

- Target: UI shell remains responsive (60 FPS shell target).
- No layout thrash on every domain publish; use incremental property updates.
- Heavy symbology: defer to measured renderer choice (open); start gauges as WinUI where sufficient.

### 7.7 Accessibility / readability

- Meet doctrine §31 acceptance criteria applicable to components.
- Critical state ≠ color alone; units visible; focus always visible when component is interactive.

### 7.8 No domain logic

- Formatting display strings may live in UI helpers if pure.
- Range enforcement for commit may live in editor **only** as presentation rules supplied by the page (min/max/step injected).
- Writing to the simulator is **never** a control responsibility.

---

## 8. Physical organization

```text
src/MFDConnect.UI/
├── Themes/
│   ├── DarkTacticalTheme.xaml          # merges tokens + chrome / control styles
│   ├── Tokens/
│   │   └── DarkTacticalTokens.xaml     # palette · spacing · margins · radii · typography · status · D1 helpers
│   └── ThemeTokenKeys.cs               # stable key contract
├── Controls/
│   ├── SharedComponentsCatalog.cs
│   ├── Layout/
│   │   ├── PageLayoutView
│   │   ├── HeaderBarView
│   │   ├── SectionContainerView
│   │   ├── ContentPanelView
│   │   ├── MfdContentFrameView
│   │   └── GridBandView
│   ├── Containers/
│   │   ├── PanelCardView
│   │   ├── GroupBoxView
│   │   ├── BorderedPanelView
│   │   └── ScrollRegionView
│   ├── Navigation/                     # 008.5
│   ├── Indicators/                     # 008.2 progress/level/trend · 008.3 flags/modes
│   ├── Gauges/                         # 008.3
│   ├── Values/                         # 008.2
│   ├── Status/                         # 008.2
│   ├── Overlays/                       # 008.5
│   ├── Diagnostics/                    # 008.5
│   └── Common/                         # 008.4
├── Views/                              # Shell + Launcher + future Pages (010+)
└── ViewModels/                         # Shell + Launcher + future page VMs
```

**Namespaces:** `MFDConnect.UI.Controls.{Family}`  
**Naming:** `{Name}View` for user controls / reusable views; styles `Mfd{Name}Style` where needed.

**008.1 theme decision:** sibling token dictionary merged into `DarkTacticalTheme.xaml` — single product identity, no second theme.

---

## 9. Data flow (frozen)

```text
IAircraftStateService / session / config
        │
        ▼
Page ViewModel (010+)  ──binds props / commands──►  Shared Component
        ▲                                              │
        │                                              │ raises presentation events
        └──────── OSB / encoder via Hardware (005) ───┘
                  mapped by page / navigation (009)
```

Components are **dumb terminals** relative to the domain. Honesty of values is the ViewModel’s duty; components must still refuse to imply validity when bound quality says unavailable (e.g. show `UnavailableValueView` pattern).

---

## 10. Testability

| Approach | Use |
| -------- | --- |
| Pure helpers (formatters, status→brush key maps) | xUnit in `MFDConnect.UI.Tests` |
| Control ViewModel state machines (editor/list) | xUnit without WinUI host where possible |
| Theme / structural | Parse token XAML keys · catalogue types · forbid Core/SimConnect usings in `Controls/` |
| XAML visual smoke | Manual / later UI test harness — avoid fragile WinUI testhost in CI if current policy holds |

**008.1:** `SharedComponentsFoundationTests` — tokens present, theme merge, catalogue, isolation, D1 geometry helpers, type loadability.  
**008.2:** same suite + `StatusSemantics` / `ValuePresentation` / `TrendSemantics` maps · Status/Values/Indicators catalogue + XAML on disk.  
**008.3:** same suite + `GaugeSemantics` / `FlagSemantics` · Gauges catalogue + Flag/Mode XAML on disk.  
**008.4:** same suite + `NumericEditorSemantics` / `ListSemantics` / `ConfirmationSemantics` · Common catalogue + XAML on disk.  
**008.5:** same suite + `NavigationSemantics` / `OverlaySemantics` / `DiagnosticSemantics` · Navigation / Overlays / Diagnostics catalogue + XAML on disk.

---

## Reproducible checks

**Theme:** Token keys present; Shell/Launcher still merge `DarkTacticalTheme.xaml`; Status/Value/Progress/Gauge/Flag/Numeric/List/Confirmation/Navigation/Overlay/Diagnostic styles present; brush fallbacks resolve via theme keys only.

**Isolation:** No `using` of Core / SimConnect / Aircraft State / Hardware / Launcher inside `Controls/`.

**D1:** `MfdContentFrameView` helpers match `D1Geometry`.

**Catalogue:** 51 controls · 10 families · docs ↔ `SharedComponentsCatalog` ↔ disk aligned.

**Status / Values / Gauges / Common / Navigation / Overlays / Diagnostics:** Unavailable quality → `UNAVAILABLE` text; status/flag/list/diagnostic labels accompany color; zones map to caution/warning brushes; editor/list/confirm/nav/blocking physical APIs present.

**Regression:** Existing Launcher + Shell still compose; full test suite green.

**Parking (not in freeze):** Dual/Vertical gauges; ToastCue; ActivityBeacon; FocusRing / OSB strip variants beyond NavigationBar.
