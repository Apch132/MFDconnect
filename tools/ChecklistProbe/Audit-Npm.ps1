[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$Api,[Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
if(Test-Path -LiteralPath $Output){throw 'Use a fresh local audit directory.'}
New-Item -ItemType Directory -Path $Output | Out-Null
function Get-Package([string]$Directory,[string]$Label,[string]$Evidence) {
    $manifest=Join-Path $Directory 'package.json'
    if(!(Test-Path -LiteralPath $manifest -PathType Leaf)){return [pscustomobject]@{Location=$Label;Missing=$true}}
    $p=Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
    $docs=@(foreach($file in Get-ChildItem -LiteralPath $Directory -File -Force | Where-Object {$_.Name -match '(?i)^(licen[cs]e|copying|copyright|notice|third[-_. ]?party[-_. ]?notices?)([._ -].*)?$'}) {
        [void][IO.Directory]::CreateDirectory($Evidence)
        Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $Evidence $file.Name)
        [pscustomobject]@{Name=$file.Name;SHA256=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash}
    })
    [pscustomobject]@{Location=$Label;Name=$p.name;Version=$p.version;License=$p.license;ManifestSHA256=(Get-FileHash -LiteralPath $manifest -Algorithm SHA256).Hash;NoticeFiles=$docs}
}
$graphs=@(foreach($entry in @(@{Root=$App;Label='app'},@{Root=$Api;Label='efb_api'})) {
    $dir=(Resolve-Path -LiteralPath $entry.Root).Path
    $label=$entry.Label
    $lock=Join-Path $dir 'package-lock.json'
    $items=@(Get-Package $dir $label (Join-Path $Output "$label/root"))
    $lockHash=$null
    if(Test-Path -LiteralPath $lock -PathType Leaf) {
        $lockHash=(Get-FileHash -LiteralPath $lock -Algorithm SHA256).Hash
        # Windows PowerShell 5.1 cannot deserialize the empty root key in npm lockfiles.
        # Node is already required by the EFB builder. Convert the map to named rows first.
        $json = & node.exe (Join-Path $PSScriptRoot 'Read-Lock.mjs') $lock
        if ($LASTEXITCODE -ne 0) { throw "Cannot read npm lockfile: $lock" }
        $data = ($json -join "`n") | ConvertFrom-Json
        $index=0
        if($data.packages) {
            foreach($item in $data.packages) {
                $index++
                # Local links are recorded without following them; efb_api is audited separately.
                if($item.Link -or $item.Name -notmatch '^node_modules/') {
                    $items+=@([pscustomobject]@{Location=$item.Name;LinkOrExternal=$true})
                    continue
                }
                $path=[IO.Path]::GetFullPath((Join-Path $dir $item.Name))
                if(!$path.StartsWith($dir+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected dependency path'}
                if((Test-Path -LiteralPath $path -PathType Container) -and ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
                    $items+=@([pscustomobject]@{Location=$item.Name;LinkOrExternal=$true})
                    continue
                }
                $items+=@(Get-Package $path $item.Name (Join-Path $Output "$label/$index"))
            }
        }
    }
    [pscustomobject]@{Component=$label;LockSHA256=$lockHash;Packages=$items}
})
[ordered]@{LocalAuditOnly=$true;RedistributionCleared=$false;Graphs=$graphs;Limitations='Installed package inventory from lockfile; not a precise bundle SBOM. Local linked API is reviewed separately. Missing notices or packages require review.'} | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $Output 'npm-dependency-audit.json') -Encoding UTF8
Write-Host "Local npm evidence: $Output"
