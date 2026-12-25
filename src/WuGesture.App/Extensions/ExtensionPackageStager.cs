using System.IO.Compression;
using System.Security.Cryptography;

namespace WuGesture.App.Extensions;

/// <summary>
/// 插件包暂存器：下载索引条目对应的 zip，校验 SHA256，按安全规则解压到临时目录并校验
/// <c>extension.json</c> 的合法性、id/version 一致性与入口程序集存在性。
/// </summary>
internal sealed class ExtensionPackageStager
{
    private const long MaxPackageBytes = 50L * 1024 * 1024;
    private const long MaxExtractedBytes = 256L * 1024 * 1024;
    // 以下划线开头，不可能与合法扩展 id（^[a-z0-9][a-z0-9.-]{1,63}$）重名。
    private const string PackageFileName = "_package";

    private readonly HttpClient httpClient;
    private readonly Version hostVersion;

    internal ExtensionPackageStager(HttpClient httpClient, Version hostVersion)
    {
        this.httpClient = httpClient;
        this.hostVersion = hostVersion;
    }

    internal async Task<StagedExtensionPackage> StageAsync(
        ExtensionCatalogEntry entry,
        string tempRoot,
        CancellationToken cancellationToken)
    {
        var packagePath = Path.Combine(tempRoot, PackageFileName);
        var pluginDirectory = Path.Combine(tempRoot, entry.Id);

        var downloadError = await DownloadPackageAsync(entry, packagePath, cancellationToken).ConfigureAwait(false);
        if (downloadError is not null)
        {
            return new StagedExtensionPackage(null, downloadError);
        }

        var checksumError = await VerifyChecksumAsync(entry, packagePath, cancellationToken).ConfigureAwait(false);
        if (checksumError is not null)
        {
            return new StagedExtensionPackage(null, checksumError);
        }

        string? extractError;
        using (var archive = ZipFile.OpenRead(packagePath))
        {
            extractError = ExtractPackage(archive, pluginDirectory, entry.Id, cancellationToken);
        }

        if (extractError is not null)
        {
            return new StagedExtensionPackage(null, extractError);
        }

        var manifestError = ValidateInstalledManifest(pluginDirectory, entry.Id, entry.Version);
        if (manifestError is not null)
        {
            return new StagedExtensionPackage(null, manifestError);
        }

        return new StagedExtensionPackage(pluginDirectory, null);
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
        var manifestPath = Path.Combine(pluginDirectory, ExtensionStore.ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            return $"扩展包中缺少清单文件：{ExtensionStore.ManifestFileName}。";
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
}

internal sealed record StagedExtensionPackage(string? PluginDirectory, string? Error);
