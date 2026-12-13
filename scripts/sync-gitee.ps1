param(
    [string]$Remote = "gitee-origin",
    [string]$Branch = "main",
    [string]$Upstream = "origin",
    [switch]$SkipTags
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDir = Split-Path -Parent $scriptDir

Push-Location $rootDir
try {
    git remote get-url $Remote 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "Git remote '$Remote' does not exist. Add it first: git remote add $Remote <gitee-repository-url>"
    }

    Write-Host "Fetching $Upstream/$Branch for comparison"
    git fetch $Upstream $Branch --quiet
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to fetch $Branch from $Upstream, so local commits cannot be verified against GitHub."
    }

    $localCommit = (git rev-parse "refs/heads/$Branch").Trim()
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($localCommit)) {
        throw "Local branch $Branch does not exist."
    }

    $upstreamCommit = (git rev-parse --verify "refs/remotes/$Upstream/$Branch" 2>$null).Trim()
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($upstreamCommit)) {
        throw "Unable to resolve $Upstream/$Branch, so local commits cannot be verified against GitHub."
    }

    if ($localCommit -ne $upstreamCommit) {
        throw "Local $Branch is at $localCommit but $Upstream/$Branch is at $upstreamCommit. Push $Branch to $Upstream before syncing Gitee."
    }

    Write-Host "Pushing $Branch to $Remote"
    git push $Remote "refs/heads/${Branch}:refs/heads/$Branch"
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to push $Branch to $Remote. If Gitee has commits that GitHub does not, resolve them manually instead of force pushing."
    }

    if ($SkipTags) {
        Write-Host "Skipping tag sync (-SkipTags)."
    } else {
        $tags = @(git tag --list "v*")
        if ($tags.Count -eq 0) {
            Write-Host "No v* tags to sync."
        } else {
            $refspecs = @($tags | ForEach-Object {
                    $tag = $_
                    "refs/tags/${tag}:refs/tags/$tag"
                })
            Write-Host ("Pushing tags: " + ($tags -join ", "))
            git push $Remote @refspecs
            if ($LASTEXITCODE -ne 0) {
                throw "Failed to push tags to $Remote. If a tag points to a different commit on Gitee, resolve it manually."
            }
        }
    }

    Write-Host "Gitee sync complete: $Branch and tags mirrored to '$Remote'."
} finally {
    Pop-Location
}
