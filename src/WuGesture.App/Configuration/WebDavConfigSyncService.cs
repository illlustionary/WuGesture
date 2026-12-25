using System.Net;
using System.Net.Http.Headers;
using System.Text;
using WuGesture.App;

namespace WuGesture.App.Configuration;

internal sealed class WebDavConfigSyncService
{
    public async Task UploadAsync(string configPath, WebDavUiSettings settings, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(configPath))
        {
            throw new FileNotFoundException("本地配置文件不存在。", configPath);
        }

        var targetUri = BuildTargetUri(settings);
        using var client = CreateHttpClient(settings);
        await EnsureRemoteCollectionsAsync(client, targetUri, cancellationToken);

        await using var stream = File.OpenRead(configPath);
        using var content = new StreamContent(stream);
        content.Headers.ContentType = WebDavProtocolContract.JsonMediaType;

        using var request = new HttpRequestMessage(HttpMethod.Put, targetUri)
        {
            Content = content
        };
        using var response = await client.SendAsync(request, cancellationToken);
        EnsureSuccess(response, "备份到 WebDAV 失败");
    }

    public async Task<string> DownloadAsync(WebDavUiSettings settings, CancellationToken cancellationToken = default)
    {
        var targetUri = BuildTargetUri(settings);
        using var client = CreateHttpClient(settings);
        using var response = await client.GetAsync(targetUri, cancellationToken);
        EnsureSuccess(response, "从 WebDAV 恢复配置失败");
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    public async Task TestConnectionAsync(WebDavUiSettings settings, CancellationToken cancellationToken = default)
    {
        var targetUri = BuildTargetUri(settings);
        using var client = CreateHttpClient(settings);
        await EnsureRemoteCollectionsAsync(client, targetUri, cancellationToken);

        using var request = new HttpRequestMessage(WebDavProtocolContract.PropFindMethod, GetCollectionUri(targetUri));
        request.Headers.Add(WebDavProtocolContract.DepthHeaderName, WebDavProtocolContract.ZeroDepth);
        using var response = await client.SendAsync(request, cancellationToken);
        EnsureSuccess(response, "WebDAV 连接测试失败");
    }

    private static HttpClient CreateHttpClient(WebDavUiSettings settings)
    {
        var handler = new HttpClientHandler
        {
            PreAuthenticate = true
        };

        var client = new HttpClient(handler)
        {
            Timeout = WebDavProtocolContract.RequestTimeout
        };

        if (!string.IsNullOrWhiteSpace(settings.UserName) || !string.IsNullOrWhiteSpace(settings.Password))
        {
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.UserName}:{settings.Password}"));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(WebDavProtocolContract.BasicAuthenticationScheme, token);
        }

        return client;
    }

    private static Uri BuildTargetUri(WebDavUiSettings settings)
    {
        if (!Uri.TryCreate(settings.Address, UriKind.Absolute, out var baseUri) ||
            baseUri.Scheme is not (WebDavProtocolContract.HttpScheme or WebDavProtocolContract.HttpsScheme))
        {
            throw new InvalidOperationException("WebDAV 地址必须是有效的 http 或 https 地址。");
        }

        var remotePath = (settings.RemotePath ?? "").Trim().Replace('\\', '/').TrimStart('/');
        if (remotePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Any(segment => segment == ".."))
        {
            throw new InvalidOperationException("WebDAV 远程路径不能包含 ..");
        }

        if (string.IsNullOrWhiteSpace(remotePath))
        {
            remotePath = ConfigStorageContract.ConfigFileName;
        }
        else if (remotePath.EndsWith('/'))
        {
            remotePath += ConfigStorageContract.ConfigFileName;
        }
        else if (!remotePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            // Only an explicit .json path is treated as a file name. Directory names may contain dots
            // (for example "backup.v1"), which Path.HasExtension used to misclassify as files.
            remotePath += "/" + ConfigStorageContract.ConfigFileName;
        }

        var baseText = baseUri.ToString();
        if (!baseText.EndsWith('/'))
        {
            baseText += "/";
        }

        return new Uri(new Uri(baseText), remotePath);
    }

    private static async Task EnsureRemoteCollectionsAsync(HttpClient client, Uri targetUri, CancellationToken cancellationToken)
    {
        var segments = targetUri.Segments
            .Select(segment => Uri.UnescapeDataString(segment).Trim('/'))
            .Where(segment => !string.IsNullOrWhiteSpace(segment))
            .ToArray();

        if (segments.Length <= 1)
        {
            return;
        }

        var builder = new UriBuilder(targetUri)
        {
            Query = "",
            Fragment = ""
        };

        var path = "";
        for (var index = 0; index < segments.Length - 1; index++)
        {
            path += "/" + Uri.EscapeDataString(segments[index]);
            builder.Path = path + "/";

            using var request = new HttpRequestMessage(WebDavProtocolContract.MkColMethod, builder.Uri);
            using var response = await client.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode ||
                response.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.Conflict)
            {
                continue;
            }

            EnsureSuccess(response, "创建 WebDAV 远程目录失败");
        }
    }

    private static Uri GetCollectionUri(Uri targetUri)
    {
        var builder = new UriBuilder(targetUri)
        {
            Query = "",
            Fragment = ""
        };

        var path = builder.Path;
        var slashIndex = path.LastIndexOf('/');
        builder.Path = slashIndex < 0 ? "/" : path[..(slashIndex + 1)];
        return builder.Uri;
    }

    private static void EnsureSuccess(HttpResponseMessage response, string prefix)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        throw new InvalidOperationException($"{prefix}：{(int)response.StatusCode} {response.ReasonPhrase}");
    }
}
