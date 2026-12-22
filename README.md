# MFDConnect

**Universal military and civil MFD for Microsoft Flight Simulator 2024**

Native Windows application · WINWING / WINCTRL MFD + D1 · Open source (MIT)

MFDConnect turns compatible physical multifunction displays into aircraft-agnostic simulator instruments. It is designed for situational awareness, with contextual physical buttons rather than touchscreen interaction. It does not emulate the avionics of a particular aircraft.

French overview: [README.fr.md](README.fr.md). Release history: [CHANGELOG.md](CHANGELOG.md). Civil and FLIR operation: [civil avionics guide](docs/civil-avionics.md).

## What MFDConnect offers

- **Three native Launcher presentations:** MFD, Tactical Kneeboard and Classic. All share hardware associations, display configuration, session controls and preferences.
- **Software updates:** the Launcher checks the official public GitHub release, shows an F/A-18-inspired cockpit light, and can download and install a newer setup after an integrity check. Automatic download and automatic installation stay off until you enable them.
- **Physical MFD operation:** contextual OSB navigation, per-display Layout / Key Bindings, software brightness, day/night presets and dedicated hardware controls.
- **MIL and CIV environments:** the physical three-position switch selects the military or civil presentation. The last environment is remembered. Layout / Key Bindings keeps independent MIL and CIV OSB assignments.
- **HUD:** full-screen tactical flight presentation driven by the simulator's actual attitude, airspeed, altitude and navigation data. In MIL, HUD → FLIR shows a synthetic terrain view in White Hot or Black Hot.
- **Civil PFD:** primary flight display with attitude, airspeed, altitude, vertical speed, GPS/NAV1 HSI, optional synthetic vision and landing-runway depiction, plus MAP or TERR picture-in-picture and the loaded flight-plan route.
- **Moving map:** MapLibre vector and satellite basemaps, terrain, 2D/tilted views, independent scales, FOLLOW/FREE/N UP, trail and configurable aircraft symbols.
- **Aircraft systems:** animated ENGINE instruments for jet, turboprop, piston and helicopter, with MAIN/SYS views and engine selection; dedicated fuel, electrical, hydraulic, gear and other systems pages. In CIV, ENGINE, FUEL and HYD use a civil presentation, including animated fuel and hydraulic fluid.
- **Navigation and flight management:** HSI, radio, autopilot, environment, optional EFB flight plan, civil FPL and NEAREST pages, and native checklists on compatible aircraft.
- **Shared acquisition:** one native C# x64 SimConnect connection serves independent MFD windows. Missing or unsupported data remains explicitly unavailable.

## Screenshots

### MFD pages

Examples of the native operational display. The upper black area of the full D1 capture corresponds to the portion hidden behind the physical bezel.

| MAP | HUD |
| :---: | :---: |
| <img src="docs/assets/screenshots/page-map.webp" width="360" alt="Moving map with navigation aids and aircraft trail"> | <img src="docs/assets/screenshots/page-hud.webp" width="360" alt="Tactical HUD in flight"> |
| Navigation aids, terrain and aircraft tracking | Flight and attitude information |

| ENGINE | RDR / TERR |
| :---: | :---: |
| <img src="docs/assets/screenshots/page-engine.webp" width="360" alt="Jet engine instruments and animated turbine representation"> | <img src="docs/assets/screenshots/page-rdr-terr.webp" width="360" alt="Forward terrain visualization"> |
| Jet engine MAIN page | Forward terrain display (not weather radar) |

### Three Launcher presentations

**MFD — display association and routing**

![MFD Launcher display association](docs/assets/screenshots/launcher-mfd-displays.webp)

**Tactical Kneeboard — Layout / Key Bindings**

![Tactical Kneeboard physical key bindings](docs/assets/screenshots/launcher-tactical-keybindings.webp)

**Classic — configuration overview**

![Classic Launcher overview](docs/assets/screenshots/launcher-classic-overview.webp)

## Reference hardware

<p align="center">
  <img src="src/MFDConnect.UI/Assets/Hardware/ddi-front.png" width="300" alt="MFD hardware reference photograph">
</p>

The reference device is a compatible WINWING / WINCTRL MFD with the D1 USB display. The physical unit offers 44 buttons, a BRT encoder, an axis and a three-position switch. Windows exposes the D1 as 768 × 1024 pixels; the visible instrument occupies a 768 × 768 square starting at y = 256.

Other devices and simulators are not currently qualified. See the [hardware guide](docs/hardware.md) and [measured HID mapping](docs/CARRIERACE-MFD-C-HID.md).

## Installation

Current build: **2.0.0**

Windows x64 and Microsoft Flight Simulator 2024 are required for normal simulator use. The installer includes .NET and Windows App SDK runtimes and checks Visual C++ x64 and WebView2 Evergreen prerequisites. Internet access is needed for map resources and missing prerequisite downloads.

1. Download the Windows setup from [GitHub Releases](https://github.com/Apch132/MFDconnect/releases) when a release is available.
2. Run setup and start MFDConnect. Setup supports updating an existing 1.0.0 installation in place and is designed to preserve profiles and settings in `%LOCALAPPDATA%\MFDConnect`. Back up that directory before upgrading.
3. Associate the physical hardware and D1 in the Launcher, configure Layout / Key Bindings, then start the MFD session.
4. Use the side switch for MIL or CIV. Centre keeps the current page and restores the last environment after a restart.
5. For FPL and CHK, install the optional Community bridge from Launcher Settings with MSFS closed, then restart the simulator.

See [installation and updates](tools/Installer/README.md) and [Launcher operation](docs/launcher.md). The setup is unsigned. No development SDK is required for end users.

## Known limitations

- WXR and MAP WX have no verified external native weather return source; they explicitly show unavailable status. TERR is a terrain visualization, not weather radar.
- Native traffic and regional navigation facilities have simulator-dependent coverage and data availability. AIRSPC has no implemented acquisition source.
- Native checklist availability depends on the aircraft; checklist synchronization is one-way.
- Individual system measurements depend on aircraft capabilities and the SDK. No universal compatibility, live-aircraft use or exhaustive physical multi-display validation is claimed.
- Civil SVS, FLIR and the NEAREST chart depend on external terrain tiles and on airport data exposed by MSFS 2024. Terrain is a display aid, not a terrain-avoidance system. Runway paint is procedural.
- FLIR is a synthetic relief presentation with White Hot and Black Hot palettes. It is not a thermal simulation.
- The civil FPL vertical profile uses planned altitudes when the Community bridge supplies them. The bridge packaged with this release remains package 1.0.0, protocol 2, and does not supply planned altitudes. Field elevations can still mark the profile; otherwise the page reports that planned altitude is missing. Direct-to and activate-leg commands stay unavailable because the EFB bridge is read-only.
- Fuel and hydraulic cutaways are generic animated depictions driven by available quantities and aircraft motion. They do not reproduce each aircraft's plumbing.
- Version 1.0.0 passed installation, same-version reinstallation and uninstall checks on the reference PC. The 2.0.0 Launcher-to-NSIS same-version reinstall completed on a Windows VM. Clean-Windows prerequisites, actual 1.0.0-to-2.0.0 migration, rollback, and downloads from a newer public release have not been qualified end to end.

## Build and contribute

The application is written in C# / .NET 10 with WinUI 3 and Windows App SDK 2.4.0. MAP uses WebView2 and MapLibre. From a Windows x64 development environment, run:

```powershell
dotnet restore src/MFDConnect.sln
dotnet build src/MFDConnect.sln -c Release -p:Platform=x64
dotnet test src/MFDConnect.sln -c Release -p:Platform=x64
dotnet run --project tools/LauncherChecks -c Release
dotnet run --project tools/TelemetryBench -c Release -- selftest
dotnet run --project src/MFDConnect.Launcher -c Release -p:Platform=x64 -r win-x64
```

The final 2.0.0 Windows Release x64 validation recorded 1,914 successful automated tests, zero failures, and a build with zero warnings and errors. LauncherChecks and TelemetryBench selftest completed successfully. These results do not replace physical simulator or upgrade testing. The optional [EFB bridge](docs/efb-bridge.md) has its own SDK build procedure. See the [technical documentation](docs/README.md), [contribution guide](CONTRIBUTING.md) and [security policy](SECURITY.md). Technical research into HID reports, SimConnect ABI, traffic, navigation facilities and weather radar is included to help other developers reproduce the findings. Contributions toward a documented native weather source are welcome.

## License and independence

MFDConnect is licensed under [MIT](LICENSE) for project-owned material. Third-party components and artwork retain their own terms; see [third-party notices](THIRD-PARTY-NOTICES.md). The native SimConnect DLL is proprietary and not covered by MIT.

MFDConnect is an independent, unofficial project, not affiliated with or endorsed by Microsoft, Asobo Studio, WINWING or WINCTRL. For simulation only — not real-world navigation or flight operations.

## Support the project

If you enjoy my work, feel free to buy me a beer. Your support is appreciated, but never expected.

[![Buy me a beer](https://img.shields.io/badge/Buy%20me%20a%20beer-Support-FFDD00?style=flat&logo=buymeacoffee&logoColor=black)](https://buymeacoffee.com/apch132)
