using System.Runtime.CompilerServices;
using WuGesture.App;
using WuGesture.Extensibility;

namespace WuGesture.App.Extensions;

/// <summary>
/// 扩展目录的加载、状态维护与动作派发入口。所有状态切换与快照读取都在同一把锁下完成；
/// 卸载后只保留只读快照，不保留已卸载的加载上下文强引用。
/// </summary>
internal sealed class ExtensionManager : IDisposable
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
        }
    }

    /// <summary>
    /// 重新读取扩展目录；与 <see cref="Load"/> 等价，保留用户的启用/禁用选择。
    /// </summary>
    internal void Reload()
    {
        Load();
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
                log(
                    AppLogLevel.Warning,
                    "extension-uninstall-failed",
                    $"Failed to remove directory '{entry.DirectoryPath}' for extension '{canonicalId}': {directoryError}",
                    null);
                error = $"删除扩展目录失败：{directoryError}";
                return false;
            }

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

    private void LoadLocked()
    {
        UnloadAllLocked();
        entries.Clear();

        if (!Directory.Exists(extensionsDirectory))
        {
            RebuildSnapshotsLocked();
            return;
        }

        IReadOnlyList<string> directories;
        try
        {
            directories = enumeratePluginDirectories(extensionsDirectory);
        }
        catch (Exception exception)
        {
            log(
                AppLogLevel.Error,
                "extension-enumerate-failed",
                $"Failed to enumerate extensions directory '{extensionsDirectory}'.",
                exception);
            RebuildSnapshotsLocked();
            return;
        }

        var sortedDirectories = directories
            .Where(directory => !string.IsNullOrWhiteSpace(directory))
            .OrderBy(ResolveFolderName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(directory => directory, StringComparer.Ordinal)
            .ToArray();

        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var directory in sortedDirectories)
        {
            var entry = PrepareEntry(directory);
            var identityId = entry.Manifest?.Id ?? entry.FolderName;
            if (!seenIds.Add(identityId))
            {
                // 重复 id 只保留先出现（目录名排序靠前）的一个，后续目录忽略并记录日志。
                log(
                    AppLogLevel.Warning,
                    "extension-duplicate-id",
                    $"Ignoring extension directory '{directory}' because id '{identityId}' is already registered.",
                    null);
                continue;
            }

            if (entry.Snapshot is null)
            {
                ActivateEntry(entry);
            }

            entries.Add(entry);
        }

        RebuildSnapshotsLocked();
    }

    /// <summary>
    /// 读取并校验清单，生成不涉及程序集加载的条目。清单有效且未被禁用时 <see cref="ExtensionEntry.Snapshot"/>
    /// 留空，交由 <see cref="ActivateEntry"/> 在通过重复 id 检查后加载。
    /// </summary>
    private ExtensionEntry PrepareEntry(string directoryPath)
    {
        var folderName = ResolveFolderName(directoryPath);
        var parseResult = ReadManifest(directoryPath);
        var manifest = parseResult.Manifest;
        var identityId = manifest?.Id ?? folderName;
        var entry = new ExtensionEntry
        {
            DirectoryPath = directoryPath,
            FolderName = folderName,
            Manifest = manifest,
            EntryAssemblyPath = parseResult.EntryAssemblyPath
        };

        if (disabledIds.Contains(identityId))
        {
            entry.Snapshot = BuildSnapshot(identityId, manifest, ExtensionStatus.Disabled, enabled: false, error: null, EmptyActions);
            return entry;
        }

        if (parseResult.Status != ExtensionStatus.Loaded || manifest is null || parseResult.EntryAssemblyPath is null)
        {
            var status = parseResult.Status == ExtensionStatus.Loaded
                ? ExtensionStatus.ManifestInvalid
                : parseResult.Status;
            var error = parseResult.Error ?? "扩展清单无效。";
            var level = status == ExtensionStatus.ManifestInvalid ? AppLogLevel.Warning : AppLogLevel.Information;
            log(
                level,
                "extension-manifest-rejected",
                $"Extension '{identityId}' rejected with status {status.ToWireString()}: {error}",
                null);
            entry.Snapshot = BuildSnapshot(identityId, manifest, status, enabled: true, error, EmptyActions);
        }

        return entry;
    }

    private ExtensionManifestParseResult ReadManifest(string directoryPath)
    {
        var manifestPath = Path.Combine(directoryPath, ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            return ExtensionManifestParseResult.Invalid($"缺少清单文件：{ManifestFileName}");
        }

        string json;
        try
        {
            json = File.ReadAllText(manifestPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            log(
                AppLogLevel.Warning,
                "extension-manifest-unreadable",
                $"Failed to read manifest '{manifestPath}': {exception.Message}",
                exception);
            return ExtensionManifestParseResult.Invalid($"无法读取清单文件：{exception.Message}");
        }

        return ExtensionManifest.Parse(json, directoryPath, hostVersion);
    }

    private void ActivateEntry(ExtensionEntry entry)
    {
        var manifest = entry.Manifest;
        var entryAssemblyPath = entry.EntryAssemblyPath;
        if (manifest is null || entryAssemblyPath is null)
        {
            entry.Snapshot = BuildSnapshot(
                entry.FolderName,
                null,
                ExtensionStatus.ManifestInvalid,
                enabled: true,
                "扩展清单无效。",
                EmptyActions);
            return;
        }

        var loadResult = ExtensionLoader.Load(manifest, entryAssemblyPath, log);
        if (loadResult.Status == ExtensionStatus.Loaded && loadResult.Loader is not null)
        {
            entry.Loader = loadResult.Loader;
            entry.Snapshot = BuildSnapshot(
                manifest.Id,
                manifest,
                ExtensionStatus.Loaded,
                enabled: true,
                error: null,
                loadResult.Loader.Actions);
            log(
                AppLogLevel.Information,
                "extension-loaded",
                $"Loaded extension '{manifest.Id}' with {loadResult.Loader.Actions.Count} action(s).",
                null);
            return;
        }

        var status = loadResult.Status == ExtensionStatus.Loaded
            ? ExtensionStatus.LoadFailed
            : loadResult.Status;
        var error = loadResult.Error ?? "扩展加载失败。";
        entry.Snapshot = BuildSnapshot(manifest.Id, manifest, status, enabled: true, error, EmptyActions);
        log(
            AppLogLevel.Warning,
            "extension-load-failed",
            $"Extension '{manifest.Id}' failed to load with status {status.ToWireString()}: {error}",
            null);
    }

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

    private static ExtensionSnapshot BuildSnapshot(
        string fallbackId,
        ExtensionManifest? manifest,
        ExtensionStatus status,
        bool enabled,
        string? error,
        IReadOnlyList<ExtensionActionSnapshot> actions)
    {
        return new ExtensionSnapshot(
            Id: manifest?.Id ?? fallbackId,
            Name: manifest?.Name ?? fallbackId,
            Version: manifest?.Version ?? "",
            Author: manifest?.Author ?? "",
            Description: manifest?.Description ?? "",
            License: manifest?.License ?? "",
            Status: status,
            Enabled: enabled,
            ApiVersion: manifest?.ApiVersion ?? 0,
            MinHostVersion: manifest?.MinHostVersion ?? "",
            Error: error,
            Actions: actions)
        {
            Keywords = manifest?.Keywords ?? Array.Empty<string>()
        };
    }

    private static string ResolveFolderName(string directoryPath)
    {
        var trimmed = Path.TrimEndingDirectorySeparator(directoryPath);
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrEmpty(name) ? trimmed : name;
    }

    private static IReadOnlyList<string> EnumerateSubdirectories(string directory)
    {
        return Directory.GetDirectories(directory);
    }

    private static void WriteToAppLogger(AppLogLevel level, string eventName, string message, Exception? exception)
    {
        switch (level)
        {
            case AppLogLevel.Information:
                AppLogger.Information(LogSource, eventName, message);
                break;
            case AppLogLevel.Warning:
                AppLogger.Warning(LogSource, eventName, message, exception);
                break;
            case AppLogLevel.Error:
                if (exception is null)
                {
                    AppLogger.Warning(LogSource, eventName, message);
                }
                else
                {
                    AppLogger.Error(LogSource, eventName, message, exception);
                }

                break;
        }
    }

    private sealed class ExtensionEntry
    {
        public required string DirectoryPath { get; init; }

        public required string FolderName { get; init; }

        public ExtensionManifest? Manifest { get; init; }

        public string? EntryAssemblyPath { get; init; }

        public ExtensionSnapshot? Snapshot { get; set; }

        public ExtensionLoader? Loader { get; set; }
    }
}
