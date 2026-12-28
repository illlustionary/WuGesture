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

}
