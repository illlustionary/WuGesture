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
                $"{direction}失败，已回滚到原来的数据位置，原有设置未丢失。\n\n" +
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
        MigrateSettingsFile(
            AppPaths.RoamingAppDataRoot,
            AppPaths.ProgramDirectory,
            createDefaultWhenSourceMissing: true,
            createDestinationDirectory: false,
            removeEmptySourceDirectory: true);
    }

    private static void MigrateToStandard()
    {
        MigrateSettingsFile(
            AppPaths.ProgramDirectory,
            AppPaths.RoamingAppDataRoot,
            createDefaultWhenSourceMissing: false,
            createDestinationDirectory: true,
            removeEmptySourceDirectory: false);
    }

    /// <summary>
    /// Copies the single settings file (<c>wugesture.settings.json</c>) from
    /// <paramref name="sourceDirectory"/> to <paramref name="destinationDirectory"/>, verifies the copy byte
    /// for byte and only then removes the source file. When enabling portable mode with no existing settings
    /// file a default configuration is written so the executable-root file exists and portable mode is
    /// detectable. On any failure the touched file and any created destination directory are restored from
    /// the in-memory snapshot before the exception propagates.
    /// </summary>
    private static void MigrateSettingsFile(
        string sourceDirectory,
        string destinationDirectory,
        bool createDefaultWhenSourceMissing,
        bool createDestinationDirectory,
        bool removeEmptySourceDirectory)
    {
        var fileName = ConfigStorageContract.ConfigFileName;
        var sourcePath = Path.Combine(sourceDirectory, fileName);
        var destinationPath = Path.Combine(destinationDirectory, fileName);
        var sourceBytes = ReadExistingFile(sourcePath);
        var destinationBytes = ReadExistingFile(destinationPath);
        var destinationTouched = false;
        var sourceDeleted = false;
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

            if (sourceBytes is not null)
            {
                destinationTouched = true;
                File.WriteAllBytes(destinationPath, sourceBytes);
                var written = File.ReadAllBytes(destinationPath);
                if (!written.AsSpan().SequenceEqual(sourceBytes))
                {
                    throw new IOException($"迁移校验失败：{destinationPath}");
                }

                File.Delete(sourcePath);
                sourceDeleted = true;
            }
            else if (createDefaultWhenSourceMissing)
            {
                destinationTouched = true;
                new GestureConfigStore(destinationPath).Save(DefaultGestureConfig.Create());
                if (!File.Exists(destinationPath))
                {
                    throw new IOException($"无法创建便携配置文件：{destinationPath}");
                }
            }

            if (removeEmptySourceDirectory)
            {
                TryDeleteDirectoryIfEmpty(sourceDirectory);
            }
        }
        catch
        {
            Rollback(
                sourcePath,
                sourceBytes,
                sourceDeleted,
                destinationPath,
                destinationBytes,
                destinationTouched,
                destinationDirectory,
                destinationDirectoryCreated);
            throw;
        }
    }

    private static byte[]? ReadExistingFile(string path)
    {
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    private static void Rollback(
        string sourcePath,
        byte[]? sourceBytes,
        bool sourceDeleted,
        string destinationPath,
        byte[]? destinationBytes,
        bool destinationTouched,
        string destinationDirectory,
        bool destinationDirectoryCreated)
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

        if (destinationTouched)
        {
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

        if (destinationDirectoryCreated)
        {
            TryDeleteDirectoryIfEmpty(destinationDirectory);
        }
    }

    private static void EnsureParentDirectory(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    private static void TryDeleteDirectoryIfEmpty(string directory)
    {
        try
        {
            if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
            {
                Directory.Delete(directory);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Leaving an empty %AppData%\WuGesture behind is harmless; the settings file was already moved.
            TraceCleanupFailure(exception);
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
}
