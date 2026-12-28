using System.Runtime.CompilerServices;
using WuGesture.App;
using WuGesture.Extensibility;

namespace WuGesture.App.Extensions;

internal sealed partial class ExtensionManager : IDisposable
{
    /// <summary>
    /// 轻量目录指纹：递归收集扩展目录内文件的相对路径、长度与最后写入时间（UTC Ticks），
    /// 按相对路径排序后拼接；目录不存在或无法枚举时返回空串。用于识别同版本内容替换等快照看不出的变化。
    /// </summary>
    private string ComputeDirectoryFingerprint()
    {
        if (!Directory.Exists(extensionsDirectory))
        {
            return "";
        }

        try
        {
            var entries = new List<string>();
            foreach (var file in Directory.EnumerateFiles(extensionsDirectory, "*", SearchOption.AllDirectories))
            {
                try
                {
                    var info = new FileInfo(file);
                    var relativePath = Path.GetRelativePath(extensionsDirectory, file).Replace('\\', '/');
                    entries.Add($"{relativePath}|{info.Length}|{info.LastWriteTimeUtc.Ticks}");
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // 单个文件在扫描期间被移除或不可读时忽略，不影响其余文件指纹。
                }
            }

            entries.Sort(StringComparer.Ordinal);
            return string.Join('\n', entries);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    /// <summary>
    /// 比较两次重载前后的扩展快照列表。记录类型默认对动作/关键词列表做引用比较，
    /// 这里显式逐项比较内容，避免重载重新创建列表导致误判为有变化。
    /// </summary>
    private static bool SnapshotsEqual(IReadOnlyList<ExtensionSnapshot> left, IReadOnlyList<ExtensionSnapshot> right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left.Count != right.Count)
        {
            return false;
        }

        for (var index = 0; index < left.Count; index++)
        {
            if (!SnapshotEquals(left[index], right[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool SnapshotEquals(ExtensionSnapshot left, ExtensionSnapshot right)
    {
        if (!string.Equals(left.Id, right.Id, StringComparison.Ordinal)
            || !string.Equals(left.Name, right.Name, StringComparison.Ordinal)
            || !string.Equals(left.Version, right.Version, StringComparison.Ordinal)
            || !string.Equals(left.Author, right.Author, StringComparison.Ordinal)
            || !string.Equals(left.Description, right.Description, StringComparison.Ordinal)
            || !string.Equals(left.License, right.License, StringComparison.Ordinal)
            || left.Status != right.Status
            || left.Enabled != right.Enabled
            || left.ApiVersion != right.ApiVersion
            || !string.Equals(left.MinHostVersion, right.MinHostVersion, StringComparison.Ordinal)
            || !string.Equals(left.Error, right.Error, StringComparison.Ordinal))
        {
            return false;
        }

        var leftKeywords = left.Keywords ?? Array.Empty<string>();
        var rightKeywords = right.Keywords ?? Array.Empty<string>();
        if (leftKeywords.Count != rightKeywords.Count)
        {
            return false;
        }

        for (var index = 0; index < leftKeywords.Count; index++)
        {
            if (!string.Equals(leftKeywords[index], rightKeywords[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        if (left.Actions.Count != right.Actions.Count)
        {
            return false;
        }

        for (var index = 0; index < left.Actions.Count; index++)
        {
            var leftAction = left.Actions[index];
            var rightAction = right.Actions[index];
            if (!string.Equals(leftAction.Id, rightAction.Id, StringComparison.Ordinal)
                || !string.Equals(leftAction.DisplayName, rightAction.DisplayName, StringComparison.Ordinal)
                || !string.Equals(leftAction.Description, rightAction.Description, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}
