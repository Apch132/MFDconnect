# MFD Layout — direct OSB editing

## Usage

The Launcher displays the active profile and its validation status. On Key Bindings, choose **MIL** or **CIV** before editing. The two environments keep independent OSB assignments in the same profile. Click one of the 36 button caps on the [shared bezel](osb-layout.md). The menu shows the HID, context and current flag. Search appears when there are more than seven choices. A choice already assigned elsewhere indicates the HID that will be freed.

Civil HOME defaults, which the profile can override, are MAP, FPL, NRST, RADIO, AP, ENG, SYS, CHK, RDR, PiP, SVS, RNG − and RNG +. Civil SYS opens ELEC, HYD, GEAR and FUEL. Civil ENG opens FUEL and PERF. Civil FPL offers PREV, NEXT, MAP, PROC and NRST. Direct-to and activate-leg stay unavailable. Civil NEAREST offers PREV, NEXT, TUNE, MAP, RADIO, FPL and direct-to; direct-to stays unavailable. TUNE writes COM1 standby when a valid tower frequency is available.

A 1.0.0 profile remains readable. Existing military assignments are kept. Civil assignments are stored beside them and are ignored by 1.0.0. Restore defaults keeps saved civil assignments.

- From HOME, select a module. The assignment is saved and the preview opens its configuration.
- Within a module, select an action to stay at the same level or a destination marked › to descend. Open visits an existing destination without reassigning it. Remove assignment clears the button in this context.
- Use Back, an item in the path or HOME to go back. Editor navigation follows the visited path, independently of flight commands.
- Every change goes through validation and then automatic saving. Wait for confirmation. On failure, review the status message before retrying. Save reapplies the profile. Reload reads it again from disk. Restore defaults, in the secondary menu, requires confirmation. These last two commands return to HOME.
- Diagnostics groups the source, projection and validation summary. Auxiliary controls remain below the bezel. HIDs 48, 49 and 50 simulate power and brightness in the Launcher.

## Contract and compatibility

The configuration path belongs to OsbEditor. It controls neither simulator navigation nor avionics actions. The 15 modules come from the Layout catalogue cross-checked against Builder pages and actions. Legacy WX remains readable and leads to ENV. DIAG without a view is excluded. ENG and HUD offer no routable local commands. A section without a distinct OSB surface remains a simple action.

MAP uses the operational MapOsbMenus, whose links open OVERLAYS, MORE, THEME and VIEW. In-flight availability remains that of the active provider. The preview does not simulate any telemetry state. Reserved HOME and BACK and local return actions are protected.

MfdLayoutDefinition remains the reference. No JSON version change. PageId, SubPageId and PhysicalInputId identify the scope of an assignment. Earlier profiles without SubPageId retain their page scope. A command moved into a submenu takes priority in that menu only. A contextual removal uses mfd.osb.empty, projected as a disabled binding to prevent an implicit value from returning on that button. The migrator preserves this intent. The runtime and preview use MfdOsbRoutes.Project and the same resolution order. The bezel and its axes remain provisional until physical measurement.

## Exact HID order (do not reverse)

| Zone | HID |
| ---- | --- |
| Left top→bottom | 1 → 9 |
| Bottom left→right | 12 → 20 |
| Right top→bottom | 31 → 23 (descending) |
| Top left→right | 42 → 34 (descending) |
| Gain +/- | 10 / 11 |
| Cont +/- | 22 / 21 |
| Symb +/- | 33 / 32 |
| Night / Day | 43 / 44 |
| Switch H/C/B | 45 / 46 / 47 |
| BRT press / CCW / CW | 48 / 49 / 50 |

## Windows and D1 acceptance testing

Use a separate working directory and a copy of the profile. Keep the originals outside the test directory. Run locally from the root with the .NET 10 SDK and WinUI tools available.

```powershell
dotnet test tests/MFDConnect.Core.Tests -c Release
dotnet test tests/MFDConnect.Hardware.Tests -c Release
dotnet test tests/MFDConnect.Persistence.Tests -c Release
dotnet test tests/MFDConnect.UI.Tests -c Release -p:Platform=x64
```

1. From HOME, select a free bottom HID, for example 20 if available, then MAP. Check the HOME / MAP path and the moved flag when returning to HOME.
2. Reopen MAP using Open. Assign ZOOM + to a second button. The context remains MAP and the previous location must no longer zoom.
3. Place OVRLYS on the first HID, MORE on that same HID in OVERLAYS, then VIEW in MORE. At each selection verify the path and that the previous level's choices disappear.
4. Place TILT UP in VIEW. Go back one level, then directly to HOME. Reopen the menus. Verify the four independent assignments and protection of return actions.
5. Replace TILT UP with TILT DN, then remove that assignment. Free two implicit positions. Verify empty flags after Save, full shutdown and restart.
6. Reload a copy of an earlier profile. Check existing shortcuts, WX if present, MAP commands without a subpage and auxiliaries. Verify cancellation and then confirmation of restoration on the copy only.
7. On D1, compare each flag and physical press along all four edges against the configured path. Verify that Launcher clicks control neither the active map nor the aircraft. Verify that HUD remains fullscreen.
8. Repeat at minimum, normal and maximized window sizes, at 100%, 125% and 150%. Check corners, scrolling, search, closing on resize, access to overflow commands and absence of distortion. Record size, DPI, HID and context for any discrepancy.

Automated validation of services and simulated HID events does not constitute Windows or hardware validation. No merge before this acceptance test.

## 13 December 2026 — flag readability and menu stability

Windows test on b7f88ae: an OSB click caused E_INVALIDARG / 0xC000027B (WinUI). Local replacement of FlyoutPlacementMode.Auto with Right: opening and configuration validated by the owner, in-flight navigation functional. Physical axis alignment visually validated on the owner's D1. Right inset 14 and bottom inset 12 (logical units of the 768 square), nominal font size 16, reduction only when necessary, left/right bands 76/84 and top/bottom bands 28/40. Same presentation for preview and runtime, without changing button coordinates or routes. Wider bands reduce the central area outside MAP/HUD: check pages and long text on D1. Initial values not calibrated; Windows compilation and rendering of this fix to be verified locally. No changes to the profile, HUD or SimConnect.

## MAP — FREE navigation

The FREE link in the main menu opens the map.pan context in Layout Builder and in flight (disabling FOLLOW in flight only). Assign ↑, ↓, ←, → to the desired HIDs, independently of other contexts. Zoom ± and local BACK (to main MAP, preserving FREE) are available. Global BACK to HOME remains separate. FOLLOW or RECENTER reactivates tracking. VIEW retains TILT and N UP, without an additional FREE PAN link.

## MAP — direct N UP access

N UP is also available in main MAP (right 1 by default, customizable). VIEW retains N UP. Both access points control the same orientation and display the same ON/OFF state; no changes to existing profiles. If another role occupies this OSB in the profile, assign N UP to a free location from main MAP.
