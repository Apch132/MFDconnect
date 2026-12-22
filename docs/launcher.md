# Launcher — configuration and operation

Launcher configuration is shared across the three presentations. The bezel uses an original photograph by the project owner, isolated from its background and retouched with AI assistance, approved on 15 December 2026. The transparent PNG asset is shared by Layout / Key Bindings and Displays; its optical coordinates do not recalibrate the physical D1.

## MFD, Tactical Kneeboard and Classic presentations

### Overview

The three native presentations share the same services, navigation and configuration. The original graphical assets are generated with Blender.


### Usage and visual options

In Settings, select MFD, Tactical Kneeboard or Classic. The three previews scale down the actual LauncherView control with a Home view, using the already loaded models and a copy of the associations at first display. The data in these thumbnails may therefore date from the last visit to Home. They never attach to the navigation service. The main application retains its Frame, cached pages and session control.

- **MFD** — seven top buttons. The four side buttons change with the page. On Home, HID and DISP open associations, I/O goes to the routing table and DIAG opens Diagnostics. On Displays, SCAN and AUTO reuse existing commands, FIT reframes. On Hardware, the buttons provide access to devices and associations. On Settings and Diagnostics, the buttons expand sections and bring them into view. The center line illustrates preparation steps. Figures come from the Home model.
- **Kneeboard** — vertical index, illustrated briefing and four controls opening the relevant pages. The index collapses to icons for Displays and Key Bindings. Below 1,200 units of width the plate moves to the bottom crossbar. Hardware lists appear side by side when the page has 700 units available. Events are expanded by default on the tablet. On the MFD, advanced details are open and the log sits beside the summary from 880 units.
- **Settings and About** — illustrated choices, direct access to symbols and Community. Settings align in two columns when the MFD has 1,050 units available. About combines the identification plate and perspective view with project links.
- **Surfaces** — two plates rendered with Blender Cycles, with corners and fasteners preserved through nine-slice scaling. Buttons, socket, lever, red guard and illustrative model are separate renders. Text, lever movement, guard rotation, focus and actions are native. The perspective model is an original illustration, distinct from the contractual Key Bindings geometry.


To regenerate assets from the root with Blender 4.3 and ImageMagick, use a temporary directory.

```sh
blender -b -t 8 -P tools/LauncherArt/render.py -- /tmp/launcher-parts
sh tools/LauncherArt/export.sh /tmp/launcher-parts
```

### Classic

Classic provides a conventional dark Windows appearance, side navigation, Start/Stop buttons and a footer with connection states. It reuses the same Frame, seven pages, services and session interlock. Positions and assignments remain shared. All three presentations remain selectable at any time. Classic is available in dark theme.

## PWR switch in the MFD and Tactical Kneeboard presentations

The red guard and metal lever are the only two targets of the PWR assembly. The pivot is fixed. The guard's active area follows its final position and remains accessible when raised. The first click on the guard exposes the lever. The lever starts or stops the session while leaving the guard open. Closing the guard returns the lever to OFF and requests shutdown without confirmation, even during startup.

The OFF position indicates the requested command. The text at the top of the panel separately describes the observed state. If the session cannot yet be stopped, the request remains pending until Stop becomes available or startup fails. The orchestrator retains its internal transition lock. Closing during shutdown does not duplicate the command. If shutdown fails and the session remains active, the guard rises to allow another attempt.

The SIM LED follows simulator connection. The HID LED reflects instance detection and availability. Gray indicates absence, amber waiting or degradation, red an error and green availability. Exceptions and device details are available in Diagnostics. The last 40 Launcher messages remain in memory during the application session.

## Visual references

Images were examined for their shapes and arrangement. No external files were added to distributed assets. The existing Displays bezel remains distinct from the new housing drawings.

| Reference consulted | Observation and adaptation to the Launcher |
| --- | --- |
| [F-16.net · Block 60](https://www.f-16.net/g3/f-16-photos/album03/album72/abj) | The reference view shows regular button spacing around the screen and narrow corners. The illustration's provenance does not establish that it is an in-flight photograph. Numbering covers only the seven available pages. |
| [F/A-18 · Naval Air Test Center, archival photograph](https://picryl.com/media/the-cockpit-of-an-fa-18-hornet-aircraft-showing-the-display-and-control-console-14aa05) | Light buttons stand out from dark recesses at the glass edge. Launcher buttons have a skirt, light face, short travel and associated marking. |
| [F-35 · Military + Aerospace Electronics](https://www.militaryaerospace.com/sensors/article/14276510/panoramic-display-f-35-cockpit-avionics) | The large continuous surface and fine information separation guided the landscape format, status ribbon and association table. |
| [PIVOT LS600](https://pivotcase.com/products/pivot-ls600-leg-strap) and [FlyBoys adapter](https://pivotcase.com/products/low-profile-kneeboard-adapter) | The photos show layers of fabric, strap, buckle, plate and ribbed jaws. Buckles disappear below 850 logical units to preserve reading space. Guards cover the housing. |
| [BangerBits · open guard](https://www.bangerbits.com/WebRoot/epagesUK/Shops/es749851/5733/8956/0FFB/6B76/0E2E/0A0F/110C/BFD9/Aircraft_switch_2.JPG) and [Invictus · metal lever](https://invictuscockpits.com/products/on-off-on-toggle-with-switch-guard) | Component photos show the hex nut flush with the plate, a rounded stem and a red shell recessed between two sides. The vector drawing separates the pivot, guard, stem and lever tip. The projection pivots in 245 ms and the lever toggles in 115 ms. |

The result is a graphical adaptation for a simulation configurator. It does not reproduce a specific cockpit to scale. Local graphical settings exclude Key Bindings, and the reflection is hidden on that page.

## Software updates

The Launcher checks only the public repository `Apch132/MFDconnect`, at `https://api.github.com/repos/Apch132/MFDconnect/releases/latest`. Drafts and prereleases are ignored. A remote version that is not higher than the installed version never proposes a downgrade. The local version is `ProductInfo.Version`.

The update light is part of the permanent Launcher frame. Classic shows it in the top bar. Kneeboard shows it in the tablet top bar. MFD shows it on the lower chassis, outside the display glass and clear of the OSB keys. The light stays dark unless a newer public version is confirmed. Clicking **UPDATE AVAIL** opens the same update panel in all three presentations. Closing the panel does not cancel a download.

Settings → **Software Updates**:

- Automatically check for updates — on by default.
- Automatically download updates — off by default.
- Automatically install downloaded updates — off by default, and only after an explicit choice.
- Check for updates now — available even when automatic checks are off.

Downloads are stored under `%LOCALAPPDATA%\MFDConnect\Updates`. The installer is accepted only when its official GitHub URL, name `MFDConnect-<version>-x64-Setup.exe`, published size and SHA-256 all match the selected release and `SHA256SUMS.txt`. SHA-256 is an integrity check, not a digital signature. The setup remains unsigned. Windows SmartScreen and any administrator prompt are left to Windows. A public release that is not newer than the installed version is reported as up to date even if that older release has no integrity file. A newer release without a valid integrity file cannot be installed.

With automatic installation off, **INSTALL UPDATE** opens the download folder so you can run the verified setup after closing MFDConnect. With it on, installation waits until no MFD session is active, then an external supervisor prepares, the Launcher authorizes that single attempt as it closes, and the supervisor runs the existing NSIS setup. A session that starts, a refused close, a withdrawn preference or a restarted Launcher cancels the attempt. If a session is active, the requested check, download or install is deferred and resumed after the session only when the same consent still applies. A download stops after 60 seconds without data or after 2 hours in total. The supervisor does not stay inside the program directory and does not terminate a running session. A missing Microsoft prerequisite, a required restart, or a failed setup is reported instead of being bypassed. The previous result stays visible after the next startup check. A failed automatic install is remembered for that version so it is not retried automatically; an explicit manual retry remains available. Profiles, layouts, OSB assignments and Community packages in `%LOCALAPPDATA%\MFDConnect` are not removed.

## MIL / CIV synchronization

Settings includes **MIL / CIV Mode Synchronization**. **Independent** lets each MFD keep its own environment. **Synchronized** applies one MIL or CIV selection to every connected display. The physical side switch remains the selector. See [physical controls](physical-controls.md) and the [civil avionics guide](civil-avionics.md).

## Displays and preferences

Displays shows enabled instances and adds a dedicated instance for each newly identified compatible HID unit, without guessing its screen. HID interfaces belonging to the same unit are grouped by the existing discovery mechanism. The + MFD button adds an instance or restores a disabled one. The × on each panel removes the instance from active configuration without deleting its associations or bindings. Targets reserved by a disabled instance are not reclaimed by auto-association. Drag the top of the bezel. Fit all reframes and Reset positions restores bezel positions. Candidate D1 screens appear first. Apply mode and Associate are distinct actions. Dissociate preserves the recorded target. Remove screen requires confirmation. Orphan targets are offered in the first configured panel. Calibration settings remain internal.

Presentation preferences are isolated in `%LOCALAPPDATA%/MFDConnect/launcher-view.json`. Positions follow stable instance identifiers, including during removal/restoration. Legacy indexed positions are imported on first display. HID, OSB, Community and profile data retain their services and formats. The native MAP preview reads local SVGs. Automatic matching follows the MAP library rules at this revision. Verify parity whenever this library changes. The built-in helicopter symbol without an SVG is identified by its name. The optional pack requires a compatible SVG data JSON object.

## Configuration tests

`dotnet run --project tools/LauncherChecks` verifies preferences, session control, graphical assets and symbol matching. Isolated tests do not replace WinUI and D1 acceptance testing.

## Local acceptance testing on Windows x64

Run from the repository root on Windows x64. Keep the output and verify the results without accepting regressions.

```powershell
dotnet build src/MFDConnect.Launcher -p:Platform=x64 -c Release
dotnet test tests/MFDConnect.UI.Tests -c Release --logger trx
dotnet test tests/MFDConnect.Core.Tests -c Release --logger trx
dotnet run --project tools/LauncherChecks
```

1. Check all seven pages in each presentation at 100, 125, 150 and 200% scaling. Check keyboard operation, labels, narrow windows and previews. Confirm the selection after restart.
2. Test startup, waiting for MSFS, connection, connection loss, error and shutdown transitions. Verify the closed guard prevents startup. Test stopping with the lever, which leaves the guard open, then with the active guard, which must force OFF without a dialog. Repeat during Starting and then Stopping. Verify reopening after failure and keyboard operation. Change presentation in flight, checking session and window continuity.
3. With D1 available, add/remove/restore instances, move bezels, restart, associate, dissociate, remove a screen target, disconnect and reconnect. Confirm a removed MFD does not reappear on refresh. Confirm states without confusing slots and present devices. Verify nominal D1 framing. No physical multi-D1 result is claimed.
4. Test Hardware and every Key Bindings interaction with D1. Verify subpages, drag-and-drop, reserved values, unassignment, saving and reloading. Compare assignments before and after changing presentation.
5. Check symbols per MFD and aircraft, both scales and automatic restoration. In a test Community directory with the simulator closed, check the three platform choices, versions, installation, update, errors, restoration and uninstallation. Verify FPL and CHK in MSFS.
6. Compare private memory, CPU, GPU and subscription count against the baseline at idle and after twenty navigation and appearance-change cycles. Check events, errors, SimConnect and advanced details. Reference acceptance testing validated all three presentations, seven pages and session continuity when switching presentation. The checks above allow reproducing and extending that validation; no exhaustive coverage of every configuration is claimed.
