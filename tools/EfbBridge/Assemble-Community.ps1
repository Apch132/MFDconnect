[CmdletBinding(DefaultParameterSetName='Template')]
param(
    [Parameter(Mandatory)][string]$FplBundle,
    [Parameter(Mandatory,ParameterSetName='Template')][string]$ChecklistPackage,
    [Parameter(Mandatory,ParameterSetName='VerifiedTest')][string]$CombinedPackage,
    [Parameter(Mandatory,ParameterSetName='UpgradeFpl')][string]$PreviousCombinedBundle,
    [string]$Output="$PSScriptRoot\..\..\artifacts\EfbBridge"
)
$ErrorActionPreference='Stop'
$utf8=[Text.UTF8Encoding]::new($false)
$id='apch132-mfdconnect-efb-bridge'
$module='modules/mfdconnect-efb.wasm'
$app='html_ui/efb_ui/efb_apps/mfdconnectchk'
$assets=@($module,"$app/mfdconnectchk.js","$app/mfdconnectchk.css")
$files=@('manifest.json','layout.json')+$assets
function Read-Json([string]$p) {Get-Content -LiteralPath $p -Raw | ConvertFrom-Json}
function Write-Json([string]$p,$v) {[IO.File]::WriteAllText($p,($v | ConvertTo-Json -Depth 12),$utf8)}
function Assert-Safe([string]$path) {
    $p=Get-Item -LiteralPath $Path
    while ($null -ne $p) {
        if ($p.Attributes -band [IO.FileAttributes]::ReparsePoint) {throw "Redirected path: $($p.FullName)"}
        $p=if ($p.PSIsContainer) {$p.Parent} else {$p.Directory}
    }
}
function Check-Asset([string]$root,$layout,[string]$rel) {
    $entry=@($layout.content | Where-Object {$_.path -ceq $rel})
    $file=Get-Item -LiteralPath (Join-Path $root $rel)
    Assert-Safe $file.FullName
    if ($entry.Count -ne 1 -or $file.PSIsContainer -or $entry[0].size -ne $file.Length) {throw "Invalid asset: $rel"}
    return $file.FullName
}
function Copy-Exact([string]$From,[string]$To) {
    Assert-Safe $From
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $To))
    [IO.File]::Copy($From,$To,$false)
    [IO.File]::SetLastWriteTimeUtc($To,[IO.File]::GetLastWriteTimeUtc($From))
}
$FplBundle=(Resolve-Path -LiteralPath $FplBundle).Path
& "$PSScriptRoot\Test-Package.ps1" -Bundle $FplBundle
$fpl=Join-Path $FplBundle $id
$fm=Read-Json (Join-Path $fpl 'manifest.json')
$fl=Read-Json (Join-Path $fpl 'layout.json')
if (@($fl.content).Count -ne 1) {throw 'Use the original FPL-only bundle, including its SDK-generated ABI'}
$wasm=Check-Asset $fpl $fl $module
$Output=[IO.Path]::GetFullPath($Output)
if ((Test-Path -LiteralPath $Output) -or $Output -match '(?i)[\\/](Community(2024)?|MSFS 2024 SDK)([\\/]|$)') {throw 'Output must be new and outside Community and SDK'}
for ($p=[IO.DirectoryInfo]::new($Output);$null -ne $p;$p=$p.Parent) {
    if ($p.Exists -and ($p.Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw "Redirected output $p"}
}
$stage=Join-Path (Split-Path -Parent $Output) ('.mfd-assemble-'+[guid]::NewGuid().ToString('N'))
$dest=Join-Path $stage $id
[void][IO.Directory]::CreateDirectory($dest)
try {
    if ($PSCmdlet.ParameterSetName -eq 'VerifiedTest') {
        # Preserve the exact bytes and payload dates of the owner-tested combined package
        # so the installer can adopt it without a destructive reinstall.
        $combined=(Resolve-Path -LiteralPath $CombinedPackage).Path
        Assert-Safe $combined
        foreach ($name in $files) {Copy-Exact (Join-Path $combined $name) (Join-Path $dest $name)}
        if ((Get-FileHash -LiteralPath (Join-Path $dest $module)).Hash -cne (Get-FileHash -LiteralPath $wasm).Hash) {throw 'Test WASM does not match the ABI source bundle'}
        $manifest=Read-Json (Join-Path $dest 'manifest.json')
        if ([version]$manifest.package_version -lt [version]$fm.package_version) {throw 'Test package is older than FPL source'}
    } elseif ($PSCmdlet.ParameterSetName -eq 'UpgradeFpl') {
        # The previous trusted, complete bundle must pass the same hash, ABI, layout
        # and WASM checks before retaining its exact CHK assets.
        $previous=(Resolve-Path -LiteralPath $PreviousCombinedBundle).Path
        & "$PSScriptRoot\Test-Package.ps1" -Bundle $previous -RequireCombined
        $old=Join-Path $previous $id
        $manifest=Read-Json (Join-Path $old 'manifest.json')
        if ([version]$manifest.package_version -lt [version]$fm.package_version) {$manifest.package_version=$fm.package_version}
        if ([version]$manifest.minimum_game_version -lt [version]$fm.minimum_game_version) {$manifest.minimum_game_version=$fm.minimum_game_version}
        Copy-Exact $wasm (Join-Path $dest $module)
        foreach ($name in $assets | Where-Object {$_ -cne $module}) {Copy-Exact (Join-Path $old $name) (Join-Path $dest $name)}
        Write-Json (Join-Path $dest 'manifest.json') $manifest
        $entries=@(foreach ($name in $assets) {
            $item=Get-Item -LiteralPath (Join-Path $dest $name)
            [ordered]@{path=$name;size=$item.Length;date=$item.LastWriteTimeUtc.ToFileTimeUtc()}
        })
        Write-Json (Join-Path $dest 'layout.json') @{content=$entries}
    } else {
        $chk=(Resolve-Path -LiteralPath $ChecklistPackage).Path
        foreach ($name in 'manifest.json','layout.json') {Assert-Safe (Join-Path $chk $name)}
        $cm=Read-Json (Join-Path $chk 'manifest.json')
        $cl=Read-Json (Join-Path $chk 'layout.json')
        $oldApp='html_ui/efb_ui/efb_apps/templateapp'
        $jsPath=Check-Asset $chk $cl "$oldApp/templateapp.js"
        $cssPath=Check-Asset $chk $cl "$oldApp/templateapp.css"
        $js=[IO.File]::ReadAllText($jsPath)
        $css=[IO.File]::ReadAllText($cssPath)
        if (!$css.Contains('--mfdconnect-chk-styles')) {throw 'Rebuild CHK using the project-owned runtime stylesheet. Legacy template CSS is not accepted for fresh assembly.'}
        if (!$js.Contains('MFDConnect-CHK-Runtime') -or !$js.Contains('checkedDiff=') -or !$js.Contains('groupsChecked=') -or $js.Contains('MFDConnect-CHK-Isolated-Probe')) {throw 'Select the final CHK runtime build, not a probe'}
        $js=[regex]::Replace($js,'(?m)^\s*//# sourceMappingURL=[^\r\n]*\s*\z','')
        $css=[regex]::Replace($css,'/\*# sourceMappingURL=[^*]*\*/\s*\z','')
        if ($js -match '(?i)efb_apps[/\\]templateapp|templateapp\.(js|css)|assets[/\\]app-icon\.svg' -or $css -match '(?i)url\s*\(') {throw 'Unexpected template asset reference'}
        Copy-Exact $wasm (Join-Path $dest $module)
        [void][IO.Directory]::CreateDirectory((Join-Path $dest $app))
        [IO.File]::WriteAllText((Join-Path $dest "$app/mfdconnectchk.js"),$js,$utf8)
        [IO.File]::WriteAllText((Join-Path $dest "$app/mfdconnectchk.css"),$css,$utf8)
        $minimum=if ([version]$fm.minimum_game_version -gt [version]$cm.minimum_game_version) {$fm.minimum_game_version} else {$cm.minimum_game_version}
        $manifest=[ordered]@{dependencies=@();content_type='MISC';title='MFDConnect EFB Bridge';manufacturer='Apch132';creator='Apch132';package_version=$fm.package_version;minimum_game_version=$minimum;package_order_hint='MISC';export_type='Community'}
        if ($cm.minimum_compatibility_version) {$manifest['minimum_compatibility_version']=$cm.minimum_compatibility_version}
        Write-Json (Join-Path $dest 'manifest.json') $manifest
        $entries=@(foreach ($name in $assets) {
            $item=Get-Item -LiteralPath (Join-Path $dest $name)
            [ordered]@{path=$name;size=$item.Length;date=$item.LastWriteTimeUtc.ToFileTimeUtc()}
        })
        Write-Json (Join-Path $dest 'layout.json') @{content=$entries}
    }
    Copy-Exact (Join-Path $FplBundle 'abi.json') (Join-Path $stage 'abi.json')
    $hashes=[ordered]@{}
    foreach ($name in $files) {$hashes[$name]=(Get-FileHash -LiteralPath (Join-Path $dest $name) -Algorithm SHA256).Hash}
    Write-Json (Join-Path $stage 'bridge.json') @{id=$id;protocol=2;version=$manifest.package_version;sha256=$hashes}
    & "$PSScriptRoot\Test-Package.ps1" -Bundle $stage -RequireCombined
    [IO.Directory]::Move($stage,$Output)
    Write-Host "Combined local bundle ready: $Output"
    Write-Host 'No Community files or receipts changed. No SDK binaries or source maps copied.'
} catch {
    Write-Warning "Assembly failed. Partial staging kept for inspection: $stage"
    throw
}
