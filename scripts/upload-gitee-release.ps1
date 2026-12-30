param(
    [Parameter(Mandatory = $true)]
    [string]$Repository,
    [Parameter(Mandatory = $true)]
    [string]$Token,
    [Parameter(Mandatory = $true)]
    [string]$Version,
    [Parameter(Mandatory = $true)]
    [string]$NotesPath,
    [Parameter(Mandatory = $true)]
    [string[]]$AssetPath,
    [string]$TargetCommitish = "main"
)

$ErrorActionPreference = "Stop"

$encodedRepository = ($Repository -split "/" | ForEach-Object { [uri]::EscapeDataString($_) }) -join "/"
# 令牌只放在请求头中，避免出现在 URL 查询串、代理日志或错误记录里。
$headers = @{ Authorization = "Bearer $Token" }
$releaseEndpoint = "https://gitee.com/api/v5/repos/$encodedRepository/releases"
$notes = Get-Content -LiteralPath $NotesPath -Raw

$release = Invoke-RestMethod -Method Post -Uri $releaseEndpoint -Headers $headers -ContentType "application/json" -Body (@{
        tag_name = $Version
        target_commitish = $TargetCommitish
        name = "WuGesture $Version"
        body = $notes
    } | ConvertTo-Json)

$uploadEndpoint = "https://gitee.com/api/v5/repos/$encodedRepository/releases/$($release.id)/attach_files"
foreach ($asset in $AssetPath) {
    Invoke-RestMethod -Method Post -Uri $uploadEndpoint -Headers $headers -Form @{ file = Get-Item -LiteralPath $asset } | Out-Null
}

Write-Host "Uploaded $Version to Gitee repository $Repository."
