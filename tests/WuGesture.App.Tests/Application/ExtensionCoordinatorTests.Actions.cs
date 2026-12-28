using System.Drawing;
using System.Text.Json;
using WuGesture.App;
using WuGesture.App.Extensions;
using WuGesture.App.Tests.Extensions;

namespace WuGesture.App.Tests;

public sealed partial class ExtensionCoordinatorTests : IDisposable
{
    [Fact]
    public void InvokeExtensionAction_Success_RunsWithManualContextAndPostsResult()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, cursor: new Point(120, 340));

        coordinator.InvokeExtensionAction(
            """{"type":"invoke-extension-action","extensionId":"test.extension","actionId":"echo"}""");

        recorder.WaitForPostedCount(1);
        using var document = JsonDocument.Parse(recorder.Posted[0]);
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionActionResult, root.GetProperty("type").GetString());
        Assert.Equal("extension-action-result", root.GetProperty("type").GetString());
        Assert.Equal(ExtensionTestEnvironment.DefaultExtensionId, root.GetProperty("extensionId").GetString());
        Assert.Equal("echo", root.GetProperty("actionId").GetString());
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);
        Assert.Contains("echo:1:0:120:340", env.MarkerLines);
        Assert.Empty(recorder.ConfigResults);
    }

    [Fact]
    public void InvokeExtensionAction_ThrowingAction_PostsFailureWithError()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.InvokeExtensionAction(
            """{"type":"invoke-extension-action","extensionId":"test.extension","actionId":"fail"}""");

        recorder.WaitForPostedCount(1);
        using var document = JsonDocument.Parse(recorder.Posted[0]);
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionActionResult, root.GetProperty("type").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Contains("fail action threw", root.GetProperty("error").GetString());
    }

    [Fact]
    public void InvokeExtensionAction_MissingExtension_PostsFailureWithError()
    {
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.InvokeExtensionAction(
            """{"type":"invoke-extension-action","extensionId":"missing.extension","actionId":"echo"}""");

        recorder.WaitForPostedCount(1);
        using var document = JsonDocument.Parse(recorder.Posted[0]);
        var root = document.RootElement;
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Contains("未找到扩展", root.GetProperty("error").GetString());
        Assert.Contains("missing.extension", root.GetProperty("error").GetString());
    }

    [Fact]
    public void InvokeExtensionAction_DisabledExtension_PostsFailureWithError()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager(initiallyDisabledIds: [ExtensionTestEnvironment.DefaultExtensionId]);
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.InvokeExtensionAction(
            """{"type":"invoke-extension-action","extensionId":"test.extension","actionId":"echo"}""");

        recorder.WaitForPostedCount(1);
        using var document = JsonDocument.Parse(recorder.Posted[0]);
        var root = document.RootElement;
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Contains("禁用", root.GetProperty("error").GetString());
        Assert.Empty(env.MarkerLines);
    }

    [Fact]
    public void InvokeExtensionAction_WithoutManager_PostsNotInitializedFailure()
    {
        ExtensionRuntime.Manager = null;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.InvokeExtensionAction(
            """{"type":"invoke-extension-action","extensionId":"test.extension","actionId":"echo"}""");

        recorder.WaitForPostedCount(1);
        using var document = JsonDocument.Parse(recorder.Posted[0]);
        var root = document.RootElement;
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Contains("扩展系统未初始化", root.GetProperty("error").GetString());
    }

    [Theory]
    [InlineData("""{"type":"invoke-extension-action","extensionId":"","actionId":"echo"}""", "extensionId")]
    [InlineData("""{"type":"invoke-extension-action","extensionId":"test.extension"}""", "actionId")]
    [InlineData("""{"type":"invoke-extension-action","extensionId":"   ","actionId":"echo"}""", "extensionId")]
    [InlineData("{not json", "无法解析")]
    public void InvokeExtensionAction_InvalidPayload_PostsFailureWithoutExecuting(string json, string expectedFragment)
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.InvokeExtensionAction(json);

        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ExtensionActionResult, root.GetProperty("type").GetString());
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Contains(expectedFragment, root.GetProperty("error").GetString());
        Assert.Empty(env.MarkerLines);
    }
}
