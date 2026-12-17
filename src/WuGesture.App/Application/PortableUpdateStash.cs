namespace WuGesture.App;

internal enum PortableUpdateStashRecoveryOutcome
{
    None,
    Restored,
    KeptExisting,
    Failed
}

internal sealed record PortableUpdateStashRecoveryResult(
    PortableUpdateStashRecoveryOutcome Outcome,
    string DestinationPath,
    string? ErrorMessage,
    Exception? Exception);

/// <summary>
/// Startup recovery for the portable settings stash written by <c>apply-update.ps1</c> while the
/// installation directory is replaced. It runs before the portable-mode decision and pending-switch
/// migration: if the executable-root settings file is missing it is restored from
/// <c>%LocalAppData%\WuGesture\portable-update-stash\wugesture.settings.json</c>; if it already exists the
/// existing file wins. Failure leaves the stash in place and never blocks startup.
/// </summary>
internal static class PortableUpdateStash
{
    public static PortableUpdateStashRecoveryResult RecoverAtStartup()
    {
        var stashPath = AppPaths.PortableUpdateStashFilePath;
        var destinationPath = AppPaths.PortableSettingsFilePath;

        try
        {
            if (!File.Exists(stashPath))
            {
                return new PortableUpdateStashRecoveryResult(
                    PortableUpdateStashRecoveryOutcome.None,
                    destinationPath,
                    null,
                    null);
            }

            if (File.Exists(destinationPath))
            {
                DeleteStash(stashPath);
                return new PortableUpdateStashRecoveryResult(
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
                    DeleteStash(stashPath);
                    return new PortableUpdateStashRecoveryResult(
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

            DeleteStash(stashPath);
            return new PortableUpdateStashRecoveryResult(
                PortableUpdateStashRecoveryOutcome.Restored,
                destinationPath,
                null,
                null);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
        {
            return new PortableUpdateStashRecoveryResult(
                PortableUpdateStashRecoveryOutcome.Failed,
                destinationPath,
                $"无法从更新暂存恢复便携配置：{exception.Message}",
                exception);
        }
    }

    private static void DeleteStash(string stashPath)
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

        try
        {
            var directory = Path.GetDirectoryName(stashPath);
            if (!string.IsNullOrEmpty(directory) &&
                Directory.Exists(directory) &&
                !Directory.EnumerateFileSystemEntries(directory).Any())
            {
                Directory.Delete(directory);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.WriteLine($"WuGesture portable stash directory cleanup failed: {exception.Message}");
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
            System.Diagnostics.Trace.WriteLine($"WuGesture portable stash temp cleanup failed: {exception.Message}");
        }
    }
}
