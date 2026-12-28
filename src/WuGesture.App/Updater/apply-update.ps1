param(
    [Parameter(Mandatory = $true)][int]$ProcessId,
    [Parameter(Mandatory = $true)][string]$InstallDir,
    [Parameter(Mandatory = $true)][string]$StagingDir,
    [Parameter(Mandatory = $true)][string]$BackupDir,
    [string]$LaunchArguments = "",
    [Parameter(Mandatory = $true)][string]$LogPath,
    [string]$StashPath = "",
    [string]$ExtensionsStashPath = ""
)

$ErrorActionPreference = "Stop"
$swapped = $false
$hasPortableStash = $false
$hasPortableExtensionsStash = $false
$portableSettingsFileName = "wugesture.settings.json"
$extensionsFolderName = "extensions"

if ([string]::IsNullOrWhiteSpace($StashPath)) {
    $localAppData = [Environment]::GetFolderPath([Environment+SpecialFolder]::LocalApplicationData)
    $StashPath = Join-Path (Join-Path (Join-Path $localAppData "WuGesture") "portable-update-stash") $portableSettingsFileName
}

$stashDirectory = Split-Path -Parent $StashPath
if ([string]::IsNullOrWhiteSpace($ExtensionsStashPath)) {
    $ExtensionsStashPath = Join-Path $stashDirectory $extensionsFolderName
}

function Write-UpdateLog([string]$Message) {
    try {
        $line = "[{0}] {1}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $Message
        Add-Content -LiteralPath $LogPath -Value $line -Encoding UTF8
    } catch {
    }
}

function Test-ProcessAlive([int]$Id) {
    return [bool](Get-Process -Id $Id -ErrorAction SilentlyContinue)
}

function Remove-DirectoryWithRetry([string]$Path) {
    for ($attempt = 0; $attempt -lt 10; $attempt++) {
        try {
            if (Test-Path -LiteralPath $Path) {
                Remove-Item -LiteralPath $Path -Recurse -Force -ErrorAction Stop
            }

            return $true
        } catch {
            Start-Sleep -Milliseconds 500
        }
    }

    return $false
}

function Start-WuGesture([string]$ExePath, [string]$Arguments) {
    if ([string]::IsNullOrWhiteSpace($Arguments)) {
        return Start-Process -FilePath $ExePath -WorkingDirectory (Split-Path -Parent $ExePath) -PassThru
    }

    return Start-Process -FilePath $ExePath -ArgumentList $Arguments -WorkingDirectory (Split-Path -Parent $ExePath) -PassThru
}

function Test-FilesMatch([string]$LeftPath, [string]$RightPath) {
    try {
        if (-not (Test-Path -LiteralPath $LeftPath -PathType Leaf) -or -not (Test-Path -LiteralPath $RightPath -PathType Leaf)) {
            return $false
        }

        $left = Get-Item -LiteralPath $LeftPath -ErrorAction Stop
        $right = Get-Item -LiteralPath $RightPath -ErrorAction Stop
        if ($left.Length -ne $right.Length) {
            return $false
        }

        $leftHash = (Get-FileHash -LiteralPath $LeftPath -Algorithm SHA256 -ErrorAction Stop).Hash
        $rightHash = (Get-FileHash -LiteralPath $RightPath -Algorithm SHA256 -ErrorAction Stop).Hash
        return ($leftHash -eq $rightHash)
    } catch {
        return $false
    }
}

function Test-DirectoriesMatch([string]$LeftPath, [string]$RightPath) {
    try {
        if (-not (Test-Path -LiteralPath $LeftPath -PathType Container) -or
            -not (Test-Path -LiteralPath $RightPath -PathType Container)) {
            return $false
        }

        $leftRoot = (Resolve-Path -LiteralPath $LeftPath).ProviderPath.TrimEnd('\')
        $rightRoot = (Resolve-Path -LiteralPath $RightPath).ProviderPath.TrimEnd('\')
        $leftFiles = @(Get-ChildItem -LiteralPath $LeftPath -Recurse -File -Force -ErrorAction Stop)
        $rightFiles = @(Get-ChildItem -LiteralPath $RightPath -Recurse -File -Force -ErrorAction Stop)
        if ($leftFiles.Count -ne $rightFiles.Count) {
            return $false
        }

        foreach ($file in $leftFiles) {
            $relative = $file.FullName.Substring($leftRoot.Length).TrimStart('\')
            $rightFile = Join-Path $rightRoot $relative
            if (-not (Test-FilesMatch $file.FullName $rightFile)) {
                return $false
            }
        }

        return $true
    } catch {
        return $false
    }
}

function Remove-UpdateStash {
    try {
        if (-not [string]::IsNullOrWhiteSpace($stashDirectory) -and (Test-Path -LiteralPath $stashDirectory)) {
            Remove-Item -LiteralPath $stashDirectory -Recurse -Force -ErrorAction Stop
        }
    } catch {
        Write-UpdateLog "Unable to remove portable update stash: $_"
    }
}

function Save-PortableExtensionsToStash([string]$ExtensionsPath) {
    try {
        if (Test-Path -LiteralPath $ExtensionsStashPath) {
            Write-UpdateLog "Removing residual portable extensions stash at $ExtensionsStashPath."
            Remove-Item -LiteralPath $ExtensionsStashPath -Recurse -Force -ErrorAction Stop
        }

        if (-not (Test-Path -LiteralPath $stashDirectory -PathType Container)) {
            New-Item -ItemType Directory -Path $stashDirectory -Force -ErrorAction Stop | Out-Null
        }

        New-Item -ItemType Directory -Path $ExtensionsStashPath -Force -ErrorAction Stop | Out-Null
        Get-ChildItem -LiteralPath $ExtensionsPath -Force -ErrorAction Stop | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination $ExtensionsStashPath -Recurse -Force -ErrorAction Stop
        }

        if (-not (Test-DirectoriesMatch $ExtensionsPath $ExtensionsStashPath)) {
            throw "Portable extensions stash verification failed."
        }

        Write-UpdateLog "Stashed portable extensions to $ExtensionsStashPath and verified."
    } catch {
        if (Test-Path -LiteralPath $ExtensionsStashPath) {
            try {
                Remove-Item -LiteralPath $ExtensionsStashPath -Recurse -Force -ErrorAction Stop
            } catch {
            }
        }

        throw "Unable to stash portable extensions before the update: $_"
    }
}

function Restore-PortableExtensionsFromStash([string]$TargetDirectory) {
    if (-not (Test-Path -LiteralPath $ExtensionsStashPath -PathType Container)) {
        Write-UpdateLog "Portable extensions stash directory was not found at $ExtensionsStashPath."
        return $false
    }

    $targetPath = Join-Path $TargetDirectory $extensionsFolderName
    $tempPath = Join-Path $TargetDirectory (".wugesture-extensions-restore-" + [Guid]::NewGuid().ToString("N"))
    try {
        New-Item -ItemType Directory -Path $tempPath -Force -ErrorAction Stop | Out-Null
        Get-ChildItem -LiteralPath $ExtensionsStashPath -Force -ErrorAction Stop | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination $tempPath -Recurse -Force -ErrorAction Stop
        }

        if (-not (Test-DirectoriesMatch $ExtensionsStashPath $tempPath)) {
            throw "Portable extensions temporary restore verification failed."
        }

        if (Test-Path -LiteralPath $targetPath) {
            Remove-Item -LiteralPath $targetPath -Recurse -Force -ErrorAction Stop
        }

        Move-Item -LiteralPath $tempPath -Destination $targetPath -ErrorAction Stop
        if (-not (Test-DirectoriesMatch $ExtensionsStashPath $targetPath)) {
            throw "Portable extensions restore verification failed."
        }

        Write-UpdateLog "Restored portable extensions from stash to $targetPath and verified."
        return $true
    } catch {
        Write-UpdateLog "Unable to restore portable extensions from stash into ${TargetDirectory}: $_"
        if (Test-Path -LiteralPath $tempPath) {
            try {
                Remove-Item -LiteralPath $tempPath -Recurse -Force -ErrorAction Stop
            } catch {
            }
        }

        return $false
    }
}

function Save-PortableSettingsToStash([string]$SettingsPath) {
    $stashDirectory = Split-Path -Parent $StashPath
    try {
        if (Test-Path -LiteralPath $StashPath) {
            Write-UpdateLog "Removing residual portable settings stash at $StashPath."
            Remove-Item -LiteralPath $StashPath -Force -ErrorAction Stop
        }

        if (-not (Test-Path -LiteralPath $stashDirectory -PathType Container)) {
            New-Item -ItemType Directory -Path $stashDirectory -Force -ErrorAction Stop | Out-Null
        }

        # Copy rather than move: the original settings file stays in the installation and its backup until
        # the update succeeds, while the stash provides a fixed, cross-drive recovery copy.
        Copy-Item -LiteralPath $SettingsPath -Destination $StashPath -Force -ErrorAction Stop
        if (-not (Test-FilesMatch $SettingsPath $StashPath)) {
            throw "Portable settings stash verification failed."
        }

        Write-UpdateLog "Stashed portable settings to $StashPath and verified."
    } catch {
        if (Test-Path -LiteralPath $StashPath) {
            try {
                Remove-Item -LiteralPath $StashPath -Force -ErrorAction Stop
            } catch {
            }
        }

        throw "Unable to stash portable settings before the update: $_"
    }
}

function Restore-PortableSettingsFromStash([string]$TargetDirectory) {
    if (-not (Test-Path -LiteralPath $StashPath -PathType Leaf)) {
        Write-UpdateLog "Portable settings stash file was not found at $StashPath."
        return $false
    }

    $targetPath = Join-Path $TargetDirectory $portableSettingsFileName
    if (Test-FilesMatch $StashPath $targetPath) {
        Write-UpdateLog "Portable settings at $targetPath already match the stash."
        return $true
    }

    $tempPath = Join-Path $TargetDirectory (".wugesture-restore-" + [Guid]::NewGuid().ToString("N") + ".tmp")
    try {
        Copy-Item -LiteralPath $StashPath -Destination $tempPath -Force -ErrorAction Stop
        if (-not (Test-FilesMatch $StashPath $tempPath)) {
            throw "Portable settings temporary restore verification failed."
        }

        if (Test-Path -LiteralPath $targetPath) {
            Remove-Item -LiteralPath $targetPath -Recurse -Force -ErrorAction Stop
        }

        Move-Item -LiteralPath $tempPath -Destination $targetPath -ErrorAction Stop
        if (-not (Test-FilesMatch $StashPath $targetPath)) {
            throw "Portable settings restore verification failed."
        }

        Write-UpdateLog "Restored portable settings from stash to $targetPath and verified."
        return $true
    } catch {
        Write-UpdateLog "Unable to restore portable settings from stash into ${TargetDirectory}: $_"
        if (Test-Path -LiteralPath $tempPath) {
            try {
                Remove-Item -LiteralPath $tempPath -Force -ErrorAction Stop
            } catch {
            }
        }

        return $false
    }
}

function Restore-PreviousVersion {
    if (-not (Test-Path -LiteralPath $BackupDir)) {
        return
    }

    Write-UpdateLog "Restoring the previous version from $BackupDir."
    Remove-DirectoryWithRetry $InstallDir | Out-Null
    try {
        Move-Item -LiteralPath $BackupDir -Destination $InstallDir -ErrorAction Stop
        Write-UpdateLog "Previous version restored."
    } catch {
        Write-UpdateLog "Unable to restore the previous version: $_"
        return
    }

    if (Test-Path -LiteralPath $StashPath -PathType Leaf) {
        if (Restore-PortableSettingsFromStash $InstallDir) {
            Remove-UpdateStash
        } else {
            Write-UpdateLog "Portable settings stash kept at $StashPath for recovery."
        }
    } elseif (Test-Path -LiteralPath $ExtensionsStashPath) {
        Remove-UpdateStash
    }

    try {
        $null = Start-WuGesture (Join-Path $InstallDir "WuGesture.exe") $LaunchArguments
        Write-UpdateLog "Previous version restarted."
    } catch {
        Write-UpdateLog "Previous version was restored but could not be restarted: $_"
    }
}

try {
    Write-UpdateLog "Waiting for process $ProcessId to exit."
    for ($attempt = 0; $attempt -lt 240 -and (Test-ProcessAlive $ProcessId); $attempt++) {
        Start-Sleep -Milliseconds 250
    }

    if (Test-ProcessAlive $ProcessId) {
        throw "The running application did not exit in time."
    }

    # Give WebView2 child processes and antivirus scanners a moment to release file handles.
    Start-Sleep -Milliseconds 400

    $portableSettingsPath = Join-Path $InstallDir $portableSettingsFileName
    $portableExtensionsPath = Join-Path $InstallDir $extensionsFolderName
    if (Test-Path -LiteralPath $portableSettingsPath -PathType Leaf) {
        # Clear any stash left by an interrupted previous update before saving the current files.
        Remove-UpdateStash
        Save-PortableSettingsToStash $portableSettingsPath
        $hasPortableStash = $true

        if (Test-Path -LiteralPath $portableExtensionsPath -PathType Container) {
            Save-PortableExtensionsToStash $portableExtensionsPath
            $hasPortableExtensionsStash = $true
        } else {
            Write-UpdateLog "No portable extensions directory found in $InstallDir."
        }
    } else {
        Write-UpdateLog "No portable settings file found in $InstallDir; continuing a standard update."
        if (Test-Path -LiteralPath $stashDirectory) {
            Write-UpdateLog "Removing stale portable update stash at $stashDirectory."
            Remove-UpdateStash
        }
    }

    Write-UpdateLog "Moving the current installation aside."
    $moved = $false
    for ($attempt = 0; $attempt -lt 20 -and -not $moved; $attempt++) {
        try {
            if (Test-Path -LiteralPath $BackupDir) {
                Remove-DirectoryWithRetry $BackupDir | Out-Null
            }

            Move-Item -LiteralPath $InstallDir -Destination $BackupDir -ErrorAction Stop
            $moved = $true
        } catch {
            Start-Sleep -Milliseconds 500
        }
    }

    if (-not $moved) {
        throw "Unable to move the current installation aside."
    }

    try {
        Move-Item -LiteralPath $StagingDir -Destination $InstallDir -ErrorAction Stop
        $swapped = $true
    } catch {
        Write-UpdateLog "Moving the new version into place failed: $_"
        Restore-PreviousVersion
        throw "Unable to move the new version into place."
    }

    $exePath = Join-Path $InstallDir "WuGesture.exe"
    if (-not (Test-Path -LiteralPath $exePath)) {
        throw "The new installation does not contain WuGesture.exe."
    }

    # The update package must not bring its own settings file; remove any stray copy before restoring the
    # user's portable settings or starting a standard-mode update.
    $installSettingsPath = Join-Path $InstallDir $portableSettingsFileName
    if (Test-Path -LiteralPath $installSettingsPath) {
        Write-UpdateLog "Removing settings file provided by the update package at $installSettingsPath."
        Remove-Item -LiteralPath $installSettingsPath -Recurse -Force -ErrorAction Stop
    }

    if ($hasPortableStash) {
        if (-not (Restore-PortableSettingsFromStash $InstallDir)) {
            throw "Unable to restore portable settings into the new installation."
        }
    } else {
        Write-UpdateLog "No portable settings stash to restore for the new installation."
    }

    if ($hasPortableExtensionsStash) {
        if (-not (Restore-PortableExtensionsFromStash $InstallDir)) {
            throw "Unable to restore portable extensions into the new installation."
        }
    } else {
        Write-UpdateLog "No portable extensions stash to restore for the new installation."
    }

    Write-UpdateLog "Starting the updated application."
    # The restart flag makes the new version open the settings window on the About page so the user can see
    # that the update finished. It is only appended here, after the files were replaced successfully.
    $updatedArguments = if ([string]::IsNullOrWhiteSpace($LaunchArguments)) {
        "--updated"
    } else {
        "$LaunchArguments --updated"
    }

    $startedAt = (Get-Date).AddSeconds(-2)
    $startedProcess = Start-WuGesture $exePath $updatedArguments

    # Wait with a real budget instead of a fixed 3 seconds: slow disks and antivirus scans can delay the first
    # process well past that, and with "run as administrator" the launched process exits and relaunches itself
    # through UAC. Check the launched PID first, then fall back to any WuGesture instance started by this update.
    $deadline = (Get-Date).AddSeconds(30)
    $running = $false
    while ((Get-Date) -lt $deadline) {
        try {
            if ($startedProcess -and -not $startedProcess.HasExited) {
                $running = $true
                break
            }
        } catch {
        }

        try {
            $candidates = @(Get-Process -Name "WuGesture" -ErrorAction SilentlyContinue | Where-Object {
                    try {
                        $_.StartTime -ge $startedAt
                    } catch {
                        $true
                    }
                })
            if ($candidates.Count -gt 0) {
                $running = $true
                break
            }
        } catch {
        }

        Start-Sleep -Milliseconds 500
    }

    if (-not $running) {
        throw "The updated application did not start."
    }

    if ($hasPortableStash -or $hasPortableExtensionsStash) {
        Remove-UpdateStash
        Write-UpdateLog "Removed portable update stash after successful update."
    }

    if (-not (Remove-DirectoryWithRetry $BackupDir)) {
        Write-UpdateLog "The update succeeded but the backup directory could not be removed: $BackupDir"
    } else {
        Write-UpdateLog "Removed the previous installation backup directory."
    }

    Write-UpdateLog "Update completed successfully."
    exit 0
} catch {
    Write-UpdateLog "Update failed: $_"
    if ($swapped) {
        Restore-PreviousVersion
    }

    exit 1
} finally {
    # Remove the staging root (downloaded package, extracted files and this script) on the next cleanup pass
    # if the file is still in use here.
    try {
        $stagingRoot = Split-Path -Parent $StagingDir
        if ($stagingRoot -and (Test-Path -LiteralPath $stagingRoot)) {
            Remove-DirectoryWithRetry $stagingRoot | Out-Null
        }
    } catch {
    }
}
