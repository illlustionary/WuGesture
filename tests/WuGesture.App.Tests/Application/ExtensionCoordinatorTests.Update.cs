using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WuGesture.App;
using WuGesture.App.Extensions;
using WuGesture.App.Tests.Extensions;
using static WuGesture.App.Tests.Extensions.ExtensionStoreTestData;

namespace WuGesture.App.Tests;

public sealed partial class ExtensionCoordinatorTests
{
    [Fact]
    public void UpdateExtension_WithoutStore_PostsNotInitializedResult()
    {
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.UpdateExtension("""{"type":"update-extension","extensionId":"test.extension"}""");

        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
        Assert.Equal("update", root.GetProperty("operation").GetString());
        Assert.Equal("test.extension", root.GetProperty("extensionId").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal("扩展索引服务未初始化。", root.GetProperty("error").GetString());
    }

    [Theory]
    [InlineData("""{"type":"update-extension","extensionId":""}""", "extensionId")]
    [InlineData("""{"type":"update-extension","extensionId":"   "}""", "extensionId")]
    [InlineData("{not json", "无法解析")]
    public void UpdateExtension_InvalidPayload_PostsFailureResultWithoutRequest(string json, string expectedFragment)
    {
        var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("载荷无效时不应发起请求"));
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, extensionStore: CreateStore(handler));

        coordinator.UpdateExtension(json);

        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
        Assert.Equal("update", root.GetProperty("operation").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Contains(expectedFragment, root.GetProperty("error").GetString());
        Assert.False(root.TryGetProperty("changed", out _));
        Assert.Empty(handler.Requests);
        Assert.Empty(recorder.ConfigResults);
    }

    [Fact]
    public void UpdateExtension_CatalogFailure_PostsFailureResultOnly()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, extensionStore: CreateStore(handler));

        coordinator.UpdateExtension("""{"type":"update-extension","extensionId":"test.extension"}""");

        recorder.WaitForPostedCount(1);
        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
        Assert.Equal("update", root.GetProperty("operation").GetString());
        Assert.Equal("test.extension", root.GetProperty("extensionId").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal("无法获取插件索引（HTTP 500）。", root.GetProperty("error").GetString());
        Assert.False(root.TryGetProperty("changed", out _));
        Assert.Empty(recorder.ConfigResults);
    }

    [Fact]
    public void UpdateExtension_Success_UpdatesReloadsAndPostsResultAndExtensions()
    {
        // 旧版本缺少入口程序集，不会锁住程序集文件；更新后 Reload 必须重新读取并加载新版本的 dll。
        env.WriteDefaultPlugin(copyAssembly: false);
        using var manager = env.CreateManager();
        manager.Load();
        Assert.NotEqual(ExtensionStatus.Loaded, Assert.Single(manager.GetSnapshots()).Status);
        ExtensionRuntime.Manager = manager;

        var manifestJson = ExtensionTestEnvironment.BuildManifest(
            id: ExtensionTestEnvironment.DefaultExtensionId,
            name: "测试扩展",
            version: "2.0.0",
            minHostVersion: "1.18.0");
        var dllBytes = File.ReadAllBytes(
            Path.Combine(AppContext.BaseDirectory, ExtensionTestEnvironment.PluginAssemblyFileName));
        var zip = BuildZip(
            ($"{ExtensionTestEnvironment.DefaultExtensionId}/extension.json", Encoding.UTF8.GetBytes(manifestJson)),
            ($"{ExtensionTestEnvironment.DefaultExtensionId}/{ExtensionTestEnvironment.PluginAssemblyFileName}", dllBytes));
        var sha256 = Convert.ToHexString(SHA256.HashData(zip)).ToLowerInvariant();
        var catalogJson = BuildCatalogJson(
            ExtensionTestEnvironment.DefaultExtensionId,
            sha256,
            zip.Length,
            version: "2.0.0");
        var handler = CreateCatalogHandler(
            catalogJson,
            () => BytesResponse(zip));
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, extensionStore: CreateStore(handler));

        coordinator.UpdateExtension("""{"type":"update-extension","extensionId":"TEST.EXTENSION"}""");

        recorder.WaitForPostedCount(2);
        using (var resultDocument = JsonDocument.Parse(recorder.Posted[0]))
        {
            var root = resultDocument.RootElement;
            Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
            Assert.Equal("update", root.GetProperty("operation").GetString());
            Assert.Equal("TEST.EXTENSION", root.GetProperty("extensionId").GetString());
            Assert.True(root.GetProperty("success").GetBoolean());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);
            Assert.False(root.TryGetProperty("changed", out _));
        }

        using (var extensionsDocument = JsonDocument.Parse(recorder.Posted[1]))
        {
            var root = extensionsDocument.RootElement;
            Assert.Equal(WebViewMessageTypes.Extensions, root.GetProperty("type").GetString());
            var extension = root.GetProperty("extensions").EnumerateArray().Single();
            Assert.Equal(ExtensionTestEnvironment.DefaultExtensionId, extension.GetProperty("id").GetString());
            Assert.Equal("2.0.0", extension.GetProperty("version").GetString());
            Assert.Equal("loaded", extension.GetProperty("status").GetString());
            Assert.Equal(
                Path.Combine(env.ExtensionsDirectory, ExtensionTestEnvironment.DefaultExtensionId),
                extension.GetProperty("directory").GetString());
        }

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal("2.0.0", snapshot.Version);
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.Equal(
            [Path.Combine(env.ExtensionsDirectory, ExtensionTestEnvironment.DefaultExtensionId)],
            Directory.GetDirectories(env.ExtensionsDirectory));
        Assert.Empty(recorder.ConfigResults);
    }
}
