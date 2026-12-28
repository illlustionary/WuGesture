using System.Drawing;
using System.Text.Json;
using WuGesture.App;
using WuGesture.App.Extensions;
using WuGesture.App.Tests.Extensions;

namespace WuGesture.App.Tests;

public sealed partial class ExtensionCoordinatorTests : IDisposable
{
    [Fact]
    public void GetExtensions_WithoutManager_PostsEmptyListAndDirectory()
    {
        ExtensionRuntime.Manager = null;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.GetExtensions();

        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.Extensions, root.GetProperty("type").GetString());
        Assert.Equal(0, root.GetProperty("extensions").GetArrayLength());
        Assert.Equal(AppPaths.ExtensionsDirectory, root.GetProperty("extensionsDirectory").GetString());
    }

    [Fact]
    public void GetExtensions_WithManager_PostsSnapshots()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.GetExtensions();

        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.Extensions, root.GetProperty("type").GetString());
        Assert.Equal(env.ExtensionsDirectory, root.GetProperty("extensionsDirectory").GetString());
        var extension = root.GetProperty("extensions").EnumerateArray().Single();
        Assert.Equal(ExtensionTestEnvironment.DefaultExtensionId, extension.GetProperty("id").GetString());
        Assert.Equal(
            Path.Combine(env.ExtensionsDirectory, ExtensionTestEnvironment.DefaultExtensionId),
            extension.GetProperty("directory").GetString());
        Assert.Equal("测试扩展", extension.GetProperty("name").GetString());
        Assert.Equal("loaded", extension.GetProperty("status").GetString());
        Assert.True(extension.GetProperty("enabled").GetBoolean());
        Assert.Equal(JsonValueKind.Null, extension.GetProperty("error").ValueKind);
        Assert.Equal(2, extension.GetProperty("actions").GetArrayLength());
    }

    [Fact]
    public void SetExtensionEnabled_UnknownId_PostsFailureAndLeavesStateUntouched()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var saveCount = 0;
        var coordinator = CreateCoordinator(recorder, saveCurrent: () => saveCount++);

        coordinator.SetExtensionEnabled(
            """{"type":"set-extension-enabled","extensionId":"missing.extension","enabled":false}""");

        var result = Assert.Single(recorder.ConfigResults);
        Assert.False(result.Success);
        Assert.Contains("missing.extension", result.Message);
        Assert.Equal("extension-toggle", result.Operation);
        Assert.Equal(0, saveCount);
        Assert.Equal(ExtensionStatus.Loaded, Assert.Single(manager.GetSnapshots()).Status);
        Assert.Empty(manager.DisabledIds);

        // 状态未变也会推送一次当前列表，让前端从乐观切换中恢复。
        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        Assert.Equal(WebViewMessageTypes.Extensions, document.RootElement.GetProperty("type").GetString());
        Assert.Equal(
            "loaded",
            document.RootElement.GetProperty("extensions").EnumerateArray().Single().GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("""{"type":"set-extension-enabled","enabled":false}""", "extensionId")]
    [InlineData("""{"type":"set-extension-enabled","extensionId":"   ","enabled":false}""", "extensionId")]
    [InlineData("""{"type":"set-extension-enabled","extensionId":"test.extension"}""", "enabled")]
    [InlineData("{not json", "无法解析")]
    public void SetExtensionEnabled_InvalidPayload_ReportsFailureWithoutSaving(string json, string expectedFragment)
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var recorder = new Recorder();
        var saveCount = 0;
        var coordinator = CreateCoordinator(recorder, saveCurrent: () => saveCount++);

        coordinator.SetExtensionEnabled(json);

        var result = Assert.Single(recorder.ConfigResults);
        Assert.False(result.Success);
        Assert.Contains(expectedFragment, result.Message);
        Assert.Equal("extension-toggle", result.Operation);
        Assert.Equal(0, saveCount);
        Assert.Empty(recorder.Posted);
        Assert.Equal(ExtensionStatus.Loaded, Assert.Single(manager.GetSnapshots()).Status);
    }

    [Fact]
    public void SetExtensionEnabled_WithoutManager_ReportsFailure()
    {
        ExtensionRuntime.Manager = null;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.SetExtensionEnabled(
            """{"type":"set-extension-enabled","extensionId":"test.extension","enabled":false}""");

        var result = Assert.Single(recorder.ConfigResults);
        Assert.False(result.Success);
        Assert.Contains("未初始化", result.Message);
        Assert.Equal("extension-toggle", result.Operation);
    }

    [Fact]
    public void SetExtensionEnabled_DisableAndEnable_PersistsDisabledListRoundTrip()
    {
        using var temp = new TemporaryDirectory("WuGesture.ExtensionToggleTests");
        var configPath = Path.Combine(temp.Path, "wugesture.settings.json");
        var recorder = new Recorder();
        LoadedGestureConfig? loadedConfig = null;
        using var configurationCoordinator = new ConfigurationCoordinator(
            getConfig: () => loadedConfig,
            applyConfig: config => loadedConfig = config,
            postRules: () => { },
            postConfigResult: recorder.PostConfigResult,
            postWebDavResult: (_, _, _) => { },
            getDialogOwner: () => null,
            dispatch: action => action(),
            configStore: new GestureConfigStore(configPath));

        loadedConfig = configurationCoordinator.Load();
        Assert.Empty(loadedConfig!.Config.UiSettings.Extensions.Disabled);

        env.WriteDefaultPlugin();
        using var manager = env.CreateManager(initiallyDisabledIds: loadedConfig!.Config.UiSettings.Extensions.Disabled);
        manager.Load();
        ExtensionRuntime.Manager = manager;

        var coordinator = new ExtensionCoordinator(
            () => loadedConfig,
            recorder.PostJson,
            recorder.PostConfigResult,
            configurationCoordinator.SaveCurrent,
            (_, _) => { },
            action => action(),
            () => Point.Empty);

        // 禁用：大小写不一致的 id 也要规范化为清单里的 id 后写入禁用列表。
        coordinator.SetExtensionEnabled(
            """{"type":"set-extension-enabled","extensionId":"TEST.EXTENSION","enabled":false}""");
        var disabledResult = recorder.WaitForConfigResult(1);
        Assert.True(disabledResult.Success);
        Assert.Equal("save", disabledResult.Operation);
        Assert.Equal("配置已保存。", disabledResult.Message);

        var disabledSnapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Disabled, disabledSnapshot.Status);
        Assert.False(disabledSnapshot.Enabled);
        Assert.Equal([ExtensionTestEnvironment.DefaultExtensionId], manager.DisabledIds);
        Assert.Equal([ExtensionTestEnvironment.DefaultExtensionId], loadedConfig!.Config.UiSettings.Extensions.Disabled);
        var persistedDisabled = new GestureConfigStore(configPath).LoadOrCreate();
        Assert.Equal(
            [ExtensionTestEnvironment.DefaultExtensionId],
            persistedDisabled.Config.UiSettings.Extensions.Disabled);
        using (var disabledList = JsonDocument.Parse(recorder.Posted[0]))
        {
            var extension = disabledList.RootElement.GetProperty("extensions").EnumerateArray().Single();
            Assert.Equal("disabled", extension.GetProperty("status").GetString());
            Assert.False(extension.GetProperty("enabled").GetBoolean());
        }

        // 启用：从禁用列表移除并重新加载插件。
        coordinator.SetExtensionEnabled(
            """{"type":"set-extension-enabled","extensionId":"test.extension","enabled":true}""");
        var enabledResult = recorder.WaitForConfigResult(2);
        Assert.True(enabledResult.Success);
        Assert.Equal("save", enabledResult.Operation);

        var enabledSnapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, enabledSnapshot.Status);
        Assert.True(enabledSnapshot.Enabled);
        Assert.Empty(manager.DisabledIds);
        Assert.Empty(loadedConfig!.Config.UiSettings.Extensions.Disabled);
        var persistedEnabled = new GestureConfigStore(configPath).LoadOrCreate();
        Assert.Empty(persistedEnabled.Config.UiSettings.Extensions.Disabled);
        using (var enabledList = JsonDocument.Parse(recorder.Posted[1]))
        {
            var extension = enabledList.RootElement.GetProperty("extensions").EnumerateArray().Single();
            Assert.Equal("loaded", extension.GetProperty("status").GetString());
            Assert.True(extension.GetProperty("enabled").GetBoolean());
        }
    }

    [Fact]
    public void ApplyDisabledChange_NormalizesListLikeConfigNormalizer()
    {
        Assert.Equal(
            ["a.extension", "b.extension", "c.extension"],
            ExtensionCoordinator.ApplyDisabledChange([" a.extension ", "A.EXTENSION", "", "b.extension"], "c.extension", enabled: false));

        Assert.Equal(
            ["a.extension", "b.extension", "c.extension"],
            ExtensionCoordinator.ApplyDisabledChange(["a.extension", "b.extension"], " c.extension ", enabled: false));

        Assert.Equal(
            ["a.extension"],
            ExtensionCoordinator.ApplyDisabledChange(["a.extension", "b.extension"], "B.EXTENSION", enabled: true));

        Assert.Equal(
            ["a.extension"],
            ExtensionCoordinator.ApplyDisabledChange(["a.extension"], "missing.extension", enabled: true));
    }
}
