# Experimental MAP TFC • Windows and D1 validation

## Targeted closure on 14 December 2026 • investigation on hold

The owner suspends range and origin research. Previous protocols remain available for reference. No new campaign planned. No V1 freeze.

The five Windows AIRCRAFT exports of 60 s each, 5/20/50/100/20 km, were reviewed. Across 295 cycles, 59 per test, inventories are complete and the 42 published contacts are constant. Median close to 872 m, rounded maximum 1,966.28 m at each radius. Last response at most 62.543 ms, with no reported lateness, saturation or expiry. 291 FILTERED and 4 REJECTED, runtime DEGRADED, no RangeEligible cycle. Published positions do not move at probe resolution. Parked aircraft and frozen data remain possible. Increasing radius brought no benefit in this scene. No universal 2 km ceiling demonstrated.

Four to six zero pairs per cycle at approximately 4,908 km, with corresponding counts of missing text. No individual attribution. AI TRAFFIC STATE was disabled. Previous checks with Traffic Type OFF and the Nice overflight remain clues, without identification of players. Generic TFC retained, UNKNOWN active, AI and MULTI N/A. Range 20 km, 1 Hz, budget 600 ms, six slots, limit 256 and freshness unchanged.

**Probe, schema 2.** Historical files remain schema 1. InventoryComplete describes essential reception. RangeEligible retains its strict definition. Received now excludes zero pairs beyond the geographic tolerance, counted in RemoteZeroPairs. A nearby zero pair remains measurable. UsableDistances describes valid current published observations; PublishedDistances retains publications including retained observations. RejectedDistances describes usable distances that were rejected. InvalidPositions, IdentityIssues, OutsideNonZero and RejectedWithoutUsableDistance distinguish anomalies. Optional distinguishes missing fields across all entries from those in publications. Original reasons and statuses are retained. An unknown publication remains null; EMPTY requires a confirmed zero.

In runs.csv, MaxReceivedM and MaxPublishedM remain empty without an eligible cycle. DescriptiveMaxUsableM and DescriptiveMaxRejectedM are descriptive across all cycles. RemoteZeroObservations counts repeated observations, not individuals. None of these fields contains coordinates. Exit codes 0/1/2 documented below remain unchanged. Serialization tests and PowerShell script with synthetic data; no new in-game measurements.

## Range and provenance • acceptance testing on 14 December 2026 from aa08dc5

This section supersedes earlier conflicting instructions. **No production changes to range, cadence, tolerance or classification.** Measurement is specific to TrafficProbe. MAP retains one AIRCRAFT producer, 20,000 m requested, nominal 1 s cycle, 600 ms budget, six requests maximum. A cycle ends on the first loop pass after the budget, even if the last packets arrived at 16 ms. Observe ElapsedMs, LastMs and OwnAgeMs separately.

### Owner measurements before changes

The four available traces were reviewed without committing them. Counts per run and unique sequence, last line for final state. Intermediate removal lines may share sequence and counters.

| AIRCRAFT scene, 20 km request | Cycles | External decoded / published | Max. last packet |
|---|---:|---|---:|
| Offline AI still active | 57 | 6–7 / 5 | 35 ms |
| Traffic Type OFF, multiplayer present according to owner, 13:18 UTC | 50 | 36–55 / 32–51 | 47 ms |
| After request to disable multiplayer, 13:21 | 59 | 0 / 0 | 32 ms |
| Second zero run, 13:23 | 59 | 0 / 0 | 31 ms |
| Approach to Nice from the sea, overflight then departure | 59 | maximum 47 / 44 | 47 ms |

The 13:26 file repeats the 13:21 check. At Nice, first 20 sequences without external targets, first position at 21, four contacts published at 25, peak at 37–39. At 48–59, three positions outside the filter and N/A. The last sequence displays 1/1 and then 4/4 five times. Aircraft movement explains an expected population variation. No measurable distances in these older logs. The ON/OFF contrast warrants a stationary check, not a certified player count.

Earlier tests reported by the owner, separate from the four files. Without targets, 17/83 cycles at 600/900 ms, latest responses at most 19/31 ms. In mixed population 89/88 sequences, up to 46 external and 42 published. Median 16 ms at both budgets, maxima 32/43 ms. No reported lateness or gain at 900 ms. Partially simultaneous sessions, no isolated load comparison.

### Technical contract and research on 14 December 2026

- [SimConnect 2024 retail, BYTYPE](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/events-and-data/simconnect_requestdataonsimobjecttype/) requests a DWORD in meters around the user, ceiling 200,000 m. Program → TrafficScan → NativeTransport.Nearby → unchanged P/Invoke uint. USER_AIRCRAFT at zero radius supplies the center, even in FREE. [Types](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_simobject_type/) 2 aircraft, 3 helicopter. ALL excluded because heterogeneous. The SDK does not promise that all potential objects are loaded, exposed or displayed.
- [Aircraft variables](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-miscellaneous-variables/) and [definitions](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/events-and-data/simconnect_addtodatadefinition/). Latitude and longitude documented in radians by default, requested in degrees by the client, MSL altitude in ft, true heading in degrees, ground speed in kt, FLOAT64. Horizontal Haversine, Earth radius 6,371,000 m, strict rejection beyond requested radius + 1,000 m. Neither a 3D measurement nor proof of the internal MSFS algorithm. Verify units with a target at a known distance. No Windows SDK headers or DLL installed here.
- [Flighting replication](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/simulation-variables/) Near 500 m and Far 10 km depending on variable. [Passive models](https://docs.flightsimulator.com/msfs2024/flighting/models-and-textures/modeling/aircraft/passive-aircraft/) also used for AI and parked aircraft. Model and visual detail level do not establish provenance. [Community advice of 18 November 2025](https://forums.flightsimulator.com/t/online-players-question/747395) for settings. No universal native aircraft ceiling or fixed loading radius established for the owner's build. Object creation limits, graphical culling, replication and MAP filtering are separate subjects.
- [DevSupport 17869, reported build 1.7.27.0](https://devsupport.flightsimulator.com/t/no-multiplayer-simobject-data-through-simconnect-requestdataonsimobjecttype/17869) on 19 June 2026, FlyingRaccoon asks about range and describes tracking certain controls, lights, engines and gear via BYTYPE. He specifies a synchronization limitation of GENERAL ENG COMBUSTION EX1 and persistent previous values. No guarantee of usable coordinates or range in this response. [Another report](https://devsupport.flightsimulator.com/t/is-user-sim-is-not-returning-correct-values-for-multiplayer-aircraft/16920) about IS USER SIM on identical models, without generalization to this build. Indexed excerpts, discussions not fully accessible.
- [Microsoft / Working Title, Traffic.ts at 366be50](https://github.com/microsoft/msfs-avionics-mirror/blob/366be5056166c639a2189e09e5af7143174fd910/src/sdk/instruments/Traffic.ts) uses an identifier, name, model, position and heading. No provenance attribute in this entry. Also see Little Navmap references below. No third-party dependency or code reuse.

| Source sought | Observed clue or candidate | Limitation and result |
|---|---|---|
| AI | Traffic present with offline AI. [AI TRAFFIC STATE](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/miscellaneous-variables/) describes an activity | STRING256 string, null unit, possibly empty without a plan. Not exclusive, testing needed |
| Native player | Variation after disabling multiplayer | No proven binary field. IS USER SIM bool serves ownship checking only |
| Injected | Not isolated | An injector-controlled object may expose AI states. No verified producer attribute |
| Static | Possible on ground | Stationary position, model type or missing text are not discriminating |
| Unknown | All targets in traces | UNKNOWN retained. AI and MULTI N/A. No classification by alias, name, proximity or setting |

### Windows x64 • from the clean checkout root

Close Launcher for isolated measurement. Start MSFS 2024 in active, unpaused flight, aircraft stationary. PowerShell, .NET 10 x64, official native 2024 SDK DLL. Never commit the DLL or exports.

```powershell
if ($LASTEXITCODE) { throw 'branch' }
if ($LASTEXITCODE) { throw 'synchronization' }
git rev-parse HEAD
dotnet build tools/TrafficProbe/TrafficProbe.csproj -c Release
if ($LASTEXITCODE) { throw 'build' }
$bin = Resolve-Path 'tools/TrafficProbe/bin/Release/net10.0'
if (!(Test-Path "$bin/SimConnect.dll")) {
  $dll = Read-Host 'Full path to official native x64 SimConnect.dll'
  Copy-Item -LiteralPath $dll -Destination "$bin/SimConnect.dll" -ErrorAction Stop
}
.\tools\TrafficProbe\Measure-Traffic.ps1 -PrivatePositions
```

The script successively runs 5, 20, 50, 100 then 20 km, 60 s each, 600 ms, type 2. Wait for each series to complete. Ctrl+C to interrupt. One probe only. Output under %TEMP%/MFD-TFC-identifier. **Share only the share directory** (runs.csv and aggregate JSONL). The adjacent private.jsonl files contain precise coordinates and must remain on the PC. The historical console remains usable. Individual example with new files and candidate enabled:

```powershell
$id = [guid]::NewGuid().ToString('N')
dotnet "$bin/TrafficProbe.dll" 20000 60 600 2 --summary "$env:TEMP/$id.jsonl" --private "$env:TEMP/$id.private.jsonl" --ai-state
```

For each controlled state, after stabilization, run the following command once. Also perform a reference run without -AiState to compare CPU, memory and volume.

```powershell
.\tools\TrafficProbe\Measure-Traffic.ps1 -Radii 20000 -Seconds 60 -AiState -PrivatePositions
```

1. Stay at the same point near Nice, same aircraft, weather, server, group and UTC reference time. Record simulator/SDK build, Traffic Type, Multiplayer, flight mode, parked aircraft quantity, graphical Aircraft Traffic Quantity (do not set OFF), proximity, replication, model settings, injectors and connection. Report absent options. For the radius series, Traffic Type OFF and multiplayer active, injectors closed. Verify a real target on the other PC at known distances, ideally on both sides of each threshold. Do not move the observer. Compare both 20 km runs before concluding.
2. At 20 km, change only one factor. AI OFF and MULTI ON, then OFF, then ON. Next MULTI OFF, AI only, injector only if possible and mixed scene, with a reference transition between changes. Include a parked reference. Privately correlate a known trajectory by distance, altitude, heading, movement, then disappearance and return. Never match two aliases across runs. Type 3 or different replication setting only as a secondary approach.
3. An increase in distances with radius supports an influence of the request. A plateau despite confirmed references farther away suggests an exposure limit. Without an external reference, a low maximum proves no ceiling. If a target is received but rejected, examine Decision before blaming streaming. If published, then examine MAP counters from the preceding protocol.
4. Close the probe, build Launcher and run UI tests using the commands below. Check two D1s with opposite TFC and UNKNOWN settings, stopping after the last requesting MAP closes, reactivation, flight change, zoom and FREE/FOLLOW. Compare load OFF / ON / ON with another telemetry client / OFF, in the same scene. 

### Reading the files

- One record per completed cycle, not per removal notification. Utc, MonotonicTick/Frequency, Generation, Sequence, RadiusM, Type, BudgetMs, ElapsedMs, Raw/Expected per slot, PositionTotal, ExternalUnique (null if uncertain), OwnAgeMs, SlotOffsetM and SlotSkewMs compare the two ownship observations if present. Time is client-side receipt time. The last interrupted cycle is not authoritative.
- Received and PublishedDistances separate valid pre-filter observations from publications, which may include retained positions. N, MinM, MedianM, P95M at the upper rank, MaxM. Bins in km, lower bounds inclusive for 0–1, 1–5, 5–10, 10–20, 20–50, 50–100 inclusive, then strictly above 100. No invalid point replaced by zero distance. Examine anomalies in the private file. Motion compares two successive observations (less than 1 m, displacement or apparent jump beyond 1,500 m/s). This diagnostic does not filter a target. Aliases do not represent people and an ID may be reused.
- InventoryComplete concerns essential responses and identity consistency. Diagnostic status is distinct from RuntimeStatus. EMPTY means confirmed zero, OUTSIDE_ONLY objects outside filter without publication, FILTERED publication with geographic exclusions, REJECTED at least one invalid or removed datum, INCOMPLETE essential loss, INVALID structural or identity error. OK may lack optional fields. Published null remains undetermined. text4/text5 counters include rejected objects. Compare Optional and Decisions. An outsideRadius sets historical collection to partial mode even if all packets arrived. This pass does not turn these runtime statuses into OK.
- --ai-state adds to the probe only a seventh independent BYTYPE request per second, not one request per target. AiStates aggregates known states, off, absent, empty, error, invalid and other, without free text. [ObjectAdded/Removed](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_recv_event_object_addremove/) events are associated with the next completed cycle, with type if transmitted. Related indicates a match in inventory or history, not origin. At most 256 events per interval, excess reported. Stop or reset before the next cycle may lose events.
- Limits to check before interpretation. 256 entries per slot, at the threshold the series is suspect, beyond it rejected. Native buffer 65,536 bytes per packet, batches of 128 per turn. Bytes and MaxPacketBytes concern correlated BYTYPE responses. LateTotal is cumulative. Do not sum cumulative counters. Exclude non-RangeEligible cycles, any output with droppedCycles, disconnection or unexplained sequence anomaly. RangeEligible is conservative screening, not proof of visibility of all targets. A batchLimit burst does not prove loss. Also measure Requests, first/last in ms, process CPU time and peak memory. Export channel holds at most eight cycles.
- Exit code 0 if at least one usable publication or a confirmed zero, even with degradation. Code 1 for undetermined result only, connection loss, write failure or lost export cycle. Code 2 for invalid environment, options or file creation. An outside-radius-only session may return 1 while providing useful distances.

### Local verification

Linux x64, .NET 10.0.405, targeted copy verified at aa08dc5. SimConnect 203/203 then 216/216. Hardware 57/57, Persistence 18/18 and the three Node scripts pass before and after. Core 899/911 initially, then 897, 899 and 898 out of 911. The 12 baseline failures remain. Two additional variations on unchanged tests without reference to the SimConnect project, SessionOrchestratorTests.Start_PublishesStartingThenRunning (collection modified) and TelemetryDistributionTests.ThreeSubscribers_SlowAndFaultingDoNotHoldBackHealthyDomain (count out of range). No disabling. Probe compiled, refusal outside Windows with exit code 2 verified. PowerShell 7.6 script executed with a substitute command and synthetic records. No native Windows SDK, WinUI build or real range test here.

---

## Supplement on 14 December 2026 • investigation from d7bd24f

This supplement takes precedence over the initial protocol below. The owner reports seeing AI on MAP and multiplayer aircraft in the tested simulation area without observed correspondence on MAP. No capture establishes packet provenance. Injector not qualified. No Windows, MSFS or hardware test performed here.

### What sources consulted on 14 December 2026 show

- [SimConnect retail 2024](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/events-and-data/simconnect_requestdataonsimobjecttype/) accepts a radius in meters up to 200,000. [Public types](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_simobject_type/) distinct for USER_AIRCRAFT, AIRCRAFT, HELICOPTER, ALL and other objects. ALL may mix non-aircraft objects. No player/AI/injector classification in this enumeration. A request [by ID](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/events-and-data/simconnect_requestdataonsimobject/) assumes an already known object. [Events](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_recv_event_object_addremove/) provide ID and type, not proof of origin. ObjectRemoved is used; ObjectAdded does not replace an inventory.
- [2024 flighting variables](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/simulation-variables/) and [retail reference](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-miscellaneous-variables/) distinguish replication of some values at 500 m or 10 km. GROUND VELOCITY is marked Far. Do not extend this to all coordinates or to IS USER SIM or TITLE. [Structure](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_recv_simobject_data/) and [BYTYPE](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_recv_simobject_data_bytype/) compared against the decoder. No ABI change based on assumption. No SDK headers installed here. Verify locally offsetof(dwData) 40, index/total +28/+32, count +36, message type 9, sizes 72/48/296 and flags 0. A size rejection does not establish absence of traffic.
- [MSFS 2020, 14 January 2022](https://devsupport.flightsimulator.com/t/online-multiplayer-traffic-not-being-returned-in-traffic-requests/3794) and [Little Navmap developer response, November 2023](https://www.avsim.com/forums/topic/639734-see-multiplayer-aircraft-in-lnm-for-msfs/) report missing players. [2.8 manual](https://www.littlenavmap.org/manuals/littlenavmap/release/2.8/en/MENUS.html) and [FAQ](https://albar965.github.io/littlenavmap-faq.html) must be distinguished from a 2024 test. [atools, revision 2d061ef](https://github.com/albar965/atools/blob/2d061ef4f35143d37002ebaecee8e7fda10fcc52/src/fs/sc/simconnecthandler.cpp) requests aircraft and helicopters separately. [Little Navmap, revision e925c14](https://github.com/albar965/littlenavmap/blob/e925c1486f7657a4623dfca23c215d3c07f49201/src/mappainter/mappainteraiaircraft.cpp) also filters isOnlineShadow network matches. No proof that this flag identifies native multiplayer. No code imported.
- [DevSupport 17557, March 2026](https://devsupport.flightsimulator.com/t/multiplayer-traffic-not-ai-incorrect-values/17557) reports zero coordinates under SU4 and a negative report under SU5 beta, including via Coherent. [DevSupport 17869, 6 May, build 1.7.27.0](https://devsupport.flightsimulator.com/t/no-multiplayer-simobject-data-through-simconnect-requestdataonsimobjecttype/17869) reports IDs with zero or repeated data. On 13 May FlyingRaccoon distinguishes coordinates from the synchronized list. On 19 June he reports tracking several states of nearby players via BYTYPE, without demonstrating a reliable and classifiable position here. [Related discussion](https://devsupport.flightsimulator.com/t/multiplayer-variables-not-synchronized-correctly-landing-gear-lights-flaps-etc/18071). Indexed excerpts consulted, direct access to some threads incomplete. No independent reproducible demonstration of native classification and continuous coordinates found. Neither GET_AIR_TRAFFIC nor WASM is retained as a guaranteed alternative.

### Reproduce on Windows x64

From PowerShell with MSFS 2024 in flight, official SDK and .NET 10. Stop the previous version. The repository must be clean. Do not publish identifying traces. Test commands at the bottom of the page remain applicable.

```powershell
# From the repository root
if ($LASTEXITCODE) { throw 'branch' }
if ($LASTEXITCODE) { throw 'synchronization' }
git rev-parse HEAD
dotnet build tools/TrafficProbe/TrafficProbe.csproj -c Release
if ($LASTEXITCODE) { throw 'probe build' }
$bin = Resolve-Path 'tools/TrafficProbe/bin/Release/net10.0'
if (!(Test-Path "$bin/SimConnect.dll")) {
  $dll = Read-Host 'Full path to the native x64 SimConnect.dll from the MSFS 2024 SDK'
  Copy-Item -LiteralPath $dll -Destination "$bin/SimConnect.dll" -ErrorAction Stop
}
dotnet "$bin/TrafficProbe.dll" 20000 90 600 2 | Tee-Object "$env:TEMP\tfc-air.txt"
dotnet "$bin/TrafficProbe.dll" 20000 90 900 2 | Tee-Object "$env:TEMP\tfc-delai.txt"
dotnet "$bin/TrafficProbe.dll" 20000 90 600 3 | Tee-Object "$env:TEMP\tfc-helico.txt"
```

Four optional arguments in order: radius 1–200000 m, duration 5–600 s, collection 300–950 ms and type 2 aircraft or 3 helicopter. Ctrl+C to stop. A silent helicopter test remains undetermined. Production retains AIRCRAFT only. Compare budgets in the same scene before any change. Do not run all three probes together.

```powershell
$env:MFDCONNECT_TFC_TRACE='1'
try {
  dotnet run --project src/MFDConnect.Launcher -c Debug -p:Platform=x64 -r win-x64
} finally {
  Remove-Item Env:MFDCONNECT_TFC_TRACE -ErrorAction SilentlyContinue
}
Get-Content "$env:LOCALAPPDATA\MFDConnect\traffic.log" -Tail 80
```

Open MAP, OVERLAYS, TFC. In this submenu TFC toggles local visibility. Local BACK returns to overlays. Global HOME and BACK unchanged. AI includes Injected but distinct provenance is retained. MULTI targets proven players only. AI and MULTI are N/A without identified data. UNKNOWN is initially enabled, like the other filters. Turning it off currently hides all SimConnect contacts. TFC ON means available source, ON* degraded. No heuristic by model, name or ID. Two windows share the feed and select their filters independently. Acquisition stops when the last requesting screen leaves, not when a filter hides the last target.

### Locate the loss

1. Repeat A–E below. For C, record the simulator build and exact labels on both sides. Enable online features and multiplayer, same server and group, same All Players mode, offline AI disabled, real traffic disabled and injector closed. Verify mutual visual presence beyond a simple label. Repeat in group-only mode if available, on the ground and in flight at the planned distances. For A disable multiplayer and real traffic and retain AI only. For B also disable AI and retain the injector only. Keep weather, location, zoom and viewpoint constant. Privately compare UTC times and second PC movement with the map. Aliases are comparable only within one probe instance. An additional correlated entry is not itself proof of origin.
2. **scan** summarizes g, seq, requests, received/expected slots (user, positions, heading, speed, title, callsign), first/last delays in ms, cumulative late responses including out-of-cycle IDs, removals, expirations and HMAC aliases of at most 12 objects. pos means decoded before radius checking. reasons details rejections or anomalies; sameLatLon flags a coincidence without classifying it. Check identity, ownConflict, coordinates, outsideRadius, missingPositions, size, index, optional fields and request errors per slot in particular. User identity remains essential. No usable response with the probe does not establish general multiplayer impossibility.
3. **OK** is complete, zero only after a valid response. **INCOMPLETE** does not give zero. **INVALID** indicates a structural or identity error. **DEGRADED** may retain valid targets and previous observations without refreshing their age. Without history a truncated initial response is insufficient. If only one position is invalid in a complete batch, others may remain. Data outside radius with a 1 km margin are rejected. A complete snapshot replaces, a removal purges, identity loss or reset invalidates. A repeated but plausible position remains a limitation. No reinterpretation of zero values as proof of presence. N/A does not mean empty airspace.
4. **feed** links g/seq to rev and coalescing losses. **filter** indicates input and selection by window win and origin. **bridge** links rev to render and count sent. **map** samples submitted GeoJSON points, points projected within the viewport and distinct symbol and text identifiers via queryRenderedFeatures at 250 ms intervals. -1 indicates unavailable measurement. Rendering may still change after this sample. Compare stable style, zero TILT, maximum SYM, then reloaded style. One symbol may cover another; text may be discarded by collision. A query result does not certify physical readability. pack/generic/fallback counters, no position, title or callsign in this trace. Bounded asynchronous writing (128 pending lines, rotation to traffic.log.1 at about 2 MB), possible line loss at shutdown or overload. Disable and restart without the variable for E.
5. The existing resolver already received TITLE in aircraftModel. The decoder rejected non-ASCII titles and those beyond 128 bytes. It now accepts valid terminated UTF-8 in STRING256. Actual encoding of each addon remains to be checked. String angles are converted to numbers; missing data remains missing. Neutral graphical orientation by default. [Local pack and licenses](aircraft-icons.md). Pinhead or existing traffic symbol if model or pack absent or decoding impossible. No new silhouette or ownship change.
6. If the failure is reproducible, proposed DevSupport question, not sent — On this build and with these settings, which native player position variables are guaranteed for AIRCRAFT and HELICOPTER via BYTYPE, and is there a public attribute distinct from IS USER SIM to classify these objects?

### Evidence from this pass

Linux x64 .NET 10.0.405, targeted copy without MSFS SDK installed. Baseline replayed. SimConnect 197/197 then 203/203, Core 896/908 then 899/911, same 12 failures by name. Hardware 57/57, Persistence 18/18 and the three Node scripts pass before and after. Synthetic test data, simulated WebGL, actual resolver, synthetic test pack. Probe built, refusal outside Windows verified. No load measurement, WinUI build, D1 acceptance test or multiplayer proof. Production radius, cadence, limit, budget and freshness durations unchanged. Older rules below remain historical in case of discrepancy.

---

Baseline 947ce1f, 14 December 2026. No simulator evidence in this pass. Tests inject in-memory packets without the MSFS DLL. Public documentation describes objects visible through SimConnect. It guarantees neither origin nor network coverage. Near (500 m) and Far (10 km) replication thresholds concern some variables. They do not define detection radius. No ADS-B, no aircraft writes, no alert.

| Case to isolate | Documentation and summary | Live evidence required |
| --- | --- | --- |
| Local AI only | AIRCRAFT objects, generic decoding tested | At an active airport, confirm appearance, movement, departure and disappearance when disabling AI |
| Injector only | Same path if objects are exposed, no injector-specific signature | AI and network disabled, start then stop the known injector and compare |
| Two players | Conditional visibility and fields, no proof of identification by title | Same server, session and group, AI and injector disabled, departure and return of the second player |
| Empty session | Only the user aircraft in a complete response gives zero on discovery | Verify zero and removal of the old layer. Silence remains unavailable |

## Contract and limitations

- TrafficScan shares the x64 DispatchPump. A MAP window with bridge attached and TFC visible is sufficient. Requests are counted and the last departure stops cycles. No request per screen or contact. The standalone test opens its own connection. Close the probe before load measurements.
- Default radius 20,000 m (API maximum 200,000 m). One cycle per second to limit cost and preserve margin before expiry. At most six BYTYPE requests per cycle, hence up to five multiple responses plus user identity. A response with more than 256 entries is rejected; this threshold does not limit upstream network traffic. Collection budget 600 ms, to be checked in a dense scene.
- USER_AIRCRAFT and IS USER SIM must confirm the user ObjectID. AIRCRAFT uses IS USER SIM, latitude and longitude in degrees, PLANE ALTITUDE in MSL feet. Generation-bound identifiers. Expected 40-byte header, indexes 1 to outOf, FLOAT64 and terminated STRING256 strings. True heading in degrees, ground speed in kt, independently optional TITLE and ATC ID. Valid UTF-8 with character checking. The UNKNOWN label denotes unknown origin even if a callsign exists. Do not publish identifying captures.
- See the partial collection and freshness rules in the 14 December supplement. Optional fields remain isolated.
- For format, validity and return codes, see the closure section and file reading contract above.

## PowerShell from a clean working copy

Use a clean checkout, .NET 10 x64, Windows App SDK, Node and local MSFS 2024 SDK. Stop on synchronization failure. Compare test failures against the baseline on the same PC.

```powershell
if ($LASTEXITCODE) { throw 'branch' }
if ($LASTEXITCODE) { throw 'synchronization' }
git rev-parse HEAD
dotnet build src/MFDConnect.Launcher -c Debug -p:Platform=x64 -r win-x64
foreach ($p in 'Core','Hardware','Persistence','SimConnect') {
  dotnet test "tests/MFDConnect.$p.Tests" -c Release -m:1
}
dotnet test tests/MFDConnect.UI.Tests -c Debug -p:Platform=x64 -r win-x64
foreach ($s in 'AircraftIcons','MapThemes','MapTilt') { node "tools/${s}Regression.mjs" }
dotnet build tools/TrafficProbe -c Release
if ($LASTEXITCODE) { throw 'probe' }
$bin = 'tools/TrafficProbe/bin/Release/net10.0'
if (!(Test-Path "$bin/SimConnect.dll")) {
  $dll = Read-Host 'Full path to the native x64 SimConnect.dll from the 2024 SDK'
  Copy-Item -LiteralPath $dll -Destination "$bin/SimConnect.dll" -ErrorAction Stop
}
dotnet "$bin/TrafficProbe.dll" 20000 90
```

Do not commit the DLL. Verify signatures, packet sizes and accepted definitions locally with the installed SDK. If N/A persists, compare expected/received entries and probe status before drawing conclusions about the network.

## Owner acceptance testing

1. Verify the functions described in this guide on D1, then disconnection, reconnection and aircraft change. Verify HOME, HUD, Layout, controls, GAIN TERR 25–100% in steps of 5, WXR without a source and WX MAP without cells. No freeze.
2. For each row of the traffic table, record settings, known count, counters and delays, on the ground then in flight. For network tests, use approximately 300 m, 2 km, 10 km and beyond within radius. Compare position, altitude and heading with the other PC at a common time. Retain only anonymized distances, deviations and counters. An uncorrelated target remains UNKNOWN.
3. Two MFDs, opposite TFC ON/OFF settings, then both ON then OFF. Verify independence, no duplicates and cessation of requests. Switch style, TILT, N UP, FREE/FOLLOW, zoom, SYM, TRAIL and FPL/WPT. Verify credits, retention of tracks, clearing on exit, pause, menu, new flight and reconnection without old ID.
4. Same scene and settings, three minutes per configuration OFF, ON, ON with another telemetry client, then OFF. Record publications/s, P95 and telemetry age, CPU, memory, D1 cadence, MSFS FPS and dispatch anomalies. Compare with OFF measurements in this session. Earlier ~20 Hz and ~16 ms are not measurements from this pass. Defer validated activation in case of regression or ambiguous identity.

## Public MSFS 2024 references consulted

- [simconnect_requestdataonsimobjecttype](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/events-and-data/simconnect_requestdataonsimobjecttype/)
- [simconnect_recv_simobject_data](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_recv_simobject_data/)
- [aircraft-miscellaneous-variables](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-miscellaneous-variables/)
- [simconnect_recv_event_object_addremove](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_recv_event_object_addremove/)
- [aircraft-radio-navigation-variables](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-radio-navigation-variables/)
- [aircraft-autopilot-and-assistant-variables](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-autopilot-and-assistant-variables/)
- [aircraft-fuel-variables](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-fuel-variables/)
- [aircraft-engine-variables](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-engine-variables/)
- [simconnect_simobject_type](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_simobject_type/)
- [aircraft-brake-and-landing-gear-variables](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-brake-and-landing-gear-variables/)
- [simulation-variables](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/simulation-variables/)
- [aircraft-system-variables](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-system-variables/)
