# MFD pages — navigation and instruments

The active product includes HOME, HUD, MAP, ENGINE, fuel, electrical, hydraulic, gear, radio, autopilot, HSI, environment, checklist, information, settings and hardware views. Version 2.0.0 also provides the civil PFD, FPL, NEAREST and civil system presentations, plus synthetic FLIR from the military HUD. Use [civil avionics](civil-avionics.md), [ENGINE](engine.md), [MAP](map.md), [EFB](efb-bridge.md) and [Layout / Key Bindings](mfd-layout-builder.md) for current behavior. The following page contracts retain useful projection and routing details from earlier development. Historical page layouts and examples are not current screenshots or feature-completeness claims.

### Runtime vs Builder navigation (012.5 — frozen)

| Route | Controlled by | Notes |
| ----- | ----------- | ----- |
| HOME / BACK / page→page (delivered `mfd.page.*`) | **Builder** (`IBuilderNavigationService`) | No hard-coded `switch` in the OSB bridge |
| Contextual actions (FUEL/ELEC/… sections, SETTINGS, MAP, …) | **Builder** (78 function IDs migrated) | `PageActionId` → `InvokePageAction` |
| OSB UI chrome | **Builder** (`BuilderRuntimeOsbSurface`) | Exclusive — no `ForPage` on the UI side |
| `ForPage` / actions without `FunctionId` | **Frozen temporary** tests / residual | `BuilderTemporaryGateways` (count = 4) |
| `mfd.page.diagnostics` | Reserved | Not rendered |

Builder persistence: `%LocalAppData%\MFDConnect\builder-definition.json`.
**Home:** `MFDConnect.UI` (`Navigation/`, `ViewModels/Mfd/`, `Views/Mfd/`, `Map/`, `Assets/Map/`) · projection / tracking in `MFDConnect.Core.Map` / `MFDConnect.Core.Settings` / `MFDConnect.Core.Hardware` · contracts in `MFDConnect.Shared` · bridge in `MFDConnect.UI.Map`  
**Upstream (frozen):** 006 SimConnect · 007 Aircraft State · 008 Shared Components · 009.5–010.5 systems / checklist / MAP foundation / SETTINGS / HARDWARE · **011.0–011.6** MAP

Related: [`docs/README.md`](README.md) · [`docs/map.md`](map.md) · [`docs/aircraft-state.md`](aircraft-state.md) · [`docs/simconnect.md`](simconnect.md) · [`docs/shared-components.md`](shared-components.md) · [`docs/hardware.md`](hardware.md) · [`docs/Doctrine/design-guidelines.md`](Doctrine/design-guidelines.md)

> **V1 product note**: the pages listed here are **provisional functional implementations**. The V1 release requires a **final MFD UI** (module 016), the **Builder** (012) and the **Keymap Builder** (013). Do not treat these raw screens as the release interface.

---

## 1. Audit — telemetry already exploitable

Pages bind **only** to `IAircraftStateService` / `AircraftState` for aircraft domain data. They never invent values.

| Facet | Fake | Live SimConnect | Pages |
| ----- | ---- | --------------- | ----- |
| Identity (title / ATC) | Yes | Partial | HOME · INFO |
| Attitude / heading | Yes | Yes | HUD · **HSI** · **ENV** (WCA) |
| Speeds (IAS / GS / VS) | Yes | Yes | HUD · **HSI** (ETA / WCA) · **ENV** (WCA) |
| Altitude indicated / radio / pressure | Yes | Yes | HUD · **ENV** (density alt) |
| Temp / QNH / wind / visibility / precip / ice | Yes | Yes (010.0 expanded) | HUD · **HSI** (WIND) · **ENV** |
| Simulator time (Zulu / Local) | Yes | Yes (010.0 mapped) | **ENV** · INFO |
| Surface phase | Yes | Yes | HUD · INFO · **GEAR** |
| Engines count + power + throttle + combustion | Yes | Yes (009.3) | ENGINE · INFO |
| Systems bag (Fuel / Electrical / …) | Partial | Yes (009.5 / 009.9) | INFO · **FUEL · ELEC · HYD · GEAR · RADIO · AP · HSI** |
| Navigation crumbs + NAV OBS/CDI/bearing | Partial | Yes (009.9 mapped) | **HSI** |
| Collector metrics / availability | — | Health + tracker | INFO (diagnostic seam) |
| Checklist engine (DEMO catalogue) | In-memory | Not required | **CHECKLIST** (010.1) |
| Position lat/lon (+ heading) | Yes | Yes | **MAP** (010.2) · HUD · HSI |
| MAP overlays / weather radar UI | — | Contracts only | Out of 010.2 render |

Honesty helpers:

- `TelemetryDisplay` — formats `TelemetryValue<T>` without inventing samples (`—` / `N/S` / `N/A`).
- `SystemsAvailability` / `SystemsDisplayRow` / `SystemsIndexedItem` / `SystemsFacetStatus` — reusable systems presentation (009.7+).

**INFO exception (documented):** the diagnostic page also reads `ITelemetryProvider.Health` and `ISimVarAvailabilityTracker` — not for inventing aircraft values, only for collector / availability observability.

**CHECKLIST exception (documented):** the checklist page binds to `IChecklistEngine` only — independent of AircraftState / SimConnect. Manual validation is the only active behaviour in 010.1.

**MAP note (011.6 freeze):** the MAP page binds to `IMapRuntimeCoordinator` (AircraftState → tracker → trail → FPL source → traffic source → weather source → navigation source → airspace source → themes → providers → overlay manager) via `IMapBridge.TryApplyRuntime` → WebView2/MapLibre. No direct SimConnect access. Ownship + session trail + Flight Plan + Waypoints + Traffic + Weather + Navigation + Airspaces live — theme/provider/FPL/waypoint/traffic/weather/navigation/airspaces updates are incremental — Airport/HSI/Fuel/User stay `NOT IMPLEMENTED`. FPL/WPT/Traffic/Weather/Navigation report `UNAVAILABLE` until ingest (never invented). Airspaces start `NOT_IMPLEMENTED` (no real provider). Remaining domain (animated radar · airports · real weather providers · tile cache) → Parking.

**SETTINGS note (010.3):** runtime MFD menu — **not** the Launcher configuration panel. Binds to `ILauncherConfigurationService` (DAY/NGT only), `IDiagnosticService`, `IAircraftStateService` (identity read-only), and `ProductInfo`. Unsupported software levels stay **NOT IMPLEMENTED**.

**HARDWARE note (010.4):** runtime observation page — **not** the Launcher Hardware panel. Binds to `IHardwareProvider`, `IDisplayProvider`, `IHardwareInputBus`, `IDiagnosticService`, and optional `IHardwareInputReaderHost`. No HID/mapping/calibration/association edits.

---

## 2. Architecture retained

```text
CarrierAce HID (HidSharp)
  → IHardwareInputReader (CarrierAceHardwareInputReader)
    → IHardwareInputBus.Publish
    → IMfdOsbNavigationBridge
    → IFunctionBindingResolver + MfdDefaultOsbBindings
    → IMfdNavigationEndpointRegistry (per instance)
    → IMfdNavigationService (Transient per window)
    → Page ViewModels → Shared Controls
```

Systems domain path (009.7):

```text
AircraftState.Systems
  → *SystemsProjector (Core, pure)
  → Presentation model (Shared.Models.Mfd)
  → *SystemsPageViewModel
  → Page XAML (functional layout only)
```

Checklist path (010.1):

```text
DemoChecklistCatalog (DEMO)
  → ChecklistEngine (IChecklistEngine)
  → ChecklistPresentationProjector
  → ChecklistPageViewModel
  → ChecklistPage.xaml
```

MAP path (010.2):

```text
AircraftState
  → MapProjectionService (IMapProjectionService)
  → MapPageViewModel
  → MapBridge (IMapBridge) → WebView2 → MapLibre → OSM
```

SETTINGS path (010.3):

```text
ILauncherConfigurationService (UxProfile.BrightnessMode)
IDiagnosticService / IAircraftStateService / ProductInfo
  → SettingsPresentationProjector (Core, pure)
  → SettingsPageViewModel
  → SettingsPage.xaml
```

HARDWARE path (010.4):

```text
IHardwareProvider / IDisplayProvider / IHardwareInputBus
IDiagnosticService / IHardwareInputReaderHost? / ProductInfo
  → HardwareRuntimePresentationProjector (Core, pure)
  → HardwareRuntimePageViewModel
  → HardwareRuntimePage.xaml
```

Constraints respected:

- Views do **not** access hardware or SimConnect; page ViewModels stay hardware-free
- Page selection only via `IMfdNavigationService`
- Independent navigation per MFD instance
- **009.7:** systems pages are functional data wiring — **not** the final military UI redesign
- **010.1:** checklist business rules live in Core engine — **not** in the ViewModel

### Routing (`IMfdNavigationService`)

| Concern | Behaviour |
| ------- | --------- |
| Catalogue | `MfdPageCatalog.Phase1` — HOME · HUD · ENGINE · INFO · **FUEL · ELEC · HYD · GEAR · RADIO · AP · HSI · ENV · CHK · MAP · SETTINGS · HARDWARE** (16) |
| Stack | `Navigate` pushes · `GoBack` pops · `GoHome` clears |
| Page actions | `InvokePageAction(actionId)` · `PageActionInvoked` |
| Host | `AttachWorkspace(Frame)` |
| Lifetime | **Transient** per `MfdWorkspaceView` |

### Contextual navigation (009.4 / 009.7)

| Concern | Behaviour |
| ------- | --------- |
| Page actions | `IMfdPageActionCatalog` — Direct / Option / OpenSubPage / NavigatePage |
| Binding | function id → `MfdNavigationIntent` (never HID button numbers) |
| HOME | Global · stable · always active (`mfd.nav.home`) · root = `MfdPageKey.Home` |
| BACK | Global · pops stack · empty → HOME |
| Systems sections | FUEL OVERVIEW/TANKS/FLOW/RANGE/STATUS · ELEC OVERVIEW/SOURCES/BUSES/STATUS · HYD OVERVIEW/CIRCUITS/STATUS · GEAR OVERVIEW/GEAR/BRAKES/STATUS |
| Pages | Never depend on `CarrierAceButton` / physical command ids |

### OSB map (009.7 defaults)

| Physical | Function id | Action |
| -------- | ----------- | ------ |
| Top1 | `mfd.nav.home` | `GoHome()` |
| Top9 | `mfd.nav.back` | `GoBack()` |
| Left1 | `mfd.page.hud` | `Navigate(Hud)` |
| Left2 | `mfd.page.engine` | `Navigate(Engine)` |
| Left3 | `mfd.page.info` | `Navigate(Info)` |
| Left4 | `mfd.page.hsi` | `Navigate(Hsi)` |
| Left5 | `mfd.page.radios` | `Navigate(Radios)` |
| Left6 | `mfd.page.checklist` | `Navigate(Checklist)` (**temporary**) |
| Left7 | `mfd.page.map` | `Navigate(Map)` (**temporary**) |
| Left8 | `mfd.page.settings` | `Navigate(Settings)` (**temporary**) |
| Left9 | `mfd.page.hardware` | `Navigate(Hardware)` (**temporary**) |
| Right1 | `mfd.page.fuel` | `Navigate(Fuel)` |
| Right2 | `mfd.page.electrical` | `Navigate(Electrical)` |
| Right3 | `mfd.page.hydraulics` | `Navigate(Hydraulics)` |
| Right4 | `mfd.page.gear` | `Navigate(Gear)` |

---

## 3. Phase-1 pages

| Page | Family | ViewModel | Data |
| ---- | ------ | --------- | ---- |
| HOME | Action | `MfdHomePageViewModel` | Identity + connection + OSB labels |
| HUD | Action | `HudPageViewModel` | Speeds · altitude · attitude · env · meta |
| ENGINE | Action | `EnginePageViewModel` | **016.7.1** animated family layouts · synthesis · AB signal-only |
| INFO | Action | `SimStatusPageViewModel` | Systems · session · collector · availability · capabilities |
| **FUEL** | Action | `FuelSystemsPageViewModel` | `Systems.Fuel` via `FuelSystemsProjector` |
| **ELECTRICAL** | Action | `ElectricalSystemsPageViewModel` | `Systems.Electrical` via `ElectricalSystemsProjector` |
| **HYDRAULICS** | Action | `HydraulicsSystemsPageViewModel` | `Systems.Hydraulics` via `HydraulicsSystemsProjector` |
| **GEAR** | Action | `GearSystemsPageViewModel` | `Systems.GearBrakes` + Dynamics + `FlightPhase` via `GearSystemsProjector` |
| **RADIO** | Action | `RadiosSystemsPageViewModel` | `Systems.Radios` via `RadiosSystemsProjector` |
| **AUTOPILOT** | Action | `AutopilotSystemsPageViewModel` | `Systems.Autopilot` via `AutopilotSystemsProjector` |

Further domain pages (MAP, checklist, …) = **009.9+ / 010+**.

---

## 4. Systems pages (009.7)

Functional layout — **no** decorative animation. Cards / lists / simple bars / status colors only.

### FUEL

| Section | Content |
| ------- | ------- |
| OVERVIEW | Total qty / capacity / percent · usable · flow · endurance · range · tank count · status |
| TANKS | Detected tanks (Left / Right / Center levels when present) · qty/cap per tank when available |
| FLOW | Instant flow (lb/h · gal/h when density known) · short/stabilized averages · weight · endurance · pump/xfer |
| RANGE | Usable · consumption averages · endurance · range NM · basis / confidence / sample · unlimited knowledge · GS avg |
| STATUS | Synthetic Available / Partial / Unavailable / Stale |

**Derivations (009.7A):**

- **Instant consumption** — aggregate `ENG FUEL FLOW PPH` (channels 1..MaxEngines); show **lb/h**; convert to **gal/h only** when density = total weight / total qty is valid.
- **Sliding averages** — `FuelConsumptionTracker` (Core singleton): short (~30 s) + stabilized (~180 s); independent of UI; does **not** smooth `AircraftState`.
- **Endurance** — usable (`FUEL SELECTED QUANTITY`) / average consumption when min observation (~20 s) met · **ESTIMATED** · never infinity.
- **Range NM** — endurance × ground-speed average when GS ≥ ~30 kt · unavailable on ground / GS≈0.
- **MAP contract** — `FuelRangeEstimate` (`IsAvailable`, `Endurance`, `RangeNauticalMiles`, `Basis`, `Confidence`, `SampleDuration`, `IsUnlimitedFuel`, `UpdatedAt`, `UnlimitedKnowledge`) via `IFuelRangeEstimateProvider`.
- **Unlimited fuel** — `UnlimitedKnowledge = Unknown` (no reliable SimVar); do **not** invent Unlimited/Limited; never fake infinite endurance.

**Honesty:** percent from projected cell or qty/capacity when capacity &gt; 0 · never divide by zero · never show `0` for missing · usable from SelectedQuantity only (not silent fall-back to total).

**Still partial / Unavailable when absent:** per-tank capacity · reliable unlimited-fuel flag.

### ELECTRICAL

| Section | Content |
| ------- | ------- |
| OVERVIEW | Master · alternator · batt/bus volts · current · external · status |
| SOURCES | Battery · alternator/gen · external/GPU when exposed |
| BUSES | Main bus (+ avionics) when exposed |
| STATUS | Synthetic status · faults / gaps |

**Not yet on Systems bag:** multi-bus catalogues beyond main.

**010.2G:** CURRENT / LOAD from `electrical.battery-load` (amperes) when collected.

### HYDRAULICS

| Section | Content |
| ------- | ------- |
| OVERVIEW | Circuit count · pressure · pump · level · cabin / ΔP / O2 crumbs |
| CIRCUITS | Detected circuits (primary pressure today) |
| STATUS | Present / unsupported · Unavailable when no hyd data |

Aircraft without hydraulics → **Unavailable**, not fake zeros.

**010.2G:** LEVEL / RESERVOIR from `systems.hydraulic-reservoir-pct` when collected. PUMP / MAIN·AUX remain Unavailable.

### GEAR

| Section | Content |
| ------- | ------- |
| OVERVIEW | Global state · handle · parking · WOW · spoilers · status |
| GEAR | Nose / left / right positions when present |
| BRAKES | Parking · L/R · antiskid · spoilers |
| STATUS | Synthetic status |

**Not yet on Systems bag:** gear warning (spoilers from `Systems.Dynamics` · WOW from `FlightPhase.SurfaceState`).

**010.2G:** BRAKE L / BRAKE R from `controls.brake-left-pct` / `controls.brake-right-pct` when collected.

### RADIO (009.8)

| Section | Content |
| ------- | ------- |
| OVERVIEW | COM1/2 act+stby · NAV1/2 · ADF · XPDR · DME · synthetic status |
| COM | Indexed COM radios present (active / standby) — ready for future select/swap |
| NAV | Indexed NAV radios · DME when present · NAV2 STBY Unavailable until catalog/mapped |
| XPDR | Code · state · IDENT (Unavailable until catalog) |
| STATUS | Full honesty dump · GPS crumbs · detected counts |

**Domain extension (009.8):** COM2 · NAV1 STBY · NAV2 ACT · ADF · XPDR state · NAV DME mapped through Systems bag. IDENT / NAV2 STBY remain explicit Unavailable.

### AUTOPILOT (009.8)

| Section | Content |
| ------- | ------- |
| OVERVIEW | AP Master · FD · ALT/VS/IAS · HDG · NAV · APR · BC · YD · A/T · key targets · status |
| MODES | Indexed mode groups (shaped for future arm/disarm commands) |
| TARGETS | ALT · VS · HDG · SPD · MACH targets |
| STATUS | Full honesty · unsupported BC / YD / MACH TARGET listed |

**Domain extension (009.8):** VS hold+var · IAS hold+var · Mach hold · NAV1 lock · GS hold. BC / YD / Mach target remain Unavailable (no reliable catalog SimVar yet).

### HSI / NAVIGATION (009.9)

| Section | Content |
| ------- | ------- |
| OVERVIEW | HDG · bearing · CRS · CDI · waypoint · DME · wind · status |
| HSI | HDG MAG/TRUE · TRACK (Unavailable) · GROUND TRACK (Unavailable) · bearing · DTK · CRS · CDI · TO/FROM (Unavailable) |
| NAVIGATION | NAV1 / NAV2 sources · CRS · DTK · bearing · DME · indexed sources (future select) |
| CDI | Horizontal CDI · GSI · TO/FROM · CRS |
| WAYPOINT | Ident · distance · bearing · DTK · XTK · ETA when GS+dist known |
| WIND | Direction · speed · wind correction (derived) · drift (Unavailable) · GS/TAS |
| STATUS | Full honesty dump · systems bag presence |

**Domain extension (009.9):** NAV OBS · NAV CDI · NAV GSI · GPS WP BEARING · GPS WP DESIRED TRACK mapped into `AircraftRadios` trailing cells. Track / ground track / TO-FROM / drift stay Unavailable (not catalogued). ETA and wind correction are derived only when inputs are present.

**Prepared for later (no architecture change):** MAP overlay · NAV source select · CRS change · military nav rose.

### ENVIRONMENT (010.0)

| Section | Content |
| ------- | ------- |
| OVERVIEW | OAT · QNH · wind · visibility · conditions · Zulu · status |
| ATMOSPHERE | OAT · SAT (Unavailable) · QNH · altimeter (Kohlsman) · density altitude (derived when OAT + PA/QNH) |
| WIND | Direction · speed · XYZ · gusts (Unavailable) · WCA (same formula as HSI) |
| WEATHER | Visibility · cloud cover/base (Unavailable) · precip · turbulence (Unavailable) · icing · in-cloud · conditions (synthesized) |
| TIME | UTC/Zulu · Local · sunrise/sunset (Unavailable) · day/night (Unavailable without sun times) |
| STATUS | Honesty dump · derived density alt / WCA when calculable |

**Domain extension (010.0):** optional trailing cells on `AircraftEnvironment` / `AircraftEnvironmentGroup` / `RawTelemetryFrame` (nullable → Absent): Kohlsman MB · wind XYZ · visibility · precip rate/state · in-cloud · structural ice %. SimConnect maps catalogued weather SimVars + LOCAL/ZULU/ABSOLUTE TIME → `DateTimeOffset`.

**Radar contracts (prepare only):** `IWeatherRadarOverlayContract` / `WeatherRadarOverlayPlaceholder` — no MapLibre, no overlay rendering.

### CHECKLIST (010.1)

| Section | Content |
| ------- | ------- |
| LIST | DEMO categories · checklist titles · cursor · selection marker · catalogue source |
| ACTIVE | Selected checklist · current / prev / next step · step states · progress · COMPLETE / SKIP / PREV |
| STATUS | Catalogue availability · session state · completed / skipped counts · persistence note |

**Engine:** `IChecklistEngine` / `ChecklistEngine` in Core — load catalogue · select · start/resume · complete · skip (optional only) · previous · reset · progress. Independent of WinUI and SimConnect.

**DEMO catalogue:** BEFORE START · TAXI · BEFORE TAKEOFF · AFTER LANDING — clearly labelled `DEMO`, not a real aircraft library.

**Actions (domain, never HID numbers):** `checklist.open` · `checklist.list` / `active` / `status` · `checklist.up` / `down` · `checklist.select` · `checklist.start` · `checklist.complete` · `checklist.skip` · `checklist.previous` · `checklist.reset` · `mfd.checklist.*` · `mfd.page.checklist`.

**Persistence (010.1):** in-memory session only. Future contract: `IChecklistSessionStore`. No parallel disk store.

**Assisted validation (prepare only):** `ChecklistValidationBinding` · `ChecklistValidationMode` · `IChecklistAssistedValidationContract` — manual remains the only active behaviour.

**OSB:** temporary Left6 → `mfd.page.checklist`.

### MAP (010.2 / 011.0–011.6 · final UI **016.6**)

| Layer | Content |
| ----- | ------- |
| Basemap | MapLibre GL JS · tile provider catalogue (OSM default) · themes (Light/Dark/Aviation/Dark Tactical) |
| Ownship | Lat/lon · true heading · freshness/quality · FOLLOW camera |
| Trail | Session in-memory polylines · filtered samples · break segments |
| Overlays V1 | Ownship · Trail · FPL · Waypoints · Traffic · Weather · Navaids · Airspaces — toggles OSB · honesty UNAVAILABLE / NOT_IMPLEMENTED |
| UI 016.6 | Black full screen · edge-to-edge WebView2 under OSBs · no desktop chrome |

**Pipeline:** `AircraftState` → `MapRuntimeCoordinator` → `MapBridge.TryApplyRuntime` → WebView2 → MapLibre. No SimConnect in the page. Theme/provider/overlay updates are incremental.

**Modes:** FOLLOW · FREE · RECENTER · ZOOM± (`TryAdjustZoom`).

**Contextual OSBs (016.5/016.6):** MAIN · OVERLAYS · THEME — HOME/BACK are the only exits. Builder `page.map` Left1–7 unchanged (ViewModel remapping).

**OSB HOME:** Left7 → `mfd.page.map`.

See [`docs/map.md`](map.md) §18.

### SETTINGS (010.3)

Runtime MFD menu — **not** the Launcher configuration panel (hardware / profiles / HID / Windows stay in the Launcher).

| Section | Content |
| ------- | ------- |
| Display | **DAY/NGT** editable (`UxProfile.BrightnessMode` via `ILauncherConfigurationService` + Save) · Brightness / Contrast / Symbol / Gain → **NOT IMPLEMENTED** (physical BRT/CONT/SYM/GAIN) |
| HUD | Layout / declutter → **NOT IMPLEMENTED** |
| Map | Placeholder until **011** |
| Units | **NOT IMPLEMENTED** (no units contract) |
| Aircraft | Identity read-only when available · display prefs → **NOT IMPLEMENTED** |
| Diagnostics | SimConnect · Hardware · D1 · Version from `IDiagnosticService` / `ProductInfo` |
| About | Name · Version · Licence (MIT) · Repository |

**Actions:** `settings.up` / `down` / `select` / `back` / `inc` / `dec` / `validate` / `cancel` · section shortcuts · `mfd.settings.*` · `mfd.page.settings`.

**OSB:** temporary Left8 → `mfd.page.settings`.

**Family:** Selection (temporary cursor).

### HARDWARE (010.4)

Runtime observation page — **not** the Launcher Hardware panel (association / mapping / calibration / display choice stay in the Launcher).

| Section | Content |
| ------- | ------- |
| MFD | Connection · identity · VID/PID · input stream · last activity · status · anomaly |
| D1 / DISPLAY | Presence · resolution · viewport ref `768×768 · y=256` · classification · WINDOW STATE → **NOT IMPLEMENTED** |
| INPUTS | Buttons · axis · 3-pos switch · last event · CALIBRATE / MAPPING → **NOT IMPLEMENTED** |
| DIAGNOSTICS | Health (NOMINAL / DEGRADED / FAULTED) · message · freshness · pending change · version |
| REFRESH | `IHardwareProvider.Refresh` + `IDisplayProvider.Refresh` (observation rescan only) |

**Actions:** `hardware.up` / `down` / `select` / `back` / `refresh` · section shortcuts · `mfd.hardware.*` · `mfd.page.hardware`.

**OSB:** temporary Left9 → `mfd.page.hardware`.

**Family:** Selection (temporary cursor).

---

## 5. INFO / SIM STATUS (009.6 / 010.2C)

Diagnostic observation of the global collector. **010.2C** adds group lifecycle rows (STATE · DEFINE/REQUEST · LAST REQ/RESP · AVAILABLE N · GEN) and INDEX MEANING for transport exceptions. ActiveGroups counts only lifecycle-`Active` groups.

---

## ENGINE

See the [current ENGINE implementation and SDK mapping](engine.md) for the four propulsion families, independent engine selection and MAIN/SYS presentation.

## 8. Tests

| Suite | Coverage |
| ------ | -------- |
| `CorePagesFreeze0105Tests` (Core/UI) | Gel 010.5 · catalogue 16 · IDs uniques · factory/actions · UI sans deps interdites · SETTINGS≠Launcher · HARDWARE≠Launcher · KB/souris IrrelevantHid · overlays stubs · placeholders |
| `HardwareRuntime0104Tests` (Core/UI) | Catalogue 16 · sections · connected/disconnected · D1 · REFRESH · UNAVAILABLE / NOT IMPLEMENTED · no SimConnect/HID/Persistence · non-regression SETTINGS |
| `SettingsMenu0103Tests` (Core/UI) | Catalogue · submenus · DAY/NGT edit validate/cancel · placeholders · diagnostics/about · no SimConnect/HID/Persistence · non-regression |
| `MapFoundation0102Tests` (Core) | ProjectionService DI · null/available/missing position · overlay contract stubs · page actions / PageMap intent |
| `MapFoundation0102Tests` (UI) | MapBridge lifecycle/dedup/dispose · navigate MAP · follow · HOME/BACK · catalogue 16 · no SimConnect/HID · non-regression |
| `ChecklistEngine0101Tests` (Core) | DEMO catalogue · select/start · sequential complete · skip optional / reject required · previous/reset · empty/invalid · presentation · page actions |
| `ChecklistEngine0101Tests` (UI) | Navigate CHECKLIST · LIST/ACTIVE/STATUS · domain actions · HOME/BACK · catalogue 16 · no SimConnect/HID · non-regression |
| `SystemsPages0097Tests` (Core) | FUEL/ELEC/HYD/GEAR projectors · percent · endurance · stale · dynamic tanks/buses · no hyd · navigation sans HID |
| `SystemsPages0098Tests` (Core) | RADIO/AP projectors · partial/stale/unavailable · COM/NAV indexed · BC/YD Unavailable · page actions HOME/BACK |
| `NavigationSystems0099Tests` (Core) | HSI projector · ETA · WCA · Unavailable track/TO-FROM/drift · page actions HOME/BACK |
| `EnvironmentSystems0100Tests` (Core/UI) | ENV projector honesty · sections · catalogue includes ENV |
| `FuelRange0097ATests` (Core) | sliding averages · min observation · identity/session reset · endurance/range · zero GS/flow · density · MAP contract · RANGE nav · DI |
| `MultiRateCollector0095Tests` (SimConnect) | aggregate ENG FUEL FLOW PPH · selected qty · unlimited null |
| `SystemsPages0097Tests` (UI) | Navigate 4 systems pages · contextual actions · HOME/BACK · placeholder honesty · no SimConnect/HID in VMs |
| `SystemsPages0098Tests` (UI) | Navigate RADIO/AP · COM/NAV/XPDR/MODES/TARGETS · HOME/BACK · HUD/ENGINE/INFO/systems non-regression · catalogue 16 |
| `NavigationSystems0099Tests` (UI) | Navigate HSI · section actions · HOME/BACK · Unavailable≠0 · catalogue 16 · no SimConnect/HID |
| `FunctionalPages0090Tests` | Catalogue count 16 · DI includes Settings + HardwareRuntime VMs · HOME destinations 15 |
| `SimStatus0096Tests` | INFO non-regression |
| `OsbNavigation0091Tests` | HOME / BACK / Left3 INFO · Left4 HSI · Left5 RADIO · Left6 CHECKLIST · Left7 MAP · Left8 SETTINGS · Left9 HARDWARE |

---

## 9. Physical validation

**010.5 freeze deliberately does not invent physical results.** Projection/menu/freeze tests and builds validate the development interfaces only.

| Surface | Executed? |
| ------- | --------- |
| MSFS 2024 | **No** |
| D1 | **No** |
| MFD / HID | **No** |
| Physical commands | **No** |

Global MSFS / D1 / MFD validation remains **PENDING** in modules **019–020**.

---

## 10. Known limits

- Physical MSFS / D1 / MFD validation **pending** (deferred by phase)
- Module **010 FROZEN** as development UI — final MFD UI is **016**
- MAP foundation only — overlays and theme manager not implemented (**011**)
- MapLibre loaded from CDN in host HTML (requires network for first basemap paint)
- Systems bag gaps → Unavailable (IDENT, NAV2 STBY, BC, YD, MACH TARGET, TRACK, TO/FROM, DRIFT, multi-hyd circuits, …)
- Fake path may leave `AircraftState.Systems` null → pages show **Unavailable**
- At most **4** engines read (`SimVarIndexLimits.MaxEngines=4`)
- Throttle UI fluidity parked
- Radio / AP / HSI command surfaces reserved in presentation models only — no live commands yet
- DAY/NGT persisted via UxProfile without live theme applicator (010.3 debt, not expanded in 010.5)
- Modern military UI/UX parked until after data validation of all functional pages
- Temporary OSB Left6–Left9 pending Keymap Builder (**013**)
