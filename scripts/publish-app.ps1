param(
    [string]$Configuration = "Release",
    [string]$OutputPath = "",
    [string]$Version = "",
    [string]$RuntimeIdentifier = "",
    [switch]$SelfContained
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "common.ps1")

$projectPath = Join-Path (Get-WuGestureRepoRoot) "src\WuGesture.App\WuGesture.App.csproj"
$webView2RuntimeIdentifier = if ([string]::IsNullOrWhiteSpace($RuntimeIdentifier)) { "win-x64" } else { $RuntimeIdentifier }

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path (Get-WuGestureRepoRoot) "artifacts\publish\WuGesture"
}

$runningProcess = @(Get-Process -Name "WuGesture" -ErrorAction SilentlyContinue)
if ($runningProcess) {
    $ids = ($runningProcess | Select-Object -ExpandProperty Id) -join ", "
    Write-Host "Stopping running WuGesture process(es): $ids"
    $runningProcess | Stop-Process -Force
    $runningProcess | Wait-Process
}

Write-Host "Publishing WuGesture application output"
Write-Host "Configuration: $Configuration"
Write-Host "Output: $OutputPath"
Write-Host "WebView2 runtime: $webView2RuntimeIdentifier"

Reset-WuGestureDirectory -Path $OutputPath -KeepRoot

$publishArguments = @(
    "publish",
    $projectPath,
    "-c", $Configuration,
    "-o", $OutputPath,
    "-p:OutputPath=$OutputPath"
)

if (-not [string]::IsNullOrWhiteSpace($Version)) {
    $publishArguments += "-p:Version=$Version"
}

if (-not [string]::IsNullOrWhiteSpace($RuntimeIdentifier)) {
    $publishArguments += "-r", $RuntimeIdentifier
    if ($SelfContained) {
        $publishArguments += "--self-contained"
    }
}

Invoke-NativeCommand -Command dotnet -Arguments $publishArguments -ErrorMessage "dotnet publish failed with exit code {0}."

$webEntryPath = Join-Path $OutputPath "Web\index.html"
if (-not (Test-Path $webEntryPath)) {
    throw "Web frontend output was not found at $webEntryPath."
}

# Portable settings (wugesture.settings.json next to a previous local build) must never be published into an
# update package.
$straySettingsPath = Join-Path $OutputPath "wugesture.settings.json"
if (Test-Path -LiteralPath $straySettingsPath) {
    Write-Host "Removing stray portable settings file from publish output: $straySettingsPath"
    Remove-Item -LiteralPath $straySettingsPath -Force
}

$webView2LoaderSourcePath = Join-Path $OutputPath "runtimes\$webView2RuntimeIdentifier\native\WebView2Loader.dll"
$webView2LoaderTargetPath = Join-Path $OutputPath "WebView2Loader.dll"
if (-not (Test-Path $webView2LoaderSourcePath)) {
    throw "WebView2Loader.dll for $webView2RuntimeIdentifier was not found at $webView2LoaderSourcePath."
}

Copy-Item -LiteralPath $webView2LoaderSourcePath -Destination $webView2LoaderTargetPath -Force

Write-Host ""
Write-Host "Publish complete:"
Write-Host $OutputPath
