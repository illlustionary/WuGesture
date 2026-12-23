using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WuGesture.App;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

/// <summary>
/// 插件商店的索引拉取与安装测试。全部通过注入的 <see cref="HttpMessageHandler"/> 返回内存响应，
/// 不访问真实网络；扩展目录与临时目录都创建在临时路径下。
/// </summary>
[Collection("Extensions")]
public sealed class ExtensionStoreTests : IDisposable
{
    private const string ExtensionId = "test.extension";
    private const string CatalogAssetUrl =
        "https://github.com/illlustionary/WuGesture-Extensions/releases/download/catalog/catalog.json";
    private const string DownloadUrl =
        "https://github.com/illlustionary/WuGesture-Extensions/releases/download/v1.0.0/test.extension.zip";

    private readonly TemporaryDirectory temp = new("WuGesture.ExtensionStoreTests");

    public void Dispose()
    {
        temp.Dispose();
    }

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

    [Fact]
    public async Task InstallAsync_ValidPackage_InstallsFilesIntoExtensionDirectory()
    {
        var manifestJson = DefaultManifest();
        var package = BuildPackage(
            ($"{ExtensionId}/", ""),
            ($"{ExtensionId}/extension.json", manifestJson),
            ($"{ExtensionId}/{ExtensionTestEnvironment.PluginAssemblyFileName}", "placeholder-dll"),
            ($"{ExtensionId}/libs/extra.txt", "extra"));
        var catalogJson = BuildCatalogJson(BuildPlugin(sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var log = new LogRecorder();
        var store = CreateStore(handler, new Version(1, 18, 0), log.Record);

        var result = await store.InstallAsync(" TEST.EXTENSION ");

        Assert.True(result.Success);
        Assert.Null(result.Error);
        var targetDirectory = Path.Combine(temp.Path, "extensions", ExtensionId);
        Assert.True(Directory.Exists(targetDirectory));
        Assert.Equal(manifestJson, File.ReadAllText(Path.Combine(targetDirectory, "extension.json")));
        Assert.Equal(
            "placeholder-dll",
            File.ReadAllText(Path.Combine(targetDirectory, ExtensionTestEnvironment.PluginAssemblyFileName)));
        Assert.Equal("extra", File.ReadAllText(Path.Combine(targetDirectory, "libs", "extra.txt")));
        Assert.Equal(3, handler.Requests.Count);
        Assert.Contains(
            log.Entries,
            entry => entry.Level == AppLogLevel.Information && entry.EventName == "extension-install-succeeded");
    }

    [Fact]
    public async Task InstallAsync_RootLevelPackage_InstallsSuccessfully()
    {
        var manifestJson = DefaultManifest();
        var package = BuildPackage(
            ("extension.json", manifestJson),
            (ExtensionTestEnvironment.PluginAssemblyFileName, "placeholder-dll"));
        var catalogJson = BuildCatalogJson(BuildPlugin(sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));

        var result = await store.InstallAsync(ExtensionId);

        Assert.True(result.Success);
        Assert.Null(result.Error);
        var targetDirectory = Path.Combine(temp.Path, "extensions", ExtensionId);
        Assert.Equal(manifestJson, File.ReadAllText(Path.Combine(targetDirectory, "extension.json")));
        Assert.True(File.Exists(Path.Combine(targetDirectory, ExtensionTestEnvironment.PluginAssemblyFileName)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task InstallAsync_MissingExtensionId_ReturnsErrorWithoutNetwork(string extensionId)
    {
        var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("不应发起请求"));
        var store = CreateStore(handler);

        var result = await store.InstallAsync(extensionId);

        Assert.False(result.Success);
        Assert.Equal("缺少扩展标识（extensionId）。", result.Error);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task InstallAsync_CatalogFailure_ReturnsCatalogError()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var store = CreateStore(handler);

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("无法获取插件索引（HTTP 500）。", result.Error);
    }

    [Fact]
    public async Task InstallAsync_UnknownExtension_ReturnsNotFoundError()
    {
        var catalogJson = BuildCatalogJson(BuildPlugin(id: "other.extension"));
        var handler = CreateCatalogHandler(catalogJson);
        var store = CreateStore(handler);

        var result = await store.InstallAsync("missing.extension");

        Assert.False(result.Success);
        Assert.Equal("索引中未找到扩展：missing.extension", result.Error);
        Assert.DoesNotContain(handler.Requests, request => request.Uri == DownloadUrl);
    }

    [Fact]
    public async Task InstallAsync_AlreadyInstalled_ReturnsErrorWithoutDownloading()
    {
        var installedDirectory = Path.Combine(temp.Path, "extensions", ExtensionId);
        Directory.CreateDirectory(installedDirectory);
        var package = BuildPackage(($"{ExtensionId}/extension.json", DefaultManifest()));
        var catalogJson = BuildCatalogJson(BuildPlugin(sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("扩展已安装，请先卸载后再安装。", result.Error);
        Assert.Equal(2, handler.Requests.Count);
        Assert.False(File.Exists(Path.Combine(installedDirectory, "extension.json")));
    }

    [Fact]
    public async Task InstallAsync_Sha256Mismatch_FailsWithoutCreatingTargetOrLeavingTempDirectories()
    {
        var package = BuildPackage(($"{ExtensionId}/extension.json", DefaultManifest()));
        var catalogJson = BuildCatalogJson(BuildPlugin(sha256: new string('0', 64), size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));
        var before = SnapshotInstallRoot();

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("扩展包完整性校验失败（SHA256 不匹配）。", result.Error);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "extensions", ExtensionId)));
        AssertNoNewInstallDirectories(before);
    }

    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("..\\evil.txt")]
    [InlineData("/absolute.txt")]
    [InlineData("C:/evil.txt")]
    [InlineData("test.extension/../evil.txt")]
    [InlineData("test.extension/lib/bad:name.txt")]
    public async Task InstallAsync_UnsafeEntryPath_Fails(string unsafeName)
    {
        var package = BuildPackage(
            (unsafeName, "evil"),
            ($"{ExtensionId}/extension.json", DefaultManifest()));
        var catalogJson = BuildCatalogJson(BuildPlugin(sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));
        var before = SnapshotInstallRoot();

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal($"扩展包中包含不安全的路径：{unsafeName}", result.Error);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "extensions", ExtensionId)));
        Assert.False(File.Exists(Path.Combine(temp.Path, "extensions", "evil.txt")));
        AssertNoNewInstallDirectories(before);
    }

    [Fact]
    public async Task InstallAsync_PackageRootedAtDifferentFolder_FailsWithStructureError()
    {
        var package = BuildPackage(
            ("other.extension/extension.json", DefaultManifest()),
            ("other.extension/readme.txt", "x"));
        var catalogJson = BuildCatalogJson(BuildPlugin(sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("扩展包目录结构无效（应以扩展标识文件夹为根）。", result.Error);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "extensions", ExtensionId)));
    }

    [Fact]
    public async Task InstallAsync_MixedRootAndPrefixedEntries_FailsWithStructureError()
    {
        var package = BuildPackage(
            ("extension.json", DefaultManifest()),
            ($"{ExtensionId}/extra.txt", "x"));
        var catalogJson = BuildCatalogJson(BuildPlugin(sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("扩展包目录结构无效（应以扩展标识文件夹为根）。", result.Error);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "extensions", ExtensionId)));
    }

    [Fact]
    public async Task InstallAsync_MixedPrefixedAndRootEntries_FailsWithStructureError()
    {
        var package = BuildPackage(
            ($"{ExtensionId}/extension.json", DefaultManifest()),
            ("extra.txt", "x"));
        var catalogJson = BuildCatalogJson(BuildPlugin(sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("扩展包目录结构无效（应以扩展标识文件夹为根）。", result.Error);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "extensions", ExtensionId)));
    }

    [Fact]
    public async Task InstallAsync_PackageWithoutManifest_Fails()
    {
        var package = BuildPackage(($"{ExtensionId}/readme.txt", "x"));
        var catalogJson = BuildCatalogJson(BuildPlugin(sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Contains("extension.json", result.Error);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "extensions", ExtensionId)));
    }

    [Fact]
    public async Task InstallAsync_ManifestIdMismatch_FailsManifestValidation()
    {
        var manifestJson = ExtensionTestEnvironment.BuildManifest(id: "other.extension", minHostVersion: "1.18.0");
        var package = BuildPackage(
            ($"{ExtensionId}/extension.json", manifestJson),
            ($"{ExtensionId}/{ExtensionTestEnvironment.PluginAssemblyFileName}", "placeholder-dll"));
        var catalogJson = BuildCatalogJson(BuildPlugin(sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.StartsWith("扩展清单无效：", result.Error);
        Assert.Contains("不一致", result.Error);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "extensions", ExtensionId)));
    }

    [Fact]
    public async Task InstallAsync_ManifestVersionMismatch_FailsManifestValidation()
    {
        var manifestJson = ExtensionTestEnvironment.BuildManifest(
            id: ExtensionId,
            version: "2.0.0",
            minHostVersion: "1.18.0");
        var package = BuildPackage(
            ($"{ExtensionId}/extension.json", manifestJson),
            ($"{ExtensionId}/{ExtensionTestEnvironment.PluginAssemblyFileName}", "placeholder-dll"));
        var catalogJson = BuildCatalogJson(BuildPlugin(version: "1.0.0", sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));
        var before = SnapshotInstallRoot();

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("扩展清单无效：扩展版本 \"2.0.0\" 与索引中的版本 \"1.0.0\" 不一致。", result.Error);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "extensions", ExtensionId)));
        AssertNoNewInstallDirectories(before);
    }

    [Fact]
    public async Task InstallAsync_HostTooOld_FailsManifestValidation()
    {
        var manifestJson = ExtensionTestEnvironment.BuildManifest(id: ExtensionId, minHostVersion: "1.19.0");
        var package = BuildPackage(
            ($"{ExtensionId}/extension.json", manifestJson),
            ($"{ExtensionId}/{ExtensionTestEnvironment.PluginAssemblyFileName}", "placeholder-dll"));
        var catalogJson = BuildCatalogJson(BuildPlugin(sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.StartsWith("扩展清单无效：", result.Error);
        Assert.Contains("1.19.0", result.Error);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "extensions", ExtensionId)));
    }

    [Fact]
    public async Task InstallAsync_MissingEntryAssembly_Fails()
    {
        var package = BuildPackage(($"{ExtensionId}/extension.json", DefaultManifest()));
        var catalogJson = BuildCatalogJson(BuildPlugin(sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal(
            $"扩展包中缺少入口文件：{ExtensionTestEnvironment.PluginAssemblyFileName}。",
            result.Error);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "extensions", ExtensionId)));
    }

    [Fact]
    public async Task InstallAsync_PackageStreamExceedsSizeLimit_Fails()
    {
        var catalogJson = BuildCatalogJson(BuildPlugin());
        var handler = CreateCatalogHandler(
            catalogJson,
            () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new OversizedContent() });
        var store = CreateStore(handler, new Version(1, 18, 0));
        var before = SnapshotInstallRoot();

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("扩展包超过大小上限。", result.Error);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "extensions", ExtensionId)));
        AssertNoNewInstallDirectories(before);
    }

    [Fact]
    public async Task InstallAsync_CorruptPackage_ReturnsWrappedError()
    {
        var payload = Encoding.UTF8.GetBytes("not a zip archive");
        var sha256 = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
        var catalogJson = BuildCatalogJson(BuildPlugin(sha256: sha256, size: payload.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(payload));
        var store = CreateStore(handler, new Version(1, 18, 0));
        var before = SnapshotInstallRoot();

        var result = await store.InstallAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.StartsWith("安装扩展失败：", result.Error);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "extensions", ExtensionId)));
        AssertNoNewInstallDirectories(before);
    }

    [Fact]
    public async Task UpdateAsync_NewerVersion_ReplacesFilesAndKeepsNoBackupInsideExtensions()
    {
        var targetDirectory = WriteInstalledExtension("1.0.0", extraFile: "old.txt", extraContent: "old");
        var backupRoot = Path.Combine(temp.Path, "extension-backups");
        var staleBackup = Path.Combine(backupRoot, $"{ExtensionId}-stale");
        Directory.CreateDirectory(staleBackup);
        File.WriteAllText(Path.Combine(staleBackup, "stale.txt"), "stale");

        var newManifest = ExtensionTestEnvironment.BuildManifest(
            id: ExtensionId,
            name: "测试扩展",
            version: "2.0.0",
            minHostVersion: "1.18.0");
        var package = BuildPackage(
            ($"{ExtensionId}/", ""),
            ($"{ExtensionId}/extension.json", newManifest),
            ($"{ExtensionId}/{ExtensionTestEnvironment.PluginAssemblyFileName}", "new-dll"),
            ($"{ExtensionId}/new.txt", "new"));
        var catalogJson = BuildCatalogJson(
            BuildPlugin(version: "2.0.0", sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var log = new LogRecorder();
        var store = CreateStore(handler, new Version(1, 18, 0), log.Record);
        var before = SnapshotInstallRoot();

        var result = await store.UpdateAsync(" TEST.EXTENSION ");

        Assert.True(result.Success);
        Assert.Null(result.Error);
        Assert.Equal(newManifest, File.ReadAllText(Path.Combine(targetDirectory, "extension.json")));
        Assert.Equal(
            "new-dll",
            File.ReadAllText(Path.Combine(targetDirectory, ExtensionTestEnvironment.PluginAssemblyFileName)));
        Assert.Equal("new", File.ReadAllText(Path.Combine(targetDirectory, "new.txt")));
        Assert.False(File.Exists(Path.Combine(targetDirectory, "old.txt")));
        Assert.Equal([targetDirectory], Directory.GetDirectories(Path.Combine(temp.Path, "extensions")));
        Assert.False(Directory.Exists(staleBackup));
        Assert.Empty(Directory.GetDirectories(backupRoot));
        AssertNoNewInstallDirectories(before);
        Assert.Equal(3, handler.Requests.Count);
        Assert.Contains(
            log.Entries,
            entry => entry.Level == AppLogLevel.Information && entry.EventName == "extension-update-succeeded");
    }

    [Fact]
    public async Task UpdateAsync_MissingExtensionId_ReturnsErrorWithoutNetwork()
    {
        var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("不应发起请求"));
        var store = CreateStore(handler);

        var result = await store.UpdateAsync("   ");

        Assert.False(result.Success);
        Assert.Equal("缺少扩展标识（extensionId）。", result.Error);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task UpdateAsync_CatalogFailure_ReturnsCatalogError()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var store = CreateStore(handler);

        var result = await store.UpdateAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("无法获取插件索引（HTTP 500）。", result.Error);
    }

    [Fact]
    public async Task UpdateAsync_UnknownExtension_ReturnsNotFoundErrorWithoutDownloading()
    {
        var catalogJson = BuildCatalogJson(BuildPlugin(id: "other.extension", version: "2.0.0"));
        var handler = CreateCatalogHandler(catalogJson);
        var store = CreateStore(handler);

        var result = await store.UpdateAsync("missing.extension");

        Assert.False(result.Success);
        Assert.Equal("索引中未找到扩展：missing.extension", result.Error);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task UpdateAsync_NotInstalled_ReturnsErrorWithoutDownloading()
    {
        var package = BuildPackage(($"{ExtensionId}/extension.json", DefaultManifest(version: "2.0.0")));
        var catalogJson = BuildCatalogJson(
            BuildPlugin(version: "2.0.0", sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));

        var result = await store.UpdateAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("扩展未安装，无法更新。", result.Error);
        Assert.Equal(2, handler.Requests.Count);
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "extensions", ExtensionId)));
    }

    [Theory]
    [InlineData("2.0.0", "2.0.0")]
    [InlineData("2.0.0", "1.9.9")]
    [InlineData("1.0.0.0", "1.0.0")]
    public async Task UpdateAsync_NotNewerVersion_RejectsWithoutDownloading(string installedVersion, string catalogVersion)
    {
        var targetDirectory = WriteInstalledExtension(installedVersion, extraFile: "old.txt", extraContent: "old");
        var oldManifest = File.ReadAllText(Path.Combine(targetDirectory, "extension.json"));
        var catalogJson = BuildCatalogJson(BuildPlugin(version: catalogVersion));
        var handler = CreateCatalogHandler(catalogJson);
        var store = CreateStore(handler);

        var result = await store.UpdateAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("当前已是最新版本，无需更新。", result.Error);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(oldManifest, File.ReadAllText(Path.Combine(targetDirectory, "extension.json")));
        Assert.True(File.Exists(Path.Combine(targetDirectory, "old.txt")));
    }

    [Theory]
    [InlineData("not-a-version")]
    [InlineData("1.0.0-beta.1")]
    [InlineData("")]
    public async Task UpdateAsync_InvalidInstalledVersion_ReturnsVersionCompareError(string installedVersion)
    {
        WriteInstalledExtension(installedVersion);
        var catalogJson = BuildCatalogJson(BuildPlugin(version: "2.0.0"));
        var handler = CreateCatalogHandler(catalogJson);
        var store = CreateStore(handler);

        var result = await store.UpdateAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal($"无法比较扩展版本：已安装版本 \"{installedVersion}\" 格式无效。", result.Error);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task UpdateAsync_InvalidCatalogVersion_ReturnsVersionCompareError()
    {
        WriteInstalledExtension("1.0.0");
        var catalogJson = BuildCatalogJson(BuildPlugin(version: "bad-version"));
        var handler = CreateCatalogHandler(catalogJson);
        var store = CreateStore(handler);

        var result = await store.UpdateAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("无法比较扩展版本：索引版本 \"bad-version\" 格式无效。", result.Error);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task UpdateAsync_InstalledManifestMissingOrInvalid_ReturnsReadError()
    {
        var directory = Path.Combine(temp.Path, "extensions", ExtensionId);
        Directory.CreateDirectory(directory);
        var catalogJson = BuildCatalogJson(BuildPlugin(version: "2.0.0"));
        var store = CreateStore(CreateCatalogHandler(catalogJson));

        var missingResult = await store.UpdateAsync(ExtensionId);

        Assert.False(missingResult.Success);
        Assert.Contains("无法比较扩展版本：", missingResult.Error);
        Assert.Contains("extension.json", missingResult.Error);

        File.WriteAllText(Path.Combine(directory, "extension.json"), "{ broken json");
        var storeForInvalidJson = CreateStore(CreateCatalogHandler(catalogJson));

        var invalidResult = await storeForInvalidJson.UpdateAsync(ExtensionId);

        Assert.False(invalidResult.Success);
        Assert.Contains("无法比较扩展版本：", invalidResult.Error);
        Assert.Contains("扩展清单", invalidResult.Error);
    }

    [Fact]
    public async Task UpdateAsync_ChecksumMismatch_KeepsInstalledExtensionAndCreatesNoBackup()
    {
        var targetDirectory = WriteInstalledExtension("1.0.0", extraFile: "old.txt", extraContent: "old");
        var oldManifest = File.ReadAllText(Path.Combine(targetDirectory, "extension.json"));
        var package = BuildPackageFor(ExtensionId, "2.0.0");
        var catalogJson = BuildCatalogJson(
            BuildPlugin(version: "2.0.0", sha256: new string('0', 64), size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));
        var before = SnapshotInstallRoot();

        var result = await store.UpdateAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("扩展包完整性校验失败（SHA256 不匹配）。", result.Error);
        Assert.Equal(oldManifest, File.ReadAllText(Path.Combine(targetDirectory, "extension.json")));
        Assert.True(File.Exists(Path.Combine(targetDirectory, "old.txt")));
        Assert.Equal([targetDirectory], Directory.GetDirectories(Path.Combine(temp.Path, "extensions")));
        var backupRoot = Path.Combine(temp.Path, "extension-backups");
        Assert.True(!Directory.Exists(backupRoot) || Directory.GetDirectories(backupRoot).Length == 0);
        AssertNoNewInstallDirectories(before);
    }

    [Fact]
    public async Task UpdateAsync_ManifestVersionMismatch_KeepsInstalledExtension()
    {
        var targetDirectory = WriteInstalledExtension("1.0.0", extraFile: "old.txt", extraContent: "old");
        var package = BuildPackageFor(ExtensionId, "1.5.0");
        var catalogJson = BuildCatalogJson(
            BuildPlugin(version: "2.0.0", sha256: package.Sha256, size: package.Zip.Length));
        var handler = CreateCatalogHandler(catalogJson, () => BytesResponse(package.Zip));
        var store = CreateStore(handler, new Version(1, 18, 0));

        var result = await store.UpdateAsync(ExtensionId);

        Assert.False(result.Success);
        Assert.Equal("扩展清单无效：扩展版本 \"1.5.0\" 与索引中的版本 \"2.0.0\" 不一致。", result.Error);
        Assert.True(File.Exists(Path.Combine(targetDirectory, "old.txt")));
        Assert.Equal("1.0.0", ReadInstalledVersionText(targetDirectory));
    }

    private string WriteInstalledExtension(string version, string? extraFile = null, string? extraContent = null)
    {
        var directory = Path.Combine(temp.Path, "extensions", ExtensionId);
        Directory.CreateDirectory(directory);
        File.WriteAllText(
            Path.Combine(directory, "extension.json"),
            ExtensionTestEnvironment.BuildManifest(
                id: ExtensionId,
                name: "测试扩展",
                version: version,
                minHostVersion: "1.18.0"));
        if (extraFile is not null)
        {
            File.WriteAllText(Path.Combine(directory, extraFile), extraContent ?? "");
        }

        return directory;
    }

    private static string ReadInstalledVersionText(string extensionDirectory)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(extensionDirectory, "extension.json")));
        return document.RootElement.GetProperty("version").GetString() ?? "";
    }

    private static (byte[] Zip, string Sha256) BuildPackageFor(string id, string version)
    {
        var manifest = ExtensionTestEnvironment.BuildManifest(
            id: id,
            name: "测试扩展",
            version: version,
            minHostVersion: "1.18.0");
        return BuildPackage(
            ($"{id}/extension.json", manifest),
            ($"{id}/{ExtensionTestEnvironment.PluginAssemblyFileName}", "placeholder-dll"));
    }

    private static string DefaultManifest(string version = "1.0.0")
    {
        return ExtensionTestEnvironment.BuildManifest(
            id: ExtensionId,
            name: "测试扩展",
            version: version,
            minHostVersion: "1.18.0");
    }

    private static string BuildReleasesJson(params string[] catalogAssetUrls)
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

    private static string BuildCatalogJson(params object?[] plugins)
    {
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["schemaVersion"] = 1,
            ["plugins"] = plugins
        });
    }

    private static Dictionary<string, object?> BuildPlugin(
        string id = ExtensionId,
        string? name = "测试扩展",
        string? version = "1.0.0",
        string? author = "tester",
        string? description = "测试用扩展",
        string? license = "MIT",
        string? homepage = "",
        object? keywords = null,
        string? downloadUrl = DownloadUrl,
        string? sha256 = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
        int? size = 21321,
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

    private static byte[] BuildZip(params (string Name, string Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = archive.CreateEntry(name);
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                writer.Write(content);
            }
        }

        return stream.ToArray();
    }

    private static (byte[] Zip, string Sha256) BuildPackage(params (string Name, string Content)[] entries)
    {
        var zip = BuildZip(entries);
        return (zip, Convert.ToHexString(SHA256.HashData(zip)).ToLowerInvariant());
    }

    private static HttpResponseMessage JsonResponse(string json, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        return new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    private static HttpResponseMessage BytesResponse(byte[] bytes)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(bytes)
        };
    }

    private static StubHttpMessageHandler CreateCatalogHandler(string catalogJson, Func<HttpResponseMessage>? download = null)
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

    private ExtensionStore CreateStore(
        StubHttpMessageHandler handler,
        Version? hostVersion = null,
        ExtensionLogHandler? log = null)
    {
        return new ExtensionStore(
            Path.Combine(temp.Path, "extensions"),
            hostVersion ?? new Version(0, 0, 0),
            handler,
            log);
    }

    private static string[] SnapshotInstallRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "WuGesture", "extension-install");
        return Directory.Exists(root) ? Directory.GetDirectories(root) : [];
    }

    private static void AssertNoNewInstallDirectories(string[] before)
    {
        Assert.Empty(SnapshotInstallRoot().Except(before, StringComparer.OrdinalIgnoreCase));
    }

    private sealed record RecordedRequest(string Method, string Uri, string Accept, string UserAgent);

    private sealed class StubHttpMessageHandler : HttpMessageHandler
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

    private sealed class LogRecorder
    {
        private readonly object gate = new();
        private readonly List<(AppLogLevel Level, string EventName, string Message)> entries = [];

        public IReadOnlyList<(AppLogLevel Level, string EventName, string Message)> Entries
        {
            get
            {
                lock (gate)
                {
                    return [.. entries];
                }
            }
        }

        public void Record(AppLogLevel level, string eventName, string message, Exception? exception)
        {
            lock (gate)
            {
                entries.Add((level, eventName, message));
            }
        }
    }

    /// <summary>
    /// 不携带 Content-Length 的虚拟下载内容：按需产出超过 50 MB 上限的零字节流，用于覆盖流式大小限制。
    /// </summary>
    private sealed class OversizedContent : HttpContent
    {
        private const long TotalBytes = (50L * 1024 * 1024) + 1;

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            throw new NotSupportedException();
        }

        protected override Task<Stream> CreateContentReadStreamAsync()
        {
            return Task.FromResult<Stream>(new RepeatedZeroStream(TotalBytes));
        }

        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<Stream>(new RepeatedZeroStream(TotalBytes));
        }

        protected override bool TryComputeLength(out long length)
        {
            // 返回 false 让响应不带 Content-Length，从而进入下载循环的流式大小检查。
            length = 0;
            return false;
        }
    }

    private sealed class RepeatedZeroStream : Stream
    {
        private readonly long totalBytes;
        private long remaining;

        public RepeatedZeroStream(long totalBytes)
        {
            this.totalBytes = totalBytes;
            remaining = totalBytes;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => totalBytes;

        public override long Position
        {
            get => totalBytes - remaining;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count <= 0 || remaining <= 0)
            {
                return 0;
            }

            var read = (int)Math.Min(count, remaining);
            Array.Clear(buffer, offset, read);
            remaining -= read;
            return read;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (buffer.Length == 0 || remaining <= 0)
            {
                return ValueTask.FromResult(0);
            }

            var read = (int)Math.Min(buffer.Length, remaining);
            buffer.Span[..read].Clear();
            remaining -= read;
            return ValueTask.FromResult(read);
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }
}
