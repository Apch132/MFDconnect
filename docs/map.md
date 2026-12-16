# MAP — rendering, navigation and overlays

The moving map uses MapLibre GL JS in WebView2, with OpenFreeMap vector styles, IGN satellite imagery and terrain data. Position and route are shared through the application session; display controls and overlay visibility are independent per MFD. FPL/WPT read the optional EFB bridge, TFC and NAVAID use demand-driven native acquisition, and TERR shows terrain. WXR/WX have no verified external weather return source; AIRSPC has no implemented source. See [traffic](traffic.md), [navaids](navaids.md), [radar](radar.md) and [EFB](efb-bridge.md) for measured limitations.

The following contracts and implementation notes document the map's evolution. The current acquisition and user controls take precedence over earlier stage descriptions.

## 1. Architecture

```text
AircraftState
    → AircraftMapTracker (Core · IAircraftMapTracker)
    → FlightTrailRecorder (Core · IFlightTrailRecorder)
    → MapFlightPlanSource (Core · IMapFlightPlanSource)
    → MapTrafficSource (Core · IMapTrafficSource)
    → MapWeatherSource (Core · IMapWeatherSource)
    → MapNavigationSource (Core · IMapNavigationSource)
    → MapAirspaceSource (Core · IMapAirspaceSource)
    → MapThemeManager (Core · IMapThemeManager)
    → MapTileProviderCatalog (Core · IMapTileProviderCatalog · GeoLibre default)
    → MapOverlayManager (Core · IMapOverlayManager / IMapOverlayComposer)
    → MapRuntimeCoordinator (Core · session singleton · zoom + pitch)
    → MapProjectionSnapshot / MapRuntimeFrame (+ MapBasemapState + OverlayRender)
    → MapBridge (UI · IMapBridge)
    → WebView2
    → MapLibre GL JS
    → GeoLibre/OpenFreeMap vector style + terrain DEM + buildings 3D + domain overlays + ownship silhouette
```

Rules:

- The MAP page **never** talks to SimConnect.
- Business logic does **not** depend on MapLibre types.
- WebView2 is the **only** allowed WebView surface in the product (MAP host).
- Position / trail / theme / provider / overlay / FPL / waypoints / traffic / weather / navigation / airspaces updates are versioned JSON messages — **never** a full HTML reload for a tick.
- Theme changes use controlled `setStyle` on GeoLibre/OpenFreeMap styles ; custom layers are restored on `style.load` (`setupLayersAfterStyle`).
- Overlays produce **descriptors / render data only** — they never manipulate MapLibre.
- **No interpolation** of position / heading.
- Position comes **exclusively** from AircraftState — never invented.
- Flight plan / waypoints come **exclusively** from `IMapFlightPlanSource` ingest — never invented.
- Traffic contacts come **exclusively** from `IMapTrafficSource` ingest — never invented ; **never** from external ADS-B / real aircraft feeds.
- Weather features come **exclusively** from `IMapWeatherSource` ingest — never invented; no network download in 011.4.
- Navigation aids come **exclusively** from `IMapNavigationSource` ingest — never invented.
- Airspaces come **exclusively** from `IMapAirspaceSource` ingest — never invented; no real provider in 011.5.
- Trail / plan / traffic / weather / navigation / airspaces belong to the **runtime session**, not the visual page lifecycle.
- **No React/Vite** in the MFDConnect MAP host.

---

## 2. Components

| Component | Location | Role |
| --------- | -------- | ---- |
| `IAircraftMapTracker` / `AircraftMapTracker` | Shared · Core | AircraftState → MapTrackingState |
| `IFlightTrailRecorder` / `FlightTrailRecorder` | Shared · Core | Filtered in-memory trail + break segmentation |
| `IMapFlightPlanSource` / `MapFlightPlanSource` | Shared · Core | Session FPL segments + waypoints ingest |
| `IMapTrafficSource` / `MapTrafficSource` | Shared · Core | Session traffic contacts ingest · STALE / expire |
| `IMapWeatherSource` / `MapWeatherSource` | Shared · Core | Session weather features ingest · STALE / expire · NOT_IMPLEMENTED |
| `IMapNavigationSource` / `MapNavigationSource` | Shared · Core | Session navaids ingest · demand-driven native facilities · STALE / expire |
| `IMapAirspaceSource` / `MapAirspaceSource` | Shared · Core | Session airspaces ingest · starts NOT_IMPLEMENTED · no real provider |
| `IMapThemeManager` / `MapThemeManager` | Shared · Core | Light / Dark / Aviation / Dark Tactical |
| `IMapTileProvider` / `GeoLibreTileProvider` | Shared · Core | Basemap vector GeoLibre/OpenFreeMap (default 016.6.1A) |
| `OsmTileProvider` | Core | Legacy OSM raster — **unavailable** (replaced, not concurrent) |
| `IMapTileProviderCatalog` / `MapTileProviderCatalog` | Shared · Core | Register / select providers |
| `IMapOverlayManager` / `MapOverlayManager` | Shared · Core | Register · enable · visibility · order · priority · compose |
| `FlightPlanMapOverlayProvider` / `WaypointMapOverlayProvider` | Core | Live domain overlays (011.2) |
| `TrafficMapOverlayProvider` | Core | Live traffic overlay (011.3) |
| `WeatherMapOverlayProvider` | Core | Live weather overlay infra (011.4) |
| `NavigationMapOverlayProvider` | Core | Live navigation aids overlay (011.5) |
| `AirspaceMapOverlayProvider` | Core | Prepared airspaces overlay (011.5) |
| `IMapOverlayComposer` / `MapOverlayComposer` | Shared · Core | Facade 011.0 → OverlayManager |
| `IMapRuntimeCoordinator` / `MapRuntimeCoordinator` | Shared · Core | Session singleton · coalesce · basemap · overlays |
| `IMapProjectionService` / `MapProjectionService` | Shared · Core | Legacy / helper projection DTO (010.2) |
| `IMapBridge` / `MapBridge` | Shared · UI | Lifecycle, `TryApplyRuntime`, revision gates |
| Host HTML/JS | `MFDConnect.UI/Assets/Map/` | MapLibre · provider · theme · ownship · trail · FPL · waypoints · traffic · weather · airspaces · navigation |
| Packaged path | `{BaseDirectory}/Assets/Map/map.html` | Launcher copies UI Map assets here (011.6A); bridge also probes `MFDConnect.UI/Assets/Map/` |
| `MapPage` / `MapPageViewModel` | UI | Subscribe coordinator · push frame · OSB actions |

---

## 3. Tile providers / basemap (016.6.1A)

- Abstraction: `IMapTileProvider` + catalogue `IMapTileProviderCatalog`.
- **GeoLibre** is the authoritative basemap (`MapTileProviderIds.GeoLibre`) — OpenFreeMap / OpenMapTiles chain.
- Style URLs: `https://tiles.openfreemap.org/styles/{liberty|dark|positron}` · planet `https://tiles.openfreemap.org/planet`.
- Attribution: `© OpenFreeMap © OpenMapTiles Data from OpenStreetMap` (+ terrain `Terrain © Mapzen / AWS`).
- **OpenStreetMap raster is no longer the active basemap** (`OsmTileProvider.IsAvailable = false`). Not kept as a concurrent fallback.
- Offline / no network: MapLibre host still loads from packaged `Assets/Map`; vector tiles fail honestly (`Provider inaccessible` / offline diag).
- Theme switch calls `map.setStyle(styleUrl)` ; custom domain layers are reinstalled on `style.load`.

### 3bis. Terrain / buildings 3D

- DEM Terrarium AWS: `https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{x}/{y}.png` · `encoding: terrarium` · `setTerrain` exaggeration `1.15`.
- Hillshade layer `mfd-hillshade` (dark/light paint).
- Buildings: `fill-extrusion` `building-3d` on `openmaptiles` / `building` · `render_min_height` / `render_height` · minzoom 14 · flat `building` maxzoom 14.

---

## 4. Themes (011.1 / 016.6.1A)

Independent public theme ids preserved. Default: **Dark Tactical** (`dark-tactical`).

| Id | Name | Kind | GeoLibre / OFM style |
| -- | ---- | ---- | -------------------- |
| `light` | Light | Light | positron |
| `dark` | Dark | Dark | dark |
| `aviation` | Aviation | Aviation | liberty |
| `dark-tactical` | Dark Tactical | Tactical (default) | dark |

Trail / ownship colors still come from theme raster adjustments ; basemap itself is the remote vector style.

---

## 5. Overlay manager

Centralized control:

- registration of `IMapOverlayProvider`
- enable / disable
- visibility
- render order
- priority (tie-break within the same order band)
- availability / status honesty
- revision tracking
- deterministic composition (`RenderOrder` ↑ · `Priority` ↓ · `OverlayId`)

Live providers: `overlay.ownship`, `overlay.trail`, `overlay.flightplan`, `overlay.waypoint`, `overlay.traffic`, `overlay.weather`, `overlay.airspace`, `overlay.navigation`.  
Future stubs remain `NOT IMPLEMENTED` (airports · HSI · fuel range · user).

---

## 6. Flight Plan & Waypoints (011.2)

| Overlay | Id | Order | Behaviour |
| ------- | -- | ----- | --------- |
| Flight plan | `overlay.flightplan` | 30 (Routes) | Ordered segments → LineString GeoJSON · `UNAVAILABLE` until ingest |
| Waypoints | `overlay.waypoint` | 31 | Point features · name/type properties · independent visibility |

- Source: `IMapFlightPlanSource` (session singleton) — `SetFlightPlan` / `SetWaypoints` / `Clear*`.
- Providers never call MapLibre; they emit `MapOverlayDescriptor` + `MapOverlayRenderPayload`.
- The optional EFB bridge supplies a shared read-only flight plan. Until valid data arrives, FPL/WPT remain unavailable.
- Visibility toggles via `IMapOverlayManager` / `IMapRuntimeCoordinator.TrySetOverlayVisible`.

---

## 6b. Traffic (011.3)

| Overlay | Id | Order | Behaviour |
| ------- | -- | ----- | --------- |
| Traffic | `overlay.traffic` | 50 | Point features · heading/altitude/speed/callsign when available · independent visibility |

- Source: `IMapTrafficSource` (session singleton) — `SetTraffic` / `UpsertContacts` / `RemoveContact` / `RefreshFreshness` / `MarkUnavailable` / `Clear`.
- Lifecycle: add · incremental update · expire stale contacts · telemetry loss → `TRAFFIC UNAVAILABLE`.
- Honesty labels: `TRAFFIC UNAVAILABLE` · `TRAFFIC STALE` · `TRAFFIC DEGRADED` · `TRAFFIC N`.
- The experimental native BYTYPE traffic acquisition supplies contacts on demand. See the measured range and origin limitations in [traffic](traffic.md). Never invent contacts.
- Out of scope: TCAS · collision alerts · advanced filtering · contact editing.

---

## 6c. Weather infrastructure (011.4)

| Overlay | Id | Order | Behaviour |
| ------- | -- | ----- | --------- |
| Weather | `overlay.weather` | 20 (SurfaceZones) | GeoJSON Point/LineString/Polygon · layerKind property · independent visibility |

- Source: `IMapWeatherSource` (session singleton) — `SetWeather` / `UpsertFeatures` / `RemoveFeature` / `RefreshFreshness` / `MarkUnavailable` / `MarkNotImplemented` / `Clear`.
- Lifecycle: add · incremental update · expire stale features · feed loss → `WEATHER UNAVAILABLE`.
- Honesty labels: `WEATHER UNAVAILABLE` · `WEATHER STALE` · `WEATHER DEGRADED` · `WEATHER NOT_IMPLEMENTED` · `WEATHER N`.
- Prepared layer kinds (enum only — not implemented): precipitation radar · cloud cover · storm cells · wind · OpenWeather · METAR · simulator native.
- No network download / OpenWeather / METAR / sim weather pull in 011.4 — ingest only; never invent features.
- Bridge: revision-gated `updateWeather` → host `applyWeather` (fill / line / circle layers).

---

## 6d. Navigation Aids & Airspaces (011.5)

| Overlay | Id | Order | Behaviour |
| ------- | -- | ----- | --------- |
| Airspaces | `overlay.airspace` | 21 (SurfaceZones+1) | GeoJSON Polygon/LineString · prepared kinds · starts `NOT_IMPLEMENTED` |
| Navigation | `overlay.navigation` | 70 (Labels) | GeoJSON Point · VOR/NDB/DME/ILS/Fix · `UNAVAILABLE` until ingest |

- Sources: `IMapNavigationSource` / `IMapAirspaceSource`. NAVAID uses regional facilities acquisition; AIRSPC remains ingest-only without a producer. Never invent geometry.
- Navigation honesty: `NAVIGATION UNAVAILABLE` · `STALE` · `DEGRADED` · `NOT_IMPLEMENTED` · `NAVIGATION N`.
- Airspaces honesty: starts `AIRSPACE NOT_IMPLEMENTED` (no real provider) · also `UNAVAILABLE` / `STALE` / `DEGRADED` when ingest/aging applies.
- Prepared airspace kinds (enum only): CTR · TMA · CTA · FIR · Restricted · Danger.
- Prepared navaid kinds: VOR · NDB · DME · ILS · Fix.
- Out of scope: external navdata integration, airspace acquisition and route editing.
- Bridge: revision-gated `updateNavigation` / `updateAirspaces` + `overlayVisibility`.

---

## 7. Tracking / trail / modes

Current behavior:

- Tracking from AircraftState only · FOLLOW / FREE / RECENTER
- Trail in-memory · filtered · segmented · `CLEAR TRAIL` / visibility toggle
- Coalesce latest-wins **100 ms** (~10 Hz)

---

## 8. Overlay render order

Basemap is MapLibre (not an overlay). Stable bands:

1. basemap  
2. **weather / surface zones** — order 20 · **airspaces** — order 21  
3. **routes / FPL** — order 30 · **waypoints** — order 31  
4. **trail** — order 40  
5. **traffic** — order 50  
6. **ownship** — order 60  
7. **navigation labels** — order 70  

---

## 9. Bridge messages (schema `v=1`)

Incremental `PostWebMessageAsJson` — no HTML reload:

| `type` | Purpose |
| ------ | ------- |
| `theme` | Theme id + raster adjustments (revision-gated) |
| `provider` | Tile URL / attribution (revision-gated) |
| `ownship` | Position, heading, camera, follow, freshness/quality/status |
| `trail` | Segments as lon/lat arrays · visibility · clear |
| `updateFlightPlan` | FPL GeoJSON features · visibility · clear (revision-gated) |
| `updateWaypoints` | Waypoint GeoJSON points · name/type · visibility (revision-gated) |
| `updateTraffic` | Traffic GeoJSON points · callsign/heading/altitude/speed · visibility (revision-gated) |
| `updateWeather` | Weather GeoJSON features · layerKind/freshness · visibility (revision-gated) |
| `updateAirspaces` | Airspace GeoJSON features · airspaceKind/freshness · visibility (revision-gated) |
| `updateNavigation` | Navaid GeoJSON points · aidKind/freshness · visibility (revision-gated) |
| `overlayVisibility` | Per-overlay visible/enabled/status (revision-gated) |
| `mode` | FOLLOW / FREE |
| `recenter` | Immediate camera jump |
| `status` | UNAVAILABLE / STALE / DEGRADED labels |
| `overlays` | Full descriptor metadata (revision-gated) |

Theme / provider / trail / FPL / waypoints / traffic / weather / navigation / airspaces / overlay payloads are sent only when their revision changes. WebView Ready resets revision gates so state is resent.

---

## 10. Performance

- Telemetry may arrive at 10–20 Hz.
- `MapTrackingOptions.RenderCoalesceInterval` default **100 ms** (~10 Hz latest-wins).
- Trail mutates only when a point is accepted.
- FPL / waypoints mutate only on ingest.
- Theme / provider swaps are paint / tile updates only.
- No unbounded queues ; trail capped at `MaxPoints`.

---

## 11. Lifecycle

| Event | Behaviour |
| ----- | --------- |
| Open MAP page | Attach bridge · init WebView · push current frame (incl. theme/provider/trail/FPL/waypoints/traffic/weather/navigation/airspaces) |
| Leave MAP | Dispose bridge only — coordinator / trail / plan / traffic / weather / navigation / airspaces / theme / provider keep running |
| Return to MAP | New bridge · on Ready, full frame resent |
| Session runtime | Trail + FPL + traffic + weather + navigation + airspaces sources + overlay manager + theme + provider owned by session singletons |

---

## 12. Actions

`map.follow` · `map.free` · `map.recenter` · `map.trail.toggle` · `map.trail.clear` · `map.status` · `map.reload` (+ `mfd.map.*`) · `mfd.page.map`.

Theme / provider / overlay visibility are available on `IMapRuntimeCoordinator` (infrastructure API — OSB cycling deferred).

OSB allocation remains temporary (Keymap **013**).

---

## 14. Honesty model (011.6 freeze)

| Signal | Where | Notes |
| ------ | ----- | ----- |
| `UNAVAILABLE` | `StatusLabel` + `MapOverlayStatus.Unavailable` | No usable data / disabled |
| `STALE` | `StatusLabel` only | Enum maps to `MapOverlayStatus.Degraded` by design |
| `DEGRADED` | `StatusLabel` + `MapOverlayStatus.Degraded` | Partial freshness / mixed quality |
| `NOT_IMPLEMENTED` | `StatusLabel` + `MapOverlayStatus.NotImplemented` | Stub overlays · airspaces default · weather MarkNotImplemented |

`MapOverlayRegistration` is **control-plane** (implemented vs stub). Live honesty is on Compose `MapOverlayDescriptor`s.

### Host / packaging diagnostics (011.6A · 011.6B)

| Situation | Diagnostic |
| --------- | ---------- |
| `map.html` not packaged / unresolved | Lifecycle `Error` · `MAP host asset missing (frontend introuvable)` — no WebView navigate |
| Frontend loaded, MapLibre init failed | JS `map-error` · bridge Lifecycle `Error` · diag `Init failed (JavaScript / MapLibre): …` |
| Style missing `glyphs` with `text-field` layers | Rejected before `new Map` · diag `Style invalid — glyphs property required…` |
| MapLibre style / glyphs runtime error | `classifyMapError` → `Style invalid (glyphs / text-field): …` |
| OSM / CDN unreachable | Host diag `Provider inaccessible` / offline · map chrome still present |
| AircraftState missing | Tracking `UNAVAILABLE` via existing honesty labels — **does not** block basemap |

---

## 15. Correctif 011.6A — Runtime frontend packaging

**011.6** froze MAP architecture. The MapLibre host (`map.html` / `map.js`) already lived under
`MFDConnect.UI/Assets/Map/`, but the Launcher resolved `{BaseDirectory}/Assets/Map/map.html` while
WinUI Content was emitted under `MFDConnect.UI/Assets/Map/` → WebView2 `ERR_FILE_NOT_FOUND`.

**011.6A** (`0.12.5.1161`) fixes packaging + resolution:

- Launcher copies Map assets to `{OutDir}/Assets/Map/` (and publish)
- `MapBridge.ResolveDefaultHostHtmlPath` probes canonical + WinUI nested layouts
- Missing host fails before navigate with an explicit diagnostic
- Structural tests prevent an empty / unresolved MAP asset host

Global product version stays **non-regressive**: `0.12.5` → `0.12.5.1161` (not `0.11.6.1`).

---

## 16. Correctif 011.6B — MapLibre style / glyphs

**Root cause:** custom style `defaultStyle()` in `map.js` declared symbol layers with
`layout.text-field` (waypoints / traffic / navigation labels) but **omitted** the required
top-level MapLibre `glyphs` URL template → MapLibre refused the style:

```text
use of "text-field" requires a style "glyphs" property
```

**Fix (`0.12.5.1162`):**

- `glyphs: https://demotiles.maplibre.org/font/{fontstack}/{range}.pbf`
- explicit `text-font` on every label layer (`Open Sans Regular` + Unicode fallback)
- pre-init guard rejects a style without `glyphs`
- richer `classifyMapError` diagnostics (glyphs · style · provider · JS init)
- map starts with WebView2 + MapLibre + OSM only — **no** AircraftState / MSFS required
- tests `MapStyleGlyphs0116BTests`

Basemap remains a custom in-host style (not an external style URL). Glyphs are fetched from the
MapLibre demo font endpoint (CDN) — same network class as OSM tiles / MapLibre JS.

---

## 17. Navigation

- `MfdPageKey.Map`
- HOME `home.open-map` · function `mfd.page.map`
- OSB temporary **Left7** → `mfd.page.map`
- Catalogue count: **16**

---

## 18. Final UI 016.6 (fullscreen + OSB + V1 overlays)

**Version:** `0.16.7.0`

### Visual

- `MapPage`: black background · edge-to-edge WebView2 · no diagnostic header / footer / cards
- Shell: `SetMapUnderChrome(true)` — content under the OSB strips · readable labels (minimal local black background)
- HTML host: `#000000` background · `#diag` corner hidden
- Fallback when not Ready: discreet centered text (LOADING / UNAVAILABLE), never a blank page

### Contextual OSBs (internal subcontexts, not modules)

| Context | Role |
| -------- | ---- |
| `map.main` | FOLLOW · FREE · RECENTER · ZOOM+ · ZOOM− · TRAIL · OVRLYS |
| `map.overlays` | Ownship · Trail · FPL · WPT · TFC · WX · MORE → Navaids · Airspaces · CLR TRL · THEME · RELOAD · **VIEW** · BACK |
| `map.theme` | LIGHT · DARK · AVIATN · TACTCL · provider (read-only) · BACK |
| `map.view` (016.6.1A) | **TILT UP** · **TILT DN** · BACK |

Builder `page.map` Left1–7 tokens remain unchanged; the ViewModel remaps them to the active subcontext slot. Global HOME/BACK remain unchanged.

### Exposed V1 overlays

| Overlay | Source | Notes |
| ------- | ------------ | ----- |
| Ownship | AircraftState | Aircraft/helicopter silhouette (016.6.1A) — no longer a dot |
| Trail | FlightTrailRecorder | ON/OFF + CLEAR |
| Flight Plan | Session ingest | UNAVAILABLE without a source |
| Waypoints | Session ingest | Same as above |
| Traffic | MFDConnect session ingest only | Gamertag/alt/GS/type label if provided · never external ADS-B |
| Weather | Infra 011.4 | HONEST NOT_IMPLEMENTED / UNAVAILABLE — no invented weather |
| Navigation (navaids) | Session ingest | VOR/NDB/DME/ILS/fixes if provided |
| Airspaces | Infra 011.5 | Starts NOT_IMPLEMENTED without a provider |

**Deferred**: Airport / HSI / FuelRange / User stubs · animated radar · OpenWeather/METAR · LNM · offline cache · Satellite · external real-world air traffic.

### Tests

`MapFinalUi0166Tests` · `MapGeoLibreRenderingTests` — GeoLibre · terrain/buildings · TILT · ownship · traffic label · overlay regression checks.

---

## 19. Delivery 016.6.1A — GeoLibre / OpenFreeMap 3D

- Application version: `0.16.7.5` → `0.16.7.6` (no return to `0.16.6.x`).
- Delivery: **016.6.1A** — **not** 016.8.
- Physical D1 validation: **PENDING** (operator checklist prepared in the validation procedure).
- Distributed attribution: OpenFreeMap · OpenMapTiles · OpenStreetMap data · Mapzen/AWS Terrarium.

## 13 December 2026 — TACTICAL vector style

After style.load and before the MFD layers, applyTacticalPalette iterates over the actual types and source-layer values. Background, land, water, roads and text are processed without altering sprites, domain layers or patterns. Unknown layers retain the provider style. DARK and TACTICAL use the same URL, with a full rebuild on style changes to avoid retaining colors from the previous theme. Updates received between styles are grouped by stream and replayed after the rebuild.

Local test with a synthetic style and the actual handlers in tools/MapThemesRegression.mjs. No real screenshot. On D1 at the same location, verify DARK → TACTICAL → DARK → AVIATION → LIGHT → TACTICAL, on a coastline and in an urban area. Compare water, parks, major roads and names. Test zoom 15, buildings, terrain, TILT, FREE, N UP, then FOLLOW and RECENTER. Check that tracks reappear, the camera is preserved, and SYM, CONT, brightness and credits work. A network failure during reload requires selecting the theme again after the service returns.


## 14 December 2026 — MAP refinements
SAT in THEME left slot 6 (existing PROV and BACK unchanged), default remains TACTICAL. The orthophoto raster uses IGN Géoplateforme WMTS `ORTHOIMAGERY.ORTHOPHOTOS` in JPEG / Web Mercator PM, without a key, with Licence Ouverte 2.0 attribution. This first version limits raster requests to metropolitan France and Corsica at zoom 6–19 (overzoom is not additional image resolution); the vector basemap remains underneath and available elsewhere. Raster coverage gaps and service errors are possible; no worldwide imagery or offline claim. Interactive requests only, no bulk download. See https://geoservices.ign.fr/services-geoplateforme-diffusion . Retain vector glyphs, labels and buildings; terrain DEM and business overlays restored above imagery, extra hillshade omitted for SAT. Verify service access, CORS, terrain, attribution and style cycles in WebView2/D1. Local NM scale measures the actual lower-right screen row via unproject and geodesic distance; not a uniform scale in TILT. Coordinates retain existing source and font without panel.


## Third-party credits and service privacy

See the [complete provider credits and notices](../THIRD-PARTY-NOTICES.md#map-data-and-rendering), also summarized in the Launcher About page. The IGN WMTS is live; imagery dates vary geographically and are available through provider metadata. Network requests expose ordinary connection and requested-resource metadata to the relevant providers. MAP is for simulation, not real-world navigation.
