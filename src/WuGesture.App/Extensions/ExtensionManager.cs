using System.Runtime.CompilerServices;
using WuGesture.App;
using WuGesture.Extensibility;

namespace WuGesture.App.Extensions;

internal sealed partial class ExtensionManager : IDisposable
{
    private const string ManifestFileName = "extension.json";
    private const string LogSource = "Extensions";
    private const int MaxDirectoryDeleteRetries = 3;
    private const int DirectoryDeleteRetryDelayMilliseconds = 50;
    private static readonly IReadOnlyList<ExtensionActionSnapshot> EmptyActions =
        Array.AsReadOnly(Array.Empty<ExtensionActionSnapshot>());

    private readonly object syncRoot = new();
    private readonly string extensionsDirectory;
    private readonly Version hostVersion;
    private readonly ExtensionLogHandler log;
    private readonly Func<string, IReadOnlyList<string>> enumeratePluginDirectories;
    private readonly HashSet<string> disabledIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ExtensionEntry> entries = [];
    private IReadOnlyList<ExtensionSnapshot> snapshots = Array.Empty<ExtensionSnapshot>();
    private string directoryFingerprint = "";
    private bool disposed;

    internal ExtensionManager(
        string extensionsDirectory,
        Version hostVersion,
        IEnumerable<string>? initiallyDisabledIds = null,
        ExtensionLogHandler? log = null)
        : this(extensionsDirectory, hostVersion, initiallyDisabledIds, log, EnumerateSubdirectories)
    {
    }

    // 测试注入目录列表：Windows 文件系统无法并存同名子目录，重复 id 场景需要直接提供目录序列。
    internal ExtensionManager(
        string extensionsDirectory,
        Version hostVersion,
        IEnumerable<string>? initiallyDisabledIds,
        ExtensionLogHandler? log,
        Func<string, IReadOnlyList<string>> enumeratePluginDirectories)
    {
        this.extensionsDirectory = extensionsDirectory;
        this.hostVersion = hostVersion;
        this.log = log ?? WriteToAppLogger;
        this.enumeratePluginDirectories = enumeratePluginDirectories;
        if (initiallyDisabledIds is not null)
        {
            foreach (var id in initiallyDisabledIds)
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    disabledIds.Add(id.Trim());
                }
            }
        }
    }

    internal string ExtensionsDirectory => extensionsDirectory;

    /// <summary>
    /// 当前被禁用的扩展 id 列表（稳定排序的只读副本），供后续持久化到设置文件。
    /// </summary>
    internal IReadOnlyList<string> DisabledIds
    {
        get
        {
            lock (syncRoot)
            {
                return Array.AsReadOnly(
                    disabledIds
                        .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(id => id, StringComparer.Ordinal)
                        .ToArray());
            }
        }
    }

    /// <summary>
    /// 扫描扩展目录并加载（重载时先释放全部已加载实例）。目录不存在时得到空列表且不创建目录。
    /// </summary>
    internal void Load()
    {
        lock (syncRoot)
        {
            if (disposed)
            {
                return;
            }

            LoadLocked();
            directoryFingerprint = ComputeDirectoryFingerprint();
        }
    }

    /// <summary>
    /// 重新读取扩展目录；与 <see cref="Load"/> 等价，保留用户的启用/禁用选择。
    /// 返回重载前后是否存在变化：快照列表（id/name/version/status/enabled/error/actions 等）
    /// 或扩展目录内文件指纹（相对路径 + 长度 + 最后写入时间，与上次 Load/Reload 记录的指纹比较）任一发生变化即为
    /// <see langword="true"/>；管理器已释放或无变化时返回 <see langword="false"/>。
    /// </summary>
    internal bool Reload()
    {
        lock (syncRoot)
        {
            if (disposed)
            {
                return false;
            }

            var previousSnapshots = snapshots;
            var previousFingerprint = directoryFingerprint;
            LoadLocked();
            directoryFingerprint = ComputeDirectoryFingerprint();
            return !SnapshotsEqual(previousSnapshots, snapshots)
                || !string.Equals(previousFingerprint, directoryFingerprint, StringComparison.Ordinal);
        }
    }

    internal IReadOnlyList<ExtensionSnapshot> GetSnapshots()
    {
        lock (syncRoot)
        {
            return snapshots;
        }
    }

    internal ExtensionDirectorySnapshot GetDirectorySnapshot()
    {
        lock (syncRoot)
        {
            return new ExtensionDirectorySnapshot(extensionsDirectory, snapshots);
        }
    }

    internal bool TryExecute(string extensionId, string actionId, ExtensionActionContext context, out string error)
    {
        lock (syncRoot)
        {
            if (disposed)
            {
                error = "扩展系统已释放";
                return false;
            }

            var entry = FindEntryLocked(extensionId);
            if (entry?.Snapshot is null)
            {
                error = $"未找到扩展：{extensionId}";
                return false;
            }

            if (entry.Snapshot.Status == ExtensionStatus.Disabled || !entry.Snapshot.Enabled)
            {
                error = $"扩展已禁用：{extensionId}";
                return false;
            }

            if (entry.Loader is null || entry.Snapshot.Status != ExtensionStatus.Loaded)
            {
                error = $"扩展未加载（{entry.Snapshot.Status.ToWireString()}）：{extensionId}";
                return false;
            }

            if (!entry.Loader.TryGetAction(actionId, out var action) || action is null)
            {
                error = $"扩展 {extensionId} 中未找到动作：{actionId}";
                return false;
            }

            // 持锁执行可防止禁用/重载在 Execute 进行中卸载上下文；扩展动作应保持短小（Win32 调用级别）。
            try
            {
                action.Execute(context);
                error = "";
                return true;
            }
            catch (Exception exception)
            {
                log(
                    AppLogLevel.Error,
                    "extension-execute-failed",
                    $"Extension action '{extensionId}/{actionId}' threw an exception.",
                    exception);
                error = $"扩展动作执行失败：{exception.GetBaseException().Message}";
                return false;
            }
        }
    }

    /// <summary>
    /// 切换扩展启用状态。禁用会立即释放实例并卸载加载上下文；启用会重新读取清单并尝试加载。
    /// 未知 id 返回 <see langword="false"/>。
    /// </summary>
    internal bool SetEnabled(string extensionId, bool enabled)
    {
        lock (syncRoot)
        {
            if (disposed)
            {
                return false;
            }

            var index = FindEntryIndexLocked(extensionId);
            if (index < 0)
            {
                return false;
            }

            var entry = entries[index];
            var canonicalId = entry.Snapshot?.Id ?? entry.FolderName;
            if (!enabled)
            {
                disabledIds.Add(canonicalId);
                if (entry.Loader is not null)
                {
                    entry.Loader.Dispose();
                    entry.Loader = null;
                }

                entry.Snapshot = entry.Snapshot! with
                {
                    Status = ExtensionStatus.Disabled,
                    Enabled = false,
                    Error = null,
                    Actions = EmptyActions
                };
                RebuildSnapshotsLocked();
                log(AppLogLevel.Information, "extension-disabled", $"Extension '{canonicalId}' was disabled.", null);
                return true;
            }

            disabledIds.Remove(canonicalId);
            if (entry.Snapshot is { Status: ExtensionStatus.Loaded, Enabled: true })
            {
                return true;
            }

            if (entry.Loader is not null)
            {
                entry.Loader.Dispose();
                entry.Loader = null;
            }

            var refreshed = PrepareEntry(entry.DirectoryPath);
            if (refreshed.Snapshot is null)
            {
                ActivateEntry(refreshed);
            }

            entries[index] = refreshed;
            RebuildSnapshotsLocked();
            return true;
        }
    }

    /// <summary>
    /// 卸载扩展：释放实例、从列表与禁用记录中移除，并删除该扩展目录。
    /// 目录只来自管理器枚举到的条目，不接受外部传入路径；可回收加载上下文卸载后程序集文件可能短暂被占用，
    /// 删除会重试并在仍失败时降级为移动到临时回收目录。目录最终无法移除时条目仍已从管理器移除，
    /// 下次 <see cref="Reload"/> 会重新发现残留目录。
    /// </summary>
    internal bool Uninstall(string extensionId, out string error)
    {
        lock (syncRoot)
        {
            if (disposed)
            {
                error = "扩展系统已释放";
                return false;
            }

            var index = FindEntryIndexLocked(extensionId);
            if (index < 0)
            {
                error = $"未找到扩展：{extensionId}";
                return false;
            }

            var entry = entries[index];
            var canonicalId = entry.Snapshot?.Id ?? entry.FolderName;
            ReleaseLoader(entry);
            entries.RemoveAt(index);
            disabledIds.Remove(canonicalId);
            disabledIds.Remove(entry.FolderName);
            RebuildSnapshotsLocked();

            if (!TryRemoveExtensionDirectory(entry.DirectoryPath, entry.FolderName, out var directoryError))
            {
                directoryFingerprint = ComputeDirectoryFingerprint();
                log(
                    AppLogLevel.Warning,
                    "extension-uninstall-failed",
                    $"Failed to remove directory '{entry.DirectoryPath}' for extension '{canonicalId}': {directoryError}",
                    null);
                error = $"删除扩展目录失败：{directoryError}";
                return false;
            }

            directoryFingerprint = ComputeDirectoryFingerprint();
            log(
                AppLogLevel.Information,
                "extension-uninstalled",
                $"Uninstalled extension '{canonicalId}' and removed directory '{entry.DirectoryPath}'.",
                null);
            error = "";
            return true;
        }
    }

    /// <summary>
    /// 释放全部已加载扩展实例（退出时恢复系统状态）；可重复调用。
    /// </summary>
    public void Dispose()
    {
        lock (syncRoot)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            UnloadAllLocked();
            entries.Clear();
            RebuildSnapshotsLocked();
        }
    }

    private ExtensionEntry? FindEntryLocked(string extensionId)
    {
        var index = FindEntryIndexLocked(extensionId);
        return index < 0 ? null : entries[index];
    }

    private int FindEntryIndexLocked(string extensionId)
    {
        for (var index = 0; index < entries.Count; index++)
        {
            if (string.Equals(entries[index].Snapshot?.Id, extensionId, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private void RebuildSnapshotsLocked()
    {
        var ordered = entries
            .Select(entry => entry.Snapshot!)
            .OrderBy(snapshot => snapshot.Id, StringComparer.Ordinal)
            .ToArray();
        snapshots = Array.AsReadOnly(ordered);
    }
}
