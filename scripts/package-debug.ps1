param(
    [string]$OutputPath = ""
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "common.ps1")

$scriptDir = $PSScriptRoot
$rootDir = Get-WuGestureRepoRoot

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $rootDir "artifacts\debug"
}

$publishDirectory = Join-Path $OutputPath "WuGesture"
$archivePath = Join-Path $OutputPath "WuGesture-debug-windows-x64.zip"

Reset-WuGestureDirectory -Path $OutputPath

& (Join-Path $scriptDir "publish-app.ps1") -Configuration Debug -OutputPath $publishDirectory -RuntimeIdentifier "win-x64"
Compress-Archive -LiteralPath $publishDirectory -DestinationPath $archivePath -CompressionLevel Optimal -Force

Write-Host "Debug package complete:"
Write-Host "Archive: $archivePath"
