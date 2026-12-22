param(
    [string]$OutputDirectory = "",
    [switch]$SkipWebBuild
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "common.ps1")

$rootDir = Get-WuGestureRepoRoot

# 默认输出到仓库根目录的 artifacts\site；显式传入 -OutputDirectory 时按当前目录解析为绝对路径。
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $outputPath = Join-Path $rootDir "artifacts\site"
} elseif ([System.IO.Path]::IsPathRooted($OutputDirectory)) {
    $outputPath = [System.IO.Path]::GetFullPath($OutputDirectory)
} else {
    $outputPath = [System.IO.Path]::GetFullPath((Join-Path (Get-Location).Path $OutputDirectory))
}

$siteDirectory = Join-Path $rootDir "site"
$docsImagesDirectory = Join-Path $rootDir "docs\images"
$webDirectory = Join-Path $rootDir "src\WuGesture.App\Web"
$webNodeModulesDirectory = Join-Path $webDirectory "node_modules"
$webDistDirectory = Join-Path $webDirectory "dist"

if (-not (Test-Path -LiteralPath $siteDirectory -PathType Container)) {
    throw "预览站点源目录不存在：$siteDirectory"
}

if (-not (Test-Path -LiteralPath $docsImagesDirectory -PathType Container)) {
    throw "站点图片来源目录不存在：$docsImagesDirectory"
}

Write-Host "正在组装 GitHub Pages 预览站点"
Write-Host "输出目录: $outputPath"

# 清空并重建输出目录，保证每次构建都是干净产物。
Reset-WuGestureDirectory -Path $outputPath

# 1. 站点源文件：产品单页、共用样式与 demo 包装页。
Copy-Item -Path (Join-Path $siteDirectory "*") -Destination $outputPath -Recurse -Force

# 2. 站点图片统一取自 docs\images，复制为 assets\images，站点源目录内不另存副本。
$imagesOutputDirectory = Join-Path $outputPath "assets\images"
New-Item -ItemType Directory -Path $imagesOutputDirectory -Force | Out-Null
Copy-Item -Path (Join-Path $docsImagesDirectory "*") -Destination $imagesOutputDirectory -Recurse -Force

# 3. 前端构建产物：作为在线体验包装页 iframe 的嵌入目标。
if (-not $SkipWebBuild) {
    if (-not (Test-Path -LiteralPath $webNodeModulesDirectory -PathType Container)) {
        throw "未找到前端依赖目录 $webNodeModulesDirectory。请先在 src\WuGesture.App\Web 目录下执行 pnpm install（本机执行策略禁止 pnpm.ps1，请用 cmd /c ""pnpm install""）。"
    }

    Write-Host "构建前端界面（cmd /c pnpm build）"
    Push-Location $webDirectory
    try {
        Invoke-NativeCommand -Command "cmd" -Arguments @("/c", "pnpm build") -ErrorMessage "前端构建失败（cmd /c pnpm build 退出码 {0}）。"
    } finally {
        Pop-Location
    }
} else {
    Write-Host "跳过前端构建（-SkipWebBuild），复用现有 dist 目录。"
}

$webIndexPath = Join-Path $webDistDirectory "index.html"
if (-not (Test-Path -LiteralPath $webIndexPath -PathType Leaf)) {
    throw "未找到前端构建产物：$webIndexPath。请先执行前端构建（去掉 -SkipWebBuild）。"
}

$webAppOutputDirectory = Join-Path $outputPath "demo\app"
New-Item -ItemType Directory -Path $webAppOutputDirectory -Force | Out-Null
Copy-Item -Path (Join-Path $webDistDirectory "*") -Destination $webAppOutputDirectory -Recurse -Force

# 3.1 前端产物自身没有 favicon 声明：复制站点图标并在构建出的入口页注入引用，避免“新窗口打开”时回退请求域名根 favicon.ico 而 404。
foreach ($iconName in @("favicon.svg", "favicon.ico")) {
    Copy-Item -Path (Join-Path $siteDirectory $iconName) -Destination (Join-Path $webAppOutputDirectory $iconName) -Force
}

$webAppIndexPath = Join-Path $webAppOutputDirectory "index.html"
$webAppIndexContent = [System.IO.File]::ReadAllText($webAppIndexPath, [System.Text.Encoding]::UTF8)
if ($webAppIndexContent -notmatch 'rel=["'']icon["'']') {
    $iconTags = @"
    <link rel="icon" href="./favicon.ico" sizes="any" />
    <link rel="icon" href="./favicon.svg" type="image/svg+xml" />
"@
    $webAppIndexContent = $webAppIndexContent.Replace("</head>", "$iconTags`n  </head>")
    [System.IO.File]::WriteAllText($webAppIndexPath, $webAppIndexContent, (New-Object System.Text.UTF8Encoding($false)))
}

# 4. 校验部署所需的关键入口与素材，缺失时直接失败。
$requiredFiles = @(
    "index.html",
    "favicon.svg",
    "favicon.ico",
    "demo\index.html",
    "demo\app\index.html",
    "demo\app\favicon.svg",
    "demo\app\favicon.ico",
    "assets\images\yanshi.gif"
)

foreach ($relativePath in $requiredFiles) {
    $requiredPath = Join-Path $outputPath $relativePath
    if (-not (Test-Path -LiteralPath $requiredPath -PathType Leaf)) {
        throw "站点构建结果缺少必需文件：$requiredPath"
    }
}

$allFiles = @(Get-ChildItem -LiteralPath $outputPath -Recurse -File)
$webFiles = @(Get-ChildItem -LiteralPath $webAppOutputDirectory -Recurse -File)
$imageFiles = @(Get-ChildItem -LiteralPath $imagesOutputDirectory -Recurse -File)

Write-Host ""
Write-Host "预览站点构建完成:"
Write-Host $outputPath
Write-Host "文件总数: $($allFiles.Count)（前端构建产物 $($webFiles.Count) 个，站点图片 $($imageFiles.Count) 个）"
