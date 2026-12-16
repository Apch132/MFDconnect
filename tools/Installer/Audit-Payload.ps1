[CmdletBinding()]
param([Parameter(Mandatory)][string]$BuildDirectory,[switch]$StageNotices)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $BuildDirectory).Path
$stage=Join-Path $root 'payload'
$assetsPath=Join-Path $root 'build/obj/MFDConnect.Launcher/project.assets.json'
if (!(Test-Path -LiteralPath $stage -PathType Container) -or !(Test-Path -LiteralPath $assetsPath -PathType Leaf)) {throw 'Use an existing isolated InstallerPreview timestamp directory.'}
$out=Join-Path $root ('dependency-audit-'+[guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $out | Out-Null
$assets=Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json
function Safe-Child([string]$Base,[string]$Relative) {
    $baseFull=[IO.Path]::GetFullPath($Base).TrimEnd([char[]]@('\','/'))
    $p=[IO.Path]::GetFullPath((Join-Path $baseFull $Relative))
    if (!$p.StartsWith($baseFull+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) {throw "Invalid relative path: $Relative"}
    return $p
}
function Relative-Name([string]$Base,[string]$Full) { $Full.Substring($Base.Length+1).Replace('\','/') }
function Is-Notice([string]$Name) { $Name -match '(?i)^(licen[cs]e|copying|copyright|notice|third[-_. ]?party[-_. ]?(notices?|licen[cs]es?)|redist)([._ -].*)?$' }
function Describe-File($File,[string]$Base) {
    [pscustomobject]@{Path=Relative-Name $Base $File.FullName;Bytes=$File.Length;SHA256=(Get-FileHash -LiteralPath $File.FullName -Algorithm SHA256).Hash}
}
$staged=@(Get-ChildItem -LiteralPath $stage -Recurse -File -Force)
$binaryRows=@(foreach($f in $staged) {
    if($f.Extension -in '.dll','.exe','.winmd','.ocx','.sys','.wasm','.lib','.a','.pri') {Describe-File $f $stage}
})
$byName=@{}
foreach($row in $binaryRows) {
    $name=[IO.Path]::GetFileName($row.Path)
    if(!$byName.ContainsKey($name)) {$byName[$name]=@()}
    $byName[$name]+=$row
}
$matched=@{}
$depsPath=Join-Path $stage 'MFDConnect.Launcher.deps.json'
$deps=@()
if(Test-Path -LiteralPath $depsPath -PathType Leaf) {
    $data=Get-Content -LiteralPath $depsPath -Raw | ConvertFrom-Json
    $deps=@(foreach($lib in $data.libraries.PSObject.Properties){[pscustomobject]@{Name=$lib.Name;Type=$lib.Value.type}})
}
$runtimeNames=@{}
$libraryItems=@{}
foreach($item in $assets.libraries.PSObject.Properties | Where-Object {$_.Value.type -eq 'package'}) {
    $libraryItems[$item.Name]=[pscustomobject]@{Name=$item.Name;Value=$item.Value;RuntimePack=$false}
}
foreach($dep in $deps) {
    if($dep.Type -eq 'package'){$runtimeNames[$dep.Name]=$true}
    if($dep.Type -ne 'runtimepack'){continue}
    $name=$dep.Name -replace '^runtimepack\.',''
    $runtimeNames[$name]=$true
    if(!$libraryItems.ContainsKey($name)){
        $libraryItems[$name]=[pscustomobject]@{Name=$name;Value=[pscustomobject]@{path=$name.ToLowerInvariant();files=@()};RuntimePack=$true}
    }
}
$dotnet=Get-Command dotnet.exe -ErrorAction SilentlyContinue
$packRoots=@()
if($dotnet){$packRoots+=@(Join-Path (Split-Path -Parent $dotnet.Source) 'packs')}
if($env:DOTNET_ROOT){$packRoots+=@(Join-Path $env:DOTNET_ROOT 'packs')}
$packages=@(foreach($item in $libraryItems.Values | Sort-Object Name) {
    $lib=$item.Value
    $cache=$null
    foreach($folder in $assets.packageFolders.PSObject.Properties.Name) {
        $candidate=Safe-Child $folder $lib.path
        if(Test-Path -LiteralPath $candidate -PathType Container) {$cache=$candidate;break}
    }
    if(!$cache -and $item.RuntimePack){
        foreach($folder in $packRoots){
            $candidate=Safe-Child $folder $item.Name
            if(Test-Path -LiteralPath $candidate -PathType Container){$cache=$candidate;break}
        }
    }
    $licenseType=$null;$license=$null;$licenseUrl=$null;$copyright=$null
    $docs=@();$matches=@();$manifestStatus='Missing cache'
    if($cache) {
        $manifest=@(Get-ChildItem -LiteralPath $cache -File -Filter '*.nuspec')
        $manifestStatus=if($manifest.Count -eq 1){'Found'}else{'Missing or ambiguous nuspec'}
        if($manifest.Count -eq 1) {
            [xml]$xml=Get-Content -LiteralPath $manifest[0].FullName -Raw
            $meta=$xml.SelectSingleNode("//*[local-name()='metadata']")
            if($meta) {
                $node=$meta.SelectSingleNode("*[local-name()='license']")
                if($node){$licenseType=$node.GetAttribute('type');$license=$node.InnerText}
                $node=$meta.SelectSingleNode("*[local-name()='licenseUrl']");if($node){$licenseUrl=$node.InnerText}
                $node=$meta.SelectSingleNode("*[local-name()='copyright']");if($node){$copyright=$node.InnerText}
            }
        }
        $relativeFiles=@($lib.files | Where-Object {$_})
        if($item.RuntimePack){
            $relativeFiles=@(Get-ChildItem -LiteralPath $cache -Recurse -File -Force |
                Where-Object {!( $_.Attributes -band [IO.FileAttributes]::ReparsePoint)} |
                ForEach-Object {Relative-Name $cache $_.FullName})
        }
        if($licenseType -eq 'file' -and $license){$relativeFiles+=@($license)}
        foreach($relative in ($relativeFiles | Sort-Object -Unique)) {
            $name=[IO.Path]::GetFileName($relative)
            $notice=(Is-Notice $name) -or ($licenseType -eq 'file' -and $relative -eq $license)
            if(!$notice -and !$byName.ContainsKey($name)){continue}
            $path=Safe-Child $cache $relative
            if(!(Test-Path -LiteralPath $path -PathType Leaf)){continue}
            $f=Get-Item -LiteralPath $path
            if($f.Attributes -band [IO.FileAttributes]::ReparsePoint){continue}
            if($notice) {
                $d=Describe-File $f $cache
                # Audit evidence is outside the installer; do not automatically redistribute these files.
                $evidence=Safe-Child $out ('licenses/'+$lib.path+'/'+$relative)
                [void][IO.Directory]::CreateDirectory((Split-Path -Parent $evidence))
                Copy-Item -LiteralPath $f.FullName -Destination $evidence
                $docs+=@($d)
            }
            if($byName.ContainsKey($name)) {
                $candidates=@($byName[$name] | Where-Object {$_.Bytes -eq $f.Length})
                if($candidates.Count) {
                    $hash=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
                    foreach($row in $candidates | Where-Object {$_.SHA256 -eq $hash}) {
                        $matches+=@([pscustomobject]@{Payload=$row.Path;PackageFile=$relative;SHA256=$hash})
                        $matched[$row.Path]=$true
                    }
                }
            }
        }
    }
    [pscustomobject]@{Package=$item.Name;RuntimePack=$item.RuntimePack;RuntimeDependency=$runtimeNames.ContainsKey($item.Name);CacheFound=[bool]$cache;ManifestStatus=$manifestStatus;LicenseType=$licenseType;License=$license;LicenseUrl=$licenseUrl;Copyright=$copyright;NoticeFiles=@($docs);ExactBinaryMatches=@($matches)}
})
$unmatched=@($binaryRows | Where-Object {!$matched.ContainsKey($_.Path)})
$payloadNotices=@(foreach($f in $staged){if(Is-Notice $f.Name){Describe-File $f $stage}})
$projectOutputs=@($unmatched | Where-Object {
    $_.Path -match '^MFDConnect\.(Launcher|UI|Core|Shared|Hardware|Configuration|Integrations|Persistence|SimConnect)\.(dll|exe|pri)$'
})
$projectPaths=@($projectOutputs | ForEach-Object {$_.Path})
$efbVerified=@()
$efbPath=Join-Path $stage 'EfbBridge'
if(Test-Path -LiteralPath $efbPath -PathType Container){
    & (Join-Path $PSScriptRoot '../EfbBridge/Test-Package.ps1') -Bundle $efbPath -RequireCombined
    $info=Get-Content -LiteralPath (Join-Path $efbPath 'bridge.json') -Raw | ConvertFrom-Json
    $rel='modules/mfdconnect-efb.wasm'
    $expected='EfbBridge/'+$info.id+'/'+$rel
    $efbVerified=@($unmatched | Where-Object {$_.Path -ceq $expected -and $_.SHA256 -ceq $info.sha256.$rel})
    if($efbVerified.Count -ne 1){throw 'Expected exactly one validated EFB WASM in the binary inventory.'}
}
$efbPaths=@($efbVerified | ForEach-Object {$_.Path})
$unresolved=@($unmatched | Where-Object {$_.Path -notin $projectPaths -and $_.Path -notin $efbPaths})
$stagedLicenses=@()
if($StageNotices){
    $winui=@($packages | Where-Object {$_.Package -like 'Microsoft.WindowsAppSDK.WinUI/*'})
    if($winui.Count -ne 1 -or $winui[0].Package -match '/(2\.3\.2|2\.3\.0|2\.2\.1|2\.1\.0|2\.0\.12)$'){
        throw 'WinUI package missing or affected by redistribution license issue #6654.'
    }
    $winuiLicense=Join-Path $out ('licenses/'+$winui[0].Package.ToLowerInvariant()+'/'+$winui[0].License)
    if(!(Test-Path -LiteralPath $winuiLicense -PathType Leaf) -or (Select-String -LiteralPath $winuiLicense -Pattern 'ENGINEERING PREVIEW' -Quiet)){
        throw 'WinUI license missing or still an Engineering Preview license.'
    }
    $noticeRoot=Join-Path $stage 'MFDConnect-Notices/Dependencies'
    if(Test-Path -LiteralPath $noticeRoot){throw 'Dependency notice staging requires a fresh payload.'}
    [void][IO.Directory]::CreateDirectory($noticeRoot)
    foreach($pkg in $packages | Where-Object {$_.RuntimeDependency -or $_.ExactBinaryMatches.Count -gt 0}){
        $relative=$pkg.Package.ToLowerInvariant()
        $source=Safe-Child $out ('licenses/'+$relative)
        $destination=Safe-Child $noticeRoot $relative
        [void][IO.Directory]::CreateDirectory($destination)
        if(Test-Path -LiteralPath $source -PathType Container){
            Get-ChildItem -LiteralPath $source -Force | Copy-Item -Destination $destination -Recurse
        }
        if($pkg.LicenseType -eq 'expression' -and $pkg.License -eq 'MIT' -and !($pkg.NoticeFiles | Where-Object {$_.Path -match '(?i)(^|/)(licen[cs]e|copying)([._ -].*)?$'})){
            if(!$pkg.Copyright){throw "Missing MIT copyright for $($pkg.Package)"}
            $mit=@'
Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
'@
            ($pkg.Copyright+"`r`n`r`n"+$mit) | Set-Content -LiteralPath (Join-Path $destination 'LICENSE-MIT.txt') -Encoding UTF8
        }
        if(!$pkg.NoticeFiles.Count -and $pkg.License -ne 'MIT'){
            $matchedNames=@($pkg.ExactBinaryMatches | ForEach-Object {[IO.Path]::GetFileName($_.Payload)} | Sort-Object -Unique)
            if($pkg.Package -eq 'Microsoft.Windows.SDK.NET.Ref/10.0.26100.57' -and
               $matchedNames.Count -eq 2 -and 'Microsoft.Windows.SDK.NET.dll' -in $matchedNames -and 'WinRT.Runtime.dll' -in $matchedNames){
                @('Local package contains no license text. Both matched DLLs are named in the official Windows SDK REDIST list.',
                  'Original terms: https://learn.microsoft.com/en-us/legal/windows-sdk/license',
                  'REDIST list: https://learn.microsoft.com/en-us/legal/windows-sdk/redist',
                  'See also MICROSOFT-COMPONENT-TERMS.txt. This reference is not the original license text.') |
                    Set-Content -LiteralPath (Join-Path $destination 'REDIST-REFERENCE.txt') -Encoding UTF8
                Write-Host "SDK.NET.Ref: matched two reviewed REDIST DLLs; original terms linked."
            } else {Write-Warning "No local notice text for $($pkg.Package); review before release."}
        }
        @("Package: $($pkg.Package)","License: $($pkg.License)","License URL: $($pkg.LicenseUrl)","Copyright: $($pkg.Copyright)") | Set-Content -LiteralPath (Join-Path $destination 'PACKAGE.txt') -Encoding UTF8
    }
    $stagedLicenses=@(Get-ChildItem -LiteralPath $noticeRoot -Recurse -File | ForEach-Object {Describe-File $_ $stage})
}
$report=[ordered]@{
    LocalAuditOnly=$true;RedistributionCleared=$false
    PackageCount=$packages.Count;BinaryCount=$binaryRows.Count
    ExactMatchedBinaryCount=$matched.Count;UnmatchedBinaryCount=$unmatched.Count
    Packages=$packages;LauncherDeps=$deps;PayloadNotices=$payloadNotices;StagedDependencyNotices=$stagedLicenses;ProjectOutputCandidates=$projectOutputs;VerifiedEfbWasm=$efbVerified;UnresolvedBinaries=$unresolved;UnmatchedBinaries=$unmatched
    Limitations=@('Exact hash matches are evidence of byte identity, not a license grant.','Project output candidates are classified by known filenames; unresolved binary provenance and license texts must be reviewed before release.','Nuspec metadata and collected texts need human review; no automatic license approval. Validated EFB bundle integrity does not establish redistribution permission.')
}
$report | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $out 'dependency-audit.json') -Encoding UTF8
Write-Host "Resolved packages: $($packages.Count); exact binary matches: $($matched.Count)/$($binaryRows.Count)"
Write-Host "Local evidence: $out"
