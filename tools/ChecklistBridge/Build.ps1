[CmdletBinding()]
param([Parameter(Mandatory)][string]$Sdk)
$ErrorActionPreference = 'Stop'
# Build the MFD runtime EFB component, not the diagnostic probe.
# The shared builder uses a local SDK scaffold with project-owned application sources and CSS in Runtime mode.
& (Join-Path $PSScriptRoot '..\ChecklistProbe\Build-Probe.ps1') -Sdk $Sdk -Runtime
