# Diagnostics — runtime telemetry and troubleshooting

The Launcher exposes actual connection, session, HID and telemetry health. See [native acquisition](simconnect.md) and [validation](validation.md). The diagnostic contracts and previous SDK issues documented below help troubleshoot missing data; historical collector descriptions do not replace the current native acquisition.

## 1. Runtime logs

Launcher Diagnostics → **Runtime logs** binds `IDiagnosticService.GetRecentLogs()`.

Entries come exclusively from `IRuntimeDiagnosticLog` (bounded ring, default **256**).

| Source | Origin |
| ------ | ------ |
| Session | `IRuntimeStateAuthority` / session orchestrator transitions |
| SimConnect | `ITelemetryProvider` connection / health |
| Collector | multi-rate collection metrics |
| Groups | active / tracked group counts |
| Providers | hardware discovery / device rows |
| Exceptions | transport / named SimVar faults |
| Lifecycle | diagnostic stream ready · AircraftState counters |

Levels: **Info** · **Warning** · **Error**. Export is deferred (API reserved).

Rules:

- Never invent placeholder rows (“Configurator shell initialized”, “Logs (simulated)”).
- Never mask faults with Demo/Fake labels when the provider is real.
- Native checklist snapshots are provided by the optional EFB bridge on compatible aircraft. Synthetic fixtures remain explicitly distinct from live data.

---

## 2. Pipeline audit (pages → data)

Canonical chain:

```text
SimVar (catalogue)
  → Group (SimVarFunctionalGroup)
  → ValueBag (SimConnectCatalogValueBag)
  → RawFrame / DTO (TelemetryDtoMapper)
  → AircraftStateSnapshot
  → AircraftState (+ SystemsProjector / page projectors)
  → Presentation DTO
  → ViewModel
  → UI
```

| Page | Domain input | Projector | Empty-field drop points |
| ---- | ------------ | --------- | ----------------------- |
| HUD | Pose / speed / attitude facets | HUD presentation | Aircraft API path · cadence batch not yet collected · quality Absent |
| ENGINE | Engine systems | engine presentation | Indexed channels gated by NUMBER OF ENGINES · Unsupported engine type |
| INFO | Identity / weights / CG | SimStatus / info rows | Optional SimVars · **CG limits** (see §3) · OnAircraftChanged staging |
| FUEL | Fuel systems | `FuelSystemsProjector` | Tank indices · capacity Absent → Partial |
| ELECTRICAL | Electrical | `ElectricalSystemsProjector` | Optional buses / APU · aircraft without circuit · CURRENT/LOAD from battery load when collected |
| HYDRAULICS | Hydraulics / cabin | `HydraulicsSystemsProjector` | Many GA aircraft → Unsupported / Unavailable (honest) · LEVEL/RESERVOIR from reservoir pct when collected |
| GEAR | Gear / WoW | `GearSystemsProjector` | Fixed-gear → positions Unavailable · BRAKE L/R from brake positions when collected · GEAR WARN still Unavailable |
| RADIO | Radios | `RadiosSystemsProjector` | COM/NAV optional · OBS/CDI trailing cells |
| AUTOPILOT | AP modes | `AutopilotSystemsProjector` | Aircraft without AP → Unsupported |
| HSI | Nav + pose | `NavigationSystemsProjector` | Track/TO-FROM/Drift Unavailable by design (009.9) |
| ENVIRONMENT | Environment | `EnvironmentSystemsProjector` | SAT/gusts/clouds Unavailable by design (010.0) |
| CHECKLIST | `DemoChecklistCatalog` | `ChecklistPresentationProjector` | **DEMO** catalogue only — not SimConnect |

When a field is empty, classify as:

1. **Unsupported** — SimVar / capability rejected (tracker)
2. **Unavailable** — not modelled / not on this aircraft
3. **Partial** — group partially collected
4. **Pipeline gap** — must not remain; fix projector / catalogue / cadence

Do **not** invent zeros or Demo fillers for missing live values.

---

## 3. CG MAX FWD LIMIT (decision)

| Item | Detail |
| ---- | ------ |
| Catalogue id | `weight.cg-fwd-limit` |
| Bad wire name (pre-010.2D) | `CG MAX FWD LIMIT` → **UnrecognizedId** |
| Official MSFS name | **`CG FWD LIMIT`** (percent over 100) |
| Sibling | `CG MAX AFT LIMIT` → **`CG AFT LIMIT`** |
| Functional interest | INFO / weight CG envelope; optional |
| Isolation | On UnrecognizedId → `ObserveUnsupported` + permanent cooldown until Reset/NotifyConnected; catalogue entry **kept** |

Decision: correct the wire name; do not delete the SimVar; isolate failures so the collector is not storm-retried.

---

## 4. Demo / Fake honesty

| Surface | Label |
| ------- | ----- |
| Real SimConnect path | no “(fake)” / “simulated” |
| `MFDCONNECT_TELEMETRY=Fake` | “(fake)” retained on connection label |
| `FakeProfileService` | `Fake · OK` (still fake) |
| Windows display / HID | real status strings |
| CHECKLIST | DEMO until real catalogue |

---

