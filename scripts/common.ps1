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
