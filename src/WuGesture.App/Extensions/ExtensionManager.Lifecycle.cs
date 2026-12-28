using System.Runtime.CompilerServices;
using WuGesture.App;
using WuGesture.Extensibility;

namespace WuGesture.App.Extensions;

internal sealed partial class ExtensionManager : IDisposable
{
    private void UnloadAllLocked()
    {
        foreach (var entry in entries)
        {
            ReleaseLoader(entry);
        }
    }

    /// <summary>
    /// 释放条目持有的加载器并清空引用。禁止内联，使持有加载器的局部变量随独立栈帧结束，
    /// 后续 <see cref="GC.Collect"/> 才能回收可回收加载上下文并释放插件文件映射。
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ReleaseLoader(ExtensionEntry entry)
    {
        var loader = entry.Loader;
        entry.Loader = null;
        loader?.Dispose();
    }

    /// <summary>
    /// 删除扩展目录。首次失败（通常是可回收加载上下文尚未回收导致 dll 仍被占用）后触发回收并重试，
    /// 最多重试 <see cref="MaxDirectoryDeleteRetries"/> 次；仍失败时把目录移动到临时回收目录，移动成功视为卸载成功。
    /// </summary>
    private static bool TryRemoveExtensionDirectory(string directoryPath, string folderName, out string error)
    {
        error = "";
        if (!Directory.Exists(directoryPath))
        {
            return true;
        }

        Exception? lastDeleteException = null;
        for (var retry = 0; retry <= MaxDirectoryDeleteRetries; retry++)
        {
            try
            {
                Directory.Delete(directoryPath, recursive: true);
                return true;
            }
            catch (DirectoryNotFoundException)
            {
                // 目录在删除前已被移除，视为删除成功。
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                lastDeleteException = exception;
                if (retry == MaxDirectoryDeleteRetries)
                {
                    break;
                }

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                Thread.Sleep(DirectoryDeleteRetryDelayMilliseconds);
            }
        }

        if (!Directory.Exists(directoryPath))
        {
            return true;
        }

        var recycleDirectory = Path.Combine(
            Path.GetTempPath(),
            "WuGesture",
            "removed-extensions",
            $"{folderName}-{Guid.NewGuid():N}");
        try
        {
            var recycleParent = Path.GetDirectoryName(recycleDirectory);
            if (!string.IsNullOrEmpty(recycleParent))
            {
                Directory.CreateDirectory(recycleParent);
            }

            Directory.Move(directoryPath, recycleDirectory);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 以删除失败原因为主错误，移动失败原因并入详情，便于日志定位是占用还是权限问题。
            error = lastDeleteException is null
                ? exception.Message
                : $"{lastDeleteException.Message}（回收移动失败：{exception.Message}）";
            return false;
        }
    }
}
