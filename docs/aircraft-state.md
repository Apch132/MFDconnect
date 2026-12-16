# Aircraft state — domain architecture

The Core aircraft-state layer projects shared telemetry into domain values and presentation contracts used by all runtime displays. Native SimConnect is described in [acquisition](simconnect.md). The contracts and quality semantics below originated during the domain-layer design; use current source for the complete field list and dependencies.

## 1. Role

Provide **one shared domain aircraft state** for the application session: a stable, quality-honest business projection built from the module-006 telemetry kernel (`AircraftStateSnapshot`), so future MFD pages (HUD, ENGINE, weather, HSI, map, radios, autopilot, …) consume **domain state** without depending on SimConnect, the SDK, or transport-level DTOs.

```text
MSFS / Fake
    → ITelemetryProvider (006)
    → AircraftStateSnapshot (kernel DTO)
    → Aircraft State (007 · Core domain)
    → ViewModels / pages (010+)
```

---

## 2. Audit summary (007.0)

| Existing asset | Role today | Reuse in 007 |
| -------------- | ---------- | ------------ |
| `AircraftStateSnapshot` (+ facet groups) | Kernel telemetry DTO (006.1+) | **Input only** — not the domain model |
| `TelemetryValue<T>` / quality enums | Honest availability / freshness | Preserved in domain cells |
| `ITelemetryProvider` | Shared connection + push snapshots/events | Upstream source; pages do **not** bind to it for aircraft data |
| `AircraftStateCoordinator` | Multi-consumer fan-out over provider | Remains telemetry fan-out; **feeds** Aircraft State |
| `FakeTelemetryProvider` | Deterministic offline / tests | Primary test seam for 007 |
| Session shared resources (006.6) | Start/Stop owns provider lifecycle | Aircraft State attaches to same session lifetime |
| Domain architecture | Core owns “Aircraft state”; name `AircraftState` | Formalize here |
| Module 006 freeze | Transport + kernel + coordinator **FROZEN** | **Do not** extend SimConnect mapping in 007 |

### Boundary clarification (audit)

| Concept | Module | Is |
| ------- | ------ | -- |
| `AircraftStateSnapshot` | 006 | Transport / kernel telemetry DTO |
| `AircraftStateCoordinator` | 006 → Core | Telemetry multi-consumer coordination |
| `AircraftState` / `IAircraftStateService` | **007** | Domain aggregate + facade for pages |
| Page HUD / ENGINE models | 010+ | UI/read-model projections — **out of 007** |

### Inconsistencies noted

- Naming: `AircraftStateCoordinator` predates the domain type `AircraftState`; keep coordinator name (006 contract); domain type remains `AircraftState` without SDK prefixes.

### Dependency matrix (verified against `.csproj` — unchanged)

| From | May reference |
| ---- | ------------- |
| Shared | — |
| Core | Shared |
| UI | Core, Shared |
| SimConnect | Shared only |
| Hardware / Integrations / Persistence / Configuration | Shared only |
| Launcher | Shared, Core, UI, Configuration, adapters (DI composition only) |

**Forbidden for 007:** Core → SimConnect · UI → SimConnect · Shared → adapters · circular Core ↔ SimConnect · changing public 006 DTOs.

---

## 4. Layer responsibilities

| Project | Owns (007) | Must not |
| ------- | ---------- | -------- |
| **Shared** | Public contracts & immutable domain DTOs: `IAircraftStateService`, `AircraftState`, facet records, degradation / availability enums | SDK types, projection algorithms, UI |
| **Core** | Projector, degradation policy, state store, domain fan-out, fake-friendly orchestration above coordinator | SimConnect, UI, HidSharp, inventing values |
| **SimConnect** | Unchanged (006 FROZEN) | Aircraft State types or page logic |
| **UI** | Later: ViewModels bind to `IAircraftStateService` / facets | Reference SimConnect; treat kernel DTO as page model |
| **Launcher** | DI registration of domain service; session lifetime already owns telemetry | Business rules inside registration |

### Separation (mandatory)

```text
AircraftStateSnapshot (006 kernel)     ≠  AircraftState (007 domain)
ITelemetryProvider                     ≠  IAircraftStateService
AircraftStateCoordinator               ≠  domain bus for pages
TelemetryValueQuality                  ≠  inventing a display zero
Domain facet (e.g. Attitude)           ≠  HUD page ViewModel
Connection health (transport)          ≠  aircraft degradation aggregate
```

---

## 5. Invariants (frozen)

1. Exactly **one** shared domain aircraft-state projection per application session.
2. All MFD windows consume the **same** `AircraftState` instance sequence.
3. UI / pages never depend on SimConnect SDK, `MFDConnect.SimConnect`, or proprietary SimConnect types.
4. Future aircraft **data** for pages flows through **Aircraft State** (`IAircraftStateService`), not through direct `ITelemetryProvider` binding (Launcher diagnostics may still observe provider/health).
5. Public contracts live in **Shared**; domain projection lives in **Core**.
6. Module **006** public DTOs and SimConnect mapping stay **unchanged** by 007.
7. Updates are **pushed** (no UI polling of SimConnect or domain store).
8. Domain publish cadence **inherits** the telemetry publish band (**10–20 Hz**); no independent high-rate poller.
9. Unavailable / unsupported / stale values remain **honest** — never invent avionics values.
10. No complex avionics calculations in this module (projection + degradation only).
11. Published domain states are **immutable**.
12. Works with **0, 1, or many** MFD windows.
13. Aircraft State does **not** Start/Stop the simulator connection — session orchestrator / shared resources remain the authority.
14. Core references **Shared only**.
15. `AircraftStateCoordinator` remains the telemetry fan-out seam; Aircraft State sits **above** it (does not replace 006).

---

## 6. Telemetry DTO vs domain state (frozen boundary)

| | Telemetry kernel (006) | Aircraft State (007) |
| - | ---------------------- | -------------------- |
| Type | `AircraftStateSnapshot` | `AircraftState` |
| Purpose | Normalized simulator transport snapshot | Stable domain aggregate for SA pages |
| Quality | Per-field `TelemetryValue<T>` | Same honesty; plus **aggregate** availability / degradation |
| Consumers | Coordinator, diagnostics, projector | Pages / ViewModels / future domain services |
| Evolution | Frozen mapping unless a dedicated 006.x reopen | May add facets **without** new SimVars when derivable honestly from kernel; new SimVars require a later transport step (not 007.0) |

**Rule:** Pages must not treat `AircraftStateSnapshot` as their long-term model. The kernel may remain visible for diagnostics and tests; product UI binds to domain state.

---

## 7. Public contracts (delivered in 007.1)

Namespace DTOs: `MFDConnect.Shared.Models.AircraftState` · facade: `MFDConnect.Shared.Contracts.IAircraftStateService`.  
Facet type names avoid collisions with module-006 Telemetry DTOs in the same assembly; **roles** match §11.

### 7.1 Facade

| Concept | Type | Role |
| ------- | ---- | ---- |
| Domain facade | `IAircraftStateService` | Latest state, availability, degradation, push subscriptions |
| Domain aggregate | `AircraftState` (record) | Immutable published state + metadata |
| Facet groups | Nested records (see §7.5 / §11) | SA slices for future pages |
| Aggregate availability | `AircraftStateAvailability` | Session-level honesty for “do we have usable aircraft data?” |
| Degradation | `AircraftDegradationLevel` | Coarse UI doctrine signal |
| Subscription | Push API (events + latest-wins consumers) | Multi-window |

### 7.2 `IAircraftStateService` surface (delivered)

```csharp
AircraftState? Current { get; }                    // null if never projected
AircraftStateAvailability Availability { get; }
AircraftDegradationLevel Degradation { get; }
SimulatorConnectionState ConnectionState { get; } // mirrored from upstream for convenience

event EventHandler<AircraftState>? StateChanged;
event EventHandler? AvailabilityChanged;
event EventHandler? DegradationChanged;

IDisposable Subscribe(Action<AircraftState> consumer); // latest-wins fan-out
```

- **Singleton** lifetime in DI (same session as `ITelemetryProvider` / coordinator) — **wired in 007.4**.
- Does **not** expose Start/Stop of SimConnect.
- Does **not** expose SDK or raw frames.
- **Core implementation delivered in 007.2** — `AircraftStateService` (constructs against `AircraftStateCoordinator`).
- **007.3** — specialized notifications + identical/stale suppress + Core diagnostics on the domain bus.
- **007.4** — `AddMfdCore` registers `AircraftStateService` / `IAircraftStateService`; Launcher diagnostics project Core counters via push.

### 7.3 Aggregate availability / degradation (frozen semantics)

| `AircraftStateAvailability` | Meaning |
| --------------------------- | ------- |
| `None` | Never projected (no snapshot yet) |
| `Partial` | At least one facet usable; others missing/stale/unavailable |
| `Ready` | Core SA facets usable for situational awareness |
| `Unavailable` | Connection/session cannot provide usable aircraft data now |

| `AircraftDegradationLevel` | Meaning |
| -------------------------- | ------- |
| `None` | Connected + current data within freshness |
| `Soft` | Stale fields or Waiting/Degraded transport while last state retained honestly |
| `Hard` | Faulted / Stopped / no usable projection — UI must show unavailable doctrine |

### Core SA thresholds (closed in 007.2)

`Ready` requires all of the following facets usable (`HasValue` = Current or Stale):

| Facet | Required cells |
| ----- | -------------- |
| Attitude | Pitch + Bank + (HeadingTrue **or** HeadingMagnetic) |
| Position | Latitude + Longitude |
| Speeds | IndicatedAirspeedKnots |
| Altitude | IndicatedAltitudeFeet |

- **Partial** — at least one usable cell anywhere, but core SA set incomplete.
- **Unavailable** — no usable cell, or hard terminal connection (`Stopped` / `Faulted`).
- **None** — never projected (service chrome before first snapshot).
- Stale usable cells on an otherwise Ready Connected projection → `Degradation = Soft`.
- Soft transport (`Degraded` / `Reconnecting` / `WaitingForSimulator` / …) with retained data → Soft; fields unchanged.

### 7.4 Value cells

Domain fields reuse `TelemetryValue<T>` (module 006) with identical honesty rules. Inventing `0`, interpolating, or silently holding stale data as `Current` is **forbidden**.

### 7.5 `AircraftState` shape (delivered)

```csharp
public sealed record AircraftState(
    AircraftStateMetadata Metadata,
    AircraftStateMeta Meta,
    AircraftIdentity Identity,
    AircraftTime Time,
    AircraftAttitude Attitude,
    AircraftPosition Position,
    AircraftSpeedGroup Speeds,
    AircraftAltitudeGroup Altitude,
    AircraftEnvironmentGroup Environment,
    AircraftPhase FlightPhase,
    AircraftEngines Engines,
    AircraftFlightControls FlightControls,
    AircraftNavigation Navigation,
    AircraftSystems? Systems = null);   // optional trailing facet (009.5)

public sealed record AircraftStateMetadata(
    long Sequence,
    DateTimeOffset PublishedAtUtc,
    DateTimeOffset? SourceCapturedAtUtc,
    DateTimeOffset? SourceTimestampUtc,
    double? SourcePublishHz);

public sealed record AircraftStateMeta(
    SimulatorConnectionState ConnectionState,
    AircraftStateAvailability Availability,
    AircraftDegradationLevel Degradation);
```

| Facet type | Aggregate property | Notes |
| ---------- | ------------------ | ----- |
| `AircraftIdentity` | `Identity` | Title / aircraft / ATC / replay |
| `AircraftTime` | `Time` | Zulu / local |
| `AircraftAttitude` | `Attitude` | Pitch / bank / headings (split from 006 combined facet) |
| `AircraftPosition` | `Position` | Lat / lon / alt (split from 006 combined facet) |
| `AircraftSpeedGroup` | `Speeds` | Distinct name vs Telemetry `AircraftSpeeds` |
| `AircraftAltitudeGroup` | `Altitude` | Distinct name vs Telemetry `AircraftAltitude` |
| `AircraftEnvironmentGroup` | `Environment` | Distinct name vs Telemetry `AircraftEnvironment` |
| `AircraftPhase` | `FlightPhase` | Distinct name vs Telemetry `AircraftFlightPhase` |
| `AircraftEngines` | `Engines` | Count + `ImmutableArray` normalized power (structural equality) |
| `AircraftFlightControls` | `FlightControls` | Surfaces / trim |
| `AircraftNavigation` | `Navigation` | Waypoint crumbs / GPS mode label |
| `AircraftSystems` | `Systems` | Optional trailing facet (009.5) — typed multi-domain bag; `null` when never projected |

### 009.5 — Systems facet (domain)

`AircraftSystems` is an **optional trailing** property on `AircraftState` (`Systems = null` until the transport publishes a systems bag). It is a **typed** aggregate — not a dictionary API.

| Sub-state | Role |
| --------- | ---- |
| `AircraftFuel` | Qty / capacity / weight / percent (derived only when qty+capacity) / tank levels · **009.7A:** selected qty · aggregate flow pph · tank quantities · crossfeed / pump · unlimited mode (`Unsupported` / Unknown — never invent) |
| `AircraftElectrical` | Master / avionics / alternator / voltages / external power · **010.2G:** battery load (amperes) |
| `AircraftSystemsHydraulics` | Hydraulic pressure · cabin altitude · ΔP · oxygen · **010.2G:** reservoir percent |
| `AircraftGearBrakes` | Gear handle / positions · parking brake · antiskid · **010.2G:** left/right brake positions |
| `AircraftAutopilot` | Master / FD / HDG·ALT locks · selected HDG/ALT · approach · A/T · **009.8:** VS/IAS/Mach holds · VS/IAS targets · NAV1 lock · GS hold |
| `AircraftRadios` | COM1 act/stby · NAV1 · XPDR · GPS crumbs · **009.8:** COM2 · NAV1 STBY · NAV2 · ADF · XPDR state · NAV DME · **009.9:** OBS · CDI · GSI · WP bearing · desired track |
| `AircraftLighting` | Nav / beacon / strobe / landing / taxi / panel |
| `AircraftWeightBalance` | Total / CG / empty / max gross |
| `AircraftSimulatorStatus` | Sim rate · slew · disabled · crash |
| `AircraftGroundOperations` | Pushback · exits · external power |
| `AircraftDynamicsExtras` | Mach and related extras when mapped |

**Page binding rule (unchanged):** pages bind **only** to `IAircraftStateService` / typed `AircraftState` facets. No primary dictionary / untyped SimVar bag on the domain facade.

---

## 8. Lifecycle (frozen)

```text
Session Start
  → ITelemetryProvider.StartAsync (006 · orchestrator)
  → AircraftStateCoordinator live
  → IAircraftStateService attached (subscribes once)

Snapshots @ 10–20 Hz
  → Projector (pure)
  → Store publishes immutable AircraftState
  → Consumers (0..n windows)

Transport Degraded / Reconnecting / WaitingForSimulator
  → Degradation policy updates aggregate
  → Field qualities remain honest (Stale / NeverReceived / …)

Session Stop
  → Provider Stop
  → Service stops publishing / marks Unavailable
  → No orphan Start authority on domain service
```

**Ownership:** Launcher session orchestrator + shared resources own connection Start/Stop. Aircraft State is a **projection lifetime** aligned to that session, not a second connection owner.

---

## 9. Update policy (frozen)

1. **Push only** — driven by upstream `SnapshotUpdated` / coordinator.
2. **Cadence** — inherit provider publish band (10–20 Hz); do not introduce a faster independent timer.
3. **Latest-wins** — slow page consumers drop intermediate domain frames; track drop counters in diagnostics if useful.
4. **Monotonic sequence** — preserve upstream `TelemetrySnapshotMetadata.Sequence` (or equivalent) on `AircraftState` for reorder/drop detection.
5. **Events** — discrete `TelemetryEvent`s may update edge/domain flags without waiting for the next periodic snapshot; they must not invent continuous quantities.
6. **No smoothing / dead-reckoning** in 007 — if a future product feature needs derived motion, it is an explicit named derivation with its own decision, not silent fill-in.
7. **Thread safety** — publish path must not block UI; marshal to UI remains a ViewModel concern (later modules).

---

## 10. Unavailable values (frozen)

| Rule | Detail |
| ---- | ------ |
| Honesty first | Reuse 006 quality semantics (`NeverReceived` · `Current` · `Stale` · `Unavailable` · `Unsupported` / `NotImplemented`) |
| No invention | Missing SimVar / Absent raw → not zero, not previous-as-current |
| Partial OK | One facet `Ready` while another is `NeverReceived` is valid |
| Aggregate | Availability / Degradation summarize for chrome / banners — they do **not** overwrite field quality |
| UI doctrine | Display placeholders per UI doctrine — never fake a gauge |

---

## 11. Aggregation for future pages

007 provides **generic SA facets**, not page ViewModels.

| Facet (domain slice) | Delivered type | Typical future consumers | Source (006 kernel) |
| -------------------- | -------------- | ------------------------ | ------------------- |
| Identity / session | `AircraftIdentity` | HOME, SETTINGS, chrome | `SimulatorSessionIdentity` |
| Time | `AircraftTime` | HOME, HUD | `SimulatorTimeData` |
| Attitude / orientation | `AircraftAttitude` | HUD, HSI | pitch/bank/heading |
| Position | `AircraftPosition` | MAP, HSI | lat/lon/alt |
| Speeds | `AircraftSpeedGroup` | HUD, ENGINE | IAS/TAS/GS/VS |
| Altitude | `AircraftAltitudeGroup` | HUD | indicated/radio/pressure |
| Environment | `AircraftEnvironmentGroup` | **ENVIRONMENT (010.0)** · weather page, HUD · HSI wind | wind/temp/QNH + Kohlsman/visibility/precip/ice (010.0) |
| Flight phase | `AircraftPhase` | HUD, logic gates | surface state |
| Engines (generic) | `AircraftEngines` | ENGINE | count + normalized power + optional combustion/throttle + group label (009.3) |
| Systems (multi-domain) | `AircraftSystems` | INFO (009.6) · **FUEL / ELEC / HYD / GEAR (009.7)** · **RADIO / AUTOPILOT (009.8)** · **HSI (009.9 Radios crumbs)** | optional trailing facet from 009.5 collector |
| Navigation crumbs | `AircraftNavigation` | NAV / **HSI** | waypoint / GPS mode |
| Flight controls | `AircraftFlightControls` | SYSTEMS / debug | surfaces / trim |
| Meta (connection + degradation) | `AircraftStateMeta` | all pages chrome | provider + policy |

### 009.4 / 009.5 / 009.6 / 009.7 — catalogue vs domain

Pages continue to bind **only** to `IAircraftStateService` for aircraft domain data. The global SimVar catalogue (`ISimVarCatalog`), multi-cadence collector, and availability tracker live beside the transport adapter; they do **not** turn `AircraftState` into an untyped dictionary. New domains are added as **typed** facets (e.g. `AircraftSystems`) when mapped, not as page-local SimVar bags.

**009.6 INFO** is an explicit diagnostic exception: it may also observe `ITelemetryProvider.Health` and `ISimVarAvailabilityTracker` for collector metrics / availability — never to invent aircraft values. See [`docs/mfd-pages.md`](mfd-pages.md).

**009.7 systems pages** project `AircraftState.Systems` through dedicated Core projectors (`FuelSystemsProjector`, `ElectricalSystemsProjector`, `HydraulicsSystemsProjector`, `GearSystemsProjector`) into presentation models — never raw DTOs in XAML. Shared honesty helpers live in `MFDConnect.Shared.Presentation.SystemsAvailability`. Gear may also read `FlightPhase.SurfaceState` for WOW. See [`docs/mfd-pages.md`](mfd-pages.md).

**010.2G quick wins:** trailing Systems bag cells for battery load · brake L/R positions · hydraulic reservoir percent — already catalogued SimVars projected through ValueBag → SystemsProjector → domain → page projectors. No catalogue / cadence changes. Missing airframe support stays Unavailable / Unsupported, never invented.

**009.7A fuel consumption / range:** `FuelConsumptionTracker` (Core singleton) observes `IAircraftStateService` publishes and maintains sliding short/stabilized flow + GS averages **without** mutating `AircraftState`. Exposes `FuelRangeEstimate` MAP contract via `IFuelRangeEstimateProvider`. Unlimited fuel remains `Unknown` (no reliable SimVar).

**009.8 RADIO / AUTOPILOT:** `RadiosSystemsProjector` / `AutopilotSystemsProjector` project `AircraftSystems.Radios` / `.Autopilot`. Domain trailing cells map catalog SimVars already collected (COM2, NAV standby/2, ADF, DME, XPDR state, VS/IAS/Mach holds, NAV1 lock, GS hold). Missing capabilities (IDENT, NAV2 STBY, BC, YD, Mach target) stay explicit Unavailable. Presentation models are shaped for future select/swap / mode arm / target edit without architecture change.

**009.9 HSI / NAVIGATION:** `NavigationSystemsProjector` projects `AircraftState` facets (Attitude / Speeds / Environment / Navigation) plus `Systems.Radios` instrument crumbs (OBS, CDI, GSI, bearing, DTK). Track / ground track / TO-FROM / drift stay Unavailable until catalogued. ETA and wind correction are derived only from known inputs. Presentation is shaped for future MAP overlay, NAV source select, CRS change, and military nav rose.

**010.0 ENVIRONMENT:** `EnvironmentSystemsProjector` projects `AircraftEnvironmentGroup` (+ Time / Altitude / Speeds / Attitude for honest derivations). Facet expansion adds optional trailing cells (Kohlsman, wind XYZ, visibility, precip, in-cloud, structural ice) defaulting to NeverReceived / Absent. Density altitude and WCA are derived only when inputs exist; SAT, gusts, clouds, turbulence, sunrise/sunset, day/night stay Unavailable without catalogued sources. Radar overlay is contract-only (`IWeatherRadarOverlayContract`).

**010.2 MAP foundation:** `MapProjectionService` projects `AircraftState.Position` (+ optional `Attitude.HeadingTrueDegrees`) into `MapProjectionSnapshot` for the WebView2 / MapLibre host. No interpolation. Ownship only — overlay contracts are prepared but not rendered. Pages still never bind SimConnect directly.

**010.2A SimConnect UNRECOGNIZED_ID:** live sample path no longer uses Aircraft API `Task.WhenAll`. Foundation pose/motion/ground are sequential SimVar Gets behind a process-wide gate; catalogue collection is batched (20 defs/cycle) with staged OnConnect/OnAircraftChanged. Transport exceptions surface correlated SendId diagnostics into INFO without inventing AircraftState cells.

**010.2C multi-rate restore:** DI wires the shared `ISimVarAvailabilityTracker` into the live session factory. ActiveGroups counts lifecycle-`Active` groups only (first successful response). SendId correlation begins before each Get and polls during the call so CORR is non-empty for mid-flight `UnrecognizedId`. Stale uses cadence thresholds (Slow ≈ 3 s), not the 250 ms snapshot freshness window alone.

**010.2D runtime honesty:** Page emptiness must be classified Unsupported / Unavailable / Partial — never silent pipeline gaps. Catalogue CG limits use official MSFS names (`CG FWD LIMIT` / `CG AFT LIMIT`). UnrecognizedId marks Unsupported and stops re-request storms. Runtime diagnostics: [`docs/diagnostics.md`](diagnostics.md).

**Explicitly deferred to later modules:** layout polish, OSB label redesign, gauge geometry, aircraft-specific engine instruments, live radio/AP/CRS commands, checklist content, MapLibre / weather radar rendering.

---

## 12. Subcomponents (retained split)

| Component | Layer | Responsibility |
| --------- | ----- | -------------- |
| Domain contracts / DTOs | Shared | `IAircraftStateService`, `AircraftState`, facets, enums |
| `AircraftStateProjector` | Core (`MFDConnect.Core.Aircraft`) | Pure map snapshot → domain (testable, no I/O) |
| `AircraftDegradationPolicy` | Core | Connection + qualities → Availability / Degradation |
| `AircraftStateStore` / `AircraftStateService` | Core | Domain bus: latest, specialized events, latest-wins `Subscribe`, diagnostics |
| `AircraftStateCoordinator` | Core (006) | Upstream telemetry fan-out — **reuse, do not fork** |
| Diagnostics (Core counters) | Core | `AircraftStateDiagnostics` — drops, suppressions, last sequence — **007.3**; Launcher bridge via `IDiagnosticService` — **✅ 007.4** |

No separate assembly: Aircraft State stays inside **Core** + **Shared** under the project dependency boundaries.

---

## 13. Data flow

```text
ITelemetryProvider (Fake | SimConnect adapter)
        │
        ▼
AircraftStateCoordinator          ←── 006 multi-consumer telemetry
        │ SnapshotChanged
        ▼
AircraftStateProjector (pure)
        │
        ▼
AircraftDegradationPolicy
        │
        ▼
IAircraftStateService / Store     ←── 007 domain publish
        │ StateChanged / AvailabilityChanged / DegradationChanged
        │ Subscribe (latest-wins)
        ▼
ViewModels / Pages (010+)
```

**Publication rules (007.3):** suppress identical states and stale (lower) sequences; raise specialized events only when the corresponding signal changes; deterministic order State → Availability → Degradation → fan-out.

---

## 14. Testability

| Seam | Purpose |
| ---- | ------- |
| `FakeTelemetryProvider` | Deterministic snapshots / qualities / connection states |
| Pure `AircraftStateProjector` | Mapping unit tests without DI |
| `AircraftDegradationPolicy` | Table-driven availability / degradation tests |
| Domain service + fake clock (if needed) | Stale / soft degradation |
| Structural `.csproj` matrix tests | Core → Shared only · no UI→SimConnect |

Required themes:

- Snapshot → domain field parity / quality preservation — **✅ 007.2**
- Partial facet readiness — **✅ 007.2**
- Soft vs Hard degradation transitions — **✅ 007.2**
- Multi-consumer same sequence — **✅ 007.2**
- Latest-wins drop isolation — **✅ 007.2**
- Session Stop → Unavailable / retained fields — **✅ 007.2**
- No mutation of published records — **✅ 007.2**
- Structural `.csproj` matrix / no SimConnect·UI in Core — **✅**

Do **not** mock private helpers — test real boundaries only.

**007.0:** architecture freeze only.  
**007.1:** Shared contract tests (`AircraftStateContractTests`) — immutability, enums, surface, no SDK/UI deps.  
**007.2:** `AircraftStateProjectorTests` · `AircraftDegradationPolicyTests` · `AircraftStateServiceTests`.  
**007.3:** `AircraftStateBusTests` — event order · suppress identical/stale · availability/degradation · multi-subscriber · unsubscribe · replay · diagnostics · rapid publish · no UI/SimConnect.  
**007.4:** `AircraftStateDiSessionTests` (+ registration asserts) — DI singleton · session Start/Stop · multi-window · dispose shared · no notify after Dispose · diagnostics push · matrix.

---

## Reproducible validation

**Offline / Fake:** Session Start → domain Availability progresses honestly · pages (when they exist) show placeholders not zeros · Stop clears/marks Unavailable.

**With MSFS (reuse 006 real provider):** Same sequence across two windows · Soft degradation on stale · no UI→SimConnect reference · kernel DTO unchanged.
