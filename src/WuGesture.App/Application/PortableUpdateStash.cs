namespace WuGesture.App;

internal enum PortableUpdateStashRecoveryOutcome
{
    None,
    Restored,
    KeptExisting,
    Failed
}

internal sealed record PortableStashRecoveryItem(
    PortableUpdateStashRecoveryOutcome Outcome,
    string DestinationPath,
    string? ErrorMessage,
    Exception? Exception);

internal sealed record PortableUpdateStashRecoveryResult(
    PortableUpdateStashRecoveryOutcome Outcome,
    string DestinationPath,
    string? ErrorMessage,
    Exception? Exception,
    PortableStashRecoveryItem? Extensions);

/// <summary>
/// Startup recovery for the portable settings file and installed extensions directory stashed by
/// <c>apply-update.ps1</c> while the installation directory is replaced. It runs before the portable-mode
/// decision and pending-switch migration: if the executable-root settings file is missing it is restored
/// from <c>%LocalAppData%\WuGesture\portable-update-stash\wugesture.settings.json</c>, and if the
/// executable-root <c>extensions</c> directory is missing or empty it is restored from
/// <c>%LocalAppData%\WuGesture\portable-update-stash\extensions</c>; if either destination already has
/// content the existing data wins. Failure leaves the corresponding stash in place and never blocks startup.
/// </summary>
internal static class PortableUpdateStash
{
    public static PortableUpdateStashRecoveryResult RecoverAtStartup()
    {
        var settings = RecoverSettings();
        var extensions = RecoverExtensions();
        return new PortableUpdateStashRecoveryResult(
            settings.Outcome,
            settings.DestinationPath,
            settings.ErrorMessage,
            settings.Exception,
            extensions);
    }

    private static PortableStashRecoveryItem RecoverSettings()
    {
        var stashPath = AppPaths.PortableUpdateStashFilePath;
        var destinationPath = AppPaths.PortableSettingsFilePath;

        try
        {
            if (!File.Exists(stashPath))
            {
                return new PortableStashRecoveryItem(
                    PortableUpdateStashRecoveryOutcome.None,
                    destinationPath,
                    null,
                    null);
            }

            if (File.Exists(destinationPath))
            {
                DeleteStashFile(stashPath);
                return new PortableStashRecoveryItem(
                    PortableUpdateStashRecoveryOutcome.KeptExisting,
                    destinationPath,
                    null,
                    null);
            }

            var stashBytes = File.ReadAllBytes(stashPath);
            var directory = Path.GetDirectoryName(destinationPath);
            if (string.IsNullOrEmpty(directory))
            {
                throw new IOException($"无法解析便携配置目录：{destinationPath}");
            }

            Directory.CreateDirectory(directory);
            var tempPath = Path.Combine(directory, $".wugesture-stash-{Guid.NewGuid():N}.tmp");
            var destinationWritten = false;
            try
            {
                File.WriteAllBytes(tempPath, stashBytes);
                var written = File.ReadAllBytes(tempPath);
                if (!written.AsSpan().SequenceEqual(stashBytes))
                {
                    throw new IOException("暂存的便携配置校验失败。");
                }

                if (File.Exists(destinationPath))
                {
                    DeleteStashFile(stashPath);
                    return new PortableStashRecoveryItem(
                        PortableUpdateStashRecoveryOutcome.KeptExisting,
                        destinationPath,
                        null,
                        null);
                }

                File.Move(tempPath, destinationPath);
                destinationWritten = true;
                var restored = File.ReadAllBytes(destinationPath);
                if (!restored.AsSpan().SequenceEqual(stashBytes))
                {
                    throw new IOException("恢复后的便携配置校验失败。");
                }
            }
            catch
            {
                if (destinationWritten && File.Exists(destinationPath))
                {
                    TryDeleteFile(destinationPath);
                }

                throw;
            }
            finally
            {
                TryDeleteFile(tempPath);
            }

            DeleteStashFile(stashPath);
            return new PortableStashRecoveryItem(
                PortableUpdateStashRecoveryOutcome.Restored,
                destinationPath,
                null,
                null);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
        {
            return new PortableStashRecoveryItem(
                PortableUpdateStashRecoveryOutcome.Failed,
                destinationPath,
                $"无法从更新暂存恢复便携配置：{exception.Message}",
                exception);
        }
    }

    private static PortableStashRecoveryItem RecoverExtensions()
    {
        var stashPath = AppPaths.PortableUpdateStashExtensionsDirectory;
        var destinationPath = Path.Combine(AppPaths.ProgramDirectory, AppPaths.ExtensionsFolderName);

        try
        {
            if (!Directory.Exists(stashPath) ||
                !Directory.EnumerateFileSystemEntries(stashPath).Any())
            {
                if (Directory.Exists(stashPath))
                {
                    DirectorySync.TryDeleteEmptyDirectory(stashPath);
                    DirectorySync.TryDeleteEmptyDirectory(AppPaths.PortableUpdateStashDirectory);
                }

                return new PortableStashRecoveryItem(
                    PortableUpdateStashRecoveryOutcome.None,
                    destinationPath,
                    null,
                    null);
            }

            if (Directory.Exists(destinationPath) &&
                Directory.EnumerateFileSystemEntries(destinationPath).Any())
            {
                DeleteExtensionsStash(stashPath);
                return new PortableStashRecoveryItem(
                    PortableUpdateStashRecoveryOutcome.KeptExisting,
                    destinationPath,
                    null,
                    null);
            }

            var parentDirectory = Path.GetDirectoryName(destinationPath)
                ?? throw new IOException($"无法解析便携扩展目录：{destinationPath}");
            Directory.CreateDirectory(parentDirectory);
            var tempPath = Path.Combine(
                parentDirectory,
                $".wugesture-extensions-stash-{Guid.NewGuid():N}");
            var destinationWritten = false;
            try
            {
                DirectorySync.CopyDirectory(stashPath, tempPath);
                DirectorySync.VerifyDirectoryMatches(stashPath, tempPath);

                if (Directory.Exists(destinationPath))
                {
                    if (Directory.EnumerateFileSystemEntries(destinationPath).Any())
                    {
                        DeleteExtensionsStash(stashPath);
                        return new PortableStashRecoveryItem(
                            PortableUpdateStashRecoveryOutcome.KeptExisting,
                            destinationPath,
                            null,
                            null);
                    }

                    Directory.Delete(destinationPath);
                }

                if (File.Exists(destinationPath))
                {
                    throw new IOException($"目标扩展路径是文件，无法恢复：{destinationPath}");
                }

                Directory.Move(tempPath, destinationPath);
                destinationWritten = true;
                DirectorySync.VerifyDirectoryMatches(stashPath, destinationPath);
            }
            catch
            {
                if (destinationWritten)
                {
                    DirectorySync.TryDeleteDirectory(destinationPath);
                }

                throw;
            }
            finally
            {
                DirectorySync.TryDeleteDirectory(tempPath);
            }

            DeleteExtensionsStash(stashPath);
            return new PortableStashRecoveryItem(
                PortableUpdateStashRecoveryOutcome.Restored,
                destinationPath,
                null,
                null);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
        {
            return new PortableStashRecoveryItem(
                PortableUpdateStashRecoveryOutcome.Failed,
                destinationPath,
                $"无法从更新暂存恢复便携扩展：{exception.Message}",
                exception);
        }
    }

    private static void DeleteStashFile(string stashPath)
    {
        try
        {
            if (File.Exists(stashPath))
            {
                File.Delete(stashPath);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The next launch will see the existing destination file and try to clean the stash again.
            System.Diagnostics.Trace.WriteLine($"WuGesture portable stash cleanup failed: {exception.Message}");
        }

        DirectorySync.TryDeleteEmptyDirectory(
            Path.GetDirectoryName(stashPath) ?? "");
    }

    private static void DeleteExtensionsStash(string stashPath)
    {
        DirectorySync.TryDeleteDirectory(stashPath);
        DirectorySync.TryDeleteEmptyDirectory(
            Path.GetDirectoryName(stashPath) ?? "");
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
            System.Diagnostics.Trace.WriteLine($"WuGesture portable stash temp cleanup failed: {exception.Message}");
        }
    }
}
