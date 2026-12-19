#requires -Version 5.1
<#
Single working-set page classification snapshot for a running process.
Usage:
  powershell -NoProfile -ExecutionPolicy Bypass -File ws-pages.ps1 -ProcessId 1234 -OutJson out.json
#>
param(
    [Parameter(Mandatory = $true)][int]$ProcessId,
    [string]$Label = "",
    [string]$OutJson = "",
    [string]$OutRegionsCsv = "",
    [string]$ExeName = ""
)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "ws-pages-lib.ps1")

$snap = Get-WsClassifiedSnapshot -ProcessId $ProcessId -ExeName $ExeName -IncludeRegions
if ($Label) { $snap["label"] = $Label }
$regions = $snap["regions"]
$snap.Remove("regions")
if ($OutJson) {
    $snap | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $OutJson -Encoding UTF8
}
if ($OutRegionsCsv -and $regions) {
    $regions | Export-Csv -LiteralPath $OutRegionsCsv -NoTypeInformation -Encoding UTF8
}
$snap | ConvertTo-Json -Depth 8
