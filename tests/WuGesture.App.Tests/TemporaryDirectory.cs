namespace WuGesture.App.Tests;

/// <summary>
/// 测试用临时目录：创建在系统临时目录下，<see cref="Dispose"/> 时递归删除。
/// 配置存储、后台写盘和日志写入的测试原先各写一份，统一到这里以免清理逻辑漂移。
/// </summary>
internal sealed class TemporaryDirectory : IDisposable
{
    public TemporaryDirectory(string prefix = "WuGestureTests")
    {
        Path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            $"{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
