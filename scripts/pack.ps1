<#
.SYNOPSIS
    Packs the Dataverse solution into managed and unmanaged .zip files.
.DESCRIPTION
    Builds the plug-in assembly first (so the latest DLL is in the solution folder),
    then uses 'pac solution pack' to produce both managed and unmanaged packages under out/.
    Requires the Power Platform CLI (pac) on PATH.
.EXAMPLE
    ./scripts/pack.ps1
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$srcFolder = Join-Path $root "solution/Alex.O19SmsChannel/unmanaged"
$outFolder = Join-Path $root "out"

& (Join-Path $PSScriptRoot "build.ps1") -Configuration $Configuration

if (-not (Test-Path $outFolder)) { New-Item -ItemType Directory -Path $outFolder | Out-Null }

Write-Host "==> Packing solution (Both)" -ForegroundColor Cyan
pac solution pack `
    --zipfile (Join-Path $outFolder "Alex.O19SmsChannel.zip") `
    --folder $srcFolder `
    --packagetype Both `
    --errorlevel Verbose
if ($LASTEXITCODE -ne 0) { throw "Solution pack failed." }

Write-Host "==> Packed to $outFolder" -ForegroundColor Green
