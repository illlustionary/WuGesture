using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WuGesture.App;
using WuGesture.App.Extensions;
using static WuGesture.App.Tests.Extensions.ExtensionStoreTestData;

namespace WuGesture.App.Tests.Extensions;

public sealed partial class ExtensionStoreTests : IDisposable
{
    [Fact]
    public async Task FetchCatalogAsync_SelectsNewestPublishedReleaseWithCatalogAsset()
    {
        const string selectedCatalogUrl =
            "https://github.com/illlustionary/WuGesture-Extensions/releases/download/v1.7.0/Catalog.JSON";
        const string releasesJson = """
            [
              { "tag_name": "v2.0.0", "draft": true, "prerelease": false,
                "assets": [ { "name": "catalog.json", "browser_download_url": "https://github.com/illlustionary/WuGesture-Extensions/releases/download/v2.0.0/catalog.json" } ] },
              { "tag_name": "v1.9.0", "draft": false, "prerelease": true,
                "assets": [ { "name": "catalog.json", "browser_download_url": "https://github.com/illlustionary/WuGesture-Extensions/releases/download/v1.9.0/catalog.json" } ] },
              { "tag_name": "v1.8.0", "draft": false, "prerelease": false,
                "assets": [ { "name": "WuGesture-v1.8.0.zip", "browser_download_url": "https://github.com/illlustionary/WuGesture-Extensions/releases/download/v1.8.0/WuGesture-v1.8.0.zip" } ] },
              { "tag_name": "v1.7.0", "draft": false, "prerelease": false,
                "assets": [
                  { "name": "notes.md", "browser_download_url": "https://github.com/illlustionary/WuGesture-Extensions/releases/download/v1.7.0/notes.md" },
                  { "name": "Catalog.JSON", "browser_download_url": "https://github.com/illlustionary/WuGesture-Extensions/releases/download/v1.7.0/Catalog.JSON" }
                ] },
              { "tag_name": "v1.6.0", "draft": false, "prerelease": false,
                "assets": [ { "name": "catalog.json", "browser_download_url": "https://github.com/illlustionary/WuGesture-Extensions/releases/download/v1.6.0/catalog.json" } ] }
            ]
            """;
        var catalogJson = BuildCatalogJson(BuildPlugin(name: "最新索引"));
        var handler = new StubHttpMessageHandler(request =>
        {
            var uri = request.RequestUri?.ToString() ?? "";
            if (uri == ExtensionStore.CatalogReleaseApiUrl)
            {
                return JsonResponse(releasesJson);
            }

            if (uri == selectedCatalogUrl)
            {
                return JsonResponse(catalogJson);
            }

            throw new InvalidOperationException($"Unexpected request: {uri}");
        });
        var store = CreateStore(handler);

        var result = await store.FetchCatalogAsync();

        Assert.Null(result.Error);
        var entry = Assert.Single(result.Entries);
        Assert.Equal("最新索引", entry.Name);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(ExtensionStore.CatalogReleaseApiUrl, handler.Requests[0].Uri);
        Assert.Equal("application/vnd.github+json", handler.Requests[0].Accept);
        Assert.StartsWith("WuGesture/", handler.Requests[0].UserAgent);
        Assert.Equal(selectedCatalogUrl, handler.Requests[1].Uri);
    }

    [Fact]
    public async Task FetchCatalogAsync_SkipsDraftPrereleaseAndReleasesWithoutCatalogAsset()
    {
        const string releasesJson = """
            [
              { "draft": true, "prerelease": false,
                "assets": [ { "name": "catalog.json", "browser_download_url": "https://github.com/illlustionary/WuGesture-Extensions/releases/download/draft/catalog.json" } ] },
              { "draft": false, "prerelease": true,
                "assets": [ { "name": "catalog.json", "browser_download_url": "https://github.com/illlustionary/WuGesture-Extensions/releases/download/pre/catalog.json" } ] },
              { "draft": false, "prerelease": false,
                "assets": [ { "name": "other.zip", "browser_download_url": "https://github.com/illlustionary/WuGesture-Extensions/releases/download/v1/other.zip" } ] },
              { "draft": false, "prerelease": false,
                "assets": [ { "name": "catalog.json", "browser_download_url": "" } ] },
              { "draft": false, "prerelease": false, "assets": [] }
            ]
            """;
        var handler = new StubHttpMessageHandler(_ => JsonResponse(releasesJson));
        var store = CreateStore(handler);

        var result = await store.FetchCatalogAsync();

        Assert.Equal("插件仓库暂未发布可用的插件索引（catalog.json）。", result.Error);
        Assert.Empty(result.Entries);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task FetchCatalogAsync_ReleasesStatusFailure_ReturnsHttpError()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        var store = CreateStore(handler);

        var result = await store.FetchCatalogAsync();

        Assert.Equal("无法获取插件索引（HTTP 403）。", result.Error);
        Assert.Empty(result.Entries);
    }

    [Fact]
    public async Task FetchCatalogAsync_CatalogStatusFailure_ReturnsHttpError()
    {
        var handler = new StubHttpMessageHandler(request =>
            (request.RequestUri?.ToString() ?? "") == ExtensionStore.CatalogReleaseApiUrl
                ? JsonResponse(BuildReleasesJson(CatalogAssetUrl))
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        var store = CreateStore(handler);

        var result = await store.FetchCatalogAsync();

        Assert.Equal("无法获取插件索引（HTTP 404）。", result.Error);
        Assert.Empty(result.Entries);
    }

    [Fact]
    public async Task FetchCatalogAsync_InvalidReleasesJson_ReturnsWrappedErrorAndLogsWarning()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse("not a json"));
        var log = new LogRecorder();
        var store = CreateStore(handler, log: log.Record);

        var result = await store.FetchCatalogAsync();

        Assert.NotNull(result.Error);
        Assert.StartsWith("无法获取插件索引：", result.Error);
        Assert.Empty(result.Entries);
        Assert.Contains(
            log.Entries,
            entry => entry.Level == AppLogLevel.Warning && entry.EventName == "extension-catalog-fetch-failed");
    }

    [Fact]
    public async Task FetchCatalogAsync_NormalizesEntriesAndSkipsInvalidOnes()
    {
        var full = BuildPlugin(
            name: "任务栏控制",
            keywords: new object?[] { " Win10 ", "win10", "", "隐藏任务栏", 42, null, "a", "b", "c", "d", "e", "f", "g" });
        var duplicate = BuildPlugin(id: ExtensionId, name: "重复条目应被忽略");
        var minimal = BuildPlugin(id: "minimal.extension");
        minimal.Remove("author");
        minimal.Remove("description");
        minimal.Remove("license");
        minimal.Remove("homepage");
        minimal.Remove("minHostVersion");
        minimal.Remove("apiVersion");
        minimal.Remove("size");
        var nonArrayKeywords = BuildPlugin(id: "nonarray.extension", keywords: "Win10");
        var mixedKeywords = BuildPlugin(id: "mixed-keywords.extension", keywords: new object?[] { "ok", 7, "OK", "next" });
        var missingDownload = BuildPlugin(id: "missing.download");
        missingDownload.Remove("downloadUrl");

        var plugins = new List<object?>
        {
            full,
            duplicate,
            minimal,
            nonArrayKeywords,
            mixedKeywords,
            BuildPlugin(id: "UpperCase.Extension"),
            BuildPlugin(id: "a"),
            BuildPlugin(id: ".leading"),
            BuildPlugin(name: ""),
            BuildPlugin(version: "   "),
            BuildPlugin(downloadUrl: "http://github.com/illlustionary/WuGesture-Extensions/releases/download/v1/test.zip"),
            BuildPlugin(downloadUrl: "https://example.com/illlustionary/test.zip"),
            BuildPlugin(downloadUrl: "https://github.com.evil.example/illlustionary/test.zip"),
            BuildPlugin(sha256: new string('a', 63)),
            BuildPlugin(sha256: new string('g', 64)),
            missingDownload,
            "not-an-object"
        };
        var handler = CreateCatalogHandler(BuildCatalogJson([.. plugins]));
        var store = CreateStore(handler);

        var result = await store.FetchCatalogAsync();

        Assert.Null(result.Error);
        Assert.Equal(
            [ExtensionId, "minimal.extension", "nonarray.extension", "mixed-keywords.extension"],
            result.Entries.Select(entry => entry.Id));

        var first = result.Entries[0];
        Assert.Equal("任务栏控制", first.Name);
        Assert.Equal("1.0.0", first.Version);
        Assert.Equal("tester", first.Author);
        Assert.Equal("测试用扩展", first.Description);
        Assert.Equal("MIT", first.License);
        Assert.Equal("", first.Homepage);
        Assert.Equal(["Win10", "隐藏任务栏", "a", "b", "c", "d", "e", "f"], first.Keywords);
        Assert.Equal(DownloadUrl, first.DownloadUrl);
        Assert.Equal("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", first.Sha256);
        Assert.Equal(21321L, first.Size);
        Assert.Equal("1.18.0", first.MinHostVersion);
        Assert.Equal(1, first.ApiVersion);

        var minimalEntry = result.Entries[1];
        Assert.Equal("测试扩展", minimalEntry.Name);
        Assert.Equal("", minimalEntry.Author);
        Assert.Equal("", minimalEntry.Description);
        Assert.Equal("", minimalEntry.License);
        Assert.Equal("", minimalEntry.Homepage);
        Assert.Equal("", minimalEntry.MinHostVersion);
        Assert.Empty(minimalEntry.Keywords);
        Assert.Equal(0L, minimalEntry.Size);
        Assert.Equal(0, minimalEntry.ApiVersion);

        Assert.Empty(result.Entries[2].Keywords);
        Assert.Equal(["ok", "next"], result.Entries[3].Keywords);
    }

    [Theory]
    [InlineData("""{ "schemaVersion": 2, "plugins": [] }""", "不支持的插件索引版本：2")]
    [InlineData("""{ "schemaVersion": 0, "plugins": [] }""", "不支持的插件索引版本：0")]
    [InlineData("""{ "schemaVersion": "1", "plugins": [] }""", "不支持的插件索引版本")]
    [InlineData("""{ "plugins": [] }""", "不支持的插件索引版本")]
    [InlineData("""{ "schemaVersion": 1 }""", "plugins")]
    [InlineData("[]", "根节点")]
    public async Task FetchCatalogAsync_InvalidCatalogShape_ReturnsError(string catalogJson, string expectedFragment)
    {
        var handler = CreateCatalogHandler(catalogJson);
        var store = CreateStore(handler);

        var result = await store.FetchCatalogAsync();

        Assert.NotNull(result.Error);
        Assert.Contains(expectedFragment, result.Error);
        Assert.Empty(result.Entries);
    }

    [Fact]
    public async Task FetchCatalogAsync_CatalogExceedsSizeLimit_ReturnsError()
    {
        var handler = CreateCatalogHandler(new string(' ', (512 * 1024) + 1));
        var store = CreateStore(handler);

        var result = await store.FetchCatalogAsync();

        Assert.Equal("插件索引超过大小上限。", result.Error);
        Assert.Empty(result.Entries);
    }

    [Fact]
    public async Task FetchCatalogAsync_Cancelled_ThrowsOperationCanceledException()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("取消后不应发起请求"));
        var store = CreateStore(handler);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.FetchCatalogAsync(cancellation.Token));
    }

}
