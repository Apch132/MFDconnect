param([Parameter(Mandatory)][string]$Sdk)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $Sdk 'SimConnect SDK')).Path
$dll=Get-ChildItem -LiteralPath $root -Filter SimConnect.dll -File -Recurse | Where-Object { $_.Directory.Name -in "lib","x64" } | Select-Object -First 1 -ExpandProperty FullName
if (!$dll) { throw 'SDK native SimConnect.dll missing' }
$dir=Join-Path ([IO.Path]::GetTempPath()) ('MFD-CHK-RX-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
$code=1
Push-Location $dir
try {
    & cl.exe /nologo /EHsc /std:c++17 "/I$root\include" "$PSScriptRoot\Receiver\Abi.cpp" /Fe:abi.exe
    if ($LASTEXITCODE) { throw 'SDK header check failed' }
    $layout=& .\abi.exe
    if ($LASTEXITCODE -or !$layout) { throw 'Missing ABI' }
    Write-Host "SDK layout $layout"
    Set-Content -Path layout.txt -Value $layout -Encoding ascii
    & dotnet build "$PSScriptRoot\Receiver\Receiver.csproj" -c Release -o "$dir\bin"
    if ($LASTEXITCODE) { throw 'Receiver build failed' }
    & dotnet "$dir\bin\Receiver.dll" "$dir\layout.txt" $dll
    $code=$LASTEXITCODE
} finally {
    Pop-Location
    Remove-Item -LiteralPath $dir -Recurse -Force
}
exit $code
