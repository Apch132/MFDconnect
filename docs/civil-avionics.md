# Civil avionics and synthetic vision

MFDConnect 2.0.0 adds a civil VFR/IFR environment beside the existing military presentation. The military pages, moving map, HUD, ENGINE mechanics and physical mapping remain available. This guide describes version 2.0.0. Missing simulator data stays unavailable.

## Choose MIL or CIV

Use the physical three-position switch on the MFD:

| Switch | HID | Result |
| --- | --- | --- |
| Down | 45 | Civil environment, civil PFD |
| Centre | 46 | Current page is kept |
| Up | 47 | Military environment, military HOME |

The last environment is remembered. If the switch is centred at startup, MFDConnect restores that environment, or MIL when none was stored. Launcher Settings can keep displays independent or synchronize MIL/CIV across connected displays.

## Civil OSB assignments

Open Layout / Key Bindings and select **CIV**. Civil and military assignments are stored separately in the same profile. Changing one environment does not rewrite the other.

Default civil HOME keys, which you can move:

- MAP, FPL, NRST, RADIO, AP
- ENG, SYS, CHK, RDR
- PiP, SVS, RNG −, RNG +

Civil SYS opens ELEC, HYD, GEAR and FUEL. Civil ENG opens FUEL and PERF. The profile format retains existing 1.0.0 military assignments; civil assignments are stored beside them. Back up profiles before upgrading.

## Civil PFD

In CIV, HOME is a primary flight display:

- Attitude, indicated airspeed, altitude, vertical speed, heading and altimeter setting
- Autopilot and flight-director annunciations when those values are available
- Wind, ground speed and the next waypoint
- An HSI with GPS or NAV1 guidance when the simulator supplies that source
- SVS on or off
- PiP cycling through OFF, MAP and TERR, with range from 1.25 to 10 NM
- The loaded flight-plan route on the MAP picture-in-picture

Synthetic vision draws external terrain and, when airport data is available, landing runways in perspective. It is a display aid. It is not a terrain-avoidance or navigation system.

The roll presentation stays continuous through ±180°, including inverted flight.

## FPL

The civil FPL page lists the loaded flight-plan fixes, track, leg distance and estimated arrival when ground speed is available. PROC shows known procedure names without loading a procedure.

The vertical profile is drawn when planned altitudes or field elevations are available. The Community bridge packaged with 2.0.0 remains package version 1.0.0 and protocol 2. It supplies the flight plan, and it does not supply planned altitudes. In that case the profile can still mark field elevations, and the page reports that planned altitude is missing when no usable height is available. Direct-to and activate-leg remain unavailable because the EFB bridge is read-only.

## NEAREST

NEAREST lists nearby airports from simulator facility data, with true bearing and distance. The selected airport shows:

- A north-up runway chart with orientation, surface family, simplified markings and identifiers when geometry is available
- The longest identified runway and its length
- Field elevation
- Tower frequency when a valid tower channel is present

TUNE copies that tower frequency into COM1 standby. Confirmation appears only after the simulator reports the matching standby frequency. CTAF or UNICOM is not substituted for a missing tower. Airport coverage depends on MSFS 2024.

## Civil systems pages

- ENGINE uses a civil instrument presentation while keeping the existing engine families and data.
- FUEL shows an animated tank cutaway. The fluid reacts to the reported quantity, attitude, acceleration and turbulence cues derived from aircraft motion.
- HYD uses the same kind of animated fluid presentation for hydraulic quantity.
- SYS summarizes battery, main bus, generator, fuel, hydraulic pump, gear handle and parking brake.
- PERF shows endurance, estimated range, ground speed and true airspeed.

These pages use the values the aircraft and SDK expose. They do not invent missing measurements. The fluid views are generic depictions, not a model of each aircraft's tanks or plumbing.

## Synthetic FLIR

In MIL, open HUD, then FLIR. The modes are OFF, White Hot (WHOT) and Black Hot (BHOT).

FLIR is a synthetic relief presentation. It draws terrain and, when available, landing runways with a hot/cold palette. It is not a thermal simulation of the outside world, and it is not a certified sensor.

## Data limits

Civil pages depend on information exposed by MSFS 2024, the optional EFB bridge, and external terrain tiles. Airport detail can arrive after the list. Terrain tiles can be missing or coarse. Unsupported or stale values are shown as unavailable.

## Implementation notes for contributors

The PFD, FPL, NEAREST and system views use native WinUI. The full moving-map page retains its existing MapLibre/WebView2 host. The PiP route uses the shared flight-plan source and the basemap projection, clips segments to the circular viewport and retains the HSI as the foreground layer. The persisted `Waypoints` page key and `civil.wpt` function preserve existing bindings even though the civil user-facing page is NEAREST.

Airport details use the native SimConnect Facilities service: the regional EX1 list and standard facility-detail request share one session-owned cache; partially available observations, expiry and session changes are handled explicitly. The same validated runway geometry feeds SVS, synthetic FLIR and the north-up airport chart. Runway rendering uses actual available geometry, a locally blended elevation surface and terrain occlusion; markings are procedural, not authoritative textures. The native ABI probe in `tools/NavaidProbe/abi.cpp` can help reproduce structure-layout checks against the installed SDK.
