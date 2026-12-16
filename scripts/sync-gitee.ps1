param(
    [string]$Remote = "gitee-origin",
    [string]$Branch = "main",
    [string]$Upstream = "origin",
    [switch]$SkipTags
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "common.ps1")

$rootDir = Get-WuGestureRepoRoot

Push-Location $rootDir
try {
    Invoke-NativeCommand -Command git -Arguments @("remote", "get-url", $Remote) -ErrorMessage "Git remote '$Remote' does not exist. Add it first: git remote add $Remote <gitee-repository-url>" | Out-Null

    Write-Host "Fetching $Upstream/$Branch for comparison"
    Invoke-NativeCommand -Command git -Arguments @("fetch", $Upstream, $Branch, "--quiet") -ErrorMessage "Unable to fetch $Branch from $Upstream, so local commits cannot be verified against GitHub."

    $localCommit = (Invoke-NativeCommand -Command git -Arguments @("rev-parse", "refs/heads/$Branch") -ErrorMessage "Local branch $Branch does not exist.").Trim()

    $upstreamCommit = (Invoke-NativeCommand -Command git -Arguments @("rev-parse", "--verify", "refs/remotes/$Upstream/$Branch") -ErrorMessage "Unable to resolve $Upstream/$Branch, so local commits cannot be verified against GitHub.").Trim()

    if ($localCommit -ne $upstreamCommit) {
        throw "Local $Branch is at $localCommit but $Upstream/$Branch is at $upstreamCommit. Push $Branch to $Upstream before syncing Gitee."
    }

    Write-Host "Pushing $Branch to $Remote"
    Invoke-NativeCommand -Command git -Arguments @("push", $Remote, "refs/heads/${Branch}:refs/heads/$Branch") -ErrorMessage "Failed to push $Branch to $Remote. If Gitee has commits that GitHub does not, resolve them manually instead of force pushing."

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
            Invoke-NativeCommand -Command git -Arguments (@("push", $Remote) + $refspecs) -ErrorMessage "Failed to push tags to $Remote. If a tag points to a different commit on Gitee, resolve it manually."
        }
    }

    Write-Host "Gitee sync complete: $Branch and tags mirrored to '$Remote'."
} finally {
    Pop-Location
}
