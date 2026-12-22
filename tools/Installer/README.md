# Windows installer

## Installation and updates

MFDConnect uses an unsigned NSIS x64 setup. Install or update from the official release when available. Close the Launcher and any active MFDConnect session first.

- Windows x64 is required; the installer checks for build 17763 or newer. Use a supported Windows release.
- The .NET and Windows App SDK runtimes are included. Visual C++ x64 and WebView2 Evergreen are checked separately and, if missing, offered for download from Microsoft. Internet access and administrator approval for Visual C++ may be required.
- The program installs per user to `%LOCALAPPDATA%/Programs/MFDConnect`. No MSFS SDK installation is required on the target PC.
- Repeat setup to repair the same version or install a newer version. A 2.0.0 setup accepts an existing 1.0.0 installation and replaces the program files. Downgrades and unrecognized existing directories are rejected. The new payload is staged and verified before replacement. Profiles, Layout / Key Bindings, `civil-display.json` and other files in `%LOCALAPPDATA%\MFDConnect` are not removed.
- Uninstall from Windows Settings. Application settings in `%LOCALAPPDATA%/MFDConnect`, MSFS Community packages and external runtimes are not removed. Unknown or modified files may be retained for inspection.
- FPL and CHK Community installation/update is performed explicitly in Launcher Settings; checklist availability depends on the aircraft and synchronization is one-way.

The reference PC passed 1.0.0 installation, same-version reinstallation and uninstall checks. A Windows VM also passed the real Launcher/supervisor/NSIS same-version 2.0.0 reinstall. Clean Windows, the 1.0.0 to 2.0.0 upgrade, download from a genuinely newer public release and failure rollback remain unqualified end to end. Back up user settings before migrating.

## Build from source

The build PC needs Windows x64, the .NET 10 SDK, Windows development tools and NSIS 3. First prepare and validate the combined FPL + CHK package using the [EFB bridge guide](../../docs/efb-bridge.md). Substitute the actual local bundle directory below.

```powershell
winget install --id NSIS.NSIS -e
.\tools\Installer\Build-Public.ps1 -EfbBundle 'C:\path\to\verified-efb-bundle'
```

Skip the NSIS installation command if already installed. An explicit compiler path can be supplied with `-MakeNsis`. The build uses a fresh isolated Release directory and preserves the complete WinUI resource tree.

Outputs: `artifacts/InstallerPublic/<timestamp>/MFDConnect-<version>-x64-Setup.exe`, `release-audit.json`, `payload-inventory.csv`, `SHA256SUMS.txt` and dependency evidence. No automatic upload, signing or license clearance occurs. The audit field `RedistributionCleared` remains false.

Each public GitHub release from 2.0.0 onward must publish both `MFDConnect-<version>-x64-Setup.exe` and `SHA256SUMS.txt`. The in-app updater reads only `https://github.com/Apch132/MFDconnect` and refuses a draft, a prerelease, a mismatched installer name, a foreign download URL, or a missing digest. An older public release without `SHA256SUMS.txt` does not block the up-to-date state when the installed version is already newer. A newer release without a valid digest cannot be installed. The published setup also contains `Update-Supervisor.ps1`, `Update-SupervisorLib.ps1` and `Prerequisites.ps1`, which the Launcher copies to `%LOCALAPPDATA%\MFDConnect\Updates` before an automatic install. One supervisor runs at a time (exclusive handle on `supervisor.lock`). It starts setup only with a single-use, expiring authorization written by the Launcher as it closes, and exits with 0 installed, 2 Launcher stayed open, 3 integrity, 4 version, 5 setup still running, 6 another supervisor, 7 cancelled or unauthorized, 8 another setup. The supervisor compares the installed product version numerically, records the result in `last-install.json`, and does not close a running MFD session. SHA-256 is not a digital signature. The setup remains unsigned.

## Prerequisites and recovery

VC++ v14.51 is a conservative build-tool baseline, not a measured minimum across every third-party DLL. Downloads use Microsoft endpoints and are verified using Authenticode. Return codes and installed registry versions are rechecked; a required reboot stops setup before application files change. If offline, install the official prerequisites manually before setup.

The installation manifest records owned files and SHA-256 hashes. Setup stages beside the installed directory, verifies hashes, temporarily renames the old directory, moves the new one into place and attempts to restore the previous installation if the commit fails. No blanket recursive deletion is used. Inspect any retained recovery or interrupted staging directory before retrying. The older local preview installs separately and can be uninstalled independently.

## Dependency and release audit

Run `Audit-Payload.ps1 -BuildDirectory <timestamp-directory>` to inspect the exact output. The build inventories the resolved NuGet graph, package licenses/notices and binary hashes, and rejects unresolved binary provenance in the public-format candidate. Identification is not a license grant. Retain the applicable third-party license texts, review the final payload, and resolve outstanding redistribution conditions before release.

Test clean Windows, missing prerequisites, offline/cancel/UAC/reboot paths, all three Launcher presentations, the EFB bridge, a real version upgrade, rejected downgrade, running-instance refusal and failure rollback. Verify settings and Community preservation.

The optional local-only `Build-Preview.ps1 -AcknowledgePrivatePreview` remains available for development; do not redistribute its outputs.

References: [NSIS](https://nsis.sourceforge.io/License), [Windows App SDK self-contained deployment](https://learn.microsoft.com/windows/apps/package-and-deploy/self-contained-deploy/deploy-self-contained-apps), [Visual C++](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist/), [WebView2](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution), [third-party notices](../../THIRD-PARTY-NOTICES.md).
