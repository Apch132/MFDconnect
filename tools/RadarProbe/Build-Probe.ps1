[CmdletBinding()]
param([Parameter(Mandatory)][string]$Sdk)
$ErrorActionPreference = 'Stop'
$root = Join-Path (Resolve-Path -LiteralPath $Sdk).Path 'Samples\DevmodeProjects\EFB'
$entry = 'PackageSources\TemplateApp\src\TemplateApp.tsx'
if (!(Test-Path -LiteralPath (Join-Path $root $entry) -PathType Leaf)) {
    throw 'Missing SDK EFB TemplateApp.tsx. Check SDK root. Nothing copied.'
}
$dest = Join-Path ([IO.Path]::GetTempPath()) ('MFD-WXR-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dest -ErrorAction Stop | Out-Null
Write-Host "Isolated DevMode workspace: $dest"
# Do not follow junctions or reuse generated packages, local dependencies or compiled output.
& robocopy.exe $root $dest /E /XJ /R:0 /W:0 /NFL /NDL /NJH /NJS /XD node_modules Packages _PackageInt .git
if ($LASTEXITCODE -ge 8) { throw "Sample copy failed ($LASTEXITCODE)" }
$app = Join-Path $dest 'PackageSources\TemplateApp'
$api = @(Get-ChildItem -LiteralPath $dest -Recurse -Directory -Filter 'efb_api' |
    Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'package.json') })
if ($api.Count -ne 1) { throw 'Expected one efb_api directory with package.json in SDK sample.' }
$target = Join-Path $dest $entry
$original = Get-Content -LiteralPath $target -Raw
$probe = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Probe.ts') -Raw
# Keep the sample's EFB module specifier if it uses an SDK-local alias.
$match = [regex]::Match($original, 'import\s*\{[^}]*\bApp\b[^}]*\}\s*from\s*["'']([^"'']+)["'']')
if ($match.Success -and $match.Groups[1].Value -match 'efb') {
    $probe = $probe.Replace('@microsoft/msfs-efb-api', $match.Groups[1].Value)
}
if ($original.Contains('TemplateApp.scss')) { $probe = "import './TemplateApp.scss';" + [Environment]::NewLine + $probe }
# The stock EFB template does not necessarily include simulator-global typings.
# Explicitly include ambient declarations not reached by the package entry point.
# All references precede imports and are relative to src/TemplateApp.tsx.
$references = @(
    '/// <reference types="@microsoft/msfs-types" />'
    '/// <reference path="../node_modules/@microsoft/msfs-types/js/netbingmap.d.ts" />'
    '/// <reference path="../node_modules/@microsoft/msfs-types/js/types.d.ts" />'
)
$probe = ($references -join [Environment]::NewLine) + [Environment]::NewLine + $probe
[IO.File]::WriteAllText($target, $probe)
foreach ($dir in @($api[0].FullName, $app)) {
    Push-Location -LiteralPath $dir
    try {
        & npm.cmd install --no-audit --no-fund
        if ($LASTEXITCODE) { throw "npm install failed in $dir" }
        if ($dir -eq $app) {
            # Same simulator type declarations used in the strict standalone probe test.
            # Install only in this isolated sample copy; no runtime JS shim or global stubs.
            & npm.cmd install --save-dev --save-exact @microsoft/msfs-types@1.14.6 --no-audit --no-fund
            if ($LASTEXITCODE) { throw 'Simulator type declarations installation failed.' }
            foreach ($declaration in @('js/netbingmap.d.ts', 'js/types.d.ts')) {
                $declarationPath = Join-Path (Join-Path $app 'node_modules/@microsoft/msfs-types') $declaration
                if (!(Test-Path -LiteralPath $declarationPath -PathType Leaf)) {
                    throw "Missing simulator declaration: $declaration"
                }
            }
            & npm.cmd run build
            if ($LASTEXITCODE) { throw 'EFB sample build failed.' }
        }
    } finally { Pop-Location }
}
$js = @(Get-ChildItem -LiteralPath (Join-Path $app 'dist') -Recurse -Filter '*.js' |
    Where-Object { Select-String -LiteralPath $_.FullName -Pattern 'MFDConnect-WXR-Isolated-Probe' -SimpleMatch -Quiet })
if (!$js.Count) { throw 'Probe marker missing from dist. Do not mount.' }
$project = @(Get-ChildItem -LiteralPath $dest -Recurse -File -Filter 'EFBTemplateAppProject.xml')
if ($project.Count -ne 1) { throw 'Locate the template XML manually in the isolated copy.' }
Write-Host 'Open only this XML in DevMode, build and mount the copied sample. No Community installation.'
Write-Output $project[0].FullName
