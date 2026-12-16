[CmdletBinding()]
param(
    [string]$Sdk = 'C:\MSFS 2024 SDK',
    [string]$Output = "$PSScriptRoot\..\..\artifacts\EfbBridge",
    [string]$Template = '',
    [string]$Version = '1.0.0',
    [switch]$AuditOnly
)
$ErrorActionPreference='Stop'
$Sdk=(Resolve-Path -LiteralPath $Sdk).Path
$Output=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
if ($Output.StartsWith($Sdk,[StringComparison]::OrdinalIgnoreCase) -or $Output -match '(?i)[\\/]Community(2024)?([\\/]|$)') { throw 'Choose a separate output directory.' }
if (Test-Path -LiteralPath $Output) { throw 'Output exists. Archive your earlier build or choose a new -Output.' }
for ($p=[IO.DirectoryInfo]::new($Output);$null -ne $p;$p=$p.Parent) {
    if ($p.Exists -and ($p.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "Redirected output $p" }
}
$wasm=Join-Path $Sdk WASM
$inc=Join-Path $Sdk 'SimConnect SDK\include'
$src=(Resolve-Path "$PSScriptRoot\..\EfbProbe\module.cpp").Path
$tools=Join-Path $wasm 'llvm\bin'
Get-Command node,cl.exe -ErrorAction Stop | Select-Object Source
Get-Item "$tools\clang-cl.exe","$tools\wasm-ld.exe","$inc\SimConnect.h","$wasm\include\MSFS\MSFS_PlannedRoute.h" | Select-Object FullName,@{Name='Version';Expression={$_.VersionInfo.FileVersion}}
Get-ChildItem "$wasm" -Include *.props,*.targets -Recurse -File | Select-String 'TargetTriple|StackProtector|sysroot|wasm-ld' | Select-Object -First 12
$work=Join-Path (Split-Path $Output) ('build-'+[guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($work)
Write-Host "Work directory $work"
$obj=Join-Path $work bridge.obj
$out=Join-Path $work mfdconnect-efb.wasm
$abi=Join-Path $work abi.exe
& cl.exe /nologo /std:c++17 /EHsc "/I$inc" "$PSScriptRoot\Abi.cpp" "/Fo$work\abi.obj" "/Fe$abi"
if ($LASTEXITCODE) {throw 'x64 SDK ABI check failed. Use x64 Developer PowerShell.'}
$layout=& $abi
if ($LASTEXITCODE) {throw 'ABI extraction failed'}
$layout | ConvertFrom-Json | Format-List
$layout | Set-Content -LiteralPath "$work\abi.json" -Encoding ASCII
Write-Host 'SDK WASM only, clang-cl /GS- /clang:-O2 /clang:-std=c++17'
& "$wasm\llvm\bin\clang-cl.exe" /c /GS- /Zc:__cplusplus /DNDEBUG /D_MSFS_WASM /D_LIBCPP_NO_EXCEPTIONS /D_LIBCPP_HAS_NO_THREADS --target=wasm32-unknown-wasi "/clang:--sysroot=$wasm\wasi-sysroot" /clang:-O2 /clang:-std=c++17 /clang:-fstack-size-section /clang:-mbulk-memory /clang:-fvisibility=hidden /clang:-ffunction-sections /clang:-fdata-sections /clang:-fno-stack-protector /clang:-fms-extensions /clang:-fwritable-strings "/I$wasm\include" "/I$wasm\include\MSFS" "/Fo$obj" "$src"
if ($LASTEXITCODE) {throw 'WASM compile failed'}
$lib = "$wasm\wasi-sysroot\lib\wasm32-wasi"
& "$wasm\llvm\bin\wasm-ld.exe" --no-entry --stack-guard-page --allow-undefined --export-dynamic --export-table --export=module_init --export=module_deinit --export=mfd_efb_protocol_2 --export=malloc --export=free --export=__wasm_call_ctors --export=mallinfo --export=mchunkit_begin --export=mchunkit_next --export=get_pages_state --export=mark_decommit_pages --export=GetSimConnectVersion --export=GetExtensionVersion --export=GetExtensionVersionBuffer --gc-sections --strip-debug -O3 --lto-O3 "$obj" -L "$lib" -lc++ -lc++abi -lc "$lib\libclang_rt.builtins-wasm32.a" -lc "$wasm\WasmVersions\MSFS_WasmVersions.a" -o "$out"
if ($LASTEXITCODE) {throw 'WASM link failed'}
& node "$PSScriptRoot\Validate.mjs" $out
if ($LASTEXITCODE) {throw 'WASM validation failed'}
# Local-only evidence for the actual SDK/link inputs; not part of the Community bundle.
$archives=@('libc++.a','libc++abi.a','libc.a','libclang_rt.builtins-wasm32.a')
$inputs=@(foreach($name in $archives) {
    $path=Join-Path $lib $name
    if(Test-Path -LiteralPath $path -PathType Leaf){@{Name=$name;SHA256=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash;Bytes=(Get-Item -LiteralPath $path).Length}}
    else {@{Name=$name;Missing=$true}}
})
$versionLib=Join-Path $wasm 'WasmVersions/MSFS_WasmVersions.a'
$inputs+=@(@{Name='MSFS_WasmVersions.a';SHA256=(Get-FileHash -LiteralPath $versionLib -Algorithm SHA256).Hash;Bytes=(Get-Item -LiteralPath $versionLib).Length})
$licenseDir=Join-Path $Sdk 'Licenses'
$licenses=@(if(Test-Path -LiteralPath $licenseDir -PathType Container){foreach($file in Get-ChildItem -LiteralPath $licenseDir -Recurse -File){@{Name=$file.FullName.Substring($licenseDir.Length+1);SHA256=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash}}})
[ordered]@{LocalAuditOnly=$true;RedistributionCleared=$false;LinkArchiveCandidates=$inputs;SDKLicenseFiles=$licenses;OutputSHA256=(Get-FileHash -LiteralPath $out -Algorithm SHA256).Hash;Note='The -l inputs are archive candidates in the explicit sysroot; not an object-level link map or redistribution approval.'} | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $work 'wasm-dependency-audit.json') -Encoding UTF8
Write-Host "Local WASM evidence: $(Join-Path $work 'wasm-dependency-audit.json')"
if ($AuditOnly) { Write-Host 'Audit-only: compilation and validation complete; no Community bundle created.'; return }
if (!$Template) {
    $Template=Join-Path $Sdk 'Samples\DevmodeProjects\Misc\StandaloneModule\Packages\mycompany-module-standalone'
}
& "$PSScriptRoot\Package.ps1" -Work $work -Output $Output -Template $Template -Version $Version
