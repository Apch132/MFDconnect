[CmdletBinding()]
param([string]$Bundle="$PSScriptRoot\..\..\artifacts\EfbBridge", [switch]$Probe)
$ErrorActionPreference='Stop'
$Bundle=(Resolve-Path -LiteralPath $Bundle).Path
& "$PSScriptRoot\Test-Package.ps1" -Bundle $Bundle
Push-Location "$PSScriptRoot\..\.."
try {
    & dotnet run --project tools/EfbProbe -c Release "-p:EfbBundle=$Bundle" -- --self-test
    if ($LASTEXITCODE) {throw 'Protocol test failed'}
    if ($Probe) {
        Write-Host 'Run with MSFS open and bridge installed. Stop this independent probe with Ctrl+C before starting an MFD session.'
        & dotnet run --project tools/EfbProbe -c Release "-p:EfbBundle=$Bundle" -- --live
        if ($LASTEXITCODE) {throw 'Probe failed'}
    } else {
        & dotnet run --project src/MFDConnect.Launcher -c Debug -p:Platform=x64 -r win-x64 "-p:EfbBundle=$Bundle"
        if ($LASTEXITCODE) {throw 'Launcher failed'}
    }
} finally {Pop-Location}
