[CmdletBinding()]
param([Parameter(Mandatory)][string]$Sdk,[switch]$Runtime)
$ErrorActionPreference = 'Stop'
$root = Join-Path (Resolve-Path -LiteralPath $Sdk).Path 'Samples\DevmodeProjects\EFB'
$entry = 'PackageSources\TemplateApp\src\TemplateApp.tsx'
if (!(Test-Path -LiteralPath (Join-Path $root $entry) -PathType Leaf)) {
    throw 'Missing SDK EFB TemplateApp.tsx. Check SDK root. Nothing copied.'
}
$dest = Join-Path ([IO.Path]::GetTempPath()) ('MFD-CHK-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dest -ErrorAction Stop | Out-Null
Write-Host "Isolated DevMode workspace: $dest"
# Do not follow junctions or reuse generated packages or local node_modules.
# Only exclude the application's old dist, not the SDK API's shipped dist.
# The local @efb/efb-api package may expose its prebuilt entry point there.
$appDist = Join-Path $root 'PackageSources\TemplateApp\dist'
& robocopy.exe $root $dest /E /XJ /R:0 /W:0 /NFL /NDL /NJH /NJS /XD node_modules Packages _PackageInt .git $appDist
if ($LASTEXITCODE -ge 8) { throw "Sample copy failed ($LASTEXITCODE)" }
$app = Join-Path $dest 'PackageSources\TemplateApp'
$api = @(Get-ChildItem -LiteralPath $dest -Recurse -Directory -Filter 'efb_api' |
    Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'package.json') })
if ($api.Count -ne 1) { throw 'Expected one efb_api directory with package.json in SDK sample.' }
$target = Join-Path $dest $entry
$original = Get-Content -LiteralPath $target -Raw
$source = if ($Runtime) { 'Runtime.ts' } else { 'Probe.ts' }
$marker = if ($Runtime) { 'MFDConnect-CHK-Runtime' } else { 'MFDConnect-CHK-Isolated-Probe' }
$probe = Get-Content -LiteralPath (Join-Path $PSScriptRoot $source) -Raw
# Keep the sample's EFB module specifier if it uses an SDK-local alias.
$match = [regex]::Match($original, 'import\s*\{[^}]*\bApp\b[^}]*\}\s*from\s*["'']([^"'']+)["'']')
if ($match.Success -and $match.Groups[1].Value -match 'efb') {
    $probe = $probe.Replace('@microsoft/msfs-efb-api', $match.Groups[1].Value)
}
if ($Runtime) {
    # Runtime uses only project-owned application sources and styles. The copied
    # SDK project remains an isolated local build scaffold and supplies the API.
    # Retain declaration-only files for type checking; never compile sample app code.
    $srcDir = Split-Path -Parent $target
    Get-ChildItem -LiteralPath $srcDir -Recurse -File -Force |
        Where-Object { $_.Name -notlike '*.d.ts' -and $_.Name -notlike '*.d.mts' } |
        Remove-Item -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Runtime.scss') -Destination (Join-Path $srcDir 'TemplateApp.scss')
    $probe = "import './TemplateApp.scss';" + [Environment]::NewLine + $probe
} elseif ($original.Contains('TemplateApp.scss')) {
    # The diagnostic-only probe may retain the SDK sample stylesheet.
    $probe = "import './TemplateApp.scss';" + [Environment]::NewLine + $probe
}
[IO.File]::WriteAllText($target, $probe)
foreach ($file in @('Capture.mjs','Capture.d.mts','Transport.mjs','Transport.d.mts')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination (Join-Path (Split-Path -Parent $target) $file)
}
foreach ($dir in @($api[0].FullName, $app)) {
    Push-Location -LiteralPath $dir
    try {
        & npm.cmd install --no-audit --no-fund
        if ($LASTEXITCODE) { throw "npm install failed in $dir" }
        if ($dir -eq $app) {
            & npm.cmd run build
            if ($LASTEXITCODE) { throw 'EFB sample build failed.' }
        }
    } finally { Pop-Location }
}
$js = @(Get-ChildItem -LiteralPath (Join-Path $app 'dist') -Recurse -Filter '*.js' |
    Where-Object { Select-String -LiteralPath $_.FullName -Pattern $marker -SimpleMatch -Quiet })
if (!$js.Count) { throw 'Probe marker missing from dist. Do not mount.' }
if ($Runtime) {
    $css = @(Get-ChildItem -LiteralPath (Join-Path $app 'dist') -Recurse -File -Filter '*.css' |
        Where-Object { Select-String -LiteralPath $_.FullName -Pattern '--mfdconnect-chk-styles' -SimpleMatch -Quiet })
    if ($css.Count -ne 1) { throw 'Expected one stylesheet built from the project-owned CHK styles.' }
    # Local provenance, not a redistribution permission or part of Community.
    $inputs = @('Runtime.ts','Runtime.scss','Transport.mjs','Transport.d.mts','Capture.mjs','Capture.d.mts')
    $report = [ordered]@{
        LocalDevelopmentOnly = $true
        ApplicationSources = 'MFDConnect'
        Scaffold = 'Local MSFS SDK EFB template and API'
        RedistributionCleared = $false
        Inputs = @(foreach ($name in $inputs) {
            @{ Name = $name; SHA256 = (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $name) -Algorithm SHA256).Hash }
        })
        Outputs = @(foreach ($file in @($js) + @($css)) {
            @{ Name = $file.Name; SHA256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash }
        })
        PackageManifests = @(foreach ($dir in @($api[0].FullName, $app)) {
            foreach ($name in @('package.json','package-lock.json')) {
                $file = Join-Path $dir $name
                if (Test-Path -LiteralPath $file -PathType Leaf) {
                    @{ Component = (Split-Path -Leaf $dir); Name = $name; SHA256 = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash }
                }
            }
        })
    }
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $dest 'runtime-provenance.json') -Encoding UTF8
    Write-Host "Runtime provenance (local only): $(Join-Path $dest 'runtime-provenance.json')"
    & (Join-Path $PSScriptRoot 'Audit-Npm.ps1') -App $app -Api $api[0].FullName -Output (Join-Path $dest 'dependency-audit')
}
$project = @(Get-ChildItem -LiteralPath $dest -Recurse -File -Filter 'EFBTemplateAppProject.xml')
if ($project.Count -ne 1) { throw 'Locate the template XML manually in the isolated copy.' }
Write-Host 'Open only this XML in DevMode, build and mount the copied sample. No Community installation.'
Write-Output $project[0].FullName
