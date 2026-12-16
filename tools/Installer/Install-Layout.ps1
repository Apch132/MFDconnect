[CmdletBinding()]
param([Parameter(Mandatory)][ValidateSet('Prepare','Commit','Uninstall')][string]$Action,
      [Parameter(Mandatory)][string]$Version)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$programs=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs'
$install=Join-Path $programs 'MFDConnect'
$stage=Join-Path $programs 'MFDConnect.__new'
$reg='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MFDConnect'
$shortcut=Join-Path ([Environment]::GetFolderPath('Programs')) 'MFDConnect.lnk'
$manifestName='MFDConnect-install-manifest.json'
$launcher='MFDConnect.Launcher.exe'
$uninstaller='uninstall.exe'
function Assert-PathChain([string]$Path) {
    for($p=[IO.DirectoryInfo]::new($Path);$null -ne $p;$p=$p.Parent){
        if($p.Exists -and ($p.Attributes -band [IO.FileAttributes]::ReparsePoint)){
            throw "Redirected directory is not supported: $($p.FullName)"
        }
    }
}
function Assert-Closed {
    if(@(Get-Process -Name 'MFDConnect.Launcher' -ErrorAction SilentlyContinue).Count){
        throw 'Close all MFDConnect instances and retry. Setup does not terminate running sessions.'
    }
}
function Safe-Relative([string]$Root,[string]$Rel) {
    $parts=$Rel -split '[\\/]'
    if(!$Rel -or [IO.Path]::IsPathRooted($Rel) -or @($parts | Where-Object {
        !$_.Length -or $_ -match '[:*?"<>|]' -or $_ -match '[. ]$'
    }).Count){throw "Invalid manifest path: $Rel"}
    $full=[IO.Path]::GetFullPath((Join-Path $Root $Rel))
    if(!$full.StartsWith($Root+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){
        throw 'Manifest path escapes installation directory.'
    }
    return $full
}
# Walk without traversing junctions. Keep both file and directory lists.
function Read-Tree([string]$Root) {
    Assert-PathChain $Root
    if(!(Test-Path -LiteralPath $Root -PathType Container)){throw "Missing directory: $Root"}
    $queue=[Collections.Generic.Queue[string]]::new()
    $queue.Enqueue($Root)
    while($queue.Count){
        foreach($item in Get-ChildItem -LiteralPath ($queue.Dequeue()) -Force){
            if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Redirected item: $($item.FullName)"}
            if($item -is [IO.DirectoryInfo]){$queue.Enqueue($item.FullName)}
            $item
        }
    }
}
function Read-Owned([string]$Root,[bool]$VerifyContent=$false) {
    $tree=@(Read-Tree $Root)
    $mfile=Join-Path $Root $manifestName
    if(!(Test-Path -LiteralPath $mfile -PathType Leaf)){throw "Not a recognized MFDConnect installation: $Root"}
    $m=Get-Content -LiteralPath $mfile -Raw | ConvertFrom-Json
    if($m.Schema -ne 1 -or $m.Product -cne 'MFDConnect' -or $m.Version -notmatch '^\d+\.\d+\.\d+\.\d+$'){
        throw 'Unexpected installation manifest.'
    }
    $known=@{}
    foreach($row in @($m.Files)){
        $full=Safe-Relative $Root ([string]$row.Path)
        if($known.ContainsKey($full) -or $row.SHA256 -notmatch '^[A-Fa-f0-9]{64}$' -or
           $full -in @($mfile,(Join-Path $Root $uninstaller))){throw 'Invalid or duplicate manifest entry.'}
        $known[$full]=$row.SHA256
    }
    if(!$known.ContainsKey((Join-Path $Root $launcher))){throw 'Launcher missing from manifest.'}
    if($VerifyContent){
        foreach($path in $known.Keys){
            if(!(Test-Path -LiteralPath $path -PathType Leaf) -or
               (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $known[$path]){
                throw "Staged file failed integrity check: $path"
            }
        }
        if(!(Test-Path -LiteralPath (Join-Path $Root $uninstaller) -PathType Leaf)){throw 'Uninstaller missing from stage.'}
        $extra=@($tree | Where-Object {$_ -is [IO.FileInfo] -and !$known.ContainsKey($_.FullName) -and $_.FullName -notin @($mfile,(Join-Path $Root $uninstaller))})
        if($extra.Count){throw 'Unexpected files in new installation stage.'}
    }
    [pscustomobject]@{Version=[version]$m.Version;Known=$known;Tree=$tree}
}
function Read-Current {
    $entry=Get-ItemProperty -LiteralPath $reg -ErrorAction SilentlyContinue
    if(Test-Path -LiteralPath $install){
        if($null -eq $entry -or $entry.InstallLocation -ne $install){throw 'Existing directory is not registered to this installer; no files changed.'}
        $current=Read-Owned $install
        if([version]$entry.DisplayVersion -ne $current.Version){throw 'Existing registration and manifest disagree; inspect installation before updating.'}
        if($Action -ne 'Uninstall' -and $current.Version -gt [version]$Version){throw 'Downgrades are not supported. No files changed.'}
        return $current
    }
    if($null -ne $entry){throw 'Existing registration has no installation directory; inspect before retrying.'}
    return $null
}
function Register-App([version]$V) {
    if(!(Test-Path -LiteralPath $reg)){New-Item -Path $reg -Force | Out-Null}
    $values=@{DisplayName='MFDConnect';DisplayVersion=$V.ToString();Publisher='Apch132';InstallLocation=$install;
      DisplayIcon=(Join-Path $install $launcher);UninstallString=('"'+(Join-Path $install $uninstaller)+'"');
      QuietUninstallString=('"'+(Join-Path $install $uninstaller)+'" /S');URLInfoAbout='https://github.com/Apch132/MFDconnect'}
    foreach($name in $values.Keys){New-ItemProperty -LiteralPath $reg -Name $name -Value $values[$name] -PropertyType String -Force | Out-Null}
    foreach($name in 'NoModify','NoRepair'){New-ItemProperty -LiteralPath $reg -Name $name -Value 1 -PropertyType DWord -Force | Out-Null}
    $ws=New-Object -ComObject WScript.Shell
    $link=$ws.CreateShortcut($shortcut)
    $link.TargetPath=Join-Path $install $launcher
    $link.WorkingDirectory=$install
    $link.Save()
}
function Unregister-App {
    if(Test-Path -LiteralPath $shortcut){Remove-Item -LiteralPath $shortcut -Force}
    if(Test-Path -LiteralPath $reg){Remove-Item -LiteralPath $reg -Force}
}
function Remove-Owned([string]$Root) {
    $owned=Read-Owned $Root
    # Delete only the exact old package inventory. Unknown user files are retained.
    $ownedDirs=@{}
    foreach($path in $owned.Known.Keys){
        $dir=Split-Path -Parent $path
        while($dir -ne $Root -and $dir.StartsWith($Root+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){
            $ownedDirs[$dir]=$true
            $dir=Split-Path -Parent $dir
        }
        if(Test-Path -LiteralPath $path -PathType Leaf){
            if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -eq $owned.Known[$path]){
                Remove-Item -LiteralPath $path -Force
            } else {Write-Output "Modified file preserved: $path"}
        }
    }
    $uninst=Join-Path $Root $uninstaller
    if(Test-Path -LiteralPath $uninst -PathType Leaf){Remove-Item -LiteralPath $uninst -Force}
    Remove-Item -LiteralPath (Join-Path $Root $manifestName) -Force
    foreach($dir in @($owned.Tree | Where-Object {$_ -is [IO.DirectoryInfo] -and $ownedDirs.ContainsKey($_.FullName)} | Sort-Object {$_.FullName.Length} -Descending)){
        if((Test-Path -LiteralPath $dir.FullName -PathType Container) -and
           @(Get-ChildItem -LiteralPath $dir.FullName -Force).Count -eq 0){
            Remove-Item -LiteralPath $dir.FullName -Force
        }
    }
    if(@(Get-ChildItem -LiteralPath $Root -Force).Count -eq 0){Remove-Item -LiteralPath $Root -Force}
    else {Write-Output "Unrecognized files preserved in: $Root"}
}
try {
    if($Version -notmatch '^\d+\.\d+\.\d+\.\d+$'){throw 'Invalid setup version.'}
    Assert-Closed
    Assert-PathChain $programs
    Assert-PathChain $install
    Assert-PathChain $stage
    $current=Read-Current
    if($Action -eq 'Prepare'){
        if(Test-Path -LiteralPath $stage){throw "A previous setup stage exists: $stage. Inspect it before retrying."}
        if($null -eq $current -and (Test-Path -LiteralPath $shortcut)){throw 'An unrelated or stale Start menu shortcut exists; inspect it first.'}
        [void][IO.Directory]::CreateDirectory($stage)
        Write-Output "New installation stage: $stage"
    } elseif($Action -eq 'Commit'){
        $candidate=Read-Owned $stage $true
        if($candidate.Version -ne [version]$Version){throw 'Stage version mismatch.'}
        $backup=Join-Path $programs ('MFDConnect.__previous-'+[guid]::NewGuid().ToString('N'))
        $movedOld=$false
        $movedNew=$false
        try {
            Assert-Closed
            if($null -ne $current){[IO.Directory]::Move($install,$backup);$movedOld=$true}
            [IO.Directory]::Move($stage,$install)
            $movedNew=$true
            Register-App $candidate.Version
        } catch {
            $failure=$_.Exception.Message
            try {
                if($movedNew){[IO.Directory]::Move($install,$stage)}
                if($movedOld){[IO.Directory]::Move($backup,$install);Register-App $current.Version}
                elseif($movedNew){Unregister-App}
            } catch {throw "Setup failed: $failure. Rollback failed: $($_.Exception.Message). Inspect $install, $stage and $backup; do not delete user data."}
            throw "Setup failed; previous installation preserved: $failure"
        }
        if($movedOld){
            try {Remove-Owned $backup}
            catch {Write-Output "Installation successful; old files retained for manual inspection: $backup ($($_.Exception.Message))"}
        }
        Write-Output "MFDConnect $Version installed in $install"
    } else {
        if($null -eq $current -or $current.Version -ne [version]$Version){throw 'Uninstaller version or registration does not match the current installation.'}
        Remove-Owned $install
        Unregister-App
        Write-Output 'Program removed. Application settings and MSFS Community were not touched.'
    }
    exit 0
} catch {
    Write-Output $_.Exception.Message
    exit 1
}
