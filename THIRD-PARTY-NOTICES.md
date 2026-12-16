# Third-party notices and redistribution

MFDConnect code is licensed under MIT as described in [LICENSE](LICENSE). Third-party works and trademarks remain subject to their own terms.

- **Aircraft artwork:** [detailed source and license notices](src/MFDConnect.UI/Assets/Map/licenses/THIRD-PARTY-NOTICES.md). Embedded Pinhead fallbacks use CC0-1.0; the optional AircraftShapesSVG pack is GPL-3.0 and is not bundled by default. Keep original notices and source obligations.
- **Map data and rendering:** see the provider credits below and [map documentation](docs/map.md). Keep attribution accessible; the map is intended for simulation only.
- **Hardware references:** WINWING/WINCTRL names identify compatible devices. The DDI photograph (`src/MFDConnect.UI/Assets/Hardware/ddi-front.png`) is derived from an original owner photograph, with AI-assisted retouching approved by the owner on 2026-12-15. The hardware documentation includes an independently measured HID mapping. Third-party documentary illustrations are not bundled. A disclaimer is not a license grant.
- **Simulator and SDK:** Microsoft Flight Simulator and SimConnect belong to their respective rights holders. See the separate SimConnect notice below. SDK-derived WASM artifacts and libraries require a separate distribution review under the applicable SDK terms. Do not bundle the SDK itself.
- **Dependencies:** NuGet packages and map libraries have their own licenses. Validate the final installer inventory and include required license texts and attribution before release.

Original ENGINE and Launcher renders are project artwork. External visual references listed in the [Launcher documentation](docs/launcher.md) are references only, not a grant of rights to external material.

## Microsoft SimConnect

SimConnect.dll is a proprietary component owned by Microsoft Corporation, provided with the Microsoft Flight Simulator 2024 SDK. The installer uses the unmodified native x64 client from SDK Core 1.6.9, also supplied by SimConnect.NET 0.2.1. It is not covered by the project's MIT license.

While its redistribution status remains unclear, MFDConnect will remove this component from future distributions upon request from Microsoft or Asobo Studio. This notice does not assert an authorization to redistribute the DLL. MFDConnect is an independent project and is not affiliated with or endorsed by Microsoft or Asobo Studio.

- SHA-256: `9EB25BF07371FB8F36494AE609BAFB12FB0F8DC64EF966361CD5080CE26F6E66` (85,504 bytes).
- [Official SDK terms](https://docs.flightsimulator.com/msfs2024/retail/introduction/sdk-eula/).
- [SDK Core 1.6.9 archive](https://sdk.flightsimulator.com/msfs2024/files/installers/1.6.9/MSFS2024_SDK_Core_Installer_1.6.9.zip).

## SimConnect.NET 0.2.1 (managed wrapper)

[Source and license](https://github.com/stopbars/SimConnect.NET/blob/fb3c25382443c5dab05bddf447e4ff757a52e351/LICENCE). The MIT license below applies to the wrapper, not Microsoft's native library.

Copyright 2025 BARS

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the “Software”), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED “AS IS”, WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

## Map data and rendering

- MapLibre GL JS 4.7.1 — BSD-3-Clause; [license](https://github.com/maplibre/maplibre-gl-js/blob/v4.7.1/LICENSE.txt). Loaded from CDN; retain any required notices if bundled locally in future.
- © OpenFreeMap, © OpenMapTiles, © OpenStreetMap contributors — [OSM copyright and ODbL](https://www.openstreetmap.org/copyright), [OpenMapTiles attribution](https://openmaptiles.org/docs/terminology/attribution/), [OpenFreeMap terms](https://openfreemap.org/tos/).
- © IGN — BD ORTHO®, Géoplateforme WMTS `ORTHOIMAGERY.ORTHOPHOTOS`, [Licence Ouverte 2.0](https://www.etalab.gouv.fr/licence-ouverte-open-licence/). [Source and metadata](https://geoservices.ign.fr/bdortho), [RGE dataset](https://www.data.gouv.fr/datasets/referentiel-a-grande-echelle-rge). Live service; imagery acquisition and update dates vary by area. Consult the provider's metadata for the applicable date; no uniform imagery date is asserted. Source checked 2026-12-15.
- Terrain: Mapzen Terrain Tiles, hosted on AWS, Terrarium elevation. [AWS dataset](https://registry.opendata.aws/terrain-tiles/), [source attribution and terms](https://github.com/tilezen/joerd/blob/master/docs/attribution.md). Terrain is processed for simulation display, not real-world navigation.

### Terrain source credits

- ArcticDEM: DEMs created from DigitalGlobe, Inc., imagery; funded under National Science Foundation awards 1043681, 1559691 and 1542736.
- Australia: © Commonwealth of Australia (Geoscience Australia) 2017.
- Austria: © offene Daten Österreichs – Digitales Geländemodell (DGM) Österreich.
- Canada: contains information licensed under the Open Government Licence – Canada.
- Europe: produced using Copernicus data and information funded by the European Union – EU-DEM layers.
- Global ETOPO1: U.S. National Oceanic and Atmospheric Administration (NOAA/NESDIS/NCEI).
- Mexico: INEGI, Continental relief, 2016.
- New Zealand: Copyright 2011 Crown copyright (c) Land Information New Zealand and the New Zealand Government (All rights reserved).
- Norway: © Kartverket.
- United Kingdom: © Environment Agency copyright and/or database right 2015. All rights reserved.
- United States 3DEP (formerly NED) and global GMTED2010 and SRTM: courtesy of the U.S. Geological Survey.

## Other dependencies and network services

CommunityToolkit.Mvvm and Microsoft.Extensions.DependencyInjection (including Abstractions) are MIT; HidSharp is Apache-2.0. Windows App SDK, .NET runtime and other resolved dependencies retain their respective terms. The installer build collects package-specific license and notice files under `MFDConnect-Notices/Dependencies`, including resolved runtime packs when available. The final installer must carry all applicable notices for the actual resolved payload; this list is not a complete binary inventory. Windows App SDK is pinned to 2.4.0 to resolve the WinUI redistribution-license defect documented in [Microsoft issue #6654](https://github.com/microsoft/WindowsAppSDK/issues/6654). The resolved WinUI 2.3.6 license was checked during qualification; verify the exact restored license and payload for every release.

MAP uses network requests to the MapLibre CDN, OpenFreeMap, AWS Terrain Tiles and IGN. The providers receive normal connection metadata (including IP address) and requested map resources/areas. No claim is made that the entire application operates offline or that external providers collect no data.

The EFB Community bundle is included only from a verified combined FPL + CHK build. See [Microsoft component terms](licenses/redistribution/MICROSOFT-COMPONENT-TERMS.txt) and [EFB/WASM upstream notices](licenses/redistribution/Efb-Upstream/README.md). These upstream texts do not establish the exact SDK component versions or grant redistribution permission. The native CHK feature is not available on all aircraft; checklist synchronization is one-way. SDK, sample files, generated development artifacts and the optional GPL aircraft pack are not authorized for inclusion merely by this notice.
