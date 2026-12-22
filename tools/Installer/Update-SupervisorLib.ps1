function ConvertTo-MfdVersion([string]$Text) {
    if ([string]::IsNullOrWhiteSpace($Text)) { return $null }
    $value = $Text.Trim()
    if ($value.StartsWith('v') -or $value.StartsWith('V')) { $value = $value.Substring(1) }
    $plus = $value.IndexOf('+')
    if ($plus -ge 0) { $value = $value.Substring(0, $plus) }
    $dash = $value.IndexOf('-')
    if ($dash -ge 0) { $value = $value.Substring(0, $dash) }
    if ([string]::IsNullOrWhiteSpace($value)) { return $null }
    $parts = $value.Split('.')
    if ($parts.Length -lt 2 -or $parts.Length -gt 4) { return $null }
    $numbers = @(0, 0, 0, 0)
    for ($i = 0; $i -lt $parts.Length; $i++) {
        $part = $parts[$i]
        if ($part.Length -eq 0) { return $null }
        if ($part.Length -gt 1 -and $part.StartsWith('0')) { return $null }
        if ($part -notmatch '^[0-9]+$') { return $null }
        $parsed = 0
        if (-not [int]::TryParse($part, [ref]$parsed)) { return $null }
        $numbers[$i] = $parsed
    }
    return ,$numbers
}

function Test-MfdVersionEqual([string]$Left, [string]$Right) {
    $a = ConvertTo-MfdVersion $Left
    $b = ConvertTo-MfdVersion $Right
    if ($null -eq $a -or $null -eq $b) { return $false }
    for ($i = 0; $i -lt 4; $i++) {
        if ($a[$i] -ne $b[$i]) { return $false }
    }
    return $true
}

function Get-MfdNsisOutcome([int]$Code) {
    if ($Code -eq 0) { return 'Succeeded' }
    if ($Code -eq 3010) { return 'RestartRequired' }
    if ($Code -eq 1) { return 'InstallerFailed' }
    return 'InstallerFailed'
}

# Exclusive file handle: released by Windows when the owner exits or is killed.
function Open-MfdExclusiveLock([string]$Path, [int]$WaitSeconds) {
    $deadline = (Get-Date).AddSeconds($WaitSeconds)
    while ($true) {
        try {
            return [IO.File]::Open($Path, [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
        }
        catch [IO.IOException], [UnauthorizedAccessException] {
            if ((Get-Date) -ge $deadline) { return $null }
            Start-Sleep -Milliseconds 100
        }
    }
}

function Write-MfdAtomicText([string]$Path, [string]$Text) {
    $temp = "$Path.$([guid]::NewGuid().ToString('N')).tmp"
    $bytes = (New-Object Text.UTF8Encoding($false)).GetBytes($Text)
    try {
        $out = New-Object IO.FileStream($temp, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
        try { $out.Write($bytes, 0, $bytes.Length); $out.Flush($true) } finally { $out.Dispose() }
        Complete-MfdAtomicWrite $temp $Path
    }
    finally {
        if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue }
    }
}

function Complete-MfdAtomicWrite([string]$Temp, [string]$Path) {
    for ($attempt = 1; ; $attempt++) {
        try {
            if (Test-Path -LiteralPath $Path) { [IO.File]::Replace($Temp, $Path, [NullString]::Value) }
            else { [IO.File]::Move($Temp, $Path) }
            return
        }
        catch [IO.IOException], [UnauthorizedAccessException] {
            if ($attempt -ge 20) { throw }
            Start-Sleep -Milliseconds 50
        }
    }
}

# Hashes through the handle the caller keeps open, so the verified bytes cannot be replaced.
function Test-MfdStreamHash([IO.Stream]$Stream, [string]$Expected) {
    $Stream.Position = 0
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $actual = [BitConverter]::ToString($sha.ComputeHash($Stream)).Replace('-', '') }
    finally { $sha.Dispose() }
    return $actual.Equals($Expected, [StringComparison]::OrdinalIgnoreCase)
}

function Test-MfdAuthorization([string]$Path, [string]$AttemptId) {
    try {
        $value = Get-Content -LiteralPath $Path -Raw -ErrorAction Stop | ConvertFrom-Json
        $expires = [DateTimeOffset]::Parse([string]$value.ExpiresUtc, [Globalization.CultureInfo]::InvariantCulture)
        return ([string]$value.AttemptId -ceq $AttemptId) -and ($expires -gt [DateTimeOffset]::UtcNow)
    }
    catch { return $false }
}

# A rename is atomic: either this claim or the Launcher's revocation (a delete) wins.
function Request-MfdAuthorizationClaim([string]$Authorization, [string]$Claimed) {
    try { [IO.File]::Move($Authorization, $Claimed); return $true }
    catch [IO.IOException], [UnauthorizedAccessException] { return $false }
}

# NSIS holds this mutex for its lifetime; it must never be held here, or setup would refuse to start.
function Test-MfdSetupRunning {
    $mutex = $null
    try {
        if ([Threading.Mutex]::TryOpenExisting('Local\MFDConnectSetup-2C9BC33F', [ref]$mutex)) {
            $mutex.Dispose()
            return $true
        }
        return $false
    }
    catch [UnauthorizedAccessException] { return $true }
}
