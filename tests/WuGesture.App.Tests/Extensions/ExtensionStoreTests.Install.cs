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

}
