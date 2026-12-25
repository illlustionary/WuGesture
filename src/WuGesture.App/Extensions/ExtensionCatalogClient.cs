using System.Text.Json;
using System.Text.RegularExpressions;

namespace WuGesture.App.Extensions;

/// <summary>
/// 插件索引客户端：请求插件仓库 Releases 列表，选中最新已发布且带 <c>catalog.json</c> 资产的版本，
/// 下载并解析索引。非法条目逐条跳过，保证单个坏条目不会让整个商店不可用。
/// </summary>
internal sealed class ExtensionCatalogClient
{
    private const int SupportedCatalogSchemaVersion = 1;
    private const long MaxCatalogBytes = 512L * 1024;
    private const long MaxReleaseListBytes = 4L * 1024 * 1024;
    private const int MaxKeywords = 8;
    private const string GitHubHost = "github.com";
    private const string GitHubAcceptHeader = "application/vnd.github+json";

    private static readonly Regex IdPattern = new(@"\A[a-z0-9][a-z0-9.-]{1,63}\z", RegexOptions.CultureInvariant);
    private static readonly Regex Sha256Pattern = new(@"\A[0-9a-fA-F]{64}\z", RegexOptions.CultureInvariant);

    private readonly HttpClient httpClient;
    private readonly ExtensionLogHandler log;

    internal ExtensionCatalogClient(HttpClient httpClient, ExtensionLogHandler log)
    {
        this.httpClient = httpClient;
        this.log = log;
    }

    /// <summary>
    /// 拉取插件索引：读取 Releases 列表，选中最新已发布且带 <c>catalog.json</c> 资产的 release，
    /// 下载并解析索引。所有业务失败都以中文错误返回（取消按常规传播）。
    /// </summary>
    internal async Task<ExtensionCatalogFetchResult> FetchCatalogAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var releasesRequest = new HttpRequestMessage(HttpMethod.Get, ExtensionStore.CatalogReleaseApiUrl);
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

    private ExtensionCatalogFetchResult FailCatalogFetch(string error, Exception? exception)
    {
        log(AppLogLevel.Warning, "extension-catalog-fetch-failed", error, exception);
        return new ExtensionCatalogFetchResult(Array.Empty<ExtensionCatalogEntry>(), error);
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
                if (downloadUrl.Length > 0 && string.Equals(name, ExtensionStore.CatalogAssetName, StringComparison.OrdinalIgnoreCase))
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

    private sealed record CatalogParseOutcome(IReadOnlyList<ExtensionCatalogEntry> Entries, string? Error);
}
