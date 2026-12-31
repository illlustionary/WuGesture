using System.Drawing;
using System.Text.Json;
using WuGesture.App;
using WuGesture.App.Extensions;
using WuGesture.App.Tests.Extensions;

namespace WuGesture.App.Tests;

public sealed partial class ExtensionCoordinatorTests
{
    [Fact]
    public void ReloadExtensions_PicksUpNewPluginAndKeepsDisabledState()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        var id = ExtensionTestEnvironment.DefaultExtensionId;
        Assert.True(manager.SetEnabled(id, enabled: false));
        ExtensionRuntime.Manager = manager;
        env.WriteDefaultPlugin("second.extension");

        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.ReloadExtensions();

        // 顺序固定：先发 extension-operation-result，再发最新的 extensions 列表。
        Assert.Equal(2, recorder.Posted.Count);
        using (var resultDocument = JsonDocument.Parse(recorder.Posted[0]))
        {
            var root = resultDocument.RootElement;
            Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
            Assert.Equal("reload", root.GetProperty("operation").GetString());
            Assert.Equal("", root.GetProperty("extensionId").GetString());
            Assert.True(root.GetProperty("success").GetBoolean());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);
            Assert.True(root.GetProperty("changed").GetBoolean());
        }

        using var document = JsonDocument.Parse(recorder.Posted[1]);
        Assert.Equal(WebViewMessageTypes.Extensions, document.RootElement.GetProperty("type").GetString());
        var extensions = document.RootElement.GetProperty("extensions").EnumerateArray().ToArray();
        Assert.Equal(2, extensions.Length);
        Assert.Equal("second.extension", extensions[0].GetProperty("id").GetString());
        Assert.Equal("loaded", extensions[0].GetProperty("status").GetString());
        Assert.True(extensions[0].GetProperty("enabled").GetBoolean());
        Assert.Equal(id, extensions[1].GetProperty("id").GetString());
        Assert.Equal("disabled", extensions[1].GetProperty("status").GetString());
        Assert.False(extensions[1].GetProperty("enabled").GetBoolean());
        Assert.Empty(recorder.ConfigResults);
    }

    [Fact]
    public void ReloadExtensions_RefreshesActionNamesAfterSuccessfulReload()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var refreshCount = 0;
        var coordinator = CreateCoordinator(recorder, refreshNames: () => refreshCount++);

        coordinator.ReloadExtensions();

        Assert.Equal(1, refreshCount);
    }

    [Fact]
    public void ReloadExtensions_NoChanges_PostsSuccessResultWithChangedFalse()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.ReloadExtensions();

        Assert.Equal(2, recorder.Posted.Count);
        using (var resultDocument = JsonDocument.Parse(recorder.Posted[0]))
        {
            var root = resultDocument.RootElement;
            Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
            Assert.Equal("reload", root.GetProperty("operation").GetString());
            Assert.Equal("", root.GetProperty("extensionId").GetString());
            Assert.True(root.GetProperty("success").GetBoolean());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);
            Assert.False(root.GetProperty("changed").GetBoolean());
        }

        using var extensionsDocument = JsonDocument.Parse(recorder.Posted[1]);
        Assert.Equal(WebViewMessageTypes.Extensions, extensionsDocument.RootElement.GetProperty("type").GetString());
        Assert.Equal(
            ExtensionTestEnvironment.DefaultExtensionId,
            Assert.Single(extensionsDocument.RootElement.GetProperty("extensions").EnumerateArray())
                .GetProperty("id")
                .GetString());
        Assert.Empty(recorder.ConfigResults);
    }

    [Fact]
    public void ReloadExtensions_WithoutManager_PostsEmptyList()
    {
        ExtensionRuntime.Manager = null;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.ReloadExtensions();

        Assert.Equal(2, recorder.Posted.Count);
        using (var resultDocument = JsonDocument.Parse(recorder.Posted[0]))
        {
            var root = resultDocument.RootElement;
            Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
            Assert.Equal("reload", root.GetProperty("operation").GetString());
            Assert.Equal("", root.GetProperty("extensionId").GetString());
            Assert.True(root.GetProperty("success").GetBoolean());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);
            Assert.False(root.GetProperty("changed").GetBoolean());
        }

        using var document = JsonDocument.Parse(recorder.Posted[1]);
        Assert.Equal(WebViewMessageTypes.Extensions, document.RootElement.GetProperty("type").GetString());
        Assert.Equal(0, document.RootElement.GetProperty("extensions").GetArrayLength());
        Assert.Empty(recorder.ConfigResults);
    }

    [Fact]
    public void ReloadExtensions_ManagerThrows_PostsFailureResultAndExtensions()
    {
        // 注入会在清单拒绝日志时抛异常的日志回调，使 manager.Reload() 抛出，验证协调器的失败契约。
        env.WritePlugin("broken.extension", "{ broken json");
        using var manager = env.CreateManager(
            log: (_, eventName, _, _) =>
            {
                if (eventName == "extension-manifest-rejected")
                {
                    throw new InvalidOperationException("reload exploded");
                }
            });
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.ReloadExtensions();

        Assert.Equal(2, recorder.Posted.Count);
        using (var resultDocument = JsonDocument.Parse(recorder.Posted[0]))
        {
            var root = resultDocument.RootElement;
            Assert.Equal(WebViewMessageTypes.ExtensionOperationResult, root.GetProperty("type").GetString());
            Assert.Equal("reload", root.GetProperty("operation").GetString());
            Assert.Equal("", root.GetProperty("extensionId").GetString());
            Assert.False(root.GetProperty("success").GetBoolean());
            Assert.Equal("重载扩展失败：reload exploded", root.GetProperty("error").GetString());
            Assert.False(root.GetProperty("changed").GetBoolean());
        }

        using var document = JsonDocument.Parse(recorder.Posted[1]);
        Assert.Equal(WebViewMessageTypes.Extensions, document.RootElement.GetProperty("type").GetString());
        Assert.Equal(0, document.RootElement.GetProperty("extensions").GetArrayLength());
        Assert.Empty(recorder.ConfigResults);
    }

    [Fact]
    public void ReloadExtensions_ContentChangedWithSameVersion_PostsChangedTrue()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        File.WriteAllText(
            Path.Combine(env.ExtensionsDirectory, ExtensionTestEnvironment.DefaultExtensionId, "notes.txt"),
            "同版本内容替换");
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.ReloadExtensions();

        Assert.Equal(2, recorder.Posted.Count);
        using var resultDocument = JsonDocument.Parse(recorder.Posted[0]);
        var root = resultDocument.RootElement;
        Assert.Equal("reload", root.GetProperty("operation").GetString());
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.True(root.GetProperty("changed").GetBoolean());
    }
}
