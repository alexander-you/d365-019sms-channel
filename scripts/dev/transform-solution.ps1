<#
.SYNOPSIS
    Builds the Alex.O19SmsChannel Dataverse solution source by transforming Microsoft's
    known-good SampleSmsChannel reference (renaming entities/fields/APIs/publisher, swapping
    in our signed plug-in assembly, and regenerating component GUIDs).

    This is an internal, one-time provisioning helper. It depends on the (gitignored)
    SampleSmsChannel reference and is not required to consume the published solution.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$ref  = Join-Path $root 'SampleSmsChannel\SampleSmsChannel\SampleSmsChannel.Solution\unmanaged'
$dest = Join-Path $root 'solution\Alex.O19SmsChannel\unmanaged'
$dll  = Join-Path $root 'src\Alex.O19Sms.Plugins\bin\Release\net471\Alex.O19Sms.Plugins.dll'

if (-not (Test-Path $ref)) { throw "Reference solution not found at $ref" }
if (-not (Test-Path $dll)) { throw "Plug-in DLL not found at $dll. Build it first." }

Write-Host "==> Resetting $dest" -ForegroundColor Cyan
if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
New-Item -ItemType Directory -Force -Path $dest | Out-Null
# NOTE: Copy-Item corrupts file contents in this environment; use .NET File.Copy (binary-safe).
$refRoot = (Resolve-Path $ref).Path
Get-ChildItem $ref -Recurse -File | ForEach-Object {
    $rel    = $_.FullName.Substring($refRoot.Length).TrimStart('\')
    $target = Join-Path $dest $rel
    $tdir   = Split-Path $target -Parent
    if (-not (Test-Path $tdir)) { New-Item -ItemType Directory -Force -Path $tdir | Out-Null }
    [System.IO.File]::Copy($_.FullName, $target, $true)
}

# Fresh component GUIDs (assembly, 3 plug-in types, channel definition, message part).
$gAsm     = [guid]::NewGuid().ToString()
$gOut     = [guid]::NewGuid().ToString()
$gDel     = [guid]::NewGuid().ToString()
$gInb     = [guid]::NewGuid().ToString()
$gChDef   = [guid]::NewGuid().ToString()
$gMsgPart = [guid]::NewGuid().ToString()

# Drop managed-layer form files; we pack as unmanaged from source.
Get-ChildItem $dest -Recurse -File | Where-Object { $_.Name -like '*_managed.xml' } | Remove-Item -Force

# Rename the plug-in assembly folder + files and swap in our DLL.
$asmFolderOld = Get-ChildItem (Join-Path $dest 'PluginAssemblies') -Directory | Select-Object -First 1
$asmFolderNew = Join-Path $dest ('PluginAssemblies\AlexO19SmsPlugins-' + $gAsm.ToUpper())
Rename-Item $asmFolderOld.FullName $asmFolderNew
Get-ChildItem $asmFolderNew -File | ForEach-Object {
    $nn = $_.Name -replace 'SampleSmsChannelPlugins', 'AlexO19SmsPlugins'
    if ($nn -ne $_.Name) { Rename-Item $_.FullName (Join-Path $asmFolderNew $nn) }
}
[System.IO.File]::Copy($dll, (Join-Path $asmFolderNew 'AlexO19SmsPlugins.dll'), $true)

# Rename entity folders + per-entity relationship files.
Rename-Item (Join-Path $dest 'Entities\cr65f_samplesmschannelinstanceaccount') (Join-Path $dest 'Entities\alex_smsaccount')
Rename-Item (Join-Path $dest 'Entities\cr65f_samplesmschannelinstance')        (Join-Path $dest 'Entities\alex_smsinstance')
Rename-Item (Join-Path $dest 'Other\Relationships\cr65f_samplesmschannelinstanceaccount.xml') (Join-Path $dest 'Other\Relationships\alex_smsaccount.xml')
Rename-Item (Join-Path $dest 'Other\Relationships\cr65f_samplesmschannelinstance.xml')        (Join-Path $dest 'Other\Relationships\alex_smsinstance.xml')

# Ordered content replacements (longest/most-specific first). A typed List[string[]]
# prevents PowerShell from unrolling the nested pair-arrays (newline-separated sub-arrays
# inside @() get flattened, which would make $pair[0]/$pair[1] single characters and
# turn .Replace into a character-substitution cipher that corrupts every file).
$replacements = New-Object 'System.Collections.Generic.List[string[]]'
$replacements.Add(@('cr65f_samplesmschannelinstanceaccount', 'alex_smsaccount'))
$replacements.Add(@('cr65f_samplesmschannelinstance',        'alex_smsinstance'))
$replacements.Add(@('cr65f_OutboundSmsCustomApi',            'alex_Outbound'))
$replacements.Add(@('cr65f_SmsDeliveryReportCustomApi',      'alex_DeliveryReport'))
$replacements.Add(@('cr65f_InboundCustomApi',                'alex_Inbound'))
$replacements.Add(@('cr65f_accountid',                       'alex_username'))
$replacements.Add(@('cr65f_accountsecret',                   'alex_apitoken'))
$replacements.Add(@('cr65f_name',                            'alex_name'))
$replacements.Add(@('SampleSmsChannelPlugins',               'AlexO19SmsPlugins'))
$replacements.Add(@('SampleSmsChannel.Plugins',              'Alex.O19Sms.Plugins'))
$replacements.Add(@('50d8b57dca274039',                      '00f48c25395c400e'))
$replacements.Add(@('F011F6DD-6E00-4A58-B28D-F9232EF09EAD',  $gAsm.ToUpper()))
$replacements.Add(@('f011f6dd-6e00-4a58-b28d-f9232ef09ead',  $gAsm))
$replacements.Add(@('dddce9e9-4480-4886-b0ad-71f992625b8f',  $gOut))
$replacements.Add(@('f74dc369-8d2f-4a86-bd52-c0dfb8143538',  $gDel))
$replacements.Add(@('dd7a0cc9-695c-4637-92a7-0cb27e7d52fd',  $gInb))
$replacements.Add(@('d856474c-904b-4b72-841e-b3d8a14a87c4',  $gChDef))
$replacements.Add(@('aaeda7c6-b6af-4c53-8bf4-b7a5fa3fe553',  $gMsgPart))
$replacements.Add(@('Cra0878',                               'alexander_yurpolsky'))
$replacements.Add(@('<CustomizationPrefix>cr65f</CustomizationPrefix>', '<CustomizationPrefix>alex</CustomizationPrefix>'))
$replacements.Add(@('smplcc_SampleSmsChannel',               'alex_SMSCIJA019Alex'))
$replacements.Add(@('<LocalizedName description="SampleSmsChannel" languagecode="1033" />', '<LocalizedName description="SMS CIJ A019 Alex" languagecode="1033" />'))
$replacements.Add(@('Custom SMS channel',                    'SMS CIJ A019 Alex'))

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
Get-ChildItem $dest -Recurse -File | Where-Object { $_.Extension -eq '.xml' } | ForEach-Object {
    $content = [System.IO.File]::ReadAllText($_.FullName)
    $orig = $content
    foreach ($pair in $replacements) { $content = $content.Replace([string]$pair[0], [string]$pair[1]) }
    if ($content -ne $orig) { [System.IO.File]::WriteAllText($_.FullName, $content, $utf8NoBom) }
}

Write-Host "==> Generated GUIDs" -ForegroundColor Green
[pscustomobject]@{
    Assembly       = $gAsm
    OutboundType   = $gOut
    DeliveryType   = $gDel
    InboundType    = $gInb
    ChannelDef     = $gChDef
    MessagePart    = $gMsgPart
} | Format-List

Write-Host "==> Transform complete: $dest" -ForegroundColor Green
