using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using WuGesture.App.Updater;

namespace WuGesture.App.Extensions;

/// <summary>
/// 插件索引条目：对应插件仓库固定索引 <c>catalog.json</c> 中单个插件的规范化描述。
/// </summary>
internal sealed record ExtensionCatalogEntry(
    string Id,
    string Name,
    string Version,
    string Author,
    string Description,
    string License,
    string Homepage,
    IReadOnlyList<string> Keywords,
    string DownloadUrl,
    string Sha256,
    long Size,
    string MinHostVersion,
    int ApiVersion);

/// <summary>
/// 拉取插件索引的结果：失败时 <see cref="Error"/> 为可直接展示的中文原因，<see cref="Entries"/> 为空。
/// </summary>
internal sealed record ExtensionCatalogFetchResult(IReadOnlyList<ExtensionCatalogEntry> Entries, string? Error);

/// <summary>
/// 商店操作（安装/卸载）的结果：失败时 <see cref="Error"/> 为可直接展示的中文原因。
/// </summary>
internal sealed record ExtensionStoreOperationResult(bool Success, string? Error);

/// <summary>
/// 插件商店的索引拉取与安装服务。索引固定在 GitHub 仓库 <c>illlustionary/WuGesture-Extensions</c> 的
/// Releases：取最新已发布且带 <c>catalog.json</c> 资产的 release，再按索引下载插件包、校验 SHA256、
/// 安全解压并校验清单后移入扩展目录。所有业务失败都以中文错误返回（取消按常规传播）。
/// </summary>
internal sealed class ExtensionStore
{
    public const string CatalogReleaseApiUrl = "https://api.github.com/repos/illlustionary/WuGesture-Extensions/releases?per_page=30";
    public const string CatalogAssetName = "catalog.json";

    private const int SupportedCatalogSchemaVersion = 1;
    private const long MaxCatalogBytes = 512L * 1024;
    private const long MaxPackageBytes = 50L * 1024 * 1024;
    private const long MaxExtractedBytes = 256L * 1024 * 1024;
    private const long MaxReleaseListBytes = 4L * 1024 * 1024;
    private const int MaxKeywords = 8;
    private const string ManifestFileName = "extension.json";
    private const string GitHubHost = "github.com";
    private const string GitHubAcceptHeader = "application/vnd.github+json";
    // 以下划线开头，不可能与合法扩展 id（^[a-z0-9][a-z0-9.-]{1,63}$）重名。
    private const string PackageFileName = "_package";
    private const string LogSource = "ExtensionStore";
    private const string TempRootFolderName = "WuGesture";
    private const string TempInstallFolderName = "extension-install";
    private const string BackupFolderName = "extension-backups";

    private static readonly Regex IdPattern = new(@"\A[a-z0-9][a-z0-9.-]{1,63}\z", RegexOptions.CultureInvariant);
    private static readonly Regex Sha256Pattern = new(@"\A[0-9a-fA-F]{64}\z", RegexOptions.CultureInvariant);

    private readonly string extensionsDirectory;
    private readonly Version hostVersion;
    private readonly ExtensionLogHandler log;
    private readonly HttpClient httpClient;

    internal ExtensionStore(
        string extensionsDirectory,
        Version hostVersion,
        HttpMessageHandler? httpMessageHandler = null,
        ExtensionLogHandler? log = null)
    {
        this.extensionsDirectory = extensionsDirectory;
        this.hostVersion = hostVersion;
        this.log = log ?? WriteToAppLogger;
        httpClient = CreateHttpClient(httpMessageHandler);
    }

    /// <summary>
    /// 拉取插件索引：读取 Releases 列表，选中最新已发布且带 <c>catalog.json</c> 资产的 release，
    /// 下载并解析索引。非法条目逐条跳过，保证单个坏条目不会让整个商店不可用。
    /// </summary>
    internal async Task<ExtensionCatalogFetchResult> FetchCatalogAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var releasesRequest = new HttpRequestMessage(HttpMethod.Get, CatalogReleaseApiUrl);
            releasesRequest.Headers.Accept.ParseAdd(GitHubAcceptHeader);
            using var releasesResponse = await httpClient
                .SendAsync(releasesRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            if (!releasesResponse.IsSuccessStatusCode)
            {
                return FailCatalogFetch($"无法获取插件索引（HTTP {(int)releasesResponse.StatusCode}）。", null);
            }

            var releasesBody = await ReadBodyWithLimitAsync(releasesResponse.Content, MaxReleaseListBytes, cancellationToken)
                .ConfigureAwait(false);
            if (releasesBody is null)
            {
                return FailCatalogFetch("无法获取插件索引：发行版本列表响应内容过大。", null);
            }

            var catalogUrl = FindCatalogAssetUrl(releasesBody);
            if (catalogUrl is null)
            {
                return FailCatalogFetch("插件仓库暂未发布可用的插件索引（catalog.json）。", null);
            }

            using var catalogResponse = await httpClient
                .GetAsync(catalogUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            if (!catalogResponse.IsSuccessStatusCode)
            {
                return FailCatalogFetch($"无法获取插件索引（HTTP {(int)catalogResponse.StatusCode}）。", null);
            }

            var catalogBody = await ReadBodyWithLimitAsync(catalogResponse.Content, MaxCatalogBytes, cancellationToken)
                .ConfigureAwait(false);
            if (catalogBody is null)
            {
                return FailCatalogFetch("插件索引超过大小上限。", null);
            }

            var outcome = ParseCatalog(catalogBody);
            if (outcome.Error is not null)
            {
                return FailCatalogFetch(outcome.Error, null);
            }

            log(
                AppLogLevel.Information,
                "extension-catalog-fetched",
                $"Fetched the extension catalog with {outcome.Entries.Count} valid entr{(outcome.Entries.Count == 1 ? "y" : "ies")}.",
                null);
            return new ExtensionCatalogFetchResult(outcome.Entries, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return FailCatalogFetch($"无法获取插件索引：{exception.Message}", exception);
        }
    }

    /// <summary>
    /// 按索引安装扩展：拉取索引定位条目，下载并校验插件包，安全解压后校验清单，最后原子移入扩展目录。
    /// 任一步失败都会清理临时目录并返回中文错误，不会留下半安装状态的扩展目录。
    /// </summary>
    internal async Task<ExtensionStoreOperationResult> InstallAsync(string extensionId, CancellationToken cancellationToken = default)
    {
        var id = (extensionId ?? "").Trim();
        if (id.Length == 0)
        {
            return FailInstall("", "缺少扩展标识（extensionId）。", null);
        }

        string? tempRoot = null;
        try
        {
            var catalog = await FetchCatalogAsync(cancellationToken).ConfigureAwait(false);
            if (catalog.Error is not null)
            {
                return FailInstall(id, catalog.Error, null);
            }

            var entry = catalog.Entries.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, id, StringComparison.OrdinalIgnoreCase));
            if (entry is null)
            {
                return FailInstall(id, $"索引中未找到扩展：{id}", null);
            }

            id = entry.Id;
            var targetDirectory = Path.Combine(extensionsDirectory, entry.Id);
            if (Directory.Exists(targetDirectory))
            {
                return FailInstall(id, "扩展已安装，请先卸载后再安装。", null);
            }

            tempRoot = CreateTempRoot();
            var staged = await StagePackageAsync(entry, tempRoot, cancellationToken).ConfigureAwait(false);
            if (staged.Error is not null)
            {
                return FailInstall(id, staged.Error, null);
            }

            Directory.CreateDirectory(extensionsDirectory);
            MoveDirectory(staged.PluginDirectory!, targetDirectory);
            log(
                AppLogLevel.Information,
                "extension-install-succeeded",
                $"Installed extension '{entry.Id}' version '{entry.Version}'.",
                null);
            return new ExtensionStoreOperationResult(true, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return FailInstall(id, $"安装扩展失败：{exception.Message}", exception);
        }
        finally
        {
            if (tempRoot is not null)
            {
                TryDeleteDirectory(tempRoot);
            }
        }
    }

    /// <summary>
    /// 按索引更新已安装扩展：拉取索引定位条目并确认目标目录已存在，读取已安装清单版本与索引版本比较，
    /// 仅当索引版本严格更新时才复用安装流水线下载/校验/解压/校验清单。替换时先把旧目录移到扩展目录之外的
    /// 备份位置，再把暂存的新目录移入；移入失败尽力恢复旧目录，成功后尽力删除备份（旧 dll 被占用时保留在
    /// 扩展目录之外，不影响更新结果）。
    /// </summary>
    internal async Task<ExtensionStoreOperationResult> UpdateAsync(string extensionId, CancellationToken cancellationToken = default)
    {
        var id = (extensionId ?? "").Trim();
        if (id.Length == 0)
        {
            return FailUpdate("", "缺少扩展标识（extensionId）。", null);
        }

        string? tempRoot = null;
        try
        {
            var catalog = await FetchCatalogAsync(cancellationToken).ConfigureAwait(false);
            if (catalog.Error is not null)
            {
                return FailUpdate(id, catalog.Error, null);
            }

            var entry = catalog.Entries.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, id, StringComparison.OrdinalIgnoreCase));
            if (entry is null)
            {
                return FailUpdate(id, $"索引中未找到扩展：{id}", null);
            }

            id = entry.Id;
            var targetDirectory = Path.Combine(extensionsDirectory, entry.Id);
            if (!Directory.Exists(targetDirectory))
            {
                return FailUpdate(id, "扩展未安装，无法更新。", null);
            }

            var (installedVersionText, readError) = ReadInstalledVersion(targetDirectory);
            if (readError is not null)
            {
                return FailUpdate(id, readError, null);
            }

            if (!AppVersionComparer.TryParseVersion(installedVersionText, out var installedVersion))
            {
                return FailUpdate(id, $"无法比较扩展版本：已安装版本 \"{installedVersionText}\" 格式无效。", null);
            }

            if (!AppVersionComparer.TryParseVersion(entry.Version, out var catalogVersion))
            {
                return FailUpdate(id, $"无法比较扩展版本：索引版本 \"{entry.Version}\" 格式无效。", null);
            }

            if (!AppVersionComparer.IsNewerVersion(installedVersion, catalogVersion))
            {
                return FailUpdate(id, "当前已是最新版本，无需更新。", null);
            }

            TryCleanupOldBackups(entry.Id);
            tempRoot = CreateTempRoot();
            var staged = await StagePackageAsync(entry, tempRoot, cancellationToken).ConfigureAwait(false);
            if (staged.Error is not null)
            {
                return FailUpdate(id, staged.Error, null);
            }

            var backupDirectory = Path.Combine(GetBackupRoot(), $"{entry.Id}-{Guid.NewGuid():N}");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(backupDirectory)!);
                MoveDirectory(targetDirectory, backupDirectory);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return FailUpdate(id, $"更新扩展失败：{exception.Message}", exception);
            }

            try
            {
                MoveDirectory(staged.PluginDirectory!, targetDirectory);
            }
            catch (Exception replaceException)
            {
                var rollbackError = TryRollbackReplacement(backupDirectory, targetDirectory, id);
                var error = rollbackError is null
                    ? $"更新扩展失败：{replaceException.Message}"
                    : $"更新扩展失败：{replaceException.Message}（恢复原扩展目录失败：{rollbackError}）";
                return FailUpdate(id, error, replaceException);
            }

            TryDeleteBackupDirectory(backupDirectory, id);
            log(
                AppLogLevel.Information,
                "extension-update-succeeded",
                $"Updated extension '{entry.Id}' from version '{installedVersionText}' to '{entry.Version}'.",
                null);
            return new ExtensionStoreOperationResult(true, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return FailUpdate(id, $"更新扩展失败：{exception.Message}", exception);
        }
        finally
        {
            if (tempRoot is not null)
            {
                TryDeleteDirectory(tempRoot);
            }
        }
    }

    private ExtensionStoreOperationResult FailInstall(string extensionId, string error, Exception? exception)
    {
        log(AppLogLevel.Warning, "extension-install-failed", $"Failed to install extension '{extensionId}': {error}", exception);
        return new ExtensionStoreOperationResult(false, error);
    }

    private ExtensionStoreOperationResult FailUpdate(string extensionId, string error, Exception? exception)
    {
        log(AppLogLevel.Warning, "extension-update-failed", $"Failed to update extension '{extensionId}': {error}", exception);
        return new ExtensionStoreOperationResult(false, error);
    }

    private static string CreateTempRoot()
    {
        var tempRoot = Path.Combine(
            Path.GetTempPath(),
            TempRootFolderName,
            TempInstallFolderName,
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        return tempRoot;
    }

    private async Task<StagedPackage> StagePackageAsync(
        ExtensionCatalogEntry entry,
        string tempRoot,
        CancellationToken cancellationToken)
    {
        var packagePath = Path.Combine(tempRoot, PackageFileName);
        var pluginDirectory = Path.Combine(tempRoot, entry.Id);

        var downloadError = await DownloadPackageAsync(entry, packagePath, cancellationToken).ConfigureAwait(false);
        if (downloadError is not null)
        {
            return new StagedPackage(null, downloadError);
        }

        var checksumError = await VerifyChecksumAsync(entry, packagePath, cancellationToken).ConfigureAwait(false);
        if (checksumError is not null)
        {
            return new StagedPackage(null, checksumError);
        }

        string? extractError;
        using (var archive = ZipFile.OpenRead(packagePath))
        {
            extractError = ExtractPackage(archive, pluginDirectory, entry.Id, cancellationToken);
        }

        if (extractError is not null)
        {
            return new StagedPackage(null, extractError);
        }

        var manifestError = ValidateInstalledManifest(pluginDirectory, entry.Id, entry.Version);
        if (manifestError is not null)
        {
            return new StagedPackage(null, manifestError);
        }

        return new StagedPackage(pluginDirectory, null);
    }

    /// <summary>
    /// 只读取已安装扩展清单里的 <c>version</c> 文本用于版本比较；不要求整份清单通过加载校验，
    /// 避免宿主升级后旧清单的宿主/契约版本问题阻塞更新。
    /// </summary>
    private static (string? Version, string? Error) ReadInstalledVersion(string extensionDirectory)
    {
        var manifestPath = Path.Combine(extensionDirectory, ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            return (null, $"无法比较扩展版本：已安装扩展缺少清单文件 {ManifestFileName}。");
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

    private string GetBackupRoot()
    {
        var fullExtensionsDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(extensionsDirectory));
        var parentDirectory = Path.GetDirectoryName(fullExtensionsDirectory)
            ?? throw new InvalidOperationException("无法解析扩展目录的父目录，无法创建扩展更新备份。");
        return Path.Combine(parentDirectory, BackupFolderName);
    }

    private void TryCleanupOldBackups(string extensionId)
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

    private ExtensionCatalogFetchResult FailCatalogFetch(string error, Exception? exception)
    {
        log(AppLogLevel.Warning, "extension-catalog-fetch-failed", error, exception);
        return new ExtensionCatalogFetchResult(Array.Empty<ExtensionCatalogEntry>(), error);
    }

    private async Task<string?> DownloadPackageAsync(
        ExtensionCatalogEntry entry,
        string packagePath,
        CancellationToken cancellationToken)
    {
        using var response = await httpClient
            .GetAsync(entry.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return $"无法下载扩展包（HTTP {(int)response.StatusCode}）。";
        }

        if (response.Content.Headers.ContentLength is { } declaredLength && declaredLength > MaxPackageBytes)
        {
            return "扩展包超过大小上限。";
        }

        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var output = new FileStream(packagePath, FileMode.Create, FileAccess.Write, FileShare.None);
        var buffer = new byte[81920];
        long receivedBytes = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            receivedBytes += read;
            if (receivedBytes > MaxPackageBytes)
            {
                return "扩展包超过大小上限。";
            }

            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        return null;
    }

    private static async Task<string?> VerifyChecksumAsync(
        ExtensionCatalogEntry entry,
        string packagePath,
        CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(packagePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var actualHash = Convert.ToHexString(
            await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
        return string.Equals(entry.Sha256, actualHash, StringComparison.OrdinalIgnoreCase)
            ? null
            : "扩展包完整性校验失败（SHA256 不匹配）。";
    }

    /// <summary>
    /// 校验 zip 内每个条目的路径安全性并解压到插件目录。支持两种结构：所有条目都以
    /// <c>&lt;id&gt;/</c> 为根（剥离该前缀），或全部是根级文件；混合结构一律拒绝。
    /// </summary>
    private static string? ExtractPackage(
        ZipArchive archive,
        string pluginDirectory,
        string extensionId,
        CancellationToken cancellationToken)
    {
        var prefix = extensionId + "/";
        var planned = new List<(ZipArchiveEntry Entry, string RelativePath, bool IsDirectory)>();
        bool? prefixedMode = null;
        long totalLength = 0;

        foreach (var zipEntry in archive.Entries)
        {
            var rawName = zipEntry.FullName;
            if (!IsSafeEntryName(rawName))
            {
                return $"扩展包中包含不安全的路径：{rawName}";
            }

            var normalized = rawName.Replace('\\', '/');
            bool entryPrefixed;
            string relativePath;
            if (normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                entryPrefixed = true;
                relativePath = normalized[prefix.Length..];
            }
            else if (!normalized.Contains('/', StringComparison.Ordinal))
            {
                entryPrefixed = false;
                relativePath = normalized;
            }
            else
            {
                return "扩展包目录结构无效（应以扩展标识文件夹为根）。";
            }

            if (prefixedMode is { } mode && mode != entryPrefixed)
            {
                return "扩展包目录结构无效（应以扩展标识文件夹为根）。";
            }

            prefixedMode = entryPrefixed;
            totalLength += zipEntry.Length;
            if (totalLength > MaxExtractedBytes)
            {
                return "扩展包解压后超过大小上限。";
            }

            var isDirectory = relativePath.Length == 0 || relativePath.EndsWith('/');
            planned.Add((zipEntry, relativePath, isDirectory));
        }

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(pluginDirectory));
        var rootPrefix = root + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(root);
        foreach (var (zipEntry, relativePath, isDirectory) in planned)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relative = relativePath.Replace('/', Path.DirectorySeparatorChar).TrimEnd(Path.DirectorySeparatorChar);
            if (relative.Length == 0)
            {
                // 形如 "<id>/" 的目录条目，插件根目录已创建。
                continue;
            }

            var destination = Path.GetFullPath(Path.Combine(root, relative));
            if (!destination.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return $"扩展包中包含不安全的路径：{zipEntry.FullName}";
            }

            if (isDirectory)
            {
                Directory.CreateDirectory(destination);
                continue;
            }

            var parent = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            zipEntry.ExtractToFile(destination, overwrite: true);
        }

        return null;
    }

    private string? ValidateInstalledManifest(string pluginDirectory, string expectedId, string expectedVersion)
    {
        var manifestPath = Path.Combine(pluginDirectory, ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            return $"扩展包中缺少清单文件：{ManifestFileName}。";
        }

        string manifestJson;
        try
        {
            manifestJson = File.ReadAllText(manifestPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"扩展清单无效：{exception.Message}";
        }

        var parseResult = ExtensionManifest.Parse(manifestJson, pluginDirectory, hostVersion);
        if (!parseResult.IsValid || parseResult.Manifest is null)
        {
            var reason = string.IsNullOrWhiteSpace(parseResult.Error) ? "扩展清单校验失败。" : parseResult.Error!;
            return $"扩展清单无效：{reason}";
        }

        var manifest = parseResult.Manifest;
        if (!string.Equals(manifest.Id, expectedId, StringComparison.Ordinal))
        {
            return $"扩展清单无效：扩展 id \"{manifest.Id}\" 与索引中的 id \"{expectedId}\" 不一致。";
        }

        if (!string.Equals(manifest.Version, expectedVersion, StringComparison.Ordinal))
        {
            return $"扩展清单无效：扩展版本 \"{manifest.Version}\" 与索引中的版本 \"{expectedVersion}\" 不一致。";
        }

        if (parseResult.EntryAssemblyPath is null || !File.Exists(parseResult.EntryAssemblyPath))
        {
            return $"扩展包中缺少入口文件：{manifest.EntryAssembly}。";
        }

        return null;
    }

    private static bool IsSafeEntryName(string entryName)
    {
        if (string.IsNullOrWhiteSpace(entryName))
        {
            return false;
        }

        if (entryName.Contains(':', StringComparison.Ordinal))
        {
            return false;
        }

        var normalized = entryName.Replace('\\', '/');
        if (normalized.StartsWith('/') || Path.IsPathRooted(entryName) || Path.IsPathRooted(normalized))
        {
            return false;
        }

        return !normalized.Split('/').Any(segment => segment == "..");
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

    private static string? FindCatalogAssetUrl(byte[] releasesJson)
    {
        using var document = JsonDocument.Parse(StripUtf8Bom(releasesJson));
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("发行版本列表不是 JSON 数组。");
        }

        // GitHub API 按创建时间倒序返回；跳过草稿与预发布，选第一个带 catalog.json 资产的已发布版本。
        foreach (var release in root.EnumerateArray())
        {
            if (release.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (IsTrue(release, "draft") || IsTrue(release, "prerelease"))
            {
                continue;
            }

            if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var asset in assets.EnumerateArray())
            {
                if (asset.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var name = ReadString(asset, "name");
                var downloadUrl = ReadString(asset, "browser_download_url");
                if (downloadUrl.Length > 0 && string.Equals(name, CatalogAssetName, StringComparison.OrdinalIgnoreCase))
                {
                    return downloadUrl;
                }
            }
        }

        return null;
    }

    private static CatalogParseOutcome ParseCatalog(byte[] catalogJson)
    {
        using var document = JsonDocument.Parse(StripUtf8Bom(catalogJson));
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return new CatalogParseOutcome([], "插件索引格式无效：根节点必须是 JSON 对象。");
        }

        if (!root.TryGetProperty("schemaVersion", out var schemaElement) ||
            schemaElement.ValueKind != JsonValueKind.Number ||
            !schemaElement.TryGetInt32(out var schemaVersion))
        {
            return new CatalogParseOutcome([], "不支持的插件索引版本：缺少有效的 schemaVersion。");
        }

        if (schemaVersion != SupportedCatalogSchemaVersion)
        {
            return new CatalogParseOutcome([], $"不支持的插件索引版本：{schemaVersion}");
        }

        if (!root.TryGetProperty("plugins", out var pluginsElement) || pluginsElement.ValueKind != JsonValueKind.Array)
        {
            return new CatalogParseOutcome([], "插件索引格式无效：缺少 plugins 数组。");
        }

        var entries = new List<ExtensionCatalogEntry>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var plugin in pluginsElement.EnumerateArray())
        {
            if (TryParseCatalogEntry(plugin, out var entry) && entry is not null && seenIds.Add(entry.Id))
            {
                entries.Add(entry);
            }
        }

        return new CatalogParseOutcome(entries, null);
    }

    private static bool TryParseCatalogEntry(JsonElement element, out ExtensionCatalogEntry? entry)
    {
        entry = null;
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var id = ReadString(element, "id");
        if (!IdPattern.IsMatch(id))
        {
            return false;
        }

        var name = ReadString(element, "name");
        var version = ReadString(element, "version");
        if (name.Length == 0 || version.Length == 0)
        {
            return false;
        }

        var downloadUrl = ReadString(element, "downloadUrl");
        if (!IsAllowedDownloadUrl(downloadUrl))
        {
            return false;
        }

        var sha256 = ReadString(element, "sha256");
        if (!Sha256Pattern.IsMatch(sha256))
        {
            return false;
        }

        entry = new ExtensionCatalogEntry(
            Id: id,
            Name: name,
            Version: version,
            Author: ReadString(element, "author"),
            Description: ReadString(element, "description"),
            License: ReadString(element, "license"),
            Homepage: ReadString(element, "homepage"),
            Keywords: ReadKeywords(element),
            DownloadUrl: downloadUrl,
            Sha256: sha256,
            Size: ReadSize(element),
            MinHostVersion: ReadString(element, "minHostVersion"),
            ApiVersion: ReadApiVersion(element));
        return true;
    }

    private static bool IsAllowedDownloadUrl(string value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(uri.Host, GitHubHost, StringComparison.OrdinalIgnoreCase);
    }

    private static IReadOnlyList<string> ReadKeywords(JsonElement element)
    {
        if (!element.TryGetProperty("keywords", out var keywordsElement) || keywordsElement.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<string>();
        }

        var keywords = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in keywordsElement.EnumerateArray())
        {
            if (keywords.Count >= MaxKeywords)
            {
                break;
            }

            if (item.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var keyword = (item.GetString() ?? "").Trim();
            if (keyword.Length == 0 || !seen.Add(keyword))
            {
                continue;
            }

            keywords.Add(keyword);
        }

        return keywords;
    }

    private static long ReadSize(JsonElement element)
    {
        return element.TryGetProperty("size", out var sizeElement) &&
            sizeElement.ValueKind == JsonValueKind.Number &&
            sizeElement.TryGetInt64(out var size) &&
            size >= 0
            ? size
            : 0;
    }

    private static int ReadApiVersion(JsonElement element)
    {
        return element.TryGetProperty("apiVersion", out var apiVersionElement) &&
            apiVersionElement.ValueKind == JsonValueKind.Number &&
            apiVersionElement.TryGetInt32(out var apiVersion)
            ? apiVersion
            : 0;
    }

    private static bool IsTrue(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.True;
    }

    private static string ReadString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? (value.GetString() ?? "").Trim()
            : "";
    }

    private static ReadOnlyMemory<byte> StripUtf8Bom(byte[] bytes)
    {
        return bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF
            ? bytes.AsMemory(3)
            : bytes;
    }

    private static async Task<byte[]?> ReadBodyWithLimitAsync(
        HttpContent content,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength is { } declaredLength && declaredLength > maxBytes)
        {
            return null;
        }

        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long totalBytes = 0;
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            totalBytes += read;
            if (totalBytes > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static HttpClient CreateHttpClient(HttpMessageHandler? handler)
    {
        var client = new HttpClient(handler ?? new HttpClientHandler(), disposeHandler: true)
        {
            Timeout = TimeSpan.FromMinutes(5)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"WuGesture/{AppIdentity.GetDisplayVersion()}");
        return client;
    }

    private static void TryDeleteDirectory(string path)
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

    private sealed record CatalogParseOutcome(IReadOnlyList<ExtensionCatalogEntry> Entries, string? Error);

    private sealed record StagedPackage(string? PluginDirectory, string? Error);
}
