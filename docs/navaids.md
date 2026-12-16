# NAVAID — SimConnect facilities acquisition and research

The runtime integrates on-demand native regional acquisition when NAVAID is enabled. The following sections preserve the probe results, ABI fixes and observed limitations; runtime behavior is described in the final two sections. N/A does not mean there are no stations. Coverage, frequencies and TACAN channels are not universally validated.

## Contract and limitations

- [MSFS 2024 retail index](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/) and [EX1 list](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/facilities/simconnect_requestfacilitieslist_ex1/). The cache follows the aircraft; its coverage varies and can exceed 200 miles for navigation stations. No extrapolated minimum range. FREE does not move the cache. A listed station does not guarantee radio reception.
- Two snapshots per launch, one per family. SubscribeToFacilities_EX1 offers entries and exits for a future continuous source. RequestAllFacilities is looked up as an export, never called. No worldwide import. Signatures printed on some pages are inconsistent with their titles. Local verification of SimConnect.h and exports is essential.
- [Definitions](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/facilities/simconnect_addtofacilitydefinition/) and [EX1 details](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/facilities/simconnect_requestfacilitydata_ex1/). The basic RequestFacilityData does not enforce the type. EX1 specifies V or N, with ident and region required here. Single root FACILITY_DATA followed by END on the same request, expected type and maximum deviation of 0.001° per axis. No confusion with WPT or FPL. Long name, altitude and radio range are unnecessary for the test. Standalone LOC, ILS, VOT, DME and TACAN are excluded. Only the VOR component is tested if NAV without LOC or glide and TYPE 1 to 3 with IS_NAV. No variant attribution.
- [DevSupport report 17250](https://devsupport.flightsimulator.com/t/simconnect-requestfacilitieslist-and-related-do-not-return-frequencies-for-vors-and-ndbs/17250) consulted through an indexed excerpt. Zeros reported in lists; current status unknown. The inherited NDB fFrequency is documented in Hz. Detail FREQUENCY is UINT32, unit to be confirmed per family. Compare every detail, even if the list value is nonzero. Local assumption: Hz only, VOR 108–117.95 MHz in 50 kHz steps, NDB 190–1,750 kHz. Conservative probe filters, not certification. A zero detail, mismatch with a nonzero list value or value outside the filter remains unknown. No automatic scaling.
- [Little Navmap, library](https://www.littlenavmap.org/manuals/littlenavmap/release/latest/en/SCENERY.html) and [3.0.14](https://albar965.github.io/release/2025/02/15/littlenavmap-stable-3014-released.html) illustrate SimConnect limitations and data becoming stale after updates. No database or code borrowed. Verify licenses and the installed SDK EULA before any distribution. No navdata redistribution authorization inferred. RAM-only cache; no database export, DLL or private trace in Git.

## Operation

Independent, read-only measurement process. No changes to the pump, radio commands or HID bindings. abi.cpp verifies signatures used by installations, expected fields and offsets, and extracts sizes, codes and the start of the payload. Compact format of requested fields and exact message sizes remain to be confirmed in flight. Any mismatch requires stopping or rejecting, never guessing an offset.

Per family, maximum 16 segments indexed from 0 to total minus one, 256 rows, 5 s. No publication of a truncated list. Deduplication by type, ident and region; reject the list on conflict. At most 512 stations and four detail requests in flight. 250 ms interval, 3 s timeout, one retry after expiration with another ID. This exploratory limit spreads 256 detail requests over at least 64 s, without a burst of detail requests. Measurements are needed before choosing a production budget. The time limit may interrupt collection in a dense region. Restart on every scenery, flight, SDK or session change. Stop and a new generation clear requests and cache.

LOADING during collection. EMPTY requires two complete, explicitly empty responses after selection. UNAVAILABLE if no complete list. PARTIAL if coverage or details are insufficient. CANDIDATES indicates values to compare, without live validation. INCOMPLETE if interrupted before completion. Exit codes: 0 collection complete with candidates or confirmed empty, 1 partial, unavailable or interrupted, 2 environment or native error. A SimConnect exception stops measurement.

## Reproducing the measurement

With Visual Studio x64 C++ tools, .NET 10 and the official 2024 SDK, open **Developer PowerShell x64**. MSFS 2024 must be in active flight in an area with known stations, not paused. Close the Launcher and other probes. Select the root containing the SimConnect SDK directory.

```powershell
# From the repository root
git status --short --branch
git rev-parse HEAD
$sdk = Read-Host 'MSFS 2024 SDK root'
.\tools\NavaidProbe\Run.ps1 -Sdk $sdk -Seconds 180
$LASTEXITCODE
```

1. Record simulator build, navigation cycle, SDK, hashes and layout. If compilation fails or an export is missing, retain the first diagnostic. Do not bypass assertions. LOCAL lines remain private.
2. Compare several VORs and NDBs by region and ident against the MSFS map or avionics, especially a zero list value with a nonzero detail. Record raw values, displayed units, discrepancies and absent types. Do not confirm one family using another. Repeat after the aircraft actually moves to another region and reconnects.
3. Record counts per family, details, unknowns, rejections, expirations, maximum delays, requests/s (including the two lists), received bytes/s for facilities responses, CPU and peak process memory. Counters describe this probe only.
4. **Only after validation and integration**, plan a shared on-demand producer, publication outside dispatch and session invalidation. Proposed D1 presentation to validate on the existing button: ident and type, then frequency on a second line if confirmed, normal MapLibre collisions. No new button. Verify OFF/ON, two MFDs with the last one stopped, region change, reconnection, FREE/FOLLOW, zoom, TILT, N UP, themes and coexistence with TFC, FPL, WPT, TRAIL and TERR.
5. For the future benchmark, close all probes. Repeat three minutes per OFF/ON/OFF state under the same conditions, measuring actual rate, P95, age, CPU, memory, simulator and D1 FPS. No production ON measurement possible today.

## Local Linux x64 validation

Probe .NET build and PowerShell syntax checked. Synthetic packets only, two in-memory subscribers and JS scripts with simulated MapLibre. No compilation of the C++ check against the Windows SDK, WinUI, simulator validation or two-D1 validation. Test labels are not a production source.

## Windows acceptance testing — ABI and list-size fixes

The installed x64 SDK uses `Ident` and `Region` (C++ case). Offset and size assertions remain active. Observed layout: `19 20 28 29 19 20 80 44 40`. Real lists contain one additional stride: 63 VOR entries, 5148 bytes; 9 NDBs, 468 bytes. The parser accepts only the compact format or compact + one stride, without decoding the additional slot. The exact origin of that slot is not established.

After the two local fixes: CANDIDATES, 22 VORs and 9 NDBs retained, 31 details matching the lists, zero zero-valued list frequencies, zero invalid/timeout/late. 41 VOR entries excluded by the historical filter. 7.79 s, maximum list delay 50 ms, maximum detail delay 33 ms. Hz interpretation to compare against avionics; production coverage and performance not validated. No local identifier published.

## Experimental TACAN / VORTAC / VOR-DME mode

`Run.ps1 -Sdk $sdk -Seconds 180 -Extended` retains the default VOR/NDB probe and expands VOR selection outside localizer/glide. Detail requests include IS_NAV, IS_DME, IS_TACAN and TACAN coordinates. ILS/VOT types and stations without NAV or TACAN are excluded after reading the detail. A standalone DME is not treated as TACAN. Attributes are documented in [AddToFacilityDefinition](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/facilities/simconnect_addtofacilitydefinition/). CLASS lines are aggregated; LOCAL remain private. The extended compact format (52 bytes) remains to be verified with MSFS. On rejection, retain diagnostics and do not guess offsets. X/Y channel not inferred from FREQUENCY: no validated TACAN interpretation; VORTAC may have a candidate NAV frequency. PARTIAL is expected if a standalone TACAN has no candidate NAV frequency. No production integration or MAP changes in this pass.

## MAP integration — current acquisition

The runtime reuses the same parser as the probe, with the validated Windows layout 19/20/28/29, 80/44 bytes and offset 40. A single native connection/pump, dedicated facilities request IDs. Two EX1 lists per cycle, 250 ms between detail requests and at most four in flight. Requests only when a MAP screen displays NAVAID; the last screen switching OFF cancels logical acquisition and invalidates late responses. Lists are requested again 20 s after collection; previously confirmed classifications and frequencies are reused if ident/region/coordinates/frequency/flags have not changed; full revalidation after at most 10 min. No worldwide import. Unclassified/unvalidated stations are not published, partial state during enrichment. Confirmed empty distinguished from unavailability. Flight reset/pause/disconnection clears the cache. Facilities call errors isolate the optional source. No new OSB command. VOR, VOR/DME, NDB, TACAN, VORTAC with distinct schematic symbols. Standard paired TACAN channel marked '?' until the FREQUENCY convention has been confirmed in MSFS avionics, N/A if outside the table or unknown. Source: https://www.faa.gov/documentLibrary/media/Advisory_Circular/AC_00-31A.pdf ; https://microsoft.github.io/msfs-avionics-mirror/docs/api/framework/classes/TacanUtils/ . No automatic radio tuning. C# tests and Windows build validated in the general suite; NAVAID-specific physical coverage and performance not established.

The source applies publications and demand changes under a bounded lock, without notifying listeners on dispatch or under the lock. Refresh tests that reuse only an unchanged station and switch between two consumers are included in the automated suite. Candidate TACAN channels retain partial status until avionics validation.

## OSB acceptance-test fix / runtime diagnostics

NAVAID starts OFF per window, with independent local visibility like TFC and a lease acquired on activation. AIRSPC remains a displayable N/A command even if the provider remains NotImplemented; pressing it has no effect until AIRSPC acquisition is implemented. No changes to the existing Layout. Opt-in trace `MFDCONNECT_NAVAID_TRACE=1`, file `%LOCALAPPDATA%/MFDConnect/navaid.log`, aggregated data only (demand, exports, lists, cycle completion, HRESULT errors). The Launcher normally uses its default-resolved DLL, unlike the probe, which explicitly loads the SDK. For acceptance testing only, `MFD_NATIVE_DLL` selects the absolute path of the same previously tested x64 SDK DLL before opening the handle; no SDK redistributed. Exact cause of NAVAID N/A still to be established on the real Launcher; do not equate absence of data with absence of stations.
