<#
.SYNOPSIS
    Imports the packed solution into a Dataverse environment.
.DESCRIPTION
    Imports the managed (default) or unmanaged solution package using 'pac solution import'.
    Connect first with 'pac auth create --url <env-url>' or select an existing profile with
    'pac auth select --index <n>'. Requires the Power Platform CLI (pac) on PATH.
.PARAMETER Managed
    Import the managed package (recommended for customer environments). Omit to import unmanaged
    (for the development environment).
.EXAMPLE
    ./scripts/import.ps1 -Managed
#>
[CmdletBinding()]
param(
    [switch]$Managed
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$outFolder = Join-Path $root "out"

$zip = if ($Managed) {
    Join-Path $outFolder "Alex.O19SmsChannel_managed.zip"
} else {
    Join-Path $outFolder "Alex.O19SmsChannel.zip"
}

if (-not (Test-Path $zip)) {
    throw "Package not found: $zip. Run ./scripts/pack.ps1 first."
}

Write-Host "==> Importing $zip" -ForegroundColor Cyan
pac solution import `
    --path $zip `
    --publish-changes `
    --force-overwrite
if ($LASTEXITCODE -ne 0) { throw "Solution import failed." }

Write-Host "==> Import complete" -ForegroundColor Green
