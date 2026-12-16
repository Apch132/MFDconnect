# Aircraft icon library (MAP)

Optional AircraftShapesSVG pack (GPL-3.0), Pinhead CC0 fallback. See [licenses](../src/MFDConnect.UI/Assets/Map/licenses/THIRD-PARTY-NOTICES.md).

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Install-AircraftShapesPack.ps1
dotnet run --project src/MFDConnect.Launcher -c Debug -p:Platform=x64 -r win-x64
```

The installer downloads one pinned source archive, keeps license/source, and generates a local JS data pack ignored by Git. No additional network dependency at runtime. Default distribution excludes the pack. Remove its directory (including copied build output, or rebuild clean) to disable it.

Resolution: exact known code, aliases in model/type/title, then category representative, then generic. Aircraft title is passed from existing AircraftState; traffic uses existing model/type when supplied. No collector changes. ATC MODEL/TYPE/CATEGORY are catalogued but not currently projected for ownship; no claim that all addons can be precisely identified. Unknowns never guessed as military from engine type alone. Fallback categories use representative aircraft when pack installed; otherwise generic Pinhead symbols or original helicopter silhouette. Alias catalogue is intentionally initial, not exhaustive.

Icons are normalized and tinted once per unique icon/color, stored as MapLibre images, reused on style reload. Check heading orientation and shape appearance in WebView2/D1 (especially helicopters and nonstandard original SVGs). Existing icon stays visible during load or on failure. Traffic ingestion and MAP tilt unchanged. No CI required; run node tools/AircraftIconsRegression.mjs locally.

## Launcher · Hardware → Target MFD → MAP · Aircraft symbols

Select a target, then Load / refresh. This takes a snapshot of the projected title and silhouette family. The local preview loads the same JS inventory and resolver as the map, without a basemap. Compare Saved, Auto and Preview. Select a symbol and Save. Restore auto removes just that title's override immediately and reloads the saved sizes. Selecting Automatic and saving also commits size edits. Refresh after changing aircraft or MFD. A stale selection cannot be saved. If the title is absent only the sizes can be changed.

The sidecar aircraft-icons.v1.json next to launcher configuration stores percentages per configuration ID, effective UX profile ID and instance ID. No profile migration. One normalized title per override within that scope (NFC, trim, collapse whitespace, invariant uppercase, retain punctuation). Identical normalized titles share the same preference, different livery names may need separate corrections. This is not a unique airframe or registration ID. The explicit local symbol wins only for ownship. Missing ids stay stored and fall back to automatic until available. A corrupt file is preserved and blocks writes. One Launcher writer assumed.

Whole percentages 50–200, default 100. MapLibre factors 0.72 ownship and 0.55 traffic multiplied independently, restored after style changes. Size-only edits do not reload the style or recreate images. The traffic setting needs actual contacts for physical verification. The preview illustrates the shape, not the D1 scale or tint. The built-in helicopter has a text indicator in preview.

Local tests use synthetic pack keys, no third-party pack included. Run node tools/AircraftIconsRegression.mjs and node tools/MapThemesRegression.mjs plus the persistence suite. On Windows check two MFDs, restart, change aircraft, reset auto, theme switches and tilt. Do not reinstall an existing pack or delete a user profile.
