[CmdletBinding()]
param([Parameter(Mandatory)][string]$EfbBundle,[string]$MakeNsis)
$ErrorActionPreference='Stop'
# Produces the public naming and installation layout for local qualification only.
# No publishing, signing, release authorization or license clearance is implied.
foreach($name in 'Prerequisites.ps1','Install-Layout.ps1','Build-Preview.ps1','Update-Supervisor.ps1','Update-SupervisorLib.ps1'){
    $tokens=$null;$errors=$null
    [void][System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot $name),[ref]$tokens,[ref]$errors)
    if($errors.Count){throw ("PowerShell syntax error in "+$name+": "+($errors.Message -join '; '))}
}
$argsForBuild=@{AcknowledgePrivatePreview=$true;PublicCandidate=$true;EfbBundle=$EfbBundle}
if($MakeNsis){$argsForBuild.MakeNsis=$MakeNsis}
& (Join-Path $PSScriptRoot 'Build-Preview.ps1') @argsForBuild
