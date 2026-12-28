namespace WuGesture.App;

/// <summary>
/// 便携模式迁移与更新暂存恢复共用的目录复制、合并、校验和容错删除辅助。不处理文件锁重试或日志初始化，
/// 失败只写 <see cref="System.Diagnostics.Trace"/>，以免在启动最早期依赖配置或日志目录。
/// </summary>
internal static class DirectorySync
{
    public static void CopyDirectory(string sourceDirectory, string destinationDirectory)
    {
        if (!Directory.Exists(sourceDirectory))
        {
            throw new DirectoryNotFoundException($"源目录不存在：{sourceDirectory}");
        }

        if (Directory.Exists(destinationDirectory) &&
            Directory.EnumerateFileSystemEntries(destinationDirectory).Any())
        {
            throw new IOException($"目标目录已存在且非空：{destinationDirectory}");
        }

        Directory.CreateDirectory(destinationDirectory);
        foreach (var directory in Directory.EnumerateDirectories(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(sourceDirectory, directory);
            Directory.CreateDirectory(Path.Combine(destinationDirectory, relativePath));
        }

        foreach (var file in Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(sourceDirectory, file);
            var destinationFile = Path.Combine(destinationDirectory, relativePath);
            EnsureParentDirectory(destinationFile);
            File.Copy(file, destinationFile, overwrite: true);
        }
    }

    public static void MergeDirectory(string sourceDirectory, string destinationDirectory)
    {
        if (!Directory.Exists(sourceDirectory))
        {
            throw new DirectoryNotFoundException($"源目录不存在：{sourceDirectory}");
        }

        Directory.CreateDirectory(destinationDirectory);
        foreach (var directory in Directory.EnumerateDirectories(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(sourceDirectory, directory);
            Directory.CreateDirectory(Path.Combine(destinationDirectory, relativePath));
        }

        foreach (var file in Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(sourceDirectory, file);
            var destinationFile = Path.Combine(destinationDirectory, relativePath);
            EnsureParentDirectory(destinationFile);
            File.Copy(file, destinationFile, overwrite: true);
        }
    }

    public static void VerifyDirectoryMatches(string expectedDirectory, string actualDirectory)
    {
        if (!Directory.Exists(expectedDirectory))
        {
            throw new DirectoryNotFoundException($"期望目录不存在：{expectedDirectory}");
        }

        if (!Directory.Exists(actualDirectory))
        {
            throw new IOException($"目录校验失败，目标目录不存在：{actualDirectory}");
        }

        foreach (var directory in Directory.EnumerateDirectories(expectedDirectory, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(expectedDirectory, directory);
            var actualDirectoryPath = Path.Combine(actualDirectory, relativePath);
            if (!Directory.Exists(actualDirectoryPath))
            {
                throw new IOException($"目录校验失败，缺少子目录：{actualDirectoryPath}");
            }
        }

        foreach (var file in Directory.EnumerateFiles(expectedDirectory, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(expectedDirectory, file);
            var actualFile = Path.Combine(actualDirectory, relativePath);
            if (!File.Exists(actualFile))
            {
                throw new IOException($"目录校验失败，缺少文件：{actualFile}");
            }

            var expectedBytes = File.ReadAllBytes(file);
            var actualBytes = File.ReadAllBytes(actualFile);
            if (!expectedBytes.AsSpan().SequenceEqual(actualBytes))
            {
                throw new IOException($"目录校验失败：{actualFile}");
            }
        }
    }

    public static void TryDeleteDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.WriteLine($"WuGesture directory cleanup failed for '{directory}': {exception.Message}");
        }
    }

    public static void TryDeleteEmptyDirectory(string directory)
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
            // 留下一个空目录不影响设置或扩展的位置，失败时保持静默即可。
            System.Diagnostics.Trace.WriteLine($"WuGesture empty directory cleanup failed for '{directory}': {exception.Message}");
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
}
