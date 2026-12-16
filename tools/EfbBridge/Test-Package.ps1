[CmdletBinding()]
param([Parameter(Mandatory)][string]$Bundle,[switch]$RequireCombined)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
function Assert-Safe([string]$Path) {
    $p=Get-Item -LiteralPath $Path
    while ($null -ne $p) {
        if ($p.Attributes -band [IO.FileAttributes]::ReparsePoint) {throw "Redirected path: $($p.FullName)"}
        # DirectoryInfo.Parent returns a plain .NET object, without PowerShell provider properties.
        if ($p -is [IO.DirectoryInfo]) { $p=$p.Parent }
        elseif ($p -is [IO.FileInfo]) { $p=$p.Directory }
        else { throw "Expected a filesystem item: $Path" }
    }
}
Assert-Safe $Bundle
foreach ($name in 'bridge.json','abi.json') {Assert-Safe (Join-Path $Bundle $name)}
$info=Get-Content -LiteralPath "$Bundle\bridge.json" -Raw | ConvertFrom-Json
$abi=Get-Content -LiteralPath "$Bundle\abi.json" -Raw | ConvertFrom-Json
if ($abi.Bus -le 0 -or $abi.Facility -le 0 -or $abi.End -le 0 -or $abi.Conflict -le 0 -or
    $abi.Data -lt 24 -or $abi.Data -gt 128 -or $abi.Payload -lt 16 -or $abi.Payload -gt 128 -or
    @(@($abi.EventId,$abi.Index,$abi.Total) | Where-Object {$_ -lt 12 -or $_ -gt ($abi.Data-4)}).Count) {throw 'Invalid ABI'}
if ($info.id -cne 'apch132-mfdconnect-efb-bridge' -or $info.protocol -ne 2 -or $info.version -notmatch '^\d+\.\d+\.\d+$') {throw 'Unexpected bridge'}
$dir=Join-Path $Bundle $info.id
$rel='modules/mfdconnect-efb.wasm'
$app='html_ui/efb_ui/efb_apps/mfdconnectchk'
$assets=@($rel)
$keys=@($info.sha256.PSObject.Properties.Name)
if ($keys.Count -eq 5) {$assets+=@("$app/mfdconnectchk.js","$app/mfdconnectchk.css")}
if ($RequireCombined -and $assets.Count -ne 3) {throw 'FPL + CHK package required'}
$expected=@('manifest.json','layout.json')+$assets
if ($keys.Count -ne $expected.Count -or @($keys | Where-Object {$_ -cnotin $expected}).Count) {throw 'Unexpected hash entries'}
function Assert-Tree([string]$Root,[string[]]$Paths) {
    Assert-Safe $Root
    $names=@($Paths | ForEach-Object {($_ -split '/',2)[0]} | Sort-Object -Unique)
    $items=@(Get-ChildItem -LiteralPath $Root -Force)
    if ($items.Count -ne $names.Count -or @($items | Where-Object {$_.Name -cnotin $names}).Count) {throw "Unexpected contents in $Root"}
    foreach ($item in $items) {
        Assert-Safe $item.FullName
        $children=@($Paths | Where-Object {$_.StartsWith($item.Name+'/',[StringComparison]::Ordinal)} | ForEach-Object {$_.Substring($item.Name.Length+1)})
        if ($children.Count) {
            if ($item -isnot [IO.DirectoryInfo]) {throw "Expected directory: $($item.Name)"}
            Assert-Tree $item.FullName $children
        } elseif ($item -isnot [IO.FileInfo]) {throw "Expected file: $($item.Name)"}
    }
}
Assert-Tree $dir $expected
$m=Get-Content -LiteralPath "$dir\manifest.json" -Raw | ConvertFrom-Json
$l=Get-Content -LiteralPath "$dir\layout.json" -Raw | ConvertFrom-Json
if ($m.creator -cne 'Apch132' -or $m.title -cne 'MFDConnect EFB Bridge' -or $m.package_version -ne $info.version -or
    !$m.content_type -or !$m.minimum_game_version -or @($l.content).Count -ne $assets.Count) {throw 'Manifest or layout mismatch'}
foreach ($name in $assets) {
    $entry=@($l.content | Where-Object {$_.path -ceq $name})
    $file=Get-Item -LiteralPath (Join-Path $dir $name)
    if ($entry.Count -ne 1 -or $entry[0].size -ne $file.Length -or $entry[0].date -ne $file.LastWriteTimeUtc.ToFileTimeUtc()) {throw "Invalid layout: $name"}
}
foreach ($name in $expected) {
    if ((Get-FileHash -LiteralPath "$dir\$name" -Algorithm SHA256).Hash -cne $info.sha256.$name) {throw "Invalid SHA256 $name"}
}
if ($assets.Count -eq 3) {
    $js=[IO.File]::ReadAllText((Join-Path $dir "$app/mfdconnectchk.js"))
    if (!$js.Contains('MFDConnect-CHK-Runtime') -or !$js.Contains('checkedDiff=') -or !$js.Contains('groupsChecked=') -or $js.Contains('MFDConnect-CHK-Isolated-Probe')) {throw 'Incorrect checklist runtime'}
}
& node "$PSScriptRoot\Validate.mjs" (Join-Path $dir $rel)
if ($LASTEXITCODE) {throw 'WASM validation failed'}
Write-Host "Verified package: $($assets.Count) payload(s), ABI and SHA256 valid."
