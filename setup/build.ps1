#Requires -Version 5.1
<#
.SYNOPSIS
    Builds StintikPlayerSetup.exe with Inno Setup.
.DESCRIPTION
    Requires the self-contained single-file app at ..\dist\StintikPlayer.exe
    (publishes it automatically if missing) and ISCC.exe from Inno Setup 7.1.1
    (or 6.3+). Output: .\dist\StintikPlayerSetup.exe
#>
param(
    [string]$Iscc = $env:ISCC_PATH,
    [switch]$ForcePublish
)

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
$exe = Join-Path $root 'dist\StintikPlayer.exe'
$testDir = Join-Path $env:TEMP 'opencode\inno\app\ISCC.exe'

if ($ForcePublish -or -not (Test-Path -LiteralPath $exe)) {
    Write-Host 'Publishing self-contained single-file app...'
    Push-Location $root
    try {
        dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }
    } finally {
        Pop-Location
    }
}

if (-not (Test-Path -LiteralPath $exe)) { throw "App exe not found: $exe" }

if (-not $Iscc) {
    $candidates = @(
        $testDir,
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 7\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
        'C:\Program Files\Inno Setup 7\ISCC.exe',
        'C:\Program Files (x86)\Inno Setup 7\ISCC.exe',
        'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
        'C:\Program Files\Inno Setup 6\ISCC.exe'
    )
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { $candidates = @($cmd.Source) + $candidates }
    foreach ($c in $candidates) {
        if ($c -and (Test-Path -LiteralPath $c)) { $Iscc = $c; break }
    }
}
if (-not $Iscc -or -not (Test-Path -LiteralPath $Iscc)) {
    throw 'ISCC.exe not found. Install Inno Setup 7.1.1 (or 6.3+) or pass -Iscc <path> / set ISCC_PATH.'
}

Write-Host "ISCC: $Iscc"
Write-Host "Exe:  $exe ($([math]::Round((Get-Item -LiteralPath $exe).Length / 1MB, 1)) MB)"
& $Iscc (Join-Path $here 'StintikPlayer.iss')
if ($LASTEXITCODE -ne 0) { throw "ISCC failed with exit code $LASTEXITCODE" }

$out = Join-Path $here 'dist\StintikPlayerSetup.exe'
$item = Get-Item -LiteralPath $out
Write-Host ("Setup: {0} ({1} MB)" -f $item.FullName, [math]::Round($item.Length / 1MB, 1))
