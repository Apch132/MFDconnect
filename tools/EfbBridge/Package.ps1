[CmdletBinding()]
param([Parameter(Mandatory)][string]$Work,[Parameter(Mandatory)][string]$Output,
      [Parameter(Mandatory)][string]$Template,[string]$Version='1.0.0')
$ErrorActionPreference='Stop'
$id='apch132-mfdconnect-efb-bridge'
if ($Version -notmatch '^\d+\.\d+\.\d+$') {throw 'Use major.minor.patch'}
$Output=[IO.Path]::GetFullPath($Output)
if ((Test-Path -LiteralPath $Output) -or $Output -match '(?i)[\\/](Community(2024)?|MSFS 2024 SDK)([\\/]|$)') {throw 'Output must be new and outside Community and SDK'}
if (!(Test-Path -LiteralPath "$Template\manifest.json")) {throw 'Use -Template with the existing Package Tool generated StandaloneModule package, not the SDK project XML.'}
# Read only the metadata shape of the locally generated official module package.
$ref=Get-Content -LiteralPath "$Template\manifest.json" -Raw | ConvertFrom-Json
$files=Get-Content -LiteralPath "$Template\layout.json" -Raw | ConvertFrom-Json
if (!$ref.content_type -or !$ref.minimum_game_version -or !($files.content.path -match '^modules/.*\.wasm$')) {throw 'Unexpected official package format'}
& node "$PSScriptRoot\Validate.mjs" "$Work\mfdconnect-efb.wasm"
if ($LASTEXITCODE) {throw 'Invalid module'}
$stage=Join-Path $Work ('bundle-'+[guid]::NewGuid().ToString('N'))
$dir=Join-Path $stage $id
[void][IO.Directory]::CreateDirectory("$dir\modules")
$rel='modules/mfdconnect-efb.wasm'
Copy-Item -LiteralPath "$Work\mfdconnect-efb.wasm" -Destination "$dir\$rel"
Copy-Item -LiteralPath "$Work\abi.json" -Destination $stage
function Write-Document($File,$Value) {
    [IO.File]::WriteAllText($File,($Value | ConvertTo-Json -Depth 10),[Text.UTF8Encoding]::new($false))
}
$manifest=[ordered]@{dependencies=@();content_type=$ref.content_type;title='MFDConnect EFB Bridge';manufacturer='Apch132';creator='Apch132';package_version=$Version;minimum_game_version=$ref.minimum_game_version}
if ($ref.package_order_hint) {$manifest['package_order_hint']=$ref.package_order_hint}
Write-Document "$dir\manifest.json" $manifest
$item=Get-Item -LiteralPath "$dir\$rel"
Write-Document "$dir\layout.json" @{content=@(@{path=$rel;size=$item.Length;date=$item.LastWriteTimeUtc.ToFileTimeUtc()})}
$hashes=@{}
foreach ($name in 'manifest.json','layout.json',$rel) {$hashes[$name]=(Get-FileHash -LiteralPath "$dir\$name" -Algorithm SHA256).Hash}
Write-Document "$stage\bridge.json" @{id=$id;protocol=2;version=$Version;sha256=$hashes}
& "$PSScriptRoot\Test-Package.ps1" -Bundle $stage
[IO.Directory]::Move($stage,$Output)
Write-Host "Local development bundle ready: $Output"
