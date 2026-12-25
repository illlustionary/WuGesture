using System.Text.Json;

namespace WuGesture.App.Extensions;

/// <summary>
/// 扩展目录事务辅助：创建临时暂存目录、将校验后的插件目录移入扩展目录、更新时以扩展目录外的备份
/// 完成替换/回滚与清理，并兼容跨卷复制移入。只负责文件系统与更新版本读取，不参与网络或索引解析。
/// </summary>
internal sealed class ExtensionDirectoryTransaction
{
    private readonly string extensionsDirectory;
    private readonly ExtensionLogHandler log;

    internal ExtensionDirectoryTransaction(string extensionsDirectory, ExtensionLogHandler log)
    {
        this.extensionsDirectory = extensionsDirectory;
        this.log = log;
    }

    internal string CreateTempRoot()
    {
        var tempRoot = Path.Combine(
            Path.GetTempPath(),
            ExtensionStore.TempRootFolderName,
            ExtensionStore.TempInstallFolderName,
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        return tempRoot;
    }

    internal void CommitInstall(string stagedPluginDirectory, string targetDirectory)
    {
        Directory.CreateDirectory(extensionsDirectory);
        MoveDirectory(stagedPluginDirectory, targetDirectory);
    }

    /// <summary>
    /// 只读取已安装扩展清单里的 <c>version</c> 文本用于版本比较；不要求整份清单通过加载校验，
    /// 避免宿主升级后旧清单的宿主/契约版本问题阻塞更新。
    /// </summary>
    internal static (string? Version, string? Error) ReadInstalledVersion(string extensionDirectory)
    {
        var manifestPath = Path.Combine(extensionDirectory, ExtensionStore.ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            return (null, $"无法比较扩展版本：已安装扩展缺少清单文件 {ExtensionStore.ManifestFileName}。");
        }

        string manifestJson;
        try
        {
            manifestJson = File.ReadAllText(manifestPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (null, $"无法比较扩展版本：无法读取已安装扩展清单：{exception.Message}");
        }

        try
        {
            using var document = JsonDocument.Parse(manifestJson);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("version", out var versionElement) &&
                versionElement.ValueKind == JsonValueKind.String)
            {
                return ((versionElement.GetString() ?? "").Trim(), null);
            }

            return (null, "无法比较扩展版本：已安装扩展清单缺少有效的版本号。");
        }
        catch (JsonException exception)
        {
            return (null, $"无法比较扩展版本：已安装扩展清单无效：{exception.Message}");
        }
    }

    internal void TryCleanupOldBackups(string extensionId)
    {
        try
        {
            var backupRoot = GetBackupRoot();
            if (!Directory.Exists(backupRoot))
            {
                return;
            }

            foreach (var directory in Directory.EnumerateDirectories(backupRoot, $"{extensionId}-*"))
            {
                TryDeleteBackupDirectory(directory, extensionId);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            log(
                AppLogLevel.Warning,
                "extension-update-backup-cleanup-failed",
                $"Failed to clean up previous backups for extension '{extensionId}': {exception.Message}",
                exception);
        }
    }

    /// <summary>
    /// 替换已安装扩展目录：先把旧目录移到扩展目录之外的备份位置，再把暂存的新目录移入；
    /// 移入失败尽力恢复旧目录，成功后尽力删除备份（旧 dll 被占用时保留在扩展目录之外，不影响更新结果）。
    /// </summary>
    internal ExtensionUpdateCommitResult CommitUpdate(
        string extensionId,
        string stagedPluginDirectory,
        string targetDirectory)
    {
        var backupDirectory = Path.Combine(GetBackupRoot(), $"{extensionId}-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(backupDirectory)!);
            MoveDirectory(targetDirectory, backupDirectory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new ExtensionUpdateCommitResult(false, $"更新扩展失败：{exception.Message}", exception);
        }

        try
        {
            MoveDirectory(stagedPluginDirectory, targetDirectory);
        }
        catch (Exception replaceException)
        {
            var rollbackError = TryRollbackReplacement(backupDirectory, targetDirectory, extensionId);
            var error = rollbackError is null
                ? $"更新扩展失败：{replaceException.Message}"
                : $"更新扩展失败：{replaceException.Message}（恢复原扩展目录失败：{rollbackError}）";
            return new ExtensionUpdateCommitResult(false, error, replaceException);
        }

        TryDeleteBackupDirectory(backupDirectory, extensionId);
        return new ExtensionUpdateCommitResult(true, null, null);
    }

    internal static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private string GetBackupRoot()
    {
        var fullExtensionsDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(extensionsDirectory));
        var parentDirectory = Path.GetDirectoryName(fullExtensionsDirectory)
            ?? throw new InvalidOperationException("无法解析扩展目录的父目录，无法创建扩展更新备份。");
        return Path.Combine(parentDirectory, ExtensionStore.BackupFolderName);
    }

    private void TryDeleteBackupDirectory(string backupDirectory, string extensionId)
    {
        try
        {
            if (Directory.Exists(backupDirectory))
            {
                Directory.Delete(backupDirectory, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 旧 dll 可能仍被扩展加载上下文占用：保留在扩展目录之外，后续更新开始时再尽力清理。
            log(
                AppLogLevel.Warning,
                "extension-update-backup-cleanup-failed",
                $"Failed to delete backup directory '{backupDirectory}' for extension '{extensionId}': {exception.Message}",
                exception);
        }
    }

    private string? TryRollbackReplacement(string backupDirectory, string targetDirectory, string extensionId)
    {
        try
        {
            MoveDirectory(backupDirectory, targetDirectory);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            log(
                AppLogLevel.Warning,
                "extension-update-rollback-failed",
                $"Failed to restore extension '{extensionId}' from backup '{backupDirectory}' to '{targetDirectory}': {exception.Message}",
                exception);
            return exception.Message;
        }
    }

    private static void MoveDirectory(string sourceDirectory, string targetDirectory)
    {
        try
        {
            Directory.Move(sourceDirectory, targetDirectory);
        }
        catch (IOException)
        {
            // 便携模式的数据目录可能位于其他盘符，Directory.Move 不支持跨卷；退化为复制后清理源目录。
            if (Directory.Exists(targetDirectory))
            {
                throw;
            }

            try
            {
                CopyDirectoryRecursive(sourceDirectory, targetDirectory);
            }
            catch
            {
                TryDeleteDirectory(targetDirectory);
                throw;
            }

            Directory.Delete(sourceDirectory, recursive: true);
        }
    }

    private static void CopyDirectoryRecursive(string sourceDirectory, string targetDirectory)
    {
        Directory.CreateDirectory(targetDirectory);
        foreach (var directory in Directory.EnumerateDirectories(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceDirectory, directory);
            Directory.CreateDirectory(Path.Combine(targetDirectory, relative));
        }

        foreach (var file in Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceDirectory, file);
            File.Copy(file, Path.Combine(targetDirectory, relative), overwrite: false);
        }
    }
}

internal sealed record ExtensionUpdateCommitResult(bool Success, string? Error, Exception? Exception);
