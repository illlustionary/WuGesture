param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string]$Version,
    [string]$NotesPath = "",
    [switch]$SkipPush
)

# 由本地草稿创建发行附注标签并推送。本脚本不负责跑发行门禁，
# 执行前须按 AGENTS.md 第 7 条在本地跑完与 test.yml 相同的门禁，并经用户审查确认说明内容。
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "common.ps1")
if (-not (Test-WuGestureReleaseTag -Tag $Version)) {
    throw "Invalid release tag '$Version'. Expected format: vX.Y, vX.Y.Z or vX.Y.Z.B (optional prerelease suffix)."
}

$rootDir = Get-WuGestureRepoRoot

# 说明正文多为中文，统一按 UTF-8 解码 git 输出，避免控制台乱码。
Set-WuGestureUtf8OutputEncoding

if ([string]::IsNullOrWhiteSpace($NotesPath)) {
    $NotesPath = Join-Path $rootDir "release-notes\$Version.md"
}
$notesFullPath = Resolve-WuGestureInputPath -Path $NotesPath
$relativeNotesPath = ([System.IO.Path]::GetRelativePath($rootDir, $notesFullPath)).Replace("\", "/")

if (-not (Test-Path -LiteralPath $notesFullPath -PathType Leaf)) {
    throw "Release notes file not found: $notesFullPath. Generate a draft first: .\scripts\draft-release-notes.ps1 -NextVersion $Version"
}

$notesContent = Get-Content -LiteralPath $notesFullPath -Raw -Encoding utf8
if ([string]::IsNullOrWhiteSpace($notesContent)) {
    throw "Release notes file is empty: $notesFullPath. Write user-facing release notes before tagging."
}

# 草稿自带 HTML 注释与参考区；残留任一标记都说明尚未完成人工改写，直接中止以免把草稿发出去。
$draftMarkers = @(
    "<!--",
    "（发布前删除）",
    "草稿：由 scripts/draft-release-notes.ps1",
    "请勿直接提交或发布"
)
$foundMarkers = @($draftMarkers | Where-Object { $notesContent.Contains($_) })
if ($foundMarkers.Count -gt 0) {
    throw "Release notes file '$relativeNotesPath' still contains draft markers ($($foundMarkers -join ', ')). Finish the manual rewrite and remove the HTML comment, the reference section, and all draft placeholders before tagging."
}

Push-Location $rootDir
try {
    $localTagOutput = @(& git rev-parse -q --verify "refs/tags/$Version" 2>&1)
    $localTag = (($localTagOutput | ForEach-Object { [string]$_ }) -join "`n").Trim()
    if ($LASTEXITCODE -eq 0 -or -not [string]::IsNullOrWhiteSpace($localTag)) {
        throw "Git tag '$Version' already exists locally. Choose a new version instead of overwriting an existing release."
    }

    Write-Host "Checking remote origin for tag $Version"
    $remoteTagOutput = @(& git ls-remote --tags origin $Version 2>&1)
    $remoteExitCode = $LASTEXITCODE
    if ($remoteExitCode -ne 0) {
        $detail = (($remoteTagOutput | ForEach-Object { [string]$_ }) -join "`n").Trim()
        $message = "Unable to query tags on remote 'origin' (git ls-remote exited with code $remoteExitCode). Check the network and retry."
        if (-not [string]::IsNullOrWhiteSpace($detail)) {
            $message = "$message $detail"
        }

        throw $message
    }

    $remoteMatches = @($remoteTagOutput | ForEach-Object { ([string]$_).Trim() } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
    if ($remoteMatches.Count -gt 0) {
        throw "Git tag '$Version' already exists on remote 'origin': $($remoteMatches -join '; '). Choose a new version instead of overwriting an existing release."
    }

    $unpushedOutput = @(& git rev-list "origin/main..HEAD" 2>$null)
    if ($LASTEXITCODE -eq 0) {
        $unpushedCommits = @($unpushedOutput | Where-Object { -not [string]::IsNullOrWhiteSpace([string]$_) })
        if ($unpushedCommits.Count -gt 0) {
            Write-Warning "HEAD has $($unpushedCommits.Count) commit(s) not pushed to origin/main. Push main first so the tag points to a commit available on the remote: git push origin main"
        }
    }

    Write-Host "Creating annotated tag $Version from $relativeNotesPath"
    # git tag -F 默认按 strip 清理消息，会丢掉以 # 开头的 Markdown 标题行；用 verbatim 保证标签正文与草稿文件一致。
    Invoke-NativeCommand -Command git -Arguments @("tag", "-a", "--cleanup=verbatim", $Version, "-F", $notesFullPath) -ErrorMessage "Unable to create annotated tag '$Version' (git tag exited with code {0})."

    if ($SkipPush) {
        Write-Host "Skipping push (-SkipPush); tag '$Version' exists locally only."
    } else {
        Write-Host "Pushing tag $Version to origin"
        try {
            Invoke-NativeCommand -Command git -Arguments @("push", "origin", $Version) -ErrorMessage "Failed to push tag '$Version' to origin (git push exited with code {0})."
        } catch {
            Write-Warning "Push failed; removing the local tag '$Version' created by this run."
            $deleteOutput = @(& git tag -d $Version 2>&1)
            if ($LASTEXITCODE -ne 0) {
                $detail = (($deleteOutput | ForEach-Object { [string]$_ }) -join "`n").Trim()
                Write-Warning "Failed to delete local tag '$Version': $detail"
            }

            throw
        }
    }

    Write-Host "Release tag ready: $Version"
    Write-Host "Notes source: $notesFullPath"
    Write-Host "Draft retained: $relativeNotesPath (release-notes/ is ignored by .gitignore; do not git add -f)"
    Write-Host "Next steps:"
    if ($SkipPush) {
        Write-Host "  - Push the tag to trigger release.yml: git push origin $Version"
    } else {
        Write-Host "  - Tag $Version was pushed; release.yml will build and publish the release."
    }
    Write-Host "  - Sync main when needed: git push origin main"
} finally {
    Pop-Location
}
