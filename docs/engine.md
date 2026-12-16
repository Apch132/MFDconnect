# ENGINE — native instruments and telemetry


## Setup on the Windows PC

From the repository root with .NET 10 and the project's WinUI components, stop the Launcher before rebuilding.

```powershell
dotnet build src/MFDConnect.Launcher/MFDConnect.Launcher.csproj -c Release -p:Platform=x64 -r win-x64
dotnet test tests/MFDConnect.UI.Tests/MFDConnect.UI.Tests.csproj -c Release -p:Platform=x64 --filter "FullyQualifiedName~Engine"
```

In the Launcher Layout, verify the ENGINE page on HOME and assign page functions to the desired buttons. Existing profiles retain their choices. An empty physical slot remains empty. Legacy FOCUS descriptors are migrated in memory. Builder logical locations do not force any hardware assignment.

| Function | Identifier | Behavior |
|---|---|---|
| ENG1 to ENG4 | `mfd.engine.1` to `mfd.engine.4` | Only present engines are offered. Selection is local to each D1. |
| SYS or MAIN | `mfd.engine.systems` | Toggles on the same button and retains the engine. |
| BACK | Existing global command | SYS returns to MAIN, MAIN returns to HOME. |
| HOME | Existing global command | Direct return to HOME. |

## Rendering and data flow

The WinUI page fills the usable 768 × 768 square. The shell retains the D1 offset and OSB labels. `EnginePage` receives the D1 navigation service. `EngineSelection` belongs to its view model. The only graphical inputs to `EngineCanvas` and `EngineMechanism` are the `EngineMonitor` projection and elapsed time. Legacy presentation objects remain available for historical diagnostics.

| Family | MAIN gauges | MAIN strip | SYS additions |
|---|---|---|---|
| Jet | N1, N2, EGT, THR | flow, oil pressure and temperature | nozzle thrust, APU, vibration, afterburner, reverse |
| Turboprop | TRQ, ITT, N1, Np | flow, pitch, oil pressure | N2, condition, feathering, reverse |
| Piston | RPM, MAP, MIX, CHT | oil pressure and temperature, flow | EGT, pitch, independent magnetos |
| Helicopter | Nr, TRQ, TURB T, N1 or Nr, RPM, CHT, MAP for a piston engine | transmission temperature and pressure, flow | R1, R2, tail rotor pitch, oil, vibration |

SYS also exposes engine states, applicable oil and fuel measurements and alerts. Both views retain individual summaries and the index of any engine in alert. Fire and failure have priority; simultaneous anomalies remain indicated. Disappearance of a fire signal removes flames. Loss of combustion alone produces NO COMB. Startup uses the actual starter.

### SDK matrix and projection

Request names and units come from `SimVarCatalog`. The path is `BlockPlan` → existing native transport → `SimConnectNetSession` → `SimConnectRawFrameBuilder` and `NativeTimes` → `TelemetryDtoMapper` → `AircraftStateProjector` → `EngineMonitor` → `EngineMonitorPresentation` → view. Individual fields are in `AircraftEngineChannel`; combustion and command arrays, engine identity, Nr, tail rotor pitch and generator are in `AircraftEngines`. Global values copied into channels are read once per aircraft. SDK engine index `{n}` runs from 1 to 4, the array starts at 0. Rotor indexes are independent.

| Class | Logical period | Native request | Freshness window |
|---|---:|---|---:|
| Identity | Aircraft change | Once | Current generation |
| Fast | 100 ms | Visual | 300 ms |
| Normal | 250 ms | Visual | 750 ms |
| Slow | 1 s | Second | 3 s |

Fast and Normal use the existing transport's visual cadence. Logical frequencies are not a measurement of in-flight throughput. Blocks are grouped by family, cadence and index. No additional SimConnect session. Age measures receipt of each variable, not the last graphical refresh.

| SimVar | Requested unit | Class | Field or channel | Projection |
|---|---|---|---|---|
| `NUMBER OF ENGINES` | number | Identity | `EngineCount` | 1 to 4, summary and ENG commands |
| `ENGINE TYPE` | number | Identity | `EngineType` | 0 piston, 1 jet, 3 helicopter, 5 turboprop |
| `CATEGORY` | string | Identity | `Category` | Helicopter takes priority, including with engine 0 or 5 |
| `GENERAL ENG COMBUSTION:{n}` | bool | Fast | `Combustion` | COMB, RUN or NO COMB, combustion glow |
| `GENERAL ENG STARTER ACTIVE:{n}` | bool | Fast | `Starting` | START and starter, all families |
| `TURB ENG IS IGNITING:{n}` | bool | Normal | `Igniting` | Turbine IGN |
| `RECIP ENG LEFT MAGNETO:{n}` | bool | Normal | `MagLeft` | Piston MAG L |
| `RECIP ENG RIGHT MAGNETO:{n}` | bool | Normal | `MagRight` | Piston MAG R |
| `ENG ON FIRE:{n}` | bool | Fast | `Fire` | FIRE, flames and smoke of selected engine |
| `ENG FAILED:{n}` | bool | Fast | `EngineFailed` | FAIL, specific signal |
| `GENERAL ENG FAILED:{n}` | bool | Fast | `GeneralFailed` | FAIL, second independent indicator |
| `GENERAL ENG RPM:{n}` | rpm | Fast | `Rpm` | Piston RPM, summary and gauge |
| `TURB ENG N1:{n}` | percent | Fast | `N1Percent` | N1 in %, jet summary and low-pressure rotation |
| `TURB ENG N2:{n}` | percent | Fast | `N2Percent` | N2 in %, high-pressure rotation and SYS |
| `GENERAL ENG THROTTLE LEVER POSITION:{n}` | percent | Fast | `ThrottleNormalized` | Jet THR in %, normalized on input then × 100 |
| `ENG EXHAUST GAS TEMPERATURE:{n}` | rankine | Normal | `EgtRankine` | EGT in °C, jet tint |
| `TURB ENG ITT:{n}` | rankine | Normal | `IttRankine` | ITT in °C, turboprop tint |
| `RECIP ENG CYLINDER HEAD TEMPERATURE:{n}` | rankine | Normal | `ChtRankine` | CHT in °C, piston tint |
| `RECIP ENG MANIFOLD PRESSURE:{n}` | inHg | Normal | `ManifoldPressureInHg` | Piston MAP in inHg |
| `GENERAL ENG MIXTURE LEVER POSITION:{n}` | percent | Normal | `MixtureNormalized` | MIX in %, normalized then × 100 |
| `TURB ENG MAX TORQUE PERCENT:{n}` | percent | Normal | `TorquePercent` | TRQ in % of rated turbine torque |
| `PROP RPM:{n}` | rpm | Fast | `PropRpm` | Np in rpm, propeller rotation independent of crankshaft |
| `GENERAL ENG PROPELLER LEVER POSITION:{n}` | percent | Normal | `PropLeverNormalized` | Command retained in telemetry, excluded from pitch and COND calculation |
| `TURB ENG CONDITION LEVER POSITION:{n}` | enum | Slow | `ConditionDetent` | Turboprop COND, 0 CUT, 1 LO, 2 HI |
| `PROP BETA:{n}` | radians | Fast | `BladeAngle` | PITCH and apparent blade width, radians × 180/π |
| `PROP FEATHERED:{n}` | bool | Normal | `Feathered` | FTHR and feathering |
| `GENERAL ENG REVERSE THRUST ENGAGED:{n}` | bool | Fast | `ReverseEngaged` | REV, reverse state |
| `TURB ENG AFTERBURNER:{n}` | bool | Normal | `Afterburner` | Jet A/B and plume |
| `TURB ENG PRIMARY NOZZLE PERCENT:{n}` | percent over 100 | Fast | `PrimaryNozzle` | NOZ THR and jet flow, fraction × 100, without inferring an area |
| `ENG FUEL FLOW PPH:{n}` | pounds per hour | Normal | `FuelFlowPph` | FUEL FLOW in kg/h, × 0.45359237 |
| `GENERAL ENG FUEL PRESSURE:{n}` | psi | Normal | `FuelPressure` | FUEL P in psi |
| `GENERAL ENG OIL PRESSURE:{n}` | psi | Normal | `OilPressurePsi` | OIL P in psi |
| `GENERAL ENG OIL TEMPERATURE:{n}` | rankine | Normal | `OilTemperatureRankine` | OIL T in °C |
| `ENG OIL QUANTITY:{n}` | percent over 100 | Slow | `OilQuantity` | OIL QTY in %, fraction × 100 |
| `GENERAL ENG OIL LEAKED PERCENT:{n}` | percent | Slow | `OilLeaked` | OIL LOSS if cumulative quantity lost is positive |
| `WARNING OIL PRESSURE` | bool | Fast | `OilWarning` | Global OIL PRESS and OIL SYS, not attributed to an engine |
| `MAX OIL TEMPERATURE` | rankine | Slow | `MaxOilRankine` | OIL > REF, comparison of both values in °R |
| `MAX EGT` | rankine | Slow | `MaxEgtRankine` | EGT > REF, comparison in °R |
| `TURB ENG VIBRATION:{n}` | number | Normal | `TurbineVibration` | Turbine VIB, raw index |
| `ENG VIBRATION:{n}` | number | Normal | `Vibration` | Piston VIB or turbine fallback, raw index |
| `ROTOR RPM PCT:0` | percent over 100 | Fast | `RotorRpmPct` | Main Nr in %, fraction × 100 |
| `ROTOR RPM:0` | rpm | Fast | `MainRotorSpeed` | R1 in rpm, main rotation |
| `ROTOR RPM:1` | rpm | Fast | `SecondRotorSpeed` | R2 in rpm, second rotor in diagram |
| `TAIL ROTOR BLADE PITCH PCT` | percent over 100 | Fast | `TailRotorPitchPct` | TAIL P in % and visual width, fraction × 100 |
| `ROTOR TEMPERATURE` | rankine | Slow | `RotorTemperature` | XMSN T in °C, main transmission |
| `ENG TRANSMISSION PRESSURE:{n}` | number | Slow | `Transmission16K` | XMSN P in psi, raw ÷ 16384 |
| `ENG TURBINE TEMPERATURE:{n}` | number | Normal | `TurbineTemp16K` | TURB T in °C, raw ÷ 16384 |
| `APU PCT RPM` | percent over 100 | Normal | `ApuSpeed` | APU RPM in %, fraction × 100 |
| `APU GENERATOR ACTIVE` | bool | Slow | `Apu.GeneratorActive` | APU GEN, generator actually active |

### Interpretation and limitations

- Only a current, finite and applicable cell may supply a measurement. Missing, stale or unsupported value → N/A. A zero actually transmitted is retained. Some third-party modules send a valid zero for absent equipment. Transport quality alone cannot distinguish this. The APU never counts as a propulsion engine.
- Temperatures in °R are converted by °R × 5/9 − 273.15. SimConnect receives the matrix target units for oil pressure (SDK in psf), MAP (SDK in psi) and CHT (SDK in °C). Do not convert twice. For the two helicopter 16K fields, the raw numeric request and factor 16384 still need comparison with the onboard instrument. If the request is rejected, the field remains unavailable.
- No universal Ng or TOT can be guaranteed through these channels. Labels name N1, ITT or TURB T according to the actual measurement. Propeller lever position replaces neither pitch nor condition detent. APU RPM and APU GEN are distinct. No running state inferred from a switch. R2 represents index 1, without certainty that this is the tail rotor in a coaxial configuration.
- Fire only from `ENG ON FIRE`. The SDK indicates `GENERAL ENG FIRE DETECTED` is unused. The two failure indicators trigger FAIL if either is true. CLR requires both false. Global oil pressure indications do not identify a faulty engine. Positive configuration maxima provide amber comparison references. Scales, bar saturation and thermal colors trigger no alarm. No automatic diagnosis of overheating, flameout or lubrication fault from demonstration thresholds.
- An unknown or electric engine, missing current type or count outside 1–4 leaves the page unavailable. Modules exposing only proprietary LVars may require a dedicated adapter.

### Illustrations and performance

The 18 files in `src/MFDConnect.UI/Assets/Engine` are original mechanical renders created for proposal C using procedural Blender/Cycles models. Eight jet phases, eight turboprop phases and one fixed base for each of the other two families. JPEG export 1080 × 540 on black background. No manufacturer photograph, simulator texture or third-party graphics library incorporated. These renders accompany the code under the project terms. Models are illustrative, with no aircraft-certified geometry.

Weak image cache per XAML thread, strong references during display. Low- and high-pressure phases use two zones and two inertias. Vector blades, glows, flow, flames and smoke are animated separately. Visual speed is slowed to limit strobing. Numerical measurements remain direct. SYS stops the graphical loop. Leaving ENGINE stops the loop and releases the state subscription. Reopening reads the latest state. A new generation clears selection and inertias.

### Official MSFS 2024 sources

- [Engines, propellers and configuration references](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-engine-variables/)
- [SimObject category](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/miscellaneous-variables/)
- [Rotors and transmission](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/helicopter-variables/)
- [APU and electrical systems](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-electrics-variables/)
- [Oil pressure warning](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-miscellaneous-variables/)
- [SimConnect units](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/simulation-variable-units/)

## Verification

Local .NET 10 Release execution on a targeted Linux copy. Replay tests inject synthetic packets into the native plan, without demonstration values in the product.

| Suite | Base | ENGINE C |
|---|---:|---:|
| SimConnect | 254/254 | 256/256 |
| Core | 902/914 | 913/925 |
| Hardware | 57/57 | 57/57 |
| Persistence | 22/22 | 22/22 |
| UI ENGINE, portable harness | — | 60/60 |

The same twelve Core cases fail at both revisions in this environment. They concern KeymapAssignment0134 (4), OsbRoute (4), BuilderAdvancedValidation0124 (1), MfdLayout0135 (2) and MapInfrastructure0111 (1). ENGINE contract tests account for the five commands and distinction between propeller lever and condition detent.

During initial integration: targeted C# compilation with Windows App SDK 2.3.1 references, ENGINE controls, view model, navigation service and page code. Zero errors and zero warnings. The old signature reproduces the five historical CS8625 warnings. `Brush? stroke` fixes them without suppression. The harness replaces only XAML initialization and generated page fields. Portable tests instantiate no window. These historical warnings were fixed. The final Release x64 solution, with Windows App SDK 2.4.0, passed all 1,720 automated tests. Not all physical checks below are covered by this result.

## Reproducing and extending physical validation

1. Verify the Windows x64 build, loading of the 18 JPEGs in the Launcher and D1 framing at 100%. Check long labels, bars and effects at all four corners of the visible square.
2. Across four families, compare values against the cockpit and SDK monitoring when cold, at startup, idle, under load and after shutdown. Prioritize oil pressure, CHT, MAP, flow, rotation and 16K scalars. Record aircraft, unit, SDK value and D1 value.
3. Move ENG and SYS buttons in Layout. On two D1s, open different engines and views. Test MAIN, SYS, BACK, HOME, reopening and then changing from a four-engine aircraft to a single-engine aircraft. Check that no ghost buttons appear.
4. Through simulated failures, observe an unselected engine, select the affected engine and then clear the fire. Test unavailability of both failure indicators, pressure and rotor data. Verify disconnection and generation change.
5. Measure rate, p95, memory and graphics cost with zero, one and then several active D1s in an identical scene. Compare with [the D1 recovery procedure](validation.md). No hardware performance result or Windows visual validation can be inferred from Linux tests.
