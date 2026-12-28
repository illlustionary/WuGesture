using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

/// <summary>
/// 扩展商店与扩展页协调器测试共用的索引、发布列表、插件包与 HTTP 桩构造，
/// 避免两处测试各自维护同一套 GitHub Release 响应格式和清单/索引夹具。
/// </summary>
internal static class ExtensionStoreTestData
{
    public const string CatalogAssetUrl =
        "https://github.com/illlustionary/WuGesture-Extensions/releases/download/catalog/catalog.json";
    public const string DownloadUrl =
        "https://github.com/illlustionary/WuGesture-Extensions/releases/download/v1.0.0/test.extension.zip";

    public static string BuildReleasesJson(params string[] catalogAssetUrls)
    {
        var releases = catalogAssetUrls.Select(url => new Dictionary<string, object?>
        {
            ["draft"] = false,
            ["prerelease"] = false,
            ["assets"] = url.Length == 0
                ? Array.Empty<object>()
                : new object[]
                {
                    new Dictionary<string, object?>
                    {
                        ["name"] = ExtensionStore.CatalogAssetName,
                        ["browser_download_url"] = url
                    }
                }
        }).ToArray();
        return JsonSerializer.Serialize(releases);
    }

    public static string BuildCatalogJson(params object?[] plugins)
    {
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["schemaVersion"] = 1,
            ["plugins"] = plugins
        });
    }

    public static string BuildCatalogJson(
        string id,
        string? sha256,
        long size,
        object? keywords = null,
        string version = "1.0.0")
    {
        return BuildCatalogJson(
            BuildPlugin(id: id, version: version, keywords: keywords, sha256: sha256, size: size));
    }

    public static Dictionary<string, object?> BuildPlugin(
        string id = ExtensionTestEnvironment.DefaultExtensionId,
        string? name = "测试扩展",
        string? version = "1.0.0",
        string? author = "tester",
        string? description = "测试用扩展",
        string? license = "MIT",
        string? homepage = "",
        object? keywords = null,
        string? downloadUrl = DownloadUrl,
        string? sha256 = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
        long? size = 21321,
        string? minHostVersion = "1.18.0",
        int? apiVersion = 1)
    {
        var plugin = new Dictionary<string, object?>
        {
            ["id"] = id,
            ["name"] = name,
            ["version"] = version,
            ["author"] = author,
            ["description"] = description,
            ["license"] = license,
            ["homepage"] = homepage,
            ["downloadUrl"] = downloadUrl,
            ["sha256"] = sha256,
            ["size"] = size,
            ["minHostVersion"] = minHostVersion,
            ["apiVersion"] = apiVersion
        };
        if (keywords is not null)
        {
            plugin["keywords"] = keywords;
        }

        return plugin;
    }

    public static byte[] BuildZip(params (string Name, string Content)[] entries)
    {
        return BuildZip(entries
            .Select(entry => (entry.Name, Encoding.UTF8.GetBytes(entry.Content)))
            .ToArray());
    }

    public static byte[] BuildZip(params (string Name, byte[] Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = archive.CreateEntry(name);
                using var entryStream = entry.Open();
                entryStream.Write(content);
            }
        }

        return stream.ToArray();
    }

    public static (byte[] Zip, string Sha256) BuildPackage(params (string Name, string Content)[] entries)
    {
        var zip = BuildZip(entries);
        return (zip, Convert.ToHexString(SHA256.HashData(zip)).ToLowerInvariant());
    }

    public static HttpResponseMessage JsonResponse(string json, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        return new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    public static HttpResponseMessage BytesResponse(byte[] bytes)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(bytes)
        };
    }

    public static StubHttpMessageHandler CreateCatalogHandler(string catalogJson, Func<HttpResponseMessage>? download = null)
    {
        return new StubHttpMessageHandler(request =>
        {
            var uri = request.RequestUri?.ToString() ?? "";
            if (uri == ExtensionStore.CatalogReleaseApiUrl)
            {
                return JsonResponse(BuildReleasesJson(CatalogAssetUrl));
            }

            if (uri == CatalogAssetUrl)
            {
                return JsonResponse(catalogJson);
            }

            if (uri == DownloadUrl && download is not null)
            {
                return download();
            }

            throw new InvalidOperationException($"Unexpected request: {uri}");
        });
    }
}

internal sealed record RecordedRequest(string Method, string Uri, string Accept, string UserAgent);

internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> responder;
    private readonly List<RecordedRequest> requests = [];

    public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        this.responder = responder;
    }

    public IReadOnlyList<RecordedRequest> Requests
    {
        get
        {
            lock (requests)
            {
                return [.. requests];
            }
        }
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (requests)
        {
            requests.Add(new RecordedRequest(
                request.Method.Method,
                request.RequestUri?.ToString() ?? "",
                request.Headers.Accept.ToString(),
                request.Headers.UserAgent.ToString()));
        }

        return Task.FromResult(responder(request));
    }
}
