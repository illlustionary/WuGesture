namespace WuGesture.App;

internal sealed record PortableModeStartupResult(
    bool HasPendingSwitch,
    bool Succeeded,
    string Target,
    string? ErrorMessage,
    Exception? Exception)
{
    public static readonly PortableModeStartupResult None = new(false, true, "", null, null);
}

/// <summary>
/// Portable mode keeps the single settings file (<c>wugesture.settings.json</c>, containing both the gesture
/// configuration and the window state) directly in <c>&lt;exeDir&gt;</c>. Every other directory (logs,
/// diagnostics, WebView2 profile, update cache and startup handoff) stays under the per-user application data
/// folders. Switching is a two-process flow: the running instance only writes a fixed marker and restarts;
/// the next instance migrates before logging, mutex creation or configuration loading, and clears the marker
/// afterwards.
/// </summary>
internal static class PortableMode
{
    public const string PortableTarget = "portable";
    public const string StandardTarget = "standard";

    /// <summary>
    /// Resolves the effective mode. A valid pending marker wins over the mere existence of the portable
    /// settings file, so a failed or rolled back switch never misreports the mode from a half-moved file.
    /// </summary>
    public static bool ResolveIsPortable()
    {
        var target = ReadPendingTarget();
        if (string.Equals(target, PortableTarget, StringComparison.Ordinal))
        {
            return true;
        }

        if (string.Equals(target, StandardTarget, StringComparison.Ordinal))
        {
            return false;
        }

        return File.Exists(AppPaths.PortableSettingsFilePath);
    }

    public static string ReadPendingTarget()
    {
        try
        {
            var markerPath = AppPaths.PortableSwitchMarkerPath;
            if (!File.Exists(markerPath))
            {
                return "";
            }

            var content = File.ReadAllText(markerPath).Trim().ToLowerInvariant();
            return content is PortableTarget or StandardTarget ? content : "";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    /// <summary>
    /// Runs once at the very start of <c>Program.Main</c>, before logging, the single-instance mutex or any
    /// configuration read. Completes and clears a pending portable-mode switch and never leaves a half-moved
    /// state behind.
    /// </summary>
    public static PortableModeStartupResult InitializeAtStartup()
    {
        var markerPath = AppPaths.PortableSwitchMarkerPath;
        if (!File.Exists(markerPath))
        {
            return PortableModeStartupResult.None;
        }

        var target = ReadPendingTarget();
        if (target.Length == 0)
        {
            TryDeleteFile(markerPath);
            return new PortableModeStartupResult(false, false, "", null, null);
        }

        try
        {
            if (string.Equals(target, PortableTarget, StringComparison.Ordinal))
            {
                MigrateToPortable();
            }
            else
            {
                MigrateToStandard();
            }

            TryDeleteFile(markerPath);
            return new PortableModeStartupResult(true, true, target, null, null);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
        {
            // Migration methods roll back before rethrowing; remove the marker so the next launch uses the
            // restored state instead of retrying a failed switch forever.
            TryDeleteFile(markerPath);
            var direction = string.Equals(target, PortableTarget, StringComparison.Ordinal)
                ? "切换到便携模式"
                : "退出便携模式";
            var message =
                $"{direction}失败，已回滚到原来的数据位置，原有设置和扩展未丢失。\n\n" +
                $"原因：{exception.Message}";
            return new PortableModeStartupResult(true, false, target, message, exception);
        }
    }

    /// <summary>
    /// Checks that the executable directory accepts new files and can delete them again. Program Files,
    /// read-only removable media and locked-down directories are rejected before any marker is written.
    /// </summary>
    public static bool CanWriteProgramDirectory(out string error)
    {
        error = "";
        var programDirectory = AppPaths.ProgramDirectory;
        if (!Directory.Exists(programDirectory))
        {
            error = $"程序目录不存在：{programDirectory}";
            return false;
        }

        var probePath = Path.Combine(programDirectory, $".wugesture-write-test-{Guid.NewGuid():N}.tmp");
        try
        {
            using (new FileStream(probePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
            }

            File.Delete(probePath);
            return true;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
        {
            TryDeleteFile(probePath);
            error =
                $"程序目录不可写（可能位于 Program Files 或只读设备）：{programDirectory}。\n\n" +
                "请将 WuGesture 放到当前用户可写的位置后再切换便携模式。";
            return false;
        }
    }

    /// <summary>
    /// Writes the fixed switch marker without touching the settings file. The running instance only calls
    /// this right before restarting; the migration happens in the new process.
    /// </summary>
    public static bool TryRequestSwitch(bool enable, out string error)
    {
        error = "";
        if (!CanWriteProgramDirectory(out error))
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(AppPaths.LocalAppDataRoot);
            File.WriteAllText(
                AppPaths.PortableSwitchMarkerPath,
                enable ? PortableTarget : StandardTarget);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error = $"无法写入便携模式切换标记：{exception.Message}";
            return false;
        }
    }

    public static void CancelPendingSwitch()
    {
        TryDeleteFile(AppPaths.PortableSwitchMarkerPath);
    }

    private static void MigrateToPortable()
    {
        MigrateData(
            AppPaths.RoamingAppDataRoot,
            AppPaths.ProgramDirectory,
            createDefaultWhenSourceMissing: true,
            createDestinationDirectory: false,
            removeEmptySourceDirectory: true);
    }

    private static void MigrateToStandard()
    {
        MigrateData(
            AppPaths.ProgramDirectory,
            AppPaths.RoamingAppDataRoot,
            createDefaultWhenSourceMissing: false,
            createDestinationDirectory: true,
            removeEmptySourceDirectory: false);
    }

    /// <summary>
    /// Moves the single settings file (<c>wugesture.settings.json</c>) and the installed extensions directory
    /// from <paramref name="sourceDirectory"/> to <paramref name="destinationDirectory"/> in one transaction:
    /// both are copied and verified before either source is removed, and any failure rolls both targets back
    /// to their original contents so a half-switched mode never loses configuration or extensions. When
    /// enabling portable mode without a settings file a default configuration is written so the
    /// executable-root file exists and portable mode is detectable.
    /// </summary>
    private static void MigrateData(
        string sourceDirectory,
        string destinationDirectory,
        bool createDefaultWhenSourceMissing,
        bool createDestinationDirectory,
        bool removeEmptySourceDirectory)
    {
        var sourceExtensionsDirectory = Path.Combine(sourceDirectory, AppPaths.ExtensionsFolderName);
        var destinationExtensionsDirectory = Path.Combine(destinationDirectory, AppPaths.ExtensionsFolderName);
        var settingsMigration = SettingsMigration.Prepare(
            Path.Combine(sourceDirectory, ConfigStorageContract.ConfigFileName),
            Path.Combine(destinationDirectory, ConfigStorageContract.ConfigFileName),
            createDefaultWhenSourceMissing);
        ExtensionsMigration? extensionsMigration = null;
        var destinationDirectoryCreated = false;

        try
        {
            if (createDestinationDirectory && !Directory.Exists(destinationDirectory))
            {
                Directory.CreateDirectory(destinationDirectory);
                destinationDirectoryCreated = true;
            }

            if (!Directory.Exists(destinationDirectory))
            {
                throw new DirectoryNotFoundException($"目标目录不存在：{destinationDirectory}");
            }

            settingsMigration.Apply();

            extensionsMigration = ExtensionsMigration.TryCreate(
                sourceExtensionsDirectory,
                destinationExtensionsDirectory);
            extensionsMigration?.Apply();

            // Everything is copied and verified; only the source removal is left. Quarantining the source
            // extensions directory by renaming it inside its own parent is atomic and keeps rollback safe.
            extensionsMigration?.QuarantineSource();
            settingsMigration.CommitSourceRemoval();
        }
        catch
        {
            extensionsMigration?.RestoreQuarantine();
            extensionsMigration?.Rollback();
            settingsMigration.Rollback();
            if (destinationDirectoryCreated)
            {
                DirectorySync.TryDeleteEmptyDirectory(destinationDirectory);
            }

            throw;
        }
        finally
        {
            extensionsMigration?.DisposeBackup();
        }

        extensionsMigration?.DiscardQuarantine();
        if (extensionsMigration is null)
        {
            DirectorySync.TryDeleteEmptyDirectory(sourceExtensionsDirectory);
        }

        if (removeEmptySourceDirectory)
        {
            DirectorySync.TryDeleteEmptyDirectory(sourceDirectory);
        }
    }

    private static byte[]? ReadExistingFile(string path)
    {
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    private static void EnsureParentDirectory(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            TraceCleanupFailure(exception);
        }
    }

    private static void TraceCleanupFailure(Exception exception)
    {
        // Migration runs before AppLogger.Initialize(); keep a trace so startup diagnostics are not lost.
        System.Diagnostics.Trace.WriteLine($"WuGesture portable migration cleanup failed: {exception.Message}");
    }

    /// <summary>
    /// Settings file snapshot and rollback state for one migration attempt. The source file is only deleted
    /// in <see cref="CommitSourceRemoval"/> after both the settings and extensions copies have been verified.
    /// </summary>
    private sealed class SettingsMigration
    {
        private readonly string sourcePath;
        private readonly string destinationPath;
        private readonly byte[]? sourceBytes;
        private readonly byte[]? destinationBytes;
        private readonly bool createDefaultWhenSourceMissing;
        private bool destinationTouched;
        private bool sourceDeleted;

        private SettingsMigration(
            string sourcePath,
            string destinationPath,
            byte[]? sourceBytes,
            byte[]? destinationBytes,
            bool createDefaultWhenSourceMissing)
        {
            this.sourcePath = sourcePath;
            this.destinationPath = destinationPath;
            this.sourceBytes = sourceBytes;
            this.destinationBytes = destinationBytes;
            this.createDefaultWhenSourceMissing = createDefaultWhenSourceMissing;
        }

        public static SettingsMigration Prepare(
            string sourcePath,
            string destinationPath,
            bool createDefaultWhenSourceMissing)
        {
            return new SettingsMigration(
                sourcePath,
                destinationPath,
                ReadExistingFile(sourcePath),
                ReadExistingFile(destinationPath),
                createDefaultWhenSourceMissing);
        }

        public void Apply()
        {
            if (sourceBytes is not null)
            {
                destinationTouched = true;
                File.WriteAllBytes(destinationPath, sourceBytes);
                var written = File.ReadAllBytes(destinationPath);
                if (!written.AsSpan().SequenceEqual(sourceBytes))
                {
                    throw new IOException($"迁移校验失败：{destinationPath}");
                }
            }
            else if (createDefaultWhenSourceMissing && destinationBytes is null)
            {
                destinationTouched = true;
                new GestureConfigStore(destinationPath).Save(DefaultGestureConfig.Create());
                if (!File.Exists(destinationPath))
                {
                    throw new IOException($"无法创建便携配置文件：{destinationPath}");
                }
            }
        }

        public void CommitSourceRemoval()
        {
            if (sourceBytes is null)
            {
                return;
            }

            File.Delete(sourcePath);
            sourceDeleted = true;
        }

        public void Rollback()
        {
            try
            {
                if (sourceBytes is not null && (sourceDeleted || !File.Exists(sourcePath)))
                {
                    EnsureParentDirectory(sourcePath);
                    File.WriteAllBytes(sourcePath, sourceBytes);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                TraceCleanupFailure(exception);
            }

            if (!destinationTouched)
            {
                return;
            }

            try
            {
                if (destinationBytes is not null)
                {
                    EnsureParentDirectory(destinationPath);
                    File.WriteAllBytes(destinationPath, destinationBytes);
                }
                else if (File.Exists(destinationPath))
                {
                    File.Delete(destinationPath);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                TraceCleanupFailure(exception);
            }
        }
    }

    /// <summary>
    /// Copies the source extensions directory over the destination (merging when a destination copy already
    /// exists), snapshots a pre-existing destination for rollback and quarantines the source only after the
    /// copy is verified. Existing destination-only extensions are preserved.
    /// </summary>
    private sealed class ExtensionsMigration
    {
        private readonly string sourceDirectory;
        private readonly string destinationDirectory;
        private readonly string backupDirectory;
        private readonly bool destinationExisted;
        private bool applied;
        private string? quarantineDirectory;

        private ExtensionsMigration(string sourceDirectory, string destinationDirectory, bool destinationExisted)
        {
            this.sourceDirectory = sourceDirectory;
            this.destinationDirectory = destinationDirectory;
            this.destinationExisted = destinationExisted;
            backupDirectory = Path.Combine(
                Path.GetTempPath(),
                $"wugesture-extensions-migration-{Guid.NewGuid():N}");
        }

        public static ExtensionsMigration? TryCreate(string sourceDirectory, string destinationDirectory)
        {
            if (!Directory.Exists(sourceDirectory) ||
                !Directory.EnumerateFileSystemEntries(sourceDirectory).Any())
            {
                return null;
            }

            if (string.Equals(
                    Path.GetFullPath(sourceDirectory),
                    Path.GetFullPath(destinationDirectory),
                    StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return new ExtensionsMigration(
                sourceDirectory,
                destinationDirectory,
                Directory.Exists(destinationDirectory));
        }

        public void Apply()
        {
            if (destinationExisted)
            {
                DirectorySync.CopyDirectory(destinationDirectory, backupDirectory);
            }

            applied = true;
            try
            {
                DirectorySync.MergeDirectory(sourceDirectory, destinationDirectory);
                DirectorySync.VerifyDirectoryMatches(sourceDirectory, destinationDirectory);
            }
            catch
            {
                Rollback();
                throw;
            }
        }

        public void QuarantineSource()
        {
            var parentDirectory = Path.GetDirectoryName(sourceDirectory)
                ?? throw new IOException($"无法解析扩展目录的父目录：{sourceDirectory}");
            var candidate = Path.Combine(
                parentDirectory,
                $".{Path.GetFileName(sourceDirectory)}.portable-migration-{Guid.NewGuid():N}");
            Directory.Move(sourceDirectory, candidate);
            quarantineDirectory = candidate;
        }

        public void RestoreQuarantine()
        {
            var quarantine = quarantineDirectory;
            if (quarantine is null)
            {
                return;
            }

            for (var attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    if (Directory.Exists(quarantine) && !Directory.Exists(sourceDirectory))
                    {
                        Directory.Move(quarantine, sourceDirectory);
                        quarantineDirectory = null;
                    }
                    else if (!Directory.Exists(quarantine))
                    {
                        quarantineDirectory = null;
                    }

                    return;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    TraceCleanupFailure(exception);
                    if (attempt == 3)
                    {
                        return;
                    }

                    Thread.Sleep(150);
                }
            }
        }

        public void DiscardQuarantine()
        {
            var quarantine = quarantineDirectory;
            if (quarantine is null)
            {
                return;
            }

            DirectorySync.TryDeleteDirectory(quarantine);
            quarantineDirectory = null;
        }

        public void Rollback()
        {
            if (!applied)
            {
                return;
            }

            try
            {
                DirectorySync.TryDeleteDirectory(destinationDirectory);
                if (destinationExisted)
                {
                    DirectorySync.CopyDirectory(backupDirectory, destinationDirectory);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                TraceCleanupFailure(exception);
            }

            applied = false;
        }

        public void DisposeBackup()
        {
            DirectorySync.TryDeleteDirectory(backupDirectory);
        }
    }
}
