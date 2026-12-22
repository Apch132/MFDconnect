[CmdletBinding()]
param([switch]$AcknowledgePrivatePreview, [string]$MakeNsis, [string]$EfbBundle, [switch]$PublicCandidate)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (!$AcknowledgePrivatePreview) { throw 'Local build only. Acknowledge local testing; do not distribute before release approval.' }
if ($PublicCandidate -and !$EfbBundle) { throw 'Public-format candidate requires the verified combined EFB bundle.' }
if ($env:OS -ne 'Windows_NT' -or ![Environment]::Is64BitOperatingSystem) { throw 'Windows x64 build host required.' }
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$project = Join-Path $root 'src/MFDConnect.Launcher/MFDConnect.Launcher.csproj'
if (!$MakeNsis) {
    $cmd = Get-Command makensis.exe -ErrorAction SilentlyContinue
    if ($cmd) { $MakeNsis = $cmd.Source }
    else {
        $candidates = @(${env:ProgramFiles(x86)}, $env:ProgramFiles) | Where-Object { $_ } | ForEach-Object { Join-Path $_ 'NSIS/makensis.exe' }
        $MakeNsis = $candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    }
}
if (!$MakeNsis -or !(Test-Path -LiteralPath $MakeNsis -PathType Leaf)) { throw 'Install NSIS 3 (winget install --id NSIS.NSIS -e) or supply -MakeNsis <path>.' }
$MakeNsis = (Resolve-Path -LiteralPath $MakeNsis).Path
$version = '2.0.0'
# Windows installer metadata and the existing installation manifest require four components.
$windowsVersion = "$version.0"
$includeEfb = [bool]$EfbBundle
if ($includeEfb) {
    $EfbBundle = (Resolve-Path -LiteralPath $EfbBundle).Path
    & (Join-Path $root 'tools/EfbBridge/Test-Package.ps1') -Bundle $EfbBundle -RequireCombined
    $expectedRoot = @('abi.json','bridge.json','apch132-mfdconnect-efb-bridge')
    $actualRoot = @(Get-ChildItem -LiteralPath $EfbBundle -Force)
    if ($actualRoot.Count -ne $expectedRoot.Count -or @($actualRoot | Where-Object { $_.Name -cnotin $expectedRoot }).Count) {
        throw 'EFB bundle root must contain exactly the validated bridge and its two metadata files.'
    }
}
$stamp = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,8)
$outputRoot = if ($PublicCandidate) { 'artifacts/InstallerPublic/' } else { 'artifacts/InstallerPreview/' }
$work = Join-Path $root ($outputRoot + $stamp)
$stage = Join-Path $work 'payload'
$suffix = if ($PublicCandidate) { '-x64-Setup.exe' } else { '-PRIVATE-PREVIEW-x64-Setup.exe' }
$output = Join-Path $work ('MFDConnect-' + $version + $suffix)
$inventory = Join-Path $work 'payload-inventory.csv'
$removeList = Join-Path $work 'uninstall-files.nsh'
if ($work.Contains('$')) { throw 'Build path containing a dollar sign is not supported by this NSIS preview.' }
New-Item -ItemType Directory -Path $stage -Force | Out-Null
Write-Host "Local build output: $work"
# Preserve the complete WinUI build layout. dotnet publish failed to resolve LauncherView.xaml
# even with its resource index present; an isolated self-contained Release build started successfully.
$build = Join-Path $work 'build'
& dotnet build $project -c Release -r win-x64 --self-contained true --artifacts-path $build -p:Platform=x64 -p:MfdInstallerPreview=true -p:PublishReadyToRun=false -p:MfdPublishEfbBundle=false "-p:EfbBundle=$build/EfbExcluded"
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }
$launchers = @(Get-ChildItem -LiteralPath (Join-Path $build 'bin') -Recurse -File -Filter 'MFDConnect.Launcher.exe')
if ($launchers.Count -ne 1) { throw "Expected one fresh Launcher executable, found $($launchers.Count)." }
$source = $launchers[0].DirectoryName
if (@(Get-ChildItem -LiteralPath $source -Recurse -Force | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }).Count) { throw 'Reparse point found in build output.' }
Get-ChildItem -LiteralPath $source -Force | Copy-Item -Destination $stage -Recurse -Force
foreach ($required in @('MFDConnect.Launcher.exe','Update-Supervisor.ps1','Update-SupervisorLib.ps1','Prerequisites.ps1','Assets/AppIcon.ico','coreclr.dll','hostfxr.dll','hostpolicy.dll','Microsoft.UI.Xaml.dll','MFDConnect.Launcher.pri','MFDConnect.UI.pri','Assets/Map/map.html','Assets/Map/map.js')) {
    if (!(Test-Path -LiteralPath (Join-Path $stage $required) -PathType Leaf)) { throw "Missing standalone build file: $required" }
}
# Reject an accidentally staged EFB; remove only known optional local artwork and symbols from this fresh staging tree.
if (@(Get-ChildItem -LiteralPath $stage -Recurse -Force | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }).Count) { throw 'Reparse point found in payload.' }
$allDirs = @(Get-ChildItem -LiteralPath $stage -Directory -Recurse -Force)
if (@($allDirs | Where-Object { $_.Name -ieq 'EfbBridge' }).Count -or @(Get-ChildItem -LiteralPath $stage -Recurse -File -Force -Filter '*.wasm').Count) { throw 'EFB/WASM unexpectedly present. Stop; review build output.' }
$allDirs | Where-Object { $_.Name -ieq 'aircraft-pack' } | ForEach-Object {
    if ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Optional artwork is a reparse point; inspect stage manually.' }
    Remove-Item -LiteralPath $_.FullName -Recurse -Force
}
Get-ChildItem -LiteralPath $stage -Recurse -File -Force -Filter '*.pdb' | Remove-Item -Force
if ($includeEfb) {
    # Copy only the already verified combined bundle, never SDK files or a build workspace.
    $target = Join-Path $stage 'EfbBridge'
    [void][IO.Directory]::CreateDirectory($target)
    foreach ($item in Get-ChildItem -LiteralPath $EfbBundle -Recurse -File -Force) {
        $relative = $item.FullName.Substring($EfbBundle.Length + 1)
        $destination = Join-Path $target $relative
        [void][IO.Directory]::CreateDirectory((Split-Path -Parent $destination))
        [IO.File]::Copy($item.FullName,$destination,$false)
        [IO.File]::SetLastWriteTimeUtc($destination,$item.LastWriteTimeUtc)
    }
    & (Join-Path $root 'tools/EfbBridge/Test-Package.ps1') -Bundle $target -RequireCombined
}
$noticeDir = Join-Path $stage 'MFDConnect-Notices'
New-Item -ItemType Directory -Path $noticeDir | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'LICENSE'), (Join-Path $root 'THIRD-PARTY-NOTICES.md') -Destination $noticeDir
# Keep the full aircraft artwork notices available locally, separately from the root notice.
Copy-Item -LiteralPath (Join-Path $root 'src/MFDConnect.UI/Assets/Map/licenses') -Destination (Join-Path $noticeDir 'Map-Artwork') -Recurse
$legalRoot = Join-Path $root 'licenses/redistribution'
Copy-Item -LiteralPath (Join-Path $legalRoot 'MICROSOFT-COMPONENT-TERMS.txt') -Destination $noticeDir
if ($includeEfb) {
    Copy-Item -LiteralPath (Join-Path $legalRoot 'Efb-Upstream') -Destination $noticeDir -Recurse
}
$efbNotice = if ($includeEfb) { 'The verified FPL + CHK bundle is included locally. Community installation remains an explicit Launcher action.' } else { 'The optional Community EFB bundle is intentionally excluded.' }
if ($PublicCandidate) {
    @('MFDConnect installation information', $efbNotice, 'Settings in LocalAppData/MFDConnect and Community files are preserved.', 'The .NET and Windows App SDK runtimes are included; Visual C++ x64 and WebView2 Evergreen are checked separately.', 'Native checklist availability depends on aircraft; synchronization is one-way.', 'See THIRD-PARTY-NOTICES.md for separate terms and unresolved SDK-component redistribution status.') | Set-Content -LiteralPath (Join-Path $noticeDir 'INSTALLATION.txt') -Encoding UTF8
} else {
    @('PRIVATE LOCAL PREVIEW ONLY - DO NOT REDISTRIBUTE.', 'SimConnect and SDK-derived redistribution rights are not yet cleared.', $efbNotice, 'Existing MFDConnect settings and Community files are not removed by this installer.', 'WebView2 Evergreen Runtime is a separate prerequisite for MAP.') | Set-Content -LiteralPath (Join-Path $noticeDir 'PREVIEW.txt') -Encoding UTF8
}
# The exact resolved package set and local package contents are audit outputs, not installer content.
$assetsPath = Join-Path $build 'obj/MFDConnect.Launcher/project.assets.json'
if (!(Test-Path -LiteralPath $assetsPath -PathType Leaf)) { throw 'Isolated Launcher NuGet assets file missing.' }
$assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json
$resolvedTargets = @(
    foreach ($target in $assets.targets.PSObject.Properties) {
        $packages = @($target.Value.PSObject.Properties | Where-Object { $_.Value.type -eq 'package' } | ForEach-Object { $_.Name } | Sort-Object)
        [pscustomobject]@{ Target = $target.Name; Packages = $packages }
    }
)
[ordered]@{ Source = 'Isolated Launcher project.assets.json'; Targets = $resolvedTargets } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $work 'nuget-packages.json') -Encoding UTF8
$nativeCache = @()
if (Test-Path -LiteralPath $assetsPath -PathType Leaf) {
    foreach ($folder in $assets.packageFolders.PSObject.Properties.Name) {
        $package = Join-Path $folder 'simconnect.net/0.2.1'
        if (Test-Path -LiteralPath $package -PathType Container) {
            $nativeCache += @(Get-ChildItem -LiteralPath $package -Recurse -File -Force | Where-Object { $_.Name -ieq 'SimConnect.dll' -or $_.Extension -ieq '.nupkg' } | ForEach-Object {
                [pscustomobject]@{ Path = $_.FullName.Substring($package.Length + 1); SHA256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash; Bytes = $_.Length }
            })
        }
    }
}
ConvertTo-Json -InputObject @($nativeCache) -Depth 4 | Set-Content -LiteralPath (Join-Path $work 'simconnect-nuget-files.json') -Encoding UTF8
# Stage dependency notices before the final inventory and NSIS uninstall list.
# This is still a private preview, not automatic license approval.
& (Join-Path $PSScriptRoot 'Audit-Payload.ps1') -BuildDirectory $work -StageNotices
if ($PublicCandidate) {
    $auditFile = @(Get-ChildItem -LiteralPath $work -Directory -Filter 'dependency-audit-*')
    if ($auditFile.Count -ne 1) { throw 'Expected exactly one fresh dependency audit.' }
    $dependencyAudit = Get-Content -LiteralPath (Join-Path $auditFile[0].FullName 'dependency-audit.json') -Raw | ConvertFrom-Json
    if (@($dependencyAudit.UnresolvedBinaries).Count -ne 0) { throw 'Unresolved binary provenance; inspect dependency audit before packaging.' }
    if (@($dependencyAudit.VerifiedEfbWasm).Count -ne 1) { throw 'Expected one verified EFB WASM.' }
    $native = Join-Path $stage 'SimConnect.dll'
    if (!(Test-Path -LiteralPath $native -PathType Leaf) -or
        (Get-FileHash -LiteralPath $native -Algorithm SHA256).Hash -cne '9EB25BF07371FB8F36494AE609BAFB12FB0F8DC64EF966361CD5080CE26F6E66') {
        throw 'Native SimConnect DLL differs from the reviewed build; audit required.'
    }
    # The installed manifest is the ownership boundary for future updates and uninstall.
    $owned = @(Get-ChildItem -LiteralPath $stage -Recurse -File -Force | Sort-Object FullName | ForEach-Object {
        [pscustomobject]@{Path=$_.FullName.Substring($stage.Length+1);SHA256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}
    })
    [ordered]@{Schema=1;Product='MFDConnect';Version=$windowsVersion;Files=$owned} | ConvertTo-Json -Depth 5 |
        Set-Content -LiteralPath (Join-Path $stage 'MFDConnect-install-manifest.json') -Encoding UTF8
}
$files = @(Get-ChildItem -LiteralPath $stage -Recurse -File -Force | Sort-Object FullName)
if (!$files.Count) { throw 'Empty payload.' }
if (@(Get-ChildItem -LiteralPath $stage -Recurse -Force | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }).Count) { throw 'Reparse point found in payload.' }
$rows = @($files | ForEach-Object {
    $relative = $_.FullName.Substring($stage.Length + 1)
    [pscustomobject]@{ Path = $relative; Bytes = $_.Length; SHA256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
})
$rows | Export-Csv -LiteralPath $inventory -NoTypeInformation -Encoding UTF8
$simConnect = @($rows | Where-Object { [IO.Path]::GetFileName($_.Path) -ieq 'SimConnect.dll' })
$simConnect | Format-Table -AutoSize | Out-Host
if (!$simConnect.Count) { Write-Warning 'SimConnect.dll absent from payload; simulator connectivity must be checked.' }
else { Write-Warning 'SimConnect.dll is in the private payload. Redistribution is NOT cleared.' }
$report = [ordered]@{ PrivatePreview = !$PublicCandidate; PublicFormatCandidate = [bool]$PublicCandidate; RedistributionCleared = $false; Version = $version; WindowsVersion = $windowsVersion; BuildMethod = 'StandaloneReleaseBuild'; PayloadFiles = $rows.Count; PayloadBytes = ($rows | Measure-Object Bytes -Sum).Sum; SimConnect = $simConnect; SimConnectNuGetFiles = $nativeCache; EfbBundled = $includeEfb }
$reportName = if ($PublicCandidate) { 'release-audit.json' } else { 'preview-audit.json' }
$report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $work $reportName) -Encoding UTF8
# Uninstall exactly the files installed; never recursively delete user or Community data.
$commands = @($rows | ForEach-Object { '  Delete "$INSTDIR\{0}"' -f $_.Path.Replace('$','$$') })
$commands += '  IfErrors uninstall_failed'
$commands += @(Get-ChildItem -LiteralPath $stage -Recurse -Directory -Force | Sort-Object { $_.FullName.Length } -Descending | ForEach-Object { '  RMDir "$INSTDIR\{0}"' -f $_.FullName.Substring($stage.Length + 1).Replace('$','$$') })
$commands | Set-Content -LiteralPath $removeList -Encoding UTF8
$nsisArgs = @("/DPAYLOAD=$stage", "/DOUTPUT=$output", "/DAPP_VERSION=$windowsVersion", "/DUNINSTALL_LIST=$removeList")
if ($PublicCandidate) {
    $nsisArgs += @("/DHELPERS=$PSScriptRoot")
    & $MakeNsis @nsisArgs (Join-Path $PSScriptRoot 'MFDConnect.nsi')
} else {
    if ($includeEfb) { $nsisArgs += '/DEFB_INCLUDED' }
    & $MakeNsis @nsisArgs (Join-Path $PSScriptRoot 'MFDConnectPreview.nsi')
}
if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $output -PathType Leaf)) { throw 'NSIS compilation failed.' }
$hash = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash
('{0}  {1}' -f $hash, (Split-Path -Leaf $output)) | Set-Content -LiteralPath (Join-Path $work 'SHA256SUMS.txt') -Encoding ASCII
Write-Host "Installer: $output"
Write-Host "Audit: $(Join-Path $work $reportName)"
Write-Host 'Do not publish this installer. Close all MFDConnect instances and back up LocalAppData/MFDConnect before testing.'
