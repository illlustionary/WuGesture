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

# 发行标签格式（vX.Y、vX.Y.Z、vX.Y.Z.B，可带预发布后缀）；各发行脚本共用同一规则。
function Test-WuGestureReleaseTag {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Tag,
        [switch]$AllowOptionalVPrefix
    )

    $pattern = if ($AllowOptionalVPrefix) {
        '^v?\d+(\.\d+){1,3}(-[0-9A-Za-z.-]+)?$'
    } else {
        '^v\d+(\.\d+){1,3}(-[0-9A-Za-z.-]+)?$'
    }
    return $Tag -cmatch $pattern
}

# 把用户传入的路径（可为相对当前目录的相对路径）解析为绝对路径。
function Resolve-WuGestureInputPath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path,
        [string]$BaseDirectory = (Get-Location).Path
    )

    if ([System.IO.Path]::IsPathRooted($Path)) {
        return [System.IO.Path]::GetFullPath($Path)
    }

    return [System.IO.Path]::GetFullPath((Join-Path $BaseDirectory $Path))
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

# 解析用于比较的发行版本号：去掉 v 前缀并拆出预发布后缀，数字段补齐到 4 位。
# 注意：这里允许预发布标签，并把同数字段的预发布版排在正式版之前；
# 运行时的 AppVersionComparer 只接受正式版本标签（拒绝预发布标签用于更新判断），
# 两者语义不同，不要合并。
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

# 比较两个发行版本标签：Left 大于 Right 返回 1，小于返回 -1，相同返回 0。
# 数字段相同时，无预发布后缀的正式版大于带后缀的预发布版；
# 两侧都有预发布后缀时按不区分大小写的序数顺序比较。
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

# 关闭正在运行的 WuGesture 并等待进程结束，避免构建/发布时输出文件被锁定。
# 优先用 WuGesture.exe --exit 请求正常退出（普通权限也能关闭管理员实例），超时后再回退强制结束；
# 便携实例的 --exit 对象名按数据目录生成，必须使用运行中实例自身的 exe（读不到 Path 时需显式传 -ExePath）。
function Stop-WuGestureProcess {
    param(
        [string]$ExePath = "",
        [int]$TimeoutSeconds = 12
    )

    $running = @(Get-Process -Name "WuGesture" -ErrorAction SilentlyContinue)
    if ($running.Count -eq 0) {
        return
    }

    $ids = @($running | Select-Object -ExpandProperty Id)
    Write-Host "Stopping running WuGesture process(es): $($ids -join ', ')"

    $candidates = @()
    if (-not [string]::IsNullOrWhiteSpace($ExePath)) {
        $candidates += $ExePath
    }
    $candidates += @($running | ForEach-Object { $_.Path } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
    $repoRoot = Get-WuGestureRepoRoot
    $candidates += @(
        (Join-Path $repoRoot "artifacts\debug\WuGesture\WuGesture.exe"),
        (Join-Path $repoRoot "artifacts\publish\WuGesture\WuGesture.exe")
    )

    $requestExe = $null
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            $requestExe = $candidate
            break
        }
    }

    if ($requestExe) {
        try {
            & $requestExe --exit | Out-Null
        } catch {
            Write-Warning "Unable to send exit request with '$requestExe': $($_.Exception.Message)"
        }
    }

    $remaining = @($running)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    do {
        Start-Sleep -Milliseconds 200
        $remaining = @(Get-Process -Name "WuGesture" -ErrorAction SilentlyContinue | Where-Object { $ids -contains $_.Id })
        if ($remaining.Count -eq 0) {
            return
        }
    } while ((Get-Date) -lt $deadline)

    Write-Warning "WuGesture did not exit after the exit request; forcing termination."
    foreach ($process in $remaining) {
        try {
            Stop-Process -Id $process.Id -Force -ErrorAction Stop
        } catch {
            throw "Unable to close WuGesture (PID $($process.Id)): $($_.Exception.Message). If it runs as administrator, run 'WuGesture.exe --exit' from its installation directory (required for portable instances), or close it manually."
        }
    }

    $deadline = (Get-Date).AddSeconds(10)
    do {
        Start-Sleep -Milliseconds 200
        $remaining = @(Get-Process -Name "WuGesture" -ErrorAction SilentlyContinue | Where-Object { $ids -contains $_.Id })
        if ($remaining.Count -eq 0) {
            return
        }
    } while ((Get-Date) -lt $deadline)

    throw "WuGesture process(es) still running after forced termination: $((@($remaining | Select-Object -ExpandProperty Id)) -join ', ')."
}
