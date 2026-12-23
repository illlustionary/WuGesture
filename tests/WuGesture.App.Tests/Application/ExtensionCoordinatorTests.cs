using System.Drawing;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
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
            AppPaths.ResetForTests();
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

    [Fact]
    public void OpenExtensionsFolder_WithoutExtensionId_UsesExtensionsDirectory()
    {
        var calls = new List<(string Directory, string Label)>();
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, openDirectory: (directory, label) => calls.Add((directory, label)));

        coordinator.OpenExtensionsFolder("""{"type":"open-extensions-folder"}""");

        var call = Assert.Single(calls);
        Assert.Equal(AppPaths.ExtensionsDirectory, call.Directory);
        Assert.Equal("extensions-directory", call.Label);
        Assert.Empty(recorder.Posted);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("""{"type":"open-extensions-folder","extensionId":""}""")]
    [InlineData("""{"type":"open-extensions-folder","extensionId":"   "}""")]
    [InlineData("""{"type":"open-extensions-folder","extensionId":null}""")]
    [InlineData("""{"type":"open-extensions-folder","extensionId":123}""")]
    [InlineData("{not json")]
    public void OpenExtensionsFolder_BlankOrInvalidExtensionId_FallsBackToExtensionsDirectory(string json)
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var calls = new List<(string Directory, string Label)>();
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, openDirectory: (directory, label) => calls.Add((directory, label)));

        coordinator.OpenExtensionsFolder(json);

        var call = Assert.Single(calls);
        Assert.Equal(AppPaths.ExtensionsDirectory, call.Directory);
        Assert.Equal("extensions-directory", call.Label);
        Assert.Empty(recorder.Posted);
    }

    [Fact]
    public void OpenExtensionsFolder_KnownExtensionWithExistingDirectory_OpensExtensionDirectory()
    {
        using var temp = new TemporaryDirectory("WuGesture.ExtensionOpenFolderTests");
        ConfigureAppPaths(temp);
        var extensionDirectory = Path.Combine(
            AppPaths.ExtensionsDirectory,
            ExtensionTestEnvironment.DefaultExtensionId);
        Directory.CreateDirectory(extensionDirectory);
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var calls = new List<(string Directory, string Label)>();
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, openDirectory: (directory, label) => calls.Add((directory, label)));

        coordinator.OpenExtensionsFolder(
            """{"type":"open-extensions-folder","extensionId":" TEST.EXTENSION "}""");

        var call = Assert.Single(calls);
        Assert.Equal(extensionDirectory, call.Directory);
        Assert.Equal("extension-directory", call.Label);
        Assert.Empty(recorder.Posted);
    }

    [Fact]
    public void OpenExtensionsFolder_UnknownExtensionId_FallsBackToExtensionsDirectory()
    {
        using var temp = new TemporaryDirectory("WuGesture.ExtensionOpenFolderTests");
        ConfigureAppPaths(temp);
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var calls = new List<(string Directory, string Label)>();
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, openDirectory: (directory, label) => calls.Add((directory, label)));

        coordinator.OpenExtensionsFolder(
            """{"type":"open-extensions-folder","extensionId":"missing.extension"}""");

        var call = Assert.Single(calls);
        Assert.Equal(AppPaths.ExtensionsDirectory, call.Directory);
        Assert.Equal("extensions-directory", call.Label);
        Assert.False(Directory.Exists(Path.Combine(AppPaths.ExtensionsDirectory, "missing.extension")));
        Assert.Empty(recorder.Posted);
    }

    [Fact]
    public void OpenExtensionsFolder_KnownExtensionMissingDirectory_FallsBackWithoutCreatingDirectory()
    {
        using var temp = new TemporaryDirectory("WuGesture.ExtensionOpenFolderTests");
        ConfigureAppPaths(temp);
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var calls = new List<(string Directory, string Label)>();
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, openDirectory: (directory, label) => calls.Add((directory, label)));

        coordinator.OpenExtensionsFolder(
            """{"type":"open-extensions-folder","extensionId":"test.extension"}""");

        var call = Assert.Single(calls);
        Assert.Equal(AppPaths.ExtensionsDirectory, call.Directory);
        Assert.Equal("extensions-directory", call.Label);
        Assert.False(Directory.Exists(Path.Combine(
            AppPaths.ExtensionsDirectory,
            ExtensionTestEnvironment.DefaultExtensionId)));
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
        var handler = CreateStoreHandler(catalogJson);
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
        var handler = CreateStoreHandler(
            catalogJson,
            () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) });
        var recorder = new Recorder();
        var coordinator = CreateCoordinator(recorder, extensionStore: CreateStore(handler));

        coordinator.InstallExtension("""{"type":"install-extension","extensionId":"test.extension"}""");

        recorder.WaitForPostedCount(2);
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
        var handler = CreateStoreHandler(
            catalogJson,
            () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) });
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

    private static ExtensionCoordinator CreateCoordinator(
        Recorder recorder,
        Action? saveCurrent = null,
        Action<string, string>? openDirectory = null,
        Point cursor = default,
        ExtensionStore? extensionStore = null)
    {
        return new ExtensionCoordinator(
            () => null,
            recorder.PostJson,
            recorder.PostConfigResult,
            saveCurrent ?? (() => { }),
            openDirectory ?? ((_, _) => { }),
            action => action(),
            () => cursor,
            extensionStore);
    }

    private static void ConfigureAppPaths(TemporaryDirectory temp)
    {
        var localRoot = Path.Combine(temp.Path, "Local", "WuGesture");
        var roamingRoot = Path.Combine(temp.Path, "Roaming", "WuGesture");
        var programDirectory = Path.Combine(temp.Path, "Program");
        Directory.CreateDirectory(programDirectory);
        AppPaths.ConfigureForTests(localRoot, roamingRoot, programDirectory);
    }

    private const string StoreCatalogAssetUrl =
        "https://github.com/illlustionary/WuGesture-Extensions/releases/download/catalog/catalog.json";
    private const string StoreDownloadUrl =
        "https://github.com/illlustionary/WuGesture-Extensions/releases/download/v1.0.0/test.extension.zip";

    private ExtensionStore CreateStore(HttpMessageHandler handler, Version? hostVersion = null)
    {
        return new ExtensionStore(
            env.ExtensionsDirectory,
            hostVersion ?? new Version(1, 18, 0),
            handler);
    }

    private static string BuildCatalogJson(
        string id,
        string sha256,
        long size,
        object? keywords = null,
        string version = "1.0.0")
    {
        var plugin = new Dictionary<string, object?>
        {
            ["id"] = id,
            ["name"] = "测试扩展",
            ["version"] = version,
            ["author"] = "tester",
            ["description"] = "测试用扩展",
            ["license"] = "MIT",
            ["homepage"] = "",
            ["downloadUrl"] = StoreDownloadUrl,
            ["sha256"] = sha256,
            ["size"] = size,
            ["minHostVersion"] = "1.18.0",
            ["apiVersion"] = 1
        };
        if (keywords is not null)
        {
            plugin["keywords"] = keywords;
        }

        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["schemaVersion"] = 1,
            ["plugins"] = new[] { plugin }
        });
    }

    private static StubHttpMessageHandler CreateStoreHandler(string catalogJson, Func<HttpResponseMessage>? download = null)
    {
        return new StubHttpMessageHandler(request =>
        {
            var uri = request.RequestUri?.ToString() ?? "";
            if (uri == ExtensionStore.CatalogReleaseApiUrl)
            {
                var releases = new[]
                {
                    new Dictionary<string, object?>
                    {
                        ["draft"] = false,
                        ["prerelease"] = false,
                        ["assets"] = new object[]
                        {
                            new Dictionary<string, object?>
                            {
                                ["name"] = ExtensionStore.CatalogAssetName,
                                ["browser_download_url"] = StoreCatalogAssetUrl
                            }
                        }
                    }
                };
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(JsonSerializer.Serialize(releases), Encoding.UTF8, "application/json")
                };
            }

            if (uri == StoreCatalogAssetUrl)
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(catalogJson, Encoding.UTF8, "application/json")
                };
            }

            if (uri == StoreDownloadUrl && download is not null)
            {
                return download();
            }

            throw new InvalidOperationException($"Unexpected request: {uri}");
        });
    }

    private static byte[] BuildZip(params (string Name, byte[] Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = archive.CreateEntry(name);
                using var entryStream = entry.Open();
                entryStream.Write(content);
            }
        }

        return stream.ToArray();
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> responder;
        private readonly List<string> requests = [];

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            this.responder = responder;
        }

        public IReadOnlyList<string> Requests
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
                requests.Add(request.RequestUri?.ToString() ?? "");
            }

            return Task.FromResult(responder(request));
        }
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
