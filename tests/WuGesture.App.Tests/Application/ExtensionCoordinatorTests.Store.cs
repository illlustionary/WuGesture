using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WuGesture.App;
using WuGesture.App.Extensions;
using WuGesture.App.Tests.Extensions;
using static WuGesture.App.Tests.Extensions.ExtensionStoreTestData;

namespace WuGesture.App.Tests;

public sealed partial class ExtensionCoordinatorTests : IDisposable
{
    [Fact]
    public void GetExtensionCatalog_WithoutStore_PostsNotInitializedError()
    {
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.GetExtensionCatalog();

        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionCatalog, root.GetProperty("type").GetString());
        Assert.Equal(0, root.GetProperty("entries").GetArrayLength());
        Assert.Equal("扩展索引服务未初始化。", root.GetProperty("error").GetString());
    }

    [Fact]
    public void GetExtensionCatalog_WithStore_PostsNormalizedEntries()
    {
        var catalogJson = BuildCatalogJson(
            ExtensionTestEnvironment.DefaultExtensionId,
            new string('a', 64),
            21321,
            new[] { "Win10", "隐藏任务栏" });
        var handler = CreateCatalogHandler(catalogJson);
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, extensionStore: CreateStore(handler));

        coordinator.GetExtensionCatalog();

        recorder.WaitForPostedCount(1);
        using var document = JsonDocument.Parse(recorder.Posted[0]);
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionCatalog, root.GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);
        var entry = root.GetProperty("entries").EnumerateArray().Single();
        Assert.Equal(ExtensionTestEnvironment.DefaultExtensionId, entry.GetProperty("id").GetString());
        Assert.Equal("测试扩展", entry.GetProperty("name").GetString());
        Assert.Equal("1.0.0", entry.GetProperty("version").GetString());
        Assert.Equal("tester", entry.GetProperty("author").GetString());
        Assert.Equal("测试用扩展", entry.GetProperty("description").GetString());
        Assert.Equal("MIT", entry.GetProperty("license").GetString());
        Assert.Equal(JsonValueKind.Null, entry.GetProperty("homepage").ValueKind);
        Assert.Equal(
            ["Win10", "隐藏任务栏"],
            entry.GetProperty("keywords").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal("1.18.0", entry.GetProperty("minHostVersion").GetString());
        Assert.Equal(1, entry.GetProperty("apiVersion").GetInt32());
        Assert.Equal(21321L, entry.GetProperty("size").GetInt64());
        Assert.False(entry.TryGetProperty("downloadUrl", out _));
        Assert.False(entry.TryGetProperty("sha256", out _));
        Assert.Empty(recorder.ConfigResults);
    }

    [Fact]
    public void GetExtensionCatalog_StoreFailure_PostsError()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, extensionStore: CreateStore(handler));

        coordinator.GetExtensionCatalog();

        recorder.WaitForPostedCount(1);
        using var document = JsonDocument.Parse(recorder.Posted[0]);
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionCatalog, root.GetProperty("type").GetString());
        Assert.Equal(0, root.GetProperty("entries").GetArrayLength());
        Assert.Equal("无法获取插件索引（HTTP 503）。", root.GetProperty("error").GetString());
    }

    [Fact]
    public void InstallExtension_WithoutStore_PostsNotInitializedResult()
    {
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.InstallExtension("""{"type":"install-extension","extensionId":"test.extension"}""");

        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
        Assert.Equal("install", root.GetProperty("operation").GetString());
        Assert.Equal("test.extension", root.GetProperty("extensionId").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal("扩展索引服务未初始化。", root.GetProperty("error").GetString());
    }

    [Theory]
    [InlineData("""{"type":"install-extension","extensionId":""}""", "extensionId")]
    [InlineData("""{"type":"install-extension","extensionId":"   "}""", "extensionId")]
    [InlineData("{not json", "无法解析")]
    public void InstallExtension_InvalidPayload_PostsFailureResultWithoutRequest(string json, string expectedFragment)
    {
        var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("载荷无效时不应发起请求"));
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, extensionStore: CreateStore(handler));

        coordinator.InstallExtension(json);

        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
        Assert.Equal("install", root.GetProperty("operation").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Contains(expectedFragment, root.GetProperty("error").GetString());
        Assert.Empty(handler.Requests);
        Assert.Empty(recorder.ConfigResults);
    }

    [Fact]
    public void InstallExtension_CatalogFailure_PostsFailureResultOnly()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, extensionStore: CreateStore(handler));

        coordinator.InstallExtension("""{"type":"install-extension","extensionId":"test.extension"}""");

        recorder.WaitForPostedCount(1);
        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
        Assert.Equal("install", root.GetProperty("operation").GetString());
        Assert.Equal("test.extension", root.GetProperty("extensionId").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal("无法获取插件索引（HTTP 500）。", root.GetProperty("error").GetString());
    }

    [Fact]
    public void InstallExtension_Success_InstallsReloadsAndPostsResultAndExtensions()
    {
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;

        var manifestJson = ExtensionTestEnvironment.BuildManifest(
            id: ExtensionTestEnvironment.DefaultExtensionId,
            name: "测试扩展",
            version: "1.0.0",
            minHostVersion: "1.18.0");
        var dllBytes = File.ReadAllBytes(
            Path.Combine(AppContext.BaseDirectory, ExtensionTestEnvironment.PluginAssemblyFileName));
        var zip = BuildZip(
            ($"{ExtensionTestEnvironment.DefaultExtensionId}/extension.json", Encoding.UTF8.GetBytes(manifestJson)),
            ($"{ExtensionTestEnvironment.DefaultExtensionId}/{ExtensionTestEnvironment.PluginAssemblyFileName}", dllBytes));
        var sha256 = Convert.ToHexString(SHA256.HashData(zip)).ToLowerInvariant();
        var catalogJson = BuildCatalogJson(ExtensionTestEnvironment.DefaultExtensionId, sha256, zip.Length);
        var handler = CreateCatalogHandler(
            catalogJson,
            () => BytesResponse(zip));
        var recorder = new Recorder();
        var refreshCount = 0;
        var coordinator = CreateCoordinator(
            recorder,
            extensionStore: CreateStore(handler),
            refreshNames: () => refreshCount++);

        coordinator.InstallExtension("""{"type":"install-extension","extensionId":"test.extension"}""");

        recorder.WaitForPostedCount(2);
        Assert.Equal(1, refreshCount);
        using (var resultDocument = JsonDocument.Parse(recorder.Posted[0]))
        {
            var root = resultDocument.RootElement;
            Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
            Assert.Equal("install", root.GetProperty("operation").GetString());
            Assert.Equal(ExtensionTestEnvironment.DefaultExtensionId, root.GetProperty("extensionId").GetString());
            Assert.True(root.GetProperty("success").GetBoolean());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);
        }

        using (var extensionsDocument = JsonDocument.Parse(recorder.Posted[1]))
        {
            var root = extensionsDocument.RootElement;
            Assert.Equal(WebViewMessageTypes.Extensions, root.GetProperty("type").GetString());
            var extension = root.GetProperty("extensions").EnumerateArray().Single();
            Assert.Equal(ExtensionTestEnvironment.DefaultExtensionId, extension.GetProperty("id").GetString());
            Assert.Equal("loaded", extension.GetProperty("status").GetString());
            Assert.True(extension.GetProperty("enabled").GetBoolean());
            Assert.Equal(0, extension.GetProperty("keywords").GetArrayLength());
        }

        Assert.True(Directory.Exists(Path.Combine(env.ExtensionsDirectory, ExtensionTestEnvironment.DefaultExtensionId)));
        Assert.Equal(ExtensionTestEnvironment.DefaultExtensionId, Assert.Single(manager.GetSnapshots()).Id);
        Assert.Empty(recorder.ConfigResults);
    }
}
