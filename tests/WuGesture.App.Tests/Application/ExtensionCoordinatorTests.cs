using System.Drawing;
using System.Text.Json;
using WuGesture.App;
using WuGesture.App.Extensions;
using WuGesture.App.Tests.Extensions;

namespace WuGesture.App.Tests;

/// <summary>
/// 扩展页 WebView 消息协调器测试。ExtensionRuntime.Manager 与假插件标记路径是进程级状态，
/// 因此加入禁止并行的 Extensions 集合，并在每个用例结束恢复静态入口。
/// </summary>
[Collection("Extensions")]
public sealed class ExtensionCoordinatorTests : IDisposable
{
    private readonly ExtensionTestEnvironment env = new();
    private readonly ExtensionManager? previousManager = ExtensionRuntime.Manager;

    public void Dispose()
    {
        // 清理临时目录前先置空静态入口，避免残留的 Manager 引用阻碍插件程序集与目录释放。
        var managerToRestore = previousManager;
        ExtensionRuntime.Manager = null;
        try
        {
            env.Dispose();
        }
        finally
        {
            ExtensionRuntime.Manager = managerToRestore;
        }
    }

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

        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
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
    public void ReloadExtensions_WithoutManager_PostsEmptyList()
    {
        ExtensionRuntime.Manager = null;
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder);

        coordinator.ReloadExtensions();

        using var document = JsonDocument.Parse(Assert.Single(recorder.Posted));
        Assert.Equal(WebViewMessageTypes.Extensions, document.RootElement.GetProperty("type").GetString());
        Assert.Equal(0, document.RootElement.GetProperty("extensions").GetArrayLength());
    }

    [Fact]
    public void OpenExtensionsFolder_UsesExtensionsDirectory()
    {
        var calls = new List<(string Directory, string Label)>();
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, openDirectory: (directory, label) => calls.Add((directory, label)));

        coordinator.OpenExtensionsFolder();

        var call = Assert.Single(calls);
        Assert.Equal(AppPaths.ExtensionsDirectory, call.Directory);
        Assert.Equal("extensions-directory", call.Label);
        Assert.Empty(recorder.Posted);
    }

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

    private static ExtensionCoordinator CreateCoordinator(
        Recorder recorder,
        Action? saveCurrent = null,
        Action<string, string>? openDirectory = null,
        Point cursor = default)
    {
        return new ExtensionCoordinator(
            () => null,
            recorder.PostJson,
            recorder.PostConfigResult,
            saveCurrent ?? (() => { }),
            openDirectory ?? ((_, _) => { }),
            action => action(),
            () => cursor);
    }

    private sealed class Recorder
    {
        private readonly object gate = new();
        private readonly List<string> posted = [];
        private readonly List<(bool Success, string Message, string Operation)> configResults = [];

        public IReadOnlyList<string> Posted
        {
            get
            {
                lock (gate)
                {
                    return [.. posted];
                }
            }
        }

        public IReadOnlyList<(bool Success, string Message, string Operation)> ConfigResults
        {
            get
            {
                lock (gate)
                {
                    return [.. configResults];
                }
            }
        }

        public void PostJson(string payload)
        {
            lock (gate)
            {
                posted.Add(payload);
            }
        }

        public void PostConfigResult(bool success, string message, string operation)
        {
            lock (gate)
            {
                configResults.Add((success, message, operation));
            }
        }

        public (bool Success, string Message, string Operation) WaitForConfigResult(int expectedCount)
        {
            WaitUntil(() => ConfigResults.Count >= expectedCount, $"{expectedCount} config result(s)");
            return ConfigResults[expectedCount - 1];
        }

        public void WaitForPostedCount(int expectedCount)
        {
            WaitUntil(() => Posted.Count >= expectedCount, $"{expectedCount} posted message(s)");
        }

        private static void WaitUntil(Func<bool> condition, string description)
        {
            var deadline = Environment.TickCount64 + 5000;
            while (Environment.TickCount64 < deadline)
            {
                if (condition())
                {
                    return;
                }

                Thread.Sleep(10);
            }

            throw new TimeoutException($"Timed out waiting for {description}.");
        }
    }
}
