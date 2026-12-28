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
    [Theory]
    [InlineData("""{"type":"uninstall-extension","extensionId":"test.extension"}""", "卸载扩展需要二次确认。")]
    [InlineData("""{"type":"uninstall-extension","extensionId":"test.extension","confirmed":false}""", "卸载扩展需要二次确认。")]
    [InlineData("""{"type":"uninstall-extension","extensionId":""}""", "extensionId")]
    [InlineData("""{"type":"uninstall-extension","extensionId":"test.extension","confirmed":"yes"}""", "无法解析")]
    [InlineData("{not json", "无法解析")]
    public void UninstallExtension_InvalidOrUnconfirmed_ReportsFailureAndKeepsExtension(string json, string expectedFragment)
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.UninstallExtension(json);

        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
        Assert.Equal("uninstall", root.GetProperty("operation").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Contains(expectedFragment, root.GetProperty("error").GetString());
        Assert.Equal(ExtensionStatus.Loaded, Assert.Single(manager.GetSnapshots()).Status);
        Assert.True(Directory.Exists(Path.Combine(env.ExtensionsDirectory, ExtensionTestEnvironment.DefaultExtensionId)));
    }

    [Fact]
    public void UninstallExtension_WithoutManager_PostsNotInitializedResult()
    {
        ExtensionRuntime.Manager = null;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.UninstallExtension(
            """{"type":"uninstall-extension","extensionId":"test.extension","confirmed":true}""");

        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
        Assert.Equal("uninstall", root.GetProperty("operation").GetString());
        Assert.Equal("test.extension", root.GetProperty("extensionId").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal("扩展系统未初始化。", root.GetProperty("error").GetString());
    }

    [Fact]
    public void UninstallExtension_Confirmed_RemovesExtensionAndPostsResultAndExtensions()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.UninstallExtension(
            """{"type":"uninstall-extension","extensionId":"test.extension","confirmed":true}""");

        recorder.WaitForPostedCount(2);
        using (var resultDocument = JsonDocument.Parse(recorder.Posted[0]))
        {
            var root = resultDocument.RootElement;
            Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
            Assert.Equal("uninstall", root.GetProperty("operation").GetString());
            Assert.Equal(ExtensionTestEnvironment.DefaultExtensionId, root.GetProperty("extensionId").GetString());
            Assert.True(root.GetProperty("success").GetBoolean());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);
        }

        using (var extensionsDocument = JsonDocument.Parse(recorder.Posted[1]))
        {
            var root = extensionsDocument.RootElement;
            Assert.Equal(WebViewMessageTypes.Extensions, root.GetProperty("type").GetString());
            Assert.Equal(0, root.GetProperty("extensions").GetArrayLength());
        }

        Assert.Empty(manager.GetSnapshots());
        Assert.False(Directory.Exists(Path.Combine(env.ExtensionsDirectory, ExtensionTestEnvironment.DefaultExtensionId)));
        Assert.Empty(recorder.ConfigResults);
    }

    [Fact]
    public void UninstallExtension_UnknownId_PostsFailureResultAndExtensions()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.UninstallExtension(
            """{"type":"uninstall-extension","extensionId":"missing.extension","confirmed":true}""");

        recorder.WaitForPostedCount(2);
        using var document = JsonDocument.Parse(recorder.Posted[0]);
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
        Assert.Equal("uninstall", root.GetProperty("operation").GetString());
        Assert.Equal("missing.extension", root.GetProperty("extensionId").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        var error = root.GetProperty("error");
        Assert.NotEqual(JsonValueKind.Null, error.ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(error.GetString()));
        Assert.Equal(ExtensionTestEnvironment.DefaultExtensionId, Assert.Single(manager.GetSnapshots()).Id);
    }
}
