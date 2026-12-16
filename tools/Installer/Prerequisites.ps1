[CmdletBinding()]
param([ValidateSet('Check','Install')][string]$Mode='Check')
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
# Run in native x64 Windows PowerShell, not the 32-bit NSIS process.
# Conservative v14 baseline for the 14.51 build toolchain; re-evaluate for each release.
$minimumVc=[version]'14.51.0.0'
function Read-Reg([Microsoft.Win32.RegistryHive]$Hive,[Microsoft.Win32.RegistryView]$View,[string]$Key,[string]$Value) {
    $base=[Microsoft.Win32.RegistryKey]::OpenBaseKey($Hive,$View)
    try {
        $item=$base.OpenSubKey($Key)
        if($null -eq $item){return $null}
        try {return $item.GetValue($Value)} finally {$item.Dispose()}
    } finally {$base.Dispose()}
}
function Parse-Version($Raw) {
    $v=$null
    if([version]::TryParse(([string]$Raw).TrimStart([char[]]'vV'),[ref]$v)){return $v}
    return [version]'0.0.0.0'
}
function Has-Vc {
    $key='SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64'
    foreach($view in 'Registry32','Registry64'){
        if((Read-Reg LocalMachine $view $key 'Installed') -eq 1 -and
           (Parse-Version (Read-Reg LocalMachine $view $key 'Version')) -ge $minimumVc){return $true}
    }
    return $false
}
function Has-WebView {
    $key='SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'
    foreach($view in 'Registry32','Registry64'){
        foreach($hive in 'LocalMachine','CurrentUser'){
            if((Parse-Version (Read-Reg $hive $view $key 'pv')) -gt [version]'0.0.0.0'){return $true}
        }
    }
    return $false
}
function Install-Microsoft([string]$Url,[string]$Name,[string[]]$Arguments,[bool]$Elevate) {
    $target=Join-Path $PSScriptRoot $Name
    if(Test-Path -LiteralPath $target){throw "Unexpected existing prerequisite file: $Name"}
    try {
        [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
        Write-Host "Downloading $Name from Microsoft..."
        Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $target -TimeoutSec 120
        $signature=Get-AuthenticodeSignature -LiteralPath $target
        if($signature.Status -ne 'Valid' -or $null -eq $signature.SignerCertificate -or
           $signature.SignerCertificate.GetNameInfo([Security.Cryptography.X509Certificates.X509NameType]::SimpleName,$false) -ne 'Microsoft Corporation'){
            throw "Authenticode verification failed for $Name. Nothing executed."
        }
        $procArgs=@{FilePath=$target;ArgumentList=$Arguments;Wait=$true;PassThru=$true}
        if($Elevate){$procArgs.Verb='RunAs'}
        $process=Start-Process @procArgs
        return [int]$process.ExitCode
    } finally {
        if(Test-Path -LiteralPath $target){Remove-Item -LiteralPath $target -Force -ErrorAction SilentlyContinue}
    }
}
try {
    if($env:PROCESSOR_ARCHITECTURE -ne 'AMD64'){throw 'This installer requires native Windows x64.'}
    $build=Read-Reg LocalMachine Registry64 'SOFTWARE\Microsoft\Windows NT\CurrentVersion' 'CurrentBuildNumber'
    if([int]$build -lt 17763){throw 'Windows build 17763 or later is required; use a supported Windows release.'}
    $vc=Has-Vc
    $web=Has-WebView
    Write-Output "Visual C++ x64 >= $minimumVc : $vc"
    Write-Output "WebView2 Evergreen Runtime: $web"
    if($vc -and $web){exit 0}
    if($Mode -eq 'Check'){exit 10}
    if(!$vc){
        $code=Install-Microsoft 'https://aka.ms/vc14/vc_redist.x64.exe' 'vc_redist.x64.exe' @('/install','/passive','/norestart') $true
        if($code -in 1641,3010){Write-Output 'Restart Windows before running setup again.';exit 3010}
        if($code -notin 0,1638 -or !(Has-Vc)){throw "Visual C++ installation not verified (exit $code)."}
    }
    if(!$web){
        $code=Install-Microsoft 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' 'MicrosoftEdgeWebview2Setup.exe' @('/silent','/install') $false
        if($code -in 1641,3010){Write-Output 'Restart Windows before running setup again.';exit 3010}
        if($code -ne 0 -or !(Has-WebView)){throw "WebView2 installation not verified (exit $code)."}
    }
    if(!(Has-Vc) -or !(Has-WebView)){throw 'Prerequisites still missing.'}
    Write-Output 'Prerequisites verified.'
    exit 0
} catch {
    Write-Output $_.Exception.Message
    exit 20
}
