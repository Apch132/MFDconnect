# Download the pinned GPL-3.0 artwork as a separate optional data pack.
# Run from any directory; no code or profile modifications. Requires network only at installation.
$ErrorActionPreference = 'Stop'
$revision = '0743718760c42a5e91801adc053b5b828a434a5e'
$root = Join-Path $PSScriptRoot '..\src\MFDConnect.UI\Assets\Map'
$target = Join-Path $root 'aircraft-pack'
$temp = Join-Path ([System.IO.Path]::GetTempPath()) ('mfd-aircraft-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    $zip = Join-Path $temp 'source.zip'
    Invoke-WebRequest -UseBasicParsing -Uri "https://github.com/RexKramer1/AircraftShapesSVG/archive/$revision.zip" -OutFile $zip
    Expand-Archive -LiteralPath $zip -DestinationPath $temp
    $source = Join-Path $temp "AircraftShapesSVG-$revision"
    $shapes = Join-Path $source 'Shapes SVG'
    if (!(Test-Path -LiteralPath (Join-Path $source 'LICENSE')) -or !(Test-Path -LiteralPath $shapes)) { throw 'Unexpected upstream archive' }
    $stage = Join-Path $temp 'pack'
    New-Item -ItemType Directory -Path $stage | Out-Null
    Copy-Item -LiteralPath (Join-Path $source 'LICENSE'), (Join-Path $source 'README.md'), $shapes -Destination $stage -Recurse
    $entries = [ordered]@{}
    Get-ChildItem -LiteralPath $shapes -Filter '*.svg' -File | Sort-Object Name | ForEach-Object {
        $entries[$_.BaseName] = 'data:image/svg+xml;base64,' + [Convert]::ToBase64String([IO.File]::ReadAllBytes($_.FullName))
    }
    if ($entries.Count -lt 100 -or !$entries.Contains('RFAL')) { throw 'Unexpected aircraft catalogue' }
    $json = ConvertTo-Json -InputObject $entries -Depth 3 -Compress
    [IO.File]::WriteAllText((Join-Path $stage 'pack.js'), "window.MfdAircraftPack = $json;", [Text.UTF8Encoding]::new($false))
    [IO.File]::WriteAllText((Join-Path $stage 'SOURCE.txt'), "AircraftShapesSVG by RexKramer1; GPL-3.0; https://github.com/RexKramer1/AircraftShapesSVG/tree/$revision`r`nOriginal SVGs and license included; pack.js is a base64 encoding of the originals.", [Text.UTF8Encoding]::new($false))
    if (Test-Path -LiteralPath $target) {
        throw "Pack already installed at $target. Move that directory aside before reinstalling."
    }
    Move-Item -LiteralPath $stage -Destination $target
    Write-Host "Installed $($entries.Count) aircraft shapes in $target"
} finally {
    Remove-Item -LiteralPath $temp -Recurse -Force
}
