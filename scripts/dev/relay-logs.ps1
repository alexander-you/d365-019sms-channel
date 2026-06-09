$ErrorActionPreference = 'Stop'
$az = Get-Content scripts/dev/.secrets/relay-azure.json | ConvertFrom-Json
$sub = '9692ab9d-bbd0-4212-a233-f426f30344a3'
$compId = "/subscriptions/$sub/resourceGroups/$($az.rg)/providers/microsoft.insights/components/$($az.func)"
$appId = az resource show --ids $compId --query "properties.AppId" -o tsv
Write-Output "appId=$appId"

$token = az account get-access-token --resource "https://api.applicationinsights.io" --query accessToken -o tsv
$q = "union traces,exceptions | where timestamp > ago(40m) | order by timestamp desc | take 40 | project timestamp, itemType, msg=coalesce(message,outerMessage)"
$uri = "https://api.applicationinsights.io/v1/apps/$appId/query"
$body = @{ query = $q } | ConvertTo-Json
$r = Invoke-RestMethod -Method Post -Uri $uri -Headers @{ Authorization = "Bearer $token"; 'Content-Type'='application/json' } -Body $body
foreach ($row in $r.tables[0].rows) {
  Write-Output ("[{0}] {1}: {2}" -f $row[0], $row[1], $row[2])
}
Write-Output 'DONE'
