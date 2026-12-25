param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string]$Version,
    [string]$OutputPath = "",
    [switch]$SkipGiteeSync
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "common.ps1")
if (-not (Test-WuGestureReleaseTag -Tag $Version)) {
    throw "Invalid release tag '$Version'. Expected format: vX.Y, vX.Y.Z or vX.Y.Z.B (optional prerelease suffix)."
}

$scriptDir = $PSScriptRoot
$rootDir = Get-WuGestureRepoRoot
$packageVersion = ConvertTo-WuGestureVersion -Version $Version

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $rootDir "artifacts\release"
}

$publishDirectory = Join-Path $OutputPath "WuGesture"
$archivePath = Join-Path $OutputPath "WuGesture-$Version-windows-x64.zip"
$notesPath = Join-Path $OutputPath "RELEASE_NOTES.md"

# 更新说明取自附注标签正文；标签缺失、是轻量标签或正文为空时在构建前直接失败。
$releaseNotesBody = Get-WuGestureTagReleaseNotesBody -Tag $Version

Reset-WuGestureDirectory -Path $OutputPath

& (Join-Path $scriptDir "publish-app.ps1") -Configuration Release -OutputPath $publishDirectory -Version $packageVersion -RuntimeIdentifier "win-x64"

Compress-Archive -LiteralPath $publishDirectory -DestinationPath $archivePath -CompressionLevel Optimal -Force
& (Join-Path $scriptDir "verify-package.ps1") -ArchivePath $archivePath -Version $Version

# The in-app updater reads the package hash from the release notes, so the checksum ships with the
# release description instead of forcing users to download a separate file.
$archiveName = Split-Path -Leaf $archivePath
$archiveHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()

@(
    $releaseNotesBody,
    "",
    "SHA256 (${archiveName}): $archiveHash"
) | Set-Content -LiteralPath $notesPath -Encoding utf8

Write-Host "Release package complete:"
Write-Host "Archive: $archivePath"
Write-Host "Notes: $notesPath"
Write-Host "SHA256 ($archiveName): $archiveHash"

if ($SkipGiteeSync) {
    Write-Host "Skipping Gitee sync (-SkipGiteeSync)."
} elseif ($env:GITHUB_ACTIONS -eq "true") {
    Write-Host "Skipping Gitee sync in GitHub Actions; release.yml mirrors code and tags itself."
} else {
    Write-Host ""
    Write-Host "Syncing commits and tags to Gitee"
    & (Join-Path $scriptDir "sync-gitee.ps1")
}

