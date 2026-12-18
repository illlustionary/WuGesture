param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern("^v\d+(\.\d+){1,3}(-[0-9A-Za-z.-]+)?$")]
    [string]$NextVersion,
    [string]$OutputPath = "",
    [switch]$SkipFetch
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "common.ps1")

$rootDir = Get-WuGestureRepoRoot
$tagPattern = "^v\d+(\.\d+){1,3}(-[0-9A-Za-z.-]+)?$"

# 提交标题多为中文，统一按 UTF-8 解码 git 输出，避免写入草稿时乱码。
Set-WuGestureUtf8OutputEncoding

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $rootDir "release-notes\$NextVersion.md"
} elseif (-not [System.IO.Path]::IsPathRooted($OutputPath)) {
    $OutputPath = Join-Path (Get-Location).Path $OutputPath
}
$OutputPath = [System.IO.Path]::GetFullPath($OutputPath)
$relativeNotesPath = ([System.IO.Path]::GetRelativePath($rootDir, $OutputPath)).Replace("\", "/")

# 解析版本号：去掉 v 前缀与预发布后缀，数字段补齐到 4 位，便于逐段比较。
function ConvertTo-WuGestureComparableVersion {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Tag
    )

    $normalized = ConvertTo-WuGestureVersion -Version $Tag
    $prerelease = ""
    $dashIndex = $normalized.IndexOf("-")
    if ($dashIndex -ge 0) {
        $prerelease = $normalized.Substring($dashIndex + 1)
        $normalized = $normalized.Substring(0, $dashIndex)
    }

    $numbers = @($normalized.Split(".") | ForEach-Object { [int]$_ })
    while ($numbers.Count -lt 4) {
        $numbers += 0
    }

    return [pscustomobject]@{
        Numbers    = $numbers
        Prerelease = $prerelease
    }
}

# 比较两个版本标签：Left 大于 Right 返回 1，小于返回 -1，相同返回 0。
# 数字段相同时，无预发布后缀的正式版大于带后缀的预发布版。
function Compare-WuGestureVersion {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Left,
        [Parameter(Mandatory = $true)]
        [string]$Right
    )

    $leftVersion = ConvertTo-WuGestureComparableVersion -Tag $Left
    $rightVersion = ConvertTo-WuGestureComparableVersion -Tag $Right
    for ($i = 0; $i -lt 4; $i++) {
        if ($leftVersion.Numbers[$i] -ne $rightVersion.Numbers[$i]) {
            if ($leftVersion.Numbers[$i] -gt $rightVersion.Numbers[$i]) {
                return 1
            }

            return -1
        }
    }

    if ([string]::IsNullOrEmpty($leftVersion.Prerelease) -and [string]::IsNullOrEmpty($rightVersion.Prerelease)) {
        return 0
    }

    if ([string]::IsNullOrEmpty($leftVersion.Prerelease)) {
        return 1
    }

    if ([string]::IsNullOrEmpty($rightVersion.Prerelease)) {
        return -1
    }

    return [Math]::Sign([string]::Compare($leftVersion.Prerelease, $rightVersion.Prerelease, [System.StringComparison]::OrdinalIgnoreCase))
}

Push-Location $rootDir
try {
    if ($SkipFetch) {
        Write-Host "Skipping git fetch (-SkipFetch)."
    } else {
        Write-Host "Fetching tags from origin"
        Invoke-NativeCommand -Command git -Arguments @("fetch", "origin", "--tags", "--quiet") -ErrorMessage "Unable to fetch tags from origin. Check the network or pass -SkipFetch to use local tags."
    }

    $allTags = @(Invoke-NativeCommand -Command git -Arguments @("tag", "--list", "v*", "--sort=-v:refname") -ErrorMessage "Unable to list Git tags.")
    $releaseTags = @($allTags | ForEach-Object { ([string]$_).Trim() } | Where-Object { $_ -match $tagPattern })

    $previousTag = $null
    if ($releaseTags.Count -eq 0) {
        Write-Warning "No release tag matching $tagPattern was found; the draft will be generated from the entire HEAD history."
    } else {
        $previousTag = $releaseTags[0]
        if ((Compare-WuGestureVersion -Left $NextVersion -Right $previousTag) -le 0) {
            $previousNumbers = (ConvertTo-WuGestureComparableVersion -Tag $previousTag).Numbers
            $nextMinor = "v$($previousNumbers[0]).$($previousNumbers[1] + 1).0"
            $nextPatch = "v$($previousNumbers[0]).$($previousNumbers[1]).$($previousNumbers[2] + 1)"
            throw "NextVersion '$NextVersion' must be greater than the latest release tag '$previousTag'. Pass the next version explicitly: -NextVersion $nextPatch for fixes or small UX tweaks, or -NextVersion $nextMinor for new user-facing features."
        }
    }

    $commitRange = if ($null -eq $previousTag) { "HEAD" } else { "$previousTag..HEAD" }
    $logLines = @(Invoke-NativeCommand -Command git -Arguments @("log", $commitRange, "--pretty=format:%h%x09%s") -ErrorMessage "Unable to read commits for range $commitRange.")

    $groups = [ordered]@{
        "新增" = @()
        "修复" = @()
        "改进" = @()
    }
    $referenceCommits = @()
    $commitCount = 0

    foreach ($line in $logLines) {
        if ([string]::IsNullOrWhiteSpace($line)) {
            continue
        }

        $commitCount++
        $parts = ([string]$line).Split("`t", 2)
        $hash = $parts[0].Trim()
        $subject = if ($parts.Count -gt 1) { $parts[1].Trim() } else { "" }
        $type = ""
        if ($subject -match "^(?<type>[A-Za-z]+)(?:\([^)]*\))?!?:\s*(?<text>.+)$") {
            $type = $Matches["type"].ToLowerInvariant()
        }

        $entry = "- $subject ($hash)"
        switch ($type) {
            "feat" { $groups["新增"] += $entry }
            "fix" { $groups["修复"] += $entry }
            "perf" { $groups["改进"] += $entry }
            "refactor" { $groups["改进"] += $entry }
            default { $referenceCommits += $entry }
        }
    }

    $diffStatLines = @()
    if ($null -ne $previousTag) {
        $diffStatLines = @(Invoke-NativeCommand -Command git -Arguments @("diff", "--stat", "$previousTag..HEAD") -ErrorMessage "Unable to read the diff stat for $previousTag..HEAD.")
    }

    $draftLines = @()
    $draftLines += "<!--"
    $draftLines += "草稿：由 scripts/draft-release-notes.ps1 根据 $commitRange 的提交自动生成，仅供人工改写，请勿直接提交或发布。"
    $draftLines += ""
    $draftLines += "后续步骤："
    $draftLines += "1. 审核并改写下方内容：用面向用户的表述替换自动生成的条目，可合并、拆分或删除。"
    $draftLines += "2. 删除本 HTML 注释、末尾的「参考」区以及所有占位提示；不要写入校验行，打包时会自动追加。"
    $draftLines += "3. 把最终正文完整展示给用户审查确认；未经用户确认不得创建或推送标签。"
    $draftLines += "4. 确认后在仓库根目录发行：.\scripts\tag-release.ps1 -Version $NextVersion（或 git tag -a $NextVersion -F $relativeNotesPath 后推送标签）。"
    $draftLines += "5. 草稿保留在本地 $relativeNotesPath（release-notes/ 已被 .gitignore 忽略，勿用 git add -f）；需要时用 git push origin main 同步 main。"
    $draftLines += "-->"
    $draftLines += ""
    $draftLines += "# WuGesture $NextVersion 更新说明"
    $draftLines += ""
    $draftLines += "> 草稿：以下条目由提交记录生成，请改写成面向用户的说明；发布前删除本提示、顶部注释和末尾「参考」区。"

    foreach ($groupName in $groups.Keys) {
        $draftLines += ""
        $draftLines += "## $groupName"
        $draftLines += ""
        if ($groups[$groupName].Count -eq 0) {
            $draftLines += "- （暂无，可删除本节）"
        } else {
            $draftLines += $groups[$groupName]
        }
    }

    $draftLines += ""
    $draftLines += "## 参考（发布前删除）"
    $draftLines += ""
    $draftLines += "### 差异摘要"
    $draftLines += ""
    if ($diffStatLines.Count -eq 0) {
        $draftLines += "（无差异摘要。）"
    } else {
        $draftLines += '```text'
        $draftLines += $diffStatLines
        $draftLines += '```'
    }
    $draftLines += ""
    $draftLines += "### 未归入面向用户分组的提交"
    $draftLines += ""
    if ($referenceCommits.Count -eq 0) {
        $draftLines += "（无。）"
    } else {
        $draftLines += $referenceCommits
    }

    $outputDirectory = Split-Path -Parent $OutputPath
    if (-not [string]::IsNullOrWhiteSpace($outputDirectory) -and -not (Test-Path -LiteralPath $outputDirectory)) {
        New-Item -ItemType Directory -Path $outputDirectory | Out-Null
    }

    Set-Content -LiteralPath $OutputPath -Value $draftLines -Encoding utf8

    Write-Host "Release notes draft written: $OutputPath"
    Write-Host "Range: $commitRange ($commitCount commit(s))"
    Write-Host "Next steps:"
    Write-Host "  1. Review and rewrite $relativeNotesPath for end users; remove the HTML comment and the reference section."
    Write-Host "  2. Show the final notes to the user and get explicit confirmation before publishing."
    Write-Host "  3. .\scripts\tag-release.ps1 -Version $NextVersion (or git tag -a $NextVersion -F $relativeNotesPath, then push the tag)"
    Write-Host "  4. The draft stays local in release-notes/ (ignored by .gitignore; do not git add -f)."
    Write-Host "  5. Push main separately when needed: git push origin main"
} finally {
    Pop-Location
}
