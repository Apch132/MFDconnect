[CmdletBinding()]
param(
    [ValidateRange(1,200000)][int[]]$Radii = @(5000,20000,50000,100000,20000),
    [ValidateRange(5,600)][int]$Seconds = 60,
    [ValidateSet(2,3)][int]$ObjectType = 2,
    [switch]$AiState,
    [switch]$PrivatePositions
)
$ErrorActionPreference = 'Stop'
$dll = Join-Path $PSScriptRoot 'bin/Release/net10.0/TrafficProbe.dll'
if (!(Test-Path -LiteralPath $dll)) { throw 'Build TrafficProbe (Release) first.' }
$root = Join-Path $env:TEMP ('MFD-TFC-' + [guid]::NewGuid().ToString('N'))
$share = Join-Path $root 'share'
$null = New-Item -ItemType Directory -Path $share -Force
Write-Host "Summary files: $share"
if ($PrivatePositions) { Write-Warning 'Precise positions are saved outside share. Keep them local.' }
$index = 0
foreach ($radius in $Radii) {
    $index++
    $name = '{0:D2}-{1}m' -f $index,$radius
    $summary = Join-Path $share "$name.jsonl"
    $options = @("$radius","$Seconds",'600',"$ObjectType",'--summary',$summary)
    if ($AiState) { $options += '--ai-state' }
    if ($PrivatePositions) { $options += @('--private',(Join-Path $root "$name.private.jsonl")) }
    Write-Host "Run $index - $radius m - $Seconds s"
    $run = & dotnet $dll @options | Select-Object -Last 1
    $rc = $LASTEXITCODE
    if ($rc -eq 2 -or !(Test-Path -LiteralPath $summary)) { throw "Probe could not start ($rc)." }
    $rows = @(Get-Content -LiteralPath $summary | ForEach-Object { ConvertFrom-Json -InputObject $_ })
    $eligible = @($rows | Where-Object { $_.RangeEligible })
    $maxRaw = ($eligible | ForEach-Object { $_.Received.MaxM } | Where-Object { $null -ne $_ } | Measure-Object -Maximum).Maximum
    $maxPub = ($eligible | ForEach-Object { $_.PublishedDistances.MaxM } | Where-Object { $null -ne $_ } | Measure-Object -Maximum).Maximum
    $descriptive = ($rows | ForEach-Object { $_.UsableDistances.MaxM } | Where-Object { $null -ne $_ } | Measure-Object -Maximum).Maximum
    $rejected = ($rows | ForEach-Object { $_.RejectedDistances.MaxM } | Where-Object { $null -ne $_ } | Measure-Object -Maximum).Maximum
    $result = [pscustomobject]@{
        Run=$index; RadiusM=$radius; Type=$ObjectType; Seconds=$Seconds; AiState=[bool]$AiState
        ExitCode=$rc; Cycles=$rows.Count; Eligible=$eligible.Count; MaxReceivedM=$maxRaw; MaxPublishedM=$maxPub
        DescriptiveMaxUsableM=$descriptive; DescriptiveMaxRejectedM=$rejected
        RemoteZeroObservations=($rows | Measure-Object -Property RemoteZeroPairs -Sum).Sum
        Session=if ("$run" -match '^cycles=[0-9]+ ') { "$run" } else { 'no summary' }
    }
    $result | Export-Csv -LiteralPath (Join-Path $share 'runs.csv') -Append -NoTypeInformation
    $result
    if ($rows.Count -eq 0 -or "$run" -match 'disconnected=True') { throw 'No surveys or connection lost. Check MSFS and SimConnect.dll.' }
    if ($rc -ne 0) { Write-Warning 'Indeterminate or incomplete result. Review this run before drawing conclusions.' }
}
Write-Host "Only share this folder: $share"
