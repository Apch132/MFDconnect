# MFDConnect

**Universal tactical MFD for Microsoft Flight Simulator 2024**

Native Windows application · WINWING / WINCTRL MFD + D1 · Open source (MIT)

MFDConnect turns compatible physical multifunction displays into aircraft-agnostic simulator instruments. It is designed for situational awareness, with contextual physical buttons rather than touchscreen interaction. It does not emulate the avionics of a particular aircraft.

## What MFDConnect offers

- **Three native Launcher presentations:** MFD, Tactical Kneeboard and Classic. All share hardware associations, display configuration, session controls and preferences.
- **Physical MFD operation:** contextual OSB navigation, per-display Layout / Key Bindings, software brightness, day/night presets and dedicated hardware controls.
- **HUD:** full-screen tactical flight presentation driven by the simulator's actual attitude, airspeed, altitude and navigation data.
- **Moving map:** MapLibre vector and satellite basemaps, terrain, 2D/tilted views, independent scales, FOLLOW/FREE/N UP, trail and configurable aircraft symbols.
- **Aircraft systems:** animated ENGINE instruments for jet, turboprop, piston and helicopter, with MAIN/SYS views and engine selection; dedicated fuel, electrical, hydraulic, gear and other systems pages.
- **Navigation and flight management:** HSI, radio, autopilot, environment, optional EFB flight plan and native checklists on compatible aircraft.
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

Current build: **1.0.0**

Windows x64 and Microsoft Flight Simulator 2024 are required for normal simulator use. The installer includes .NET and Windows App SDK runtimes and checks Visual C++ x64 and WebView2 Evergreen prerequisites. Internet access is needed for map resources and missing prerequisite downloads.

1. Download the Windows setup from [GitHub Releases](https://github.com/Apch132/MFDconnect/releases) when a release is available.
2. Run setup and start MFDConnect.
3. Associate the physical hardware and D1 in the Launcher, configure Layout / Key Bindings, then start the MFD session.
4. For FPL and CHK, install the optional Community bridge from Launcher Settings with MSFS closed, then restart the simulator.

See [installation and updates](tools/Installer/README.md) and [Launcher operation](docs/launcher.md). The setup is unsigned. No development SDK is required for end users.

## Known limitations

- WXR and MAP WX have no verified external native weather return source; they explicitly show unavailable status. TERR is a terrain visualization, not weather radar.
- Native traffic and regional navigation facilities have simulator-dependent coverage and data availability. AIRSPC has no implemented acquisition source.
- Native checklist availability depends on the aircraft; checklist synchronization is one-way.
- Individual system measurements depend on aircraft capabilities and the SDK. No universal compatibility, live-aircraft use or exhaustive physical multi-display validation is claimed.
- The reference PC passed installation, same-version reinstallation and uninstall checks. Missing-prerequisite installation on clean Windows, distinct-version upgrades and failure rollback have not been independently qualified.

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

The Release baseline passed 1,720 automated tests. The optional [EFB bridge](docs/efb-bridge.md) has its own SDK build procedure. See the [technical documentation](docs/README.md), [contribution guide](CONTRIBUTING.md) and [security policy](SECURITY.md). Technical research into HID reports, SimConnect ABI, traffic, navigation facilities and weather radar is included to help other developers reproduce the findings. Contributions toward a documented native weather source are welcome.

## License and independence

MFDConnect is licensed under [MIT](LICENSE) for project-owned material. Third-party components and artwork retain their own terms; see [third-party notices](THIRD-PARTY-NOTICES.md). The native SimConnect DLL is proprietary and not covered by MIT.

MFDConnect is an independent, unofficial project, not affiliated with or endorsed by Microsoft, Asobo Studio, WINWING or WINCTRL. For simulation only — not real-world navigation or flight operations.

## Support the project

If you enjoy my work, feel free to buy me a beer. Your support is appreciated, but never expected.

[![Buy me a beer](https://img.shields.io/badge/Buy%20me%20a%20beer-Support-FFDD00?style=flat&logo=buymeacoffee&logoColor=black)](https://buymeacoffee.com/apch132)
