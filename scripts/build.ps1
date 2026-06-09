<#
.SYNOPSIS
    Builds the plug-in assembly and the Azure Functions relay.
.DESCRIPTION
    Restores and compiles both .NET projects in Release configuration. The plug-in
    project's post-build target copies the signed DLL into the unmanaged solution folder
    so it is ready to be packed.
.EXAMPLE
    ./scripts/build.ps1
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

Write-Host "==> Building plug-in assembly ($Configuration)" -ForegroundColor Cyan
dotnet build (Join-Path $root "src/Alex.O19Sms.Plugins/Alex.O19Sms.Plugins.csproj") -c $Configuration
if ($LASTEXITCODE -ne 0) { throw "Plug-in build failed." }

Write-Host "==> Building relay ($Configuration)" -ForegroundColor Cyan
dotnet build (Join-Path $root "relay/Alex.O19Sms.Relay/Alex.O19Sms.Relay.csproj") -c $Configuration
if ($LASTEXITCODE -ne 0) { throw "Relay build failed." }

Write-Host "==> Build complete" -ForegroundColor Green
