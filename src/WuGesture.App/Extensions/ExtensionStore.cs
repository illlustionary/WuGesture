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
/// 商店操作（安装/更新/卸载）的结果：失败时 <see cref="Error"/> 为可直接展示的中文原因。
/// </summary>
internal sealed record ExtensionStoreOperationResult(bool Success, string? Error);

/// <summary>
/// 插件商店门面：索引固定在 GitHub 仓库 <c>illlustionary/WuGesture-Extensions</c> 的 Releases，
/// 由 <see cref="ExtensionCatalogClient"/> 拉取索引，<see cref="ExtensionPackageStager"/> 下载/校验/解压，
/// <see cref="ExtensionDirectoryTransaction"/> 完成目录安装与更新替换。所有业务失败都以中文错误返回
/// （取消按常规传播）。
/// </summary>
internal sealed class ExtensionStore : IDisposable
{
    public const string CatalogReleaseApiUrl = "https://api.github.com/repos/illlustionary/WuGesture-Extensions/releases?per_page=30";
    public const string CatalogAssetName = "catalog.json";

    internal const string ManifestFileName = "extension.json";
    internal const string TempRootFolderName = "WuGesture";
    internal const string TempInstallFolderName = "extension-install";
    internal const string BackupFolderName = "extension-backups";
    private const string LogSource = "ExtensionStore";

    private readonly string extensionsDirectory;
    private readonly ExtensionLogHandler log;
    private readonly HttpClient httpClient;
    private readonly ExtensionCatalogClient catalogClient;
    private readonly ExtensionPackageStager packageStager;
    private readonly ExtensionDirectoryTransaction directoryTransaction;
    private bool disposed;

    internal ExtensionStore(
        string extensionsDirectory,
        Version hostVersion,
        HttpMessageHandler? httpMessageHandler = null,
        ExtensionLogHandler? log = null)
    {
        this.extensionsDirectory = extensionsDirectory;
        this.log = log ?? WriteToAppLogger;
        httpClient = CreateHttpClient(httpMessageHandler);
        catalogClient = new ExtensionCatalogClient(httpClient, this.log);
        packageStager = new ExtensionPackageStager(httpClient, hostVersion);
        directoryTransaction = new ExtensionDirectoryTransaction(extensionsDirectory, this.log);
    }

    /// <summary>
    /// 拉取插件索引：读取 Releases 列表，选中最新已发布且带 <c>catalog.json</c> 资产的 release，
    /// 下载并解析索引。非法条目逐条跳过，保证单个坏条目不会让整个商店不可用。
    /// </summary>
    internal Task<ExtensionCatalogFetchResult> FetchCatalogAsync(CancellationToken cancellationToken = default)
    {
        return catalogClient.FetchCatalogAsync(cancellationToken);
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

            tempRoot = directoryTransaction.CreateTempRoot();
            var staged = await packageStager.StageAsync(entry, tempRoot, cancellationToken).ConfigureAwait(false);
            if (staged.Error is not null)
            {
                return FailInstall(id, staged.Error, null);
            }

            directoryTransaction.CommitInstall(staged.PluginDirectory!, targetDirectory);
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
                ExtensionDirectoryTransaction.TryDeleteDirectory(tempRoot);
            }
        }
    }

    /// <summary>
    /// 按索引更新已安装扩展：拉取索引定位条目并确认目标目录已存在，读取已安装清单版本与索引版本比较，
    /// 仅当索引版本严格更新时才复用安装流水线下载/校验/解压/校验清单，随后交给目录事务替换并保留回滚能力。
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

            var (installedVersionText, readError) = ExtensionDirectoryTransaction.ReadInstalledVersion(targetDirectory);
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

            directoryTransaction.TryCleanupOldBackups(entry.Id);
            tempRoot = directoryTransaction.CreateTempRoot();
            var staged = await packageStager.StageAsync(entry, tempRoot, cancellationToken).ConfigureAwait(false);
            if (staged.Error is not null)
            {
                return FailUpdate(id, staged.Error, null);
            }

            var commit = directoryTransaction.CommitUpdate(entry.Id, staged.PluginDirectory!, targetDirectory);
            if (!commit.Success)
            {
                return FailUpdate(id, commit.Error ?? "更新扩展失败。", commit.Exception);
            }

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
                ExtensionDirectoryTransaction.TryDeleteDirectory(tempRoot);
            }
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        httpClient.Dispose();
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

    private static HttpClient CreateHttpClient(HttpMessageHandler? handler)
    {
        var client = new HttpClient(handler ?? new HttpClientHandler(), disposeHandler: true)
        {
            Timeout = TimeSpan.FromMinutes(5)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"WuGesture/{AppIdentity.GetDisplayVersion()}");
        return client;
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
}
