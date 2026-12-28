using System.Runtime.CompilerServices;
using WuGesture.App;
using WuGesture.Extensibility;

namespace WuGesture.App.Extensions;

internal sealed partial class ExtensionManager : IDisposable
{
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
}
