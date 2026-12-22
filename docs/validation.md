# MFDConnect · D1 and SimConnect acceptance testing

## Stabilization on 13 December 2026

**Validation status — 15 December 2026:** 1,720 successful Release x64 tests, 40 LauncherChecks checks, seven synthetic CHK groups. Acceptance testing on the reference PC: installation, three presentations, MFD session, FPL/CHK on compatible aircraft, same-version reinstallation and uninstallation. Missing prerequisites on a clean Windows installation, upgrades between different versions and rollback on failure have not been tested.

**2.0.0 final validation — 22 December 2026:** Windows Release x64 build: 0 warnings, 0 errors; 1,914 automated tests passed, zero failures. LauncherChecks passed 40 checks; TelemetryBench selftest completed. The Windows VM exercised a same-version 2.0.0 reinstall through the actual Launcher, supervisor and NSIS setup (close, silent install, version check, restart and successful result). This does not establish a real upgrade from 1.0.0, download from a newer public release, clean-Windows prerequisite handling, or rollback. The civil and military display changes were accepted on physical hardware by the owner; automated tests do not replace simulator and hardware verification.

The native C# x64 transport is the reference. The two tests on 12 December at 1aac0af yielded 19.86 and 19.94 fresh sequences/s and P95 ages of 16.7 and 16.4 ms. These results precede the fixes below. They remain reproducible historical references; the physical scenarios below extend coverage.

### Immediate two-minute check

Launch PowerShell from the root of a clean repository copy. Use .NET 10 x64 and stabilized flight with at least 30 FPS. Close all other MFDConnect instances for the benchmark. Keep the same view and aircraft.

```powershell
dotnet run --project tools/TelemetryBench -c Release -- validate short
```

This command runs the real runtime for 60 s with one consumer and then 60 s with three, even if the first measurement fails. It displays a unique directory under `$HOME\MFDConnect-Tests`. Keep the entire directory. Tests without a profile or comparable reference yield an exploratory result and exit code 1. The reasons `profile_missing` and `reference_missing` are then expected. Examine all other reasons as well. Do not enter an arbitrary reference to obtain a pass.

### Verification of the seven keys

| Domain key | SDK request | Real verification |
|---|---|---|
| fuel.total-weight | FUEL TOTAL QUANTITY WEIGHT in pounds | Read weight before and after consumption. Inclusion of unusable fuel depends on the system; retain the semantics of FUEL TOTAL QUANTITY. |
| gear.center-on-ground, gear.left-on-ground, gear.right-on-ground | GEAR IS ON GROUND:0, :1, :2 in bool | Check existing ground contacts on the ground and at takeoff. An absent skid or landing gear cannot be inferred from zero. |
| ground.pushback-wait | PUSHBACK WAIT in bool | Request pushback at a compatible parking stand, then cancel. Do not confuse waiting with attachment. |
| systems.pressure-diff | PRESSURIZATION PRESSURE DIFFERENTIAL in psf | Verify aboard a pressurized aircraft in climb. The rejection concerned the third argument. SDK unit verified, successful reading still to be confirmed. |
| systems.oxygen-total-pct | Legacy name OXYGEN TOTAL PERCENTAGE not listed in the generic index | Unresolved. Historical identifier retained in the on-demand catalogue, excluded from automatic sending. Explicit unresolved event and summary. Require a documented per-aircraft source before enabling. |

For two engines and eight stations, the plan provides 224 channels and an explicitly declared oxygen gap. Never present 224/224 as 225 received values. Retain any applicable oxygen requirement in the profile. Both Balloon variables remain P3. Six other failure variables are on demand. The [catalogue](telemetry-catalog.csv) retains 193 entries.

Microsoft sources consulted on 13 December 2026 — [fuel](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-fuel-variables/), [landing gear](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-brake-and-landing-gear-variables/), [services](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/services-variables/), [systems](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-system-variables/), [units](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/simulation-variable-units/), [index](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/simulation-variables/), [events](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/general/simconnect_subscribetosystemevent/).

### Nominal qualification and endurance

Freeze required keys before flight. Adapt engine and station counts to the aircraft, with current limits of four and eight. Justify each exclusion using aircraft documentation or Inspector. Describe the actual model and conditions in MFD_AIRCRAFT and MFD_CONDITIONS. MFD_REFERENCE_HZ must be a genuinely comparable prior measurement. The catalogue reference of 65.75 Hz applies only to the same scene, schema and comparable visual cadence. No new transport comparison.

```powershell
dotnet build tools/TelemetryBench -c Release
$bench = (Resolve-Path "tools/TelemetryBench/bin/Release/net10.0/TelemetryBench.dll").Path
$env:MFD_REQUIRED = Join-Path $env:TEMP ("profil-" + [guid]::NewGuid() + ".txt")
dotnet $bench profile 2 8 | Set-Content -Encoding utf8 $env:MFD_REQUIRED
$env:MFD_AIRCRAFT = Read-Host "Exact model"
$env:MFD_CONDITIONS = Read-Host "MSFS build, location, weather, view, FPS"
$env:MFD_REFERENCE_HZ = Read-Host "Comparable reference in Hz, decimal point"
notepad.exe $env:MFD_REQUIRED
```

After checking and saving the profile, run `dotnet $bench validate short`. Compare series, cockpit states and Inspector values. Check separately on D1. Proceed to the next duration only after reviewing the previous one. Each line is an independent test.

```powershell
dotnet $bench validate 30m 1
dotnet $bench validate 30m 3
dotnet $bench validate 2h 1
dotnet $bench validate 2h 3
dotnet $bench validate 8h 1
dotnet $bench validate 8h 3
```

Long commands require a profile and reference. Check available disk space before starting. The JSONL trace is gzip-compressed from 30 min onward. Each directory contains conditions, a copy of the supplied profile, rates per consumer, console, channel and 10 s window CSVs, JSON summary, stderr and exit codes. The version and SHA-256 of the loaded DLL are recorded in stderr if present at startup. For diagnostics, correlate generation, publication and motion sequence. Examine `long_turn` (dispatch turn ≥ 50 ms), `batch_limit` (128 messages), GC counters and gaps between packets. The first earlier test had 153.17 ms between two RT blocks, including 137.89 ms without an accepted block. The second test's RT maximum was 31.75 ms. The origin of the gap remains unresolved. Visual cadences are retained.

Definition errors identified by SendID are isolated together during the same dispatch turn. Requests, stops and removals are correlated. `late_error`, `retired_packet`, `unmatched` and cleanup errors remain counted. Nominal target: zero error events, compared with 58 previously. Verify that no required subscription disappears.

### Transitions outside nominal measurements

Use a separate session by launching `dotnet $bench live 300 3` from a new directory with the absolute path to the benchmark. This scenario deliberately causes interruptions and cannot qualify nominal flight. Record action times for correlation with JSONL.

1. Normal pause then active pause, each for at least 15 s. The motion sequence stops advancing. Age continues increasing. No reconnection if transport responds. Verify recovery within two publications after new receipt.
2. Change aircraft, from two engines to one and then to a helicopter. Return to menu, then start a new flight. Verify the generation changes and previous channels never return as current. Look for new discovery 19/19.
3. Close MSFS, wait beyond rapid retry attempts and restart. Also test abrupt shutdown while paused. The Sim check after 3 s of silence during pause does not refresh any data. QUIT or 10 s of transport silence triggers connection loss. Verify automatic waiting, a single session upon recovery and no duplicate delivery. Extend this scenario's duration if necessary.

### Criteria to retain

- Obtain the first three blocks within 2/2/3 s and the 19 discovery classifications within 5 s. Zero duplicates, decoding errors, fallbacks or trace loss. Verify exclusions and each required field in the cockpit and Inspector, especially units and indexes.
- Motion reception ≥ 95% of the comparable reference, no gap > 250 ms, 18 to 21 publications/s at 20 Hz and ≥ 18 distinct motion sequences/s. Age P95 ≤ 100 ms and P99 ≤ 150 ms. After expiry, only new receipt restores freshness.
- Per applicable channel, ≥ 90% of 20/10/4/1 Hz according to cadence, P95 interval ≤ 2 periods, no unexplained wait > 3 periods. Also check 10 s windows and delay to the consumer in traces. A timeout does not establish incompatibility.
- Test a single-engine piston aircraft, a twin-engine turbine or jet aircraft and a helicopter. Each healthy consumer's throughput ≥ 95% of the single-screen reference. Check page changes and return to HOME on D1. Separately simulate pause, isolated loss, menu, aircraft change and restart. Verify detection at the threshold to within one publication and recovery within two publications.
- After approval of short tests, extend to 1,800, 7,200 and 28,800 seconds, with one and then three consumers. Zero unexpected reconnections or stale generations. Compare median memory, handles and threads over 10 min after warm-up, target final drift ≤ 10%. Examine traces even if exit code is 0.
- Windows CI runs replay and distribution tests via the SimConnect and Core suites. Synthetic modes `silence 10 3` and `slow 10 3` pass through the domain service. None of these results validates MSFS or D1.

## Historical integration matrix (V1 prototypes)

The [catalogue](telemetry-catalog.csv) is exported from code with `dotnet run --project tools/TelemetryBench -- catalog`. Each row gives the SimConnect name, unit, type, indexing and catalogue target period. A catalogue entry guarantees neither support by an aircraft nor its presence in rendering. Telemetry is observational; explicit supported simulator commands use the existing command interfaces. The optional EFB flight-plan bridge is read-only.

| Page | Source / calculation | Limitations and in-game checks |
|---|---|---|
| HOME | Layout Builder assignments and OSB shell | Move an assignment, then check the contextual function on the page. MIL retains the black HOME; CIV uses the PFD. |
| FUEL | Fuel, engine flow, averages and range estimate | Compare quantity and capacity, then detected left, right and center tanks. No inferred valves or lines. Check mass/volume units. |
| ELEC | Electrical, battery, alternator, main bus, external source | Switch power in the simulator and compare voltage. Do not draw additional buses based solely on assumptions. |
| HYD | HydraulicPneumaticPressurization, circuit 1 pressure and reserve | The current catalogue does not describe A/B topology. Check psf and percentages before any conversion. |
| GEAR | GearBrakes, positions, aggregate state and command | Test retraction, transit and extension on retractable gear, then fixed gear. Display only reported legs. |
| HSI | Navigation, magnetic heading, OBS, CDI, bearing, distance | Compare north and crossing 359°/0°. Compass rose and course axis if data is present. Deviations are not treated as heading. |
| ENGINE JET | Indexed Engines, N1/N2, EGT, flow | Compare each channel against the cockpit. Existing per-family rendering retained and recolored. |
| ENGINE PISTON | RPM, manifold pressure, CHT, oil | Test a single-engine aircraft. No fictitious cylinders. |
| ENGINE TURBOPROP | Torque, ITT and propeller parameters | Check ranges and units aircraft by aircraft. Do not derive a condition lever position without a source. |
| ENGINE HELICOPTER | Helicopter, rotor, collective and engine | Test a helicopter. Model-specific parameters may be absent. |
| RADIO | Radios, COM1/2, NAV1/2, transponder | Swap active/standby in the simulator. NAV2 standby remains unavailable on this path. |
| AUTOPILOT | Autopilot, states and targets | Compare FD, heading and altitude hold. No generic armed mode inferred from an active mode. |
| ENVIRONMENT | WeatherEnvironment, wind direction and speed, pressure, temperature, visibility | Wind from north then west. Arrow points toward destination. No radar inferred from point weather. |
| MAP | Position, existing projection, WebView2 and MapLibre | Check position, orientation and zoom on D1. Do not display fictitious mockup points. |
| CHECKLIST | Local checklist engine | Validate progression and return. Demonstration catalogue identified as such. |
| SETTINGS | Runtime menu state | Check OSB selection. Builders remain in the Launcher. |
| HARDWARE | HID inputs and local hardware state | Check physical controls on D1, then disconnect and reconnect. |
| SIM STATUS | Provider state, age, measured throughput, native and push counters | Compare counters with the benchmark and cause stream loss. |

Modular circuits and proprietary variables still require an inventory of available equipment per model. The display is limited to observations projected by the current code.

## Visual acceptance testing

Verify at 768 × 768 in the usable D1 area. Check all four edges, section changes via OSB, missing data, long values, return to HOME and two windows on different pages. Check the eight Launcher pages, preparation shortcuts, Layout Builder drag-and-drop, saving and restart. Compare native HUD with the baseline without changing symbology or geometry.

## V1 hybrid — FUEL / ELEC / HYD (12 December 2026)

Systems pages use a hybrid presentation. The three OVERVIEW views now use dedicated native rendering while retaining the runtime palette, graphics pool and refresh cadence. Other pages, contextual sections, HUD, Launcher and SimConnect engine are unchanged.

- FUEL: graphical tanks positioned according to reported identifiers, fill from available level, quantity, capacity, consumption, usable quantity, endurance and range.
- ELEC: reported sources, state/voltage, isolated main bus, battery charge and source count. No assumed connection.
- HYD: numeric pressure (psf to PSI by dividing by 144 when the unit is explicitly psf), reservoir, pump and role. No assumed hydraulic range, needle or threshold.
- Unavailable values: dash; stale values: gray and asterisk, without updated fill. No demonstration value or fictitious topology enters the runtime.
- Richer synoptics with mockup connections remain a target conditional on actual discovery of aircraft topology. More than four equipment items and contextual details retain generic rendering; multiple hydraulic circuits use the existing equipment view.

File: `InstrumentSurface.Hybrid.cs` — draws the three hybrid systems views from presentation rows and indexed equipment, reusing WinUI primitives from `InstrumentSurface.cs`.

Required validation: Windows build, D1 rendering, missing and stale data, one to three tanks, partial electrical sources, absent or present hydraulic circuit, OSB navigation. This is a historical description of the V1 presentation; see the civil avionics guide for current CIV fluid displays.

## GEAR / FLAPS — first Windows test feedback

The GEAR OVERVIEW view uses the V2 aircraft drawing: schematic silhouette, observed landing gear with states and travel, commanded graphical flaps, brakes and spoilers. The projector exposes flap commands and brakes in the overview. Commanded flap position is expressed as a percentage, not degrees or independent left/right positions. Mechanical locking is not asserted. Existing details and OSBs remain in place. For current controls and layout validation, see [Layout / Key Bindings](mfd-layout-builder.md).


## 2.0.0 physical regression checklist

- Verify MIL/CIV switching, persistence and independent or synchronized multi-display selection.
- In CIV, check PFD attitude and roll through ±180°, HSI, PiP OFF/MAP/TERR, route alignment, SVS and actual runway data; test FPL and NEAREST with missing and complete data.
- Check the native ENGINE, FUEL and HYD presentation, fluid movement and unavailable values.
- In MIL, confirm HUD OFF is unchanged, and WHOT/BHOT use synthetic terrain and white symbology when active.
- In all three Launchers, verify the update light and panel. Test a genuine newer release, cancellation, deferred installation, preservation of profiles, rollback and restart handling. Use a backup of user settings before upgrade tests.
