[CmdletBinding()]
param([Parameter(Mandatory)][string]$Sdk)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Sdk).Path
$headers = @(Get-ChildItem -LiteralPath $root -Recurse -File -Include *.h,*.hpp,*.hxx |
    Where-Object { $_.FullName -match 'WASM|SimConnect' })
if (!$headers.Count) { throw 'No WASM or SimConnect headers. Check SDK root.' }
$pattern = 'fsMapView\w+|fsRender\w+|fs\w*(?:Weather|Radar|ReadPixels|Readback|TextureData)\w*|SimConnect_Weather\w*'
$symbols = foreach ($h in $headers) {
    $text = Get-Content -LiteralPath $h.FullName -Raw
    # Windows PowerShell returns $null for an empty file, even with -Raw.
    if ([string]::IsNullOrEmpty($text)) { continue }
    foreach ($m in [regex]::Matches([string]$text, "\b($pattern)\s*\(")) {
        $m.Groups[1].Value
    }
}
if ($symbols -notcontains 'fsMapViewCreate') { throw 'MapView API missing. Check installed SDK and headers.' }
$symbols | Sort-Object -Unique
Write-Host 'Header inventory only. Verify context, readback semantics and rights in SDK before testing a gauge.'

# Inspect only published EFB API definitions supplied with the SDK.
$efb = @(Get-ChildItem -LiteralPath $root -Recurse -File -Filter '*.ts' |
    Where-Object { $_.FullName -match 'efb[_-]?api' -and $_.FullName -notmatch 'node_modules' })
if (!$efb.Count) { Write-Warning 'No EFB API TypeScript files found under this SDK root.' }
else {
    Write-Host "Public EFB API files inspected: $($efb.Count)"
    $matchesFound = $efb | Select-String -Pattern 'Wxr|WeatherRadar|Precipitation|BingComponent|RadarImage|ReadPixels|Readback|TextureData'
    foreach ($hit in $matchesFound) {
        Write-Output ("{0}({1}) {2}" -f $hit.Filename,$hit.LineNumber,($hit.Line.Trim() -replace '^(.{180}).*','$1'))
    }
    if (!$matchesFound) { Write-Host 'No matching symbols. This does not exclude other SDKs or versions.' }
}
