# RDR • acceptance testing on 14 December 2026

Development probe only. No Community package to update. No new WASM, CommBus event, SimConnect reader or regional weather producer. The EFB probe is an optional DevMode project independent of Launcher.

## Product decision — WXR suspended, contributions welcome

On 14 December 2026 the owner decided to suspend native weather acquisition after repeated investigations and real tests. This external limitation no longer blocks V1. The shared WXR/TERR interface, forward projection, sweep, ranges and EFB probe are retained. TERR is visually validated on D1. WXR remains `NO SOURCE`, precipitation at the aircraft is local only, MAP WX remains N/A or OFF. Internal weather rendering, including custom weather, is demonstrated; regional extraction to C# is not. This is not proof of universal impossibility.

Contributions to resolve this blocker are welcome: new or documented SDK references, reproducible proof of geographical sampling of simulated precipitation or native export of radar returns, followed by external transport and validation. Prefer a solution specific to MFDConnect, stable, authorized and distributable, independent of opening the EFB. Screen/window capture, DLL injection, simulator modification, ReShade/Isobar and substitution with external weather are out of scope. No changes to the validated UI. Reopen on new evidence without repeating the already unsuccessful Canvas tests. The DevSupport question below remains unsent.

## GAIN controls — TERR only

Physical GAIN+/- buttons (HID 10/11) use existing 017 bindings and the active instance navigation endpoint. In TERR, they adjust visual return intensity from 25 to 100% (5% steps, default 100%), labeled VIS GAIN. Legend color swatches follow return opacity; text and grid remain unchanged. No effect on DEM heights, classification, coverage, range, sweep or acquisition. Setting remains local to the window and survives mode/page changes. WXR remains GAIN N/A; no effect in the selector or other pages. No new OSB assignment, profile rewriting or real simulated radar sensitivity. Windows/D1 acceptance test: decrease then increase, verify bounds, WXR/TERR transition, range retention, independence of two MFDs and other physical controls. Core tests added; local Windows execution pending.

## Native WXR extraction • 14 December 2026 after 09d70d2

**A — NO SOURCE.** The owner validates the shared scene and TERR on D1. The new WXR observation at 40 NM, 176°T and 36,392 ft indicates local SNOW and regional NO SOURCE. In parallel TOPVIEW #17 shows returns in our probe with IMG PRESENT and CANVAS TEST READ / NotSupportedError. The red control fails before the radar copy. No conclusion about drawImage alone or spatial coincidence of the two displays. **B and C not started** because no documented precipitation source or established rights. Zero regional samples received by C#. No UI, transport, package or telemetry change.

### New avenue tested • route forecasts

[WeatherClient](https://microsoft.github.io/msfs-avionics-mirror/2024/docs/api/%40microsoft/msfs-sdk/classes/WeatherClient/) exposes `static getWeatherFromPath(request: WeatherPathRequest): Promise<WeatherPathResponse>` in [msfs-sdk 2.3.3](https://www.npmjs.com/package/@microsoft/msfs-sdk/v/2.3.3), absent from sample 2.1.1 exports. JS avionics API, lat/lon points, altitudes in feet and ISO 8601 interval. Response structured by point, altitude, then time. [WeatherSample](https://microsoft.github.io/msfs-avionics-mirror/2024/docs/api/%40microsoft/msfs-sdk/interfaces/WeatherSample/) contains only true wind direction (°), speed (kt), pressure (daPa) and temperature (°C). No precipitation or reflectivity. These are forecasts. No guarantee of correspondence with custom weather. Do not derive returns from them.

Public contract test executed outside the simulator. Optional PowerShell reproduction in a temporary directory, without modifying the installed sample, from a clean working copy with Node and npm. Copy only the probe files for strict checking.

```powershell
$work = Join-Path ([IO.Path]::GetTempPath()) ("wxr-types-" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $work | Out-Null
Copy-Item tools/RadarProbe/Probe.ts,tools/RadarProbe/Smoke.mjs $work
Push-Location $work
try {
    npm install --ignore-scripts --legacy-peer-deps --no-audit --no-fund typescript@5.9.3 @microsoft/msfs-sdk@2.1.1 @microsoft/msfs-types@1.14.6 @microsoft/msfs-efb-api@1.0.2
    if ($LASTEXITCODE) { throw 'npm sample' }
    $tsc = Join-Path $work 'node_modules\.bin\tsc.cmd'
    & $tsc Probe.ts --target es2020 --module commonjs --moduleResolution node --types @microsoft/msfs-types --strict --skipLibCheck --noEmitOnError
    if ($LASTEXITCODE) { throw 'Probe typecheck' }
    node Smoke.mjs Probe.js
    if ($LASTEXITCODE) { throw 'Smoke' }
    New-Item -ItemType Directory -Path compare | Out-Null
    npm install --prefix compare --ignore-scripts --legacy-peer-deps --no-audit --no-fund @microsoft/msfs-sdk@2.3.3 @microsoft/msfs-types@1.14.6 @microsoft/msfs-garminsdk@2.3.4
    if ($LASTEXITCODE) { throw 'npm compare' }
    @'
import type { WeatherClient, WeatherSample } from '@microsoft/msfs-sdk';
type Sample = Awaited<ReturnType<typeof WeatherClient.getWeatherFromPath>>['points'][number]['points'][number]['points'][number]['sample'];
type Assert<T extends true> = T;
type Keys = 'windDirection' | 'windMagnitude' | 'pressure' | 'oat';
type Exact = Assert<[keyof Sample, Keys] extends [Keys, keyof Sample] ? true : false>;
type Documented = Assert<Sample extends WeatherSample ? true : false>;
'@ | Set-Content compare/contract.ts -Encoding ascii
    & $tsc --strict --skipLibCheck --noEmit --target es2020 --moduleResolution node compare/contract.ts
    if ($LASTEXITCODE) { throw 'Inspect WeatherSample' }
} finally { Pop-Location }
```

On Linux, strict Probe.ts checking and synthetic Smoke.mjs passed. Exact key test above passed in 2.3.3. Expected negative checks observed: adding `'precipitation'` to Keys → TS2344, same test placed alongside Probe.ts in 2.1.1 → TS2305 on both imports. skipLibCheck ignores internal dependency diagnostics. No real weather call, PowerShell or Windows validation in this pass.

### Additional checks

- **Avionics.** Comparison of exported declarations with the TypeScript compiler. [BingComponent](https://microsoft.github.io/msfs-avionics-mirror/2024/docs/api/%40microsoft/msfs-sdk/classes/BingComponent/) retains `setPositionRadius(pos: LatLong, radius: number): void`, `render(): VNode` and `resetImgSrc(): void`. The new 3D camera setting in 2.3.3 returns no data. MapWxrModule publishes settings. [Garmin WeatherRadar 2.3.4](https://microsoft.github.io/msfs-avionics-mirror/2024/docs/api/%40microsoft/msfs-garminsdk/classes/WeatherRadar/) exposes notably `update(): void` and `render(): VNode`. No cell return, pixel callback or CPU stream identified. [Coherent GT](https://coherent-labs.com/Documentation/cpp-gt/db/d12/rendering_guide.html) documents the GPU readback restriction. No established supported alternative path in MSFS.
- **Examples.** [Éric, Asobo, 14 March 2023](https://devsupport.flightsimulator.com/t/weather-api-for-external-use/5348/6) refers to MapView and [MapViewAircraft](https://docs.flightsimulator.com/msfs2024/retail/samples-tutorials/samples/simobjects-aircraft/modularaircraft/mapviewaircraft/), three internal displays. This response predates MSFS 2024 and confirms no export. [Bendix RDR-1 SimAttachments](https://docs.flightsimulator.com/msfs2024/retail/content-configuration/modular-simobjects/simattachments/included-attachments/instrument-attachments/) WorkingTitle_RDR_Controls and WorkingTitle_RDR_Panel, added in 1.8.1 notes, are an integrated aircraft control and display. No documented output contract found. SU7 transparency concerns composition.
- **WASM.** In gauge rendering context, [fsRenderCreateTexture](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/wasm/low-level-api/functions/fsrendercreatetexture/) (FsContext, int type, int w, int h, int flags, const unsigned char* data, const char* debugName) → int and [fsRenderUpdateTexture](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/wasm/low-level-api/functions/fsrenderupdatetexture/) (FsContext, int image, int x, int y, int w, int h, const unsigned char* data) → int take bytes as input. The N1 functions below provide neither a CPU copy nor an established shareable surface. The standalone FPL module uses fsPlannedRouteGetEfbRoute and fsCommBusCall with mfd.efb.v1 events, received by SimConnect_SubscribeToCommBusEvent. This contract remains reserved for the flight plan.
- **SimConnect.** [2024 retail reference](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/simconnect-api-reference/) lists SimConnect_WeatherRequestCloudState among deprecated functions. No current precipitation contract or demonstrated actual support. RATE and STATE follow the user aircraft independently of camera and selected aircraft.
- **Limitations.** Retail SDK 1.8.2 at the top of the consulted notes, same number as the reported installation. Exact game build not verified. Sample documentation consulted; Windows headers and local sample sources unavailable here. Earlier Windows inventory remains distinct from npm comparison. No established export or redistribution right. No assertion of a general prohibition. Nothing sent to a third party.

### Proposed DevSupport question • not sent

> MSFS 2024 PC, SDK 1.8.2. Our own EFB BingComponent renders TOPVIEW precipitation and responds to custom clear/storm changes. A local solid-color Canvas read fails with NotSupportedError before any map copy. MapView gives a gauge FsTextureId, and WeatherClient 2.3.3 only documents wind, pressure and temperature. Is there a supported public API to read simulated precipitation at specified coordinates (including custom weather), or to obtain CPU-readable weather returns from our own MapView with documented orientation and extent? Can it run with the EFB closed independently of the aircraft? Which SDK version, sample, and terms cover sending those returns locally to a companion SimConnect client and distributing the add-on for custom and live weather?

## N1 result on 14 December 2026 • WXR NO SOURCE

The isolated probe at 5849487 compiled and passed type checking on the owner's PC. After restart, OFF #11 black, TOPVIEW #18 then #695 colored. Returns disappear in clear skies and return in custom storm weather. Component requests 256 × 256 and 40 NM. Effective range, axes, intensity, latency, georeferencing and operation with EFB closed remain unknown. CANVAS TEST READ diagnostic reports NotSupportedError during getImageData on the local red pixel, before drawImage. No radar byte received by an external client. Do not repeat this test as a product path.

[Retail SDK notes](https://docs.flightsimulator.com/msfs2024/retail/introduction/sdk-release-notes/) consulted on 14 December, version 1.8.2 also reported by the owner. Reported local inventory of 138 EFB files with no radar symbol. No MSFS installation available on the Linux machine for this pass.

| Public interface | Context and result | Limitation for D1 |
|---|---|---|
| [fsMapViewCreate](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/wasm/mapview-api/fsmapviewcreate/) (FsContext, unsigned, unsigned, FsRenderImageFlags) → FsTextureId | WASM gauge context. [fsMapViewSetWeatherRadarV2](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/wasm/mapview-api/fsmapviewsetweatherradarv2/) (FsContext, FsTextureId, bool) → bool | Enables rendering. No CPU buffer obtained. SU7 transparency and horizontal mode do not grant pixel access. |
| [fsRenderGetTextureSize](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/wasm/low-level-api/functions/fsrendergettexturesize/) (FsContext, int, int*, int*) → int | Internal dimensions only | No documented texel reader found. |
| [SimVars](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/miscellaneous-variables/) via SimConnect | AMBIENT PRECIP RATE calculated at user position. STATE is a local mask. | Neither point observation nor METAR describes sector cells. No usable regional grid identified. |
| BingComponent.setPositionRadius(center, meters) in the EFB sample, msfs-sdk 2.1.1 and types 1.14.6 | Responsive internal image confirmed. Canvas readback unavailable on this installation. | No established display-independent path. No EFB, WebGL or internal URL dependency added. |
| [CommBus](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/wasm/communication-api/communication-api/) fsCommBusCall(event, data, size, flags) | Transport to SimConnect of data already held | Produces no weather. Image throughput and redistribution rights not established. |

**N2 not activated.** No new PoC justified, no package to install, no export right inferred from SDK. No change to FPL/WPT v2. Question to Asobo, not sent: “Is there an authorized public API outside a gauge and with EFB closed to read and export a georeferenced MSFS 2024 precipitation grid or radar texels with their projection to a SimConnect client, including in custom weather?”

To reopen N2, require a public example and appropriate authorization. Prove provenance, generation, timestamp, dimensions, units, extent and orientation on the client side. Compare clear → rain → clear, live weather, OFF/ON, rotation, movement, range, EFB closed, aircraft, flight and reconnection. Measure throughput, latency and loss. None of these external measurements has been achieved.

## UI1 • shared display

RadarPage.Scope builds a single 768² scene in the calibrated Viewbox. Origin (384,574), radius 420 (330 before visual refinement), sector ±60°, true heading, graduations every 15°, arcs at 50 and 100%. RNG± adjusts scale 5/10/20/40/80 NM in both modes. In WXR this scale indicates the grid only. NO SOURCE remains displayed. Terrain retains its absolute legend. The historical WX page and MAP WX remain independent.

After owner visual acceptance of c295640 (TERR accepted, WXR without source), shared refinement: radius +27.3%, theoretical sector area +62%, nominal side margins about 20 units in the 768² Canvas. Title, navigation and status compressed at top; source state, legend and footer at bottom. RDR menu retains title and status positions. Bitmap size, relative projection, sector, cadence and ranges do not change. Interface accepted by the owner after 09d70d2. No new weather extraction attempt in this refinement.

RadarSweep uses TickCount64 and a 3.6 s round-trip period. Visual target 33 ms per tick. Presentation sweep, no request per slice. Forward mask indexes shared. Per screen, one latest BGRA source and a persistent 321 × 161 image. The 241 angular positions are updated as the sweep passes, including reversals. Only modified row segments are transferred. A valid transparent frame clears on sweep. A missing frame never means clear sky. DEM refreshed at most every 60 s and expires 65 s after production, independently of tile cache. Purge on navigation loss, generation, aircraft, mode or range change, and at 3° or 3% of radius from anchor. Sustained turns can therefore temporarily produce an incomplete view. On exit or hiding, stop timers and cancel local demand.

## V1 • evidence outside the simulator

Access through targeted GitHub files, no full clone. .NET 10.0.405 Linux, isolated xUnit project with substituted navigation contracts and RadarInput. Before 4/4 TerrainTests, after 10/10 TerrainTests and RadarSweepTests. Targeted C# page compilation with Microsoft.WindowsAppSDK 2.3.1 and substituted services, zero errors and warnings. Probe.ts passes strict TypeScript 5.9.3 with skipLibCheck, npm SDK 2.1.1, types 1.14.6 and EFB API 1.0.2. Synthetic Smoke.mjs and the three MAP Node scripts below pass. Full suites, Windows rendering, performance, DEM network and two-D1 tests remain to be done. The 11 previously documented Core failures are historical, not remeasured here.

## Probe history • procedures before N1

The tests below are retained for traceability. The current acceptance procedure starts at “D1 acceptance testing independent of the probe”.


[Sim Update 7, 1.9.18.0](https://www.flightsimulator.com/msfs2024-sim-update-7/) announces weather map transparency. It enables composition inside the simulator. Export is a separate question. Record the actual game and installed SDK versions; SDK 1.8.2 used for the bridge build does not prove parity.

- [MapView](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/wasm/mapview-api/mapview-api/) produces an FsTextureId within a gauge FsContext. V2 enables rain rendering; setters adjust alpha, colors, tilt, cadence and visibility. fsRenderGetTextureSize supplies dimensions. fsRenderCreateTexture and UpdateTexture receive data. No texel readback identified in the consulted public lists. The standalone PlannedRoute module lacks a gauge rendering callback. CommBus does not transport a texture identifier usable under WinUI.
- [EFB API](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/efb/efb-api/) and @microsoft/msfs-efb-api 1.0.2 declarations have no identified reader for the original weather layer. [BingComponent](https://microsoft.github.io/msfs-avionics-mirror/2024/docs/api/%40microsoft/msfs-sdk/classes/BingComponent/) provides its own rendering. Resolution, mode and RGBA palette [properties](https://microsoft.github.io/msfs-avionics-mirror/2024/docs/api/%40microsoft/msfs-sdk/interfaces/BingComponentProps/) with thresholds in mm/h. Published 2.3.3 code renders an img, with no identified public pixel-readback method. Standard Canvas access is a hypothesis to test, without accessing internal component fields. The owner's capture shows EFB rendering; it proves neither readback nor correspondence with custom weather.
- [NOAA MRMS](https://www.nssl.noaa.gov/projects/mrms/) could supply an external US layer with explicit coverage, rights, UTC observation and expiry after product review. Does not meet the worldwide MSFS custom-weather need. Not enabled.

### Separate experiment without installation

From the repository root, on the development PC equipped with SDK, Node and npm, run in PowerShell. The second script copies the [Microsoft EFB sample](https://docs.flightsimulator.com/msfs2024/retail/samples-tutorials/samples/efb/efb-template-sample/) into a new temporary directory, replaces only its working entry point, installs npm dependencies and checks the probe marker in dist. It modifies neither SDK nor Community. Do not mount another copy of the EFB sample simultaneously.

```powershell
$sdk = Read-Host 'MSFS 2024 SDK root'
.\tools\Inspect-RadarSdk.ps1 -Sdk $sdk
.\tools\RadarProbe\Build-Probe.ps1 -Sdk $sdk
```

1. DevMode → File → Open Project → XML printed by the script → select the sample package in Project Editor → Build Package and mount the DevMode copy. Open WXR Probe on the EFB. On build failure, keep the first error and SDK version. No replacement of the flight package.
2. Stationary aircraft in session, unobstructed area. Observe for at least 45 s. The probe requests a 256² image, 40 NM radius, black altitude background. It samples its sole img child at 1 Hz on a 128² canvas. OFF cycle 15 s then TOPVIEW 30 s. Counters for each phase ignore the first seconds. Repeat at the same place in custom rain or storm covering the radius, then return to clear weather and test live weather. Keep ON and OFF counters, visible appearance and versions for each test.
3. A counts nonzero alpha across 16,384 pixels, RGB visible nonblack pixels and PAL red, yellow or green candidates from the test palette. Hash and changes measure no intensity. Constant A at 16,384 indicates an opaque surface. READ OK validates only the Canvas call. Require reproducible correspondence between visible returns, increasing PAL during ON in rain, decreasing PAL during OFF and then clear weather, and temporal renewal. Background alone, zero counters despite returns, an isolated hash change or live-weather variation alone remain insufficient. WAIT / NO BIND, NO IMG, RENDER ONLY and per-step diagnostics distinguish failures. No bypass of SecurityError. Leave the view to stop the probe.
4. If readback is convincing, verify export rights, behavior with EFB closed again, center position, north/heading orientation, radius, symmetry on two axes, projection limits and timestamps through movement and rotation. A relative image can feed WXR only. Before transport, measure bytes/s and loss, isolate a bounded, expiring, versioned channel without modifying the FPL protocol. Do not send text PNG or route data to MAP at this stage. The probe saves and transmits no pixels. To revert, close the project and unmount the DevMode sample. Delete only the identified temporary copy if desired.

### Windows PowerShell / SDK 1.8.2 build fix

The first owner test failed before mounting: some empty SDK headers return null with Get-Content -Raw, then EFB sample type checking cannot see EWeatherRadar, EBingMode, SimVar and LatLong. The inventory script skips empty files; the build script installs @microsoft/msfs-types 1.14.6 in the temporary copy and adds an explicit reference before imports. This does not define fake runtime globals. Rerun both scripts after pulling. Compilation inside the sample and availability of these globals in the EFB context remain to be confirmed on Windows/MSFS.

The second Windows test confirms the SDK inventory and SimVar resolution. SDK 1.8.2 sample uses msfs-sdk 2.1.1 (not 2.3.3 used for isolated testing). Installed declarations netbingmap.d.ts (EBingMode, EWeatherRadar) and types.d.ts (LatLong) exist but are not included by the package reference alone. Explicit references added and presence checked before build. No runtime code change or symbol substitution. Type checking and in-flight globals remain to be validated.

### Diagnostics after first real test on 14 December 2026

The owner confirms type checking and DevMode mounting. The EFB displays WXR PROBE / READ FAILED / NotSupportedError, with no visible radar returns in the capture. The old catch did not locate the operation and also stopped rendering. The new probe tests a local red pixel before copying the img, identifies CANVAS INIT, CANVAS TEST DRAW/READ, CANVAS CLEAR, DRAW IMAGE, READ PIXELS or a rendering step, with error name and message. A non-transient read failure locks reads for the session, but keeps the OFF/TOPVIEW cycle at 1 Hz and RENDER ONLY diagnostic active. IMG PRESENT indicates DOM presence only, not valid weather rendering. InvalidStateError permits a retry; SecurityError stops the probe without bypass. Explicitly reopening the view resets the session. Photograph status after TOPVIEW (at least 20 s), then at 45 s if READ OK. Do not modify simulator, bridge or runtime. No export.

### Instrumented probe compilation fix

The Windows build of 0654927 produced the bundle but failed type checking (TS2416 and TS2344): AppView/DisplayComponent already has a context property of type [] | undefined. Strict renaming of the private property to canvasContext and its four references, without behavior change. Rerun Build-Probe.ps1 after pulling; SDK type checking and real testing remain to be confirmed.

### Results available outside the simulator

Strict compilation of Probe.ts with TypeScript 5.6.2, @microsoft/msfs-sdk 2.3.3, @microsoft/msfs-types 1.14.6 and @microsoft/msfs-efb-api 1.0.2. Dependency declarations ignored via skipLibCheck. Commands for a temporary directory containing these dependencies and a copy of Probe.ts and Smoke.mjs.

```sh
npx tsc Probe.ts --target es2020 --module commonjs --moduleResolution node --types @microsoft/msfs-types --strict --skipLibCheck --noEmitOnError
node Smoke.mjs Probe.js
```

Synthetic adapters only, OFF/ON counters, pause/resume and SecurityError. PowerShell build, SDK sample, Coherent, real weather data readback and export not validated.

## RDR in the product

HOME retains the physical routing page.environment and mfd.page.environment for RDR (new Radar key 16). WX retains page.weather, mfd.page.weather and Environment 11 with WEATHER on opening, OVERVIEW, ATMOS, WIND, TIME and STATUS available. New defaults are Right6 and Right7. A historical profile without WX does not receive a forced new OSB. Assign it to a free location in Layout. Legacy local ENV shortcuts migrate in memory to WX, with radarContextsV1 marker in metadata on next save. Unresolved duplicates remain validation issues to correct; do not reset. Legacy standard Builders are adapted on load. Check nonstandard custom catalogues separately.

RadarControls per window, RTN returns to the selector. Global HOME and BACK remain shared. WXR displays NO SOURCE and unavailable rendering commands. PRECIP AT ACFT reads only AMBIENT PRECIP STATE from the native session (2 none, 4 rain, 8 snow, 12 combination), never a geographic field. Stale data or after 2.5 s marked STALE, cleared at 5 s. Unknown value N/A. MAP WX retains the shared geographic source and per-window visibility, N/A when requested without a source, OFF when hidden. No conversion of point precipitation into a polygon.

## TERR / DEM

Same source as MAP, [Mapzen on AWS](https://registry.opendata.aws/terrain-tiles/), direct HTTPS access on opening TERR, tile coordinates visible to provider. [Terrarium](https://github.com/tilezen/joerd/blob/master/docs/formats.md) PNG 256² RGB or RGBA 8 bits, elevation in meters = 256 R + G + B / 256 − 32768. Convert to feet by dividing by 0.3048. Heterogeneous [sources by zoom level](https://github.com/tilezen/joerd/blob/master/docs/data-sources.md), worldwide coverage with possible gaps, SRTM often 30 m resampled even at z15. No uniform vertical guarantee. Aircraft-centered spherical azimuthal equidistant projection to Web Mercator, antimeridian wrapping, limit ±85.0511°. True heading at top. Point sampling may miss fine terrain.

Legend lower bounds in DEM feet 0, 500, 2000, 5000. UNK for missing, transparent, negative or out-of-range values. Aircraft altitude comes from PLANE ALTITUDE in feet in BlockPlan.Motion. No AGL substitution. If altitude missing, N/A and absolute terrain only. REL N/A remains explicit because vertical compatibility between composite data and simulator has not been demonstrated. No clearance, obstacle or TAWS calculation.

The page reads the latest AircraftState at 4 Hz while displayed. Current motion at most 500 ms old. Incompatible generation, aircraft, range or position invalidates the view. Refresh at 0.6% of radius, 1° or 60 s; remove beyond 3% or 3°. Altitude-only changes update text. Work and decoding off UI thread, 321² pixels, maximum 16 tiles per view, 48 shared entries (12 MiB of values excluding transient allocations), 4 concurrent transfers, starts spaced 125 ms apart, 512 KiB per PNG, timeout 6 s, failure retryable after 15 s, on-demand cache 15 min. One screen leaving TERR does not interrupt another's download. Displayed ms cover possible network access, processing and projection, not SimConnect latency.

### Credits to retain

[Attributions and licenses by source](https://github.com/tilezen/joerd/blob/master/docs/attribution.md). Mapzen terrain, AWS hosting. Europe EU-DEM based on Copernicus data funded by the European Union. SRTM, 3DEP and GMTED2010 supplied by USGS. ETOPO1 by NOAA. ArcticDEM derived from DigitalGlobe imagery with NSF funding 1043681, 1559691, 1542736. Australia © Commonwealth of Australia (Geoscience Australia) 2017. Austria © offene Daten Österreichs, DGM Österreich. Canada under Open Government Licence – Canada. Mexico INEGI, continental relief 2016. New Zealand © Crown 2011, Land Information New Zealand. Norway © Kartverket. United Kingdom © Environment Agency, database rights 2015, all rights reserved. Verify notices and distribution terms region by region before publication.

## D1 acceptance testing independent of the probe

```powershell
# From a clean working copy, clean copy, stop at the first error
git status --short
dotnet build src/MFDConnect.Launcher -c Debug -p:Platform=x64 -r win-x64
dotnet test tests/MFDConnect.Core.Tests -c Release --filter "FullyQualifiedName~Radar|FullyQualifiedName~TerrainTests|FullyQualifiedName~EfbOverlayTests"
foreach ($suite in "Core","Hardware","Persistence","SimConnect") {
    dotnet test "tests/MFDConnect.$suite.Tests" -c Release -m:1
    if ($LASTEXITCODE) { Write-Warning "Compare $suite failures against the baseline" }
}
dotnet test tests/MFDConnect.UI.Tests -c Debug -p:Platform=x64 -r win-x64
node tools/MapThemesRegression.mjs
node tools/MapTiltRegression.mjs
node tools/AircraftIconsRegression.mjs
.\tools\EfbBridge\Check-Windows.ps1 -Bundle (Read-Host 'Existing EfbBridge bundle')
dotnet run --project src/MFDConnect.Launcher -c Debug -p:Platform=x64 -r win-x64
```

- Verify on a profile copy HOME → RDR → WXR → RTN → TERR → BACK → HOME. Enter RDR again, find the selector. Move TERR and RNG+ in Layout, restart and compare HID, flag, action, RNG± in WXR and TERR and range limits. Verify the six WX functions and retention of legacy buttons.
- At the same location compare flat terrain then the Alpilles, 90° rotation, half-range and full-range arcs, 5/10/20/40/80 NM. Check cold and warm delay, heading and consistency with MAP. Disconnect network in an uncached area, require DEM N/A or PARTIAL and UNK. Verify network recovery. Pause, menu, aircraft change, disconnection and recovery without an old image when freshness is lost.
- On two D1s, one MAP and one TERR, then two TERRs with different ranges. Verify WX independence, TRAIL continuity, TACTICAL/SAT, FREE, TILT, N UP, RECENTER, FPL/WPT and OSB responsiveness. Record memory, CPU, motion age and losses against the historical reference of 20 Hz, P95 near 16 ms. No real performance result inferred from synthetic tests.

- Verify the same sector and a 3.6 s round trip. Change range during sweep, hide and reopen, turn, change session. Require zero WXR returns even in rain, no residual terrain in WXR, unchanged HUD/FPM. Time cadence and command latency on two D1s, compare CPU and memory over equal durations with and without TERR.
