# scripts 目录下各脚本共享的辅助函数。
# 用法：先设置 $ErrorActionPreference，再 dot-source 本文件：
#   $ErrorActionPreference = "Stop"
#   . (Join-Path $PSScriptRoot "common.ps1")
# 注意：src\WuGesture.App\Updater\apply-update.ps1 需要兼容 Windows PowerShell 5.1，不引用本文件。

# 返回仓库根目录。common.ps1 固定位于仓库的 scripts 目录下，
# 因此无论调用方当前工作目录是什么，都能定位到仓库根目录。
function Get-WuGestureRepoRoot {
    return (Split-Path -Parent $PSScriptRoot)
}

# 清空并重建输出目录。默认删除目录本身后重新创建；
# 传入 -KeepRoot 时保留目录本身，只清空其中内容。
function Reset-WuGestureDirectory {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path,
        [switch]$KeepRoot
    )

    if (Test-Path -LiteralPath $Path) {
        if ($KeepRoot) {
            Get-ChildItem -LiteralPath $Path -Force | Remove-Item -Recurse -Force
        } else {
            Remove-Item -LiteralPath $Path -Recurse -Force
        }
    }

    if (-not (Test-Path -LiteralPath $Path)) {
        New-Item -ItemType Directory -Path $Path | Out-Null
    }
}

# 规范化发行版本号：去掉可选的 v 前缀；
# 传入 -WithoutPrerelease 时同时去掉 -beta 之类的预发布后缀。
function ConvertTo-WuGestureVersion {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Version,
        [switch]$WithoutPrerelease
    )

    $normalized = $Version.Trim()
    if ($normalized.StartsWith("v")) {
        $normalized = $normalized.Substring(1)
    }

    if ($WithoutPrerelease) {
        $normalized = $normalized.Split("-")[0]
    }

    return $normalized
}

# 执行原生命令并检查退出码。失败时抛出 -ErrorMessage；
# 错误信息中的 {0} 会被替换为实际退出码，便于保持各脚本原有的报错文本。
function Invoke-NativeCommand {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Command,
        [string[]]$Arguments = @(),
        [string]$ErrorMessage = ""
    )

    & $Command @Arguments
    $exitCode = $LASTEXITCODE
    if ($exitCode -ne 0) {
        if ([string]::IsNullOrWhiteSpace($ErrorMessage)) {
            $ErrorMessage = "$Command 执行失败，退出码 $exitCode。"
        } else {
            $ErrorMessage = $ErrorMessage.Replace("{0}", [string]$exitCode)
        }

        throw $ErrorMessage
    }
}

# 让原生命令（如 git）的输出按 UTF-8 解码，避免中文在 GBK 控制台下变成乱码。
# 没有控制台句柄时设置可能失败，此时保持现状即可。
function Set-WuGestureUtf8OutputEncoding {
    try {
        [Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
    } catch {
    }
}

# 读取附注标签正文作为发行更新说明。标签不存在、是轻量标签或正文为空时直接抛错，
# 让 package-release.ps1 在开始构建前失败，并提示改用带 -F 的附注标签。
function Get-WuGestureTagReleaseNotesBody {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Tag
    )

    Set-WuGestureUtf8OutputEncoding

    $tagRef = "refs/tags/$Tag"
    $verifyOutput = @(& git rev-parse -q --verify $tagRef 2>&1)
    $exitCode = $LASTEXITCODE
    if ($exitCode -ne 0) {
        $detail = (($verifyOutput | ForEach-Object { [string]$_ }) -join "`n").Trim()
        $message = "Git tag '$Tag' does not exist. Create an annotated tag with the release notes first: git tag -a $Tag -F release-notes/$Tag.md"
        if (-not [string]::IsNullOrWhiteSpace($detail)) {
            $message = "$message ($detail)"
        }

        throw $message
    }

    # 轻量标签直接指向提交，%(contents) 会回退成提交说明而不是标签正文，必须先确认标签对象类型。
    $typeOutput = @(& git cat-file -t $tagRef 2>&1)
    $exitCode = $LASTEXITCODE
    $objectType = (($typeOutput | ForEach-Object { [string]$_ }) -join "`n").Trim()
    if ($exitCode -ne 0) {
        throw "Unable to inspect Git tag '$Tag' (git cat-file exited with code $exitCode): $objectType"
    }

    if ($objectType -ne "tag") {
        throw "Git tag '$Tag' is not an annotated tag (it is a lightweight tag, which cannot carry release notes). Recreate it as an annotated tag with user-facing notes: git tag -a $Tag -F release-notes/$Tag.md. Packaging aborted."
    }

    $contentsOutput = @(& git tag -l --format="%(contents)" -- $Tag 2>&1)
    $exitCode = $LASTEXITCODE
    if ($exitCode -ne 0) {
        $detail = (($contentsOutput | ForEach-Object { [string]$_ }) -join "`n").Trim()
        throw "Unable to read the release notes from Git tag '$Tag' (git tag exited with code $exitCode): $detail"
    }

    $body = (($contentsOutput | ForEach-Object { [string]$_ }) -join "`n").Trim()
    if ([string]::IsNullOrWhiteSpace($body)) {
        throw "Git tag '$Tag' has no release notes body (it is a lightweight tag or its message is empty). Recreate it as an annotated tag with user-facing notes: git tag -a $Tag -F release-notes/$Tag.md. Packaging aborted."
    }

    return $body
}
