$ErrorActionPreference = 'Stop'
$az = Get-Content scripts/dev/.secrets/relay-azure.json | ConvertFrom-Json
$proj = 'relay/Alex.O19Sms.Relay'
$pub  = Join-Path $PWD.Path 'relay/Alex.O19Sms.Relay/bin/azpublish'
$zip  = Join-Path $PWD.Path 'relay/Alex.O19Sms.Relay/bin/relay.zip'

if (Test-Path $pub) { Remove-Item $pub -Recurse -Force }
if (Test-Path $zip) { Remove-Item $zip -Force }

Write-Output '--- dotnet publish ---'
dotnet publish $proj -c Release -o $pub --nologo | Select-Object -Last 5

Write-Output '--- zip ---'
Compress-Archive -Path (Join-Path $pub '*') -DestinationPath $zip -Force
Write-Output "zip=$zip size=$([math]::Round((Get-Item $zip).Length/1MB,2))MB"

Write-Output '--- deploy via config-zip (MI) ---'
az functionapp deployment source config-zip --name $az.func --resource-group $az.rg --src $zip --build-remote false --output none
Write-Output 'DONE'
