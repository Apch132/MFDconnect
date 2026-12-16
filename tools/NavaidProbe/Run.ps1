param([Parameter(Mandatory)][string]$Sdk,[ValidateRange(10,300)][int]$Seconds=90,[switch]$Extended)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $Sdk 'SimConnect SDK')).Path
$dll=Get-ChildItem -LiteralPath $root -Filter SimConnect.dll -File -Recurse | Where-Object { $_.Directory.Name -in "lib","x64" } | Select-Object -First 1 -ExpandProperty FullName
if (!$dll) { throw "Native SimConnect.dll missing in SDK lib or x64" }
$dir=Join-Path ([IO.Path]::GetTempPath()) ("MFD-NAV-"+[guid]::NewGuid())
New-Item -ItemType Directory -Path $dir | Out-Null
Push-Location $dir
try {
    Get-FileHash "$root\include\SimConnect.h",$dll | Format-Table -AutoSize
    & cl.exe /nologo /EHsc /std:c++17 "/I$root\include" "$PSScriptRoot\abi.cpp" /Fe:abi.exe
    if ($LASTEXITCODE) { throw 'SDK x64 header check failed. Stop here.' }
    $layout = & .\abi.exe
    if ($LASTEXITCODE -or !$layout) { throw 'Missing layout' }
    Write-Host "SDK layout $layout"
    Set-Content -Path layout.txt -Value $layout -Encoding ascii
    & dotnet build "$PSScriptRoot\NavaidProbe.csproj" -c Release -o "$dir\bin"
    if ($LASTEXITCODE) { throw 'Build failed' }
    $probeArgs = @("$dir\layout.txt", $dll, "$Seconds")
    if ($Extended) { $probeArgs += '--extended' }
    & dotnet "$dir\bin\NavaidProbe.dll" @probeArgs
    $code=$LASTEXITCODE
} finally {
    Pop-Location
    Remove-Item -LiteralPath $dir -Recurse -Force
}
exit $code
