[CmdletBinding()]
param(
    [Parameter(Mandatory)][int]$LauncherPid,
    [Parameter(Mandatory)][string]$Installer,
    [Parameter(Mandatory)][string]$ExpectedSha256,
    [Parameter(Mandatory)][string]$ExpectedVersion,
    [Parameter(Mandatory)][string]$LauncherPath,
    [Parameter(Mandatory)][string]$ResultPath,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{32}$')][string]$AttemptId,
    [string]$InstallRoot = (Join-Path $env:LOCALAPPDATA 'Programs\MFDConnect'),
    [ValidateRange(1, 3600)][int]$CloseTimeoutSeconds = 180,
    [ValidateRange(1, 7200)][int]$SetupTimeoutSeconds = 1800,
    [switch]$Silent
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$lib = Join-Path $PSScriptRoot 'Update-SupervisorLib.ps1'
if (!(Test-Path -LiteralPath $lib -PathType Leaf)) {
    throw 'Update supervisor library is missing.'
}
. $lib

# Exit codes: 0 installed, 2 Launcher did not close, 3 integrity, 4 version, 5 setup still running,
# 6 another supervisor owns the lock, 7 cancelled or not authorized, 8 another setup is running.
$work = Split-Path -Parent $ResultPath
$attempts = Join-Path $work 'attempts'
$blockPath = Join-Path $work 'auto-install-block.json'
$readyPath = Join-Path $attempts "$AttemptId.ready"
$authorizationPath = Join-Path $attempts "$AttemptId.authorize"
$claimedPath = Join-Path $attempts "$AttemptId.claimed"
$cancelPath = Join-Path $attempts "$AttemptId.cancel"

function Write-Result([string]$Status, [string]$Detail, [int]$Code, [string]$InstalledVersion = '') {
    $payload = [ordered]@{
        Status = $Status
        Detail = $Detail
        ExitCode = $Code
        ExpectedVersion = $ExpectedVersion
        InstalledVersion = $InstalledVersion
        AttemptId = $AttemptId
        FinishedUtc = [DateTime]::UtcNow.ToString('o')
    }
    Write-MfdAtomicText $ResultPath ($payload | ConvertTo-Json)
    if ($Status -eq 'Succeeded') {
        if (Test-Path -LiteralPath $blockPath) { Remove-Item -LiteralPath $blockPath -Force }
    }
    elseif ($Status -ne 'Pending' -and $Status -ne 'Cancelled') {
        $block = [ordered]@{
            Version = $ExpectedVersion
            Status = $Status
            BlockedUtc = [DateTime]::UtcNow.ToString('o')
        }
        Write-MfdAtomicText $blockPath ($block | ConvertTo-Json)
    }
}

function Test-LauncherRunning {
    return @(Get-Process -Name 'MFDConnect.Launcher' -ErrorAction SilentlyContinue).Count -gt 0
}

function Start-PreviousLauncher {
    try {
        if (Test-LauncherRunning) { return }
        if (Test-Path -LiteralPath $LauncherPath) { Start-Process -FilePath $LauncherPath | Out-Null }
    }
    catch { Write-Output "MFDConnect could not be relaunched: $($_.Exception.Message)" }
}

New-Item -ItemType Directory -Force -Path $attempts | Out-Null

# A supervisor that does not own the lock writes nothing: the result belongs to the owner.
$lock = Open-MfdExclusiveLock (Join-Path $work 'supervisor.lock') 2
if ($null -eq $lock) { exit 6 }

$authorized = $false
$completed = $false
$installerStream = $null
try {
    Get-ChildItem -LiteralPath $attempts -File | Where-Object { $_.BaseName -ne $AttemptId } |
        Remove-Item -Force -ErrorAction SilentlyContinue
    Write-Result 'Pending' 'Update supervisor is waiting for MFDConnect to close.' 0

    $launcher = Get-Process -Id $LauncherPid -ErrorAction SilentlyContinue
    if ($null -eq $launcher) {
        Write-Result 'Cancelled' 'MFDConnect closed before installation was authorized. Setup was not started.' 7
        exit 7
    }
    $null = $launcher.Handle

    $installerStream = [IO.File]::Open($Installer, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read)
    if (-not (Test-MfdStreamHash $installerStream $ExpectedSha256)) {
        Write-Result 'IntegrityFailed' 'Installer hash changed before launch.' 3
        exit 3
    }

    Write-MfdAtomicText $readyPath ([string]$PID)
    $deadline = (Get-Date).AddSeconds($CloseTimeoutSeconds)
    while ($true) {
        if (Test-Path -LiteralPath $cancelPath) {
            Write-Result 'Cancelled' 'Installation was cancelled before MFDConnect closed. Setup was not started.' 7
            exit 7
        }
        $launcher.Refresh()
        if ($launcher.HasExited -and -not (Test-LauncherRunning)) { break }
        if ((Get-Date) -ge $deadline) {
            Write-Result 'CloseFailed' 'MFDConnect did not close. Setup was not started.' 2
            exit 2
        }
        Start-Sleep -Milliseconds 200
    }

    # The Launcher disappearing is not consent: it must have written this attempt's authorization.
    if ((Test-Path -LiteralPath $cancelPath) -or -not (Test-MfdAuthorization $authorizationPath $AttemptId)) {
        Write-Result 'Cancelled' 'MFDConnect closed without authorizing installation. Setup was not started.' 7
        exit 7
    }
    $authorized = $true

    $prereq = Join-Path $PSScriptRoot 'Prerequisites.ps1'
    if ($Silent -and (Test-Path -LiteralPath $prereq)) {
        $check = Start-Process -FilePath "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe" -ArgumentList @(
            '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', "`"$prereq`"", '-Mode', 'Check'
        ) -Wait -PassThru -WindowStyle Hidden
        if ($check.ExitCode -ne 0) {
            Write-Result 'NeedsUser' 'Microsoft prerequisites need an interactive setup. Windows approval was not bypassed.' $check.ExitCode
            Start-PreviousLauncher
            exit $check.ExitCode
        }
    }

    if (Test-MfdSetupRunning) {
        Write-Result 'NeedsUser' 'Another MFDConnect setup is running. Setup was not started.' 8
        Start-PreviousLauncher
        exit 8
    }
    if (-not (Test-MfdStreamHash $installerStream $ExpectedSha256)) {
        Write-Result 'IntegrityFailed' 'Installer hash changed immediately before launch.' 3
        Start-PreviousLauncher
        exit 3
    }
    if (Test-LauncherRunning) {
        Write-Result 'Cancelled' 'MFDConnect was opened again. Setup was not started.' 7
        exit 7
    }
    if (-not (Request-MfdAuthorizationClaim $authorizationPath $claimedPath)) {
        Write-Result 'Cancelled' 'Installation authorization was withdrawn. Setup was not started.' 7
        exit 7
    }

    $start = @{ FilePath = $Installer; PassThru = $true }
    if ($Silent) { $start.ArgumentList = '/S' }
    $setup = Start-Process @start
    $setupDeadline = (Get-Date).AddSeconds($SetupTimeoutSeconds)
    while (-not $setup.HasExited -and (Get-Date) -lt $setupDeadline) {
        Start-Sleep -Milliseconds 500
        $setup.Refresh()
    }
    if (-not $setup.HasExited) {
        Write-Result 'NeedsUser' 'Setup is still running. MFDConnect was not relaunched while the installer is open.' 5
        exit 5
    }
    $code = $setup.ExitCode
    $outcome = Get-MfdNsisOutcome $code

    if ($outcome -eq 'RestartRequired') {
        Write-Result 'RestartRequired' 'Windows must be restarted before setup can continue. Application files were not treated as updated.' 3010
        exit 3010
    }
    if ($code -ne 0) {
        Write-Result 'InstallerFailed' "Setup exited with code $code." $code
        Start-PreviousLauncher
        exit $code
    }

    $installed = Join-Path $InstallRoot 'MFDConnect.Launcher.exe'
    if (!(Test-Path -LiteralPath $installed)) {
        Write-Result 'VersionMismatch' 'Setup finished but the Launcher executable is missing.' 4
        Start-PreviousLauncher
        exit 4
    }
    $version = [Diagnostics.FileVersionInfo]::GetVersionInfo($installed).ProductVersion
    if (-not (Test-MfdVersionEqual $version $ExpectedVersion)) {
        Write-Result 'VersionMismatch' "Installed version '$version' does not match $ExpectedVersion." 4 $version
        Start-PreviousLauncher
        exit 4
    }

    Write-Result 'Succeeded' "MFDConnect $ExpectedVersion is installed." 0 $version
    $completed = $true
    try { if (-not (Test-LauncherRunning)) { Start-Process -FilePath $installed | Out-Null } }
    catch { Write-Output "MFDConnect could not be relaunched: $($_.Exception.Message)" }
    exit 0
}
catch {
    if (-not $completed) {
        Write-Result 'SupervisorFailed' $_.Exception.Message 1
        if ($authorized) { Start-PreviousLauncher }
    }
    exit 1
}
finally {
    if ($null -ne $installerStream) { $installerStream.Dispose() }
    foreach ($path in $readyPath, $authorizationPath, $claimedPath, $cancelPath) {
        Remove-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
    }
    $lock.Dispose()
}
