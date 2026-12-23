using System.Text.Json.Nodes;
using WuGesture.App;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

[Collection("Extensions")]
public sealed class ExtensionManagerLoadingTests : IDisposable
{
    private static readonly Version HostVersion = new(1, 17, 0);
    private readonly ExtensionTestEnvironment env = new();

    public void Dispose()
    {
        env.Dispose();
    }

    [Fact]
    public void Load_ValidPlugin_ProducesLoadedSnapshotWithActions()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionTestEnvironment.DefaultExtensionId, snapshot.Id);
        Assert.Equal("测试扩展", snapshot.Name);
        Assert.Equal("1.0.0", snapshot.Version);
        Assert.Equal("tester", snapshot.Author);
        Assert.Equal("测试用扩展", snapshot.Description);
        Assert.Equal("MIT", snapshot.License);
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.Equal("loaded", snapshot.Status.ToWireString());
        Assert.True(snapshot.Enabled);
        Assert.Equal(1, snapshot.ApiVersion);
        Assert.Equal("1.0.0", snapshot.MinHostVersion);
        Assert.Null(snapshot.Error);
        Assert.Collection(
            snapshot.Actions,
            action =>
            {
                Assert.Equal("echo", action.Id);
                Assert.Equal("回显", action.DisplayName);
                Assert.Equal("记录调用次数与执行上下文", action.Description);
            },
            action =>
            {
                Assert.Equal("fail", action.Id);
                Assert.Equal("失败动作", action.DisplayName);
                Assert.Equal("总是抛出异常，用于验证宿主隔离", action.Description);
            });

        var directorySnapshot = manager.GetDirectorySnapshot();
        Assert.Equal(env.ExtensionsDirectory, directorySnapshot.ExtensionsDirectory);
        Assert.Single(directorySnapshot.Extensions);
    }

    [Fact]
    public void Load_MissingExtensionsDirectory_ReturnsEmptyWithoutCreatingDirectory()
    {
        var missingDirectory = Path.Combine(env.ExtensionsDirectory, "missing");
        using var manager = new ExtensionManager(missingDirectory, HostVersion);

        manager.Load();

        Assert.Empty(manager.GetSnapshots());
        Assert.False(Directory.Exists(missingDirectory));
        Assert.Equal(missingDirectory, manager.GetDirectorySnapshot().ExtensionsDirectory);
        Assert.Empty(manager.DisabledIds);
    }

    [Fact]
    public void Load_MissingManifestFile_ReturnsManifestInvalid()
    {
        env.CreatePluginDirectory("empty.extension");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal("empty.extension", snapshot.Id);
        Assert.Equal(ExtensionStatus.ManifestInvalid, snapshot.Status);
        Assert.Equal("manifestInvalid", snapshot.Status.ToWireString());
        Assert.True(snapshot.Enabled);
        Assert.NotNull(snapshot.Error);
        Assert.Contains("extension.json", snapshot.Error);
        Assert.Empty(snapshot.Actions);
    }

    [Fact]
    public void Load_InvalidManifestJson_ReturnsManifestInvalid()
    {
        env.WritePlugin("broken.extension", "{ broken json");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal("broken.extension", snapshot.Id);
        Assert.Equal(ExtensionStatus.ManifestInvalid, snapshot.Status);
        Assert.Contains("JSON", snapshot.Error);
    }

    [Fact]
    public void Load_MissingEntryAssembly_ReturnsLoadFailed()
    {
        env.WriteDefaultPlugin(entryAssembly: "Missing.dll", copyAssembly: false);
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.LoadFailed, snapshot.Status);
        Assert.Equal("loadFailed", snapshot.Status.ToWireString());
        Assert.Equal("测试扩展", snapshot.Name);
        Assert.True(snapshot.Enabled);
        Assert.Contains("Missing.dll", snapshot.Error);
        Assert.Empty(snapshot.Actions);
    }

    [Fact]
    public void Load_EntryTypeMissing_ReturnsEntryNotFound()
    {
        env.WriteDefaultPlugin(entryType: "WuGesture.TestExtensions.DoesNotExist");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.EntryNotFound, snapshot.Status);
        Assert.Equal("entryNotFound", snapshot.Status.ToWireString());
        Assert.Contains("DoesNotExist", snapshot.Error);
    }

    [Fact]
    public void Load_EntryTypeNotImplementingContract_ReturnsEntryNotFound()
    {
        env.WriteDefaultPlugin(entryType: "WuGesture.TestExtensions.NotAnExtension");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.EntryNotFound, snapshot.Status);
        Assert.NotNull(snapshot.Error);
    }

    [Fact]
    public void Load_ThrowingConstructor_ReturnsInitFailed()
    {
        env.WriteDefaultPlugin(entryType: "WuGesture.TestExtensions.ThrowingCtorExtension");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.InitFailed, snapshot.Status);
        Assert.Equal("initFailed", snapshot.Status.ToWireString());
        Assert.Contains("ctor failed", snapshot.Error);
    }

    [Fact]
    public void Load_ThrowingGetActions_ReturnsInitFailed()
    {
        env.WriteDefaultPlugin(entryType: "WuGesture.TestExtensions.ThrowingGetActionsExtension");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.InitFailed, snapshot.Status);
        Assert.Contains("get actions failed", snapshot.Error);
    }

    [Fact]
    public void Load_NullActions_ReturnsLoadedWithNoActions()
    {
        env.WriteDefaultPlugin(entryType: "WuGesture.TestExtensions.NullActionsExtension");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.Empty(snapshot.Actions);
    }

    [Fact]
    public void Load_MixedActions_SkipsInvalidAndDuplicateActions()
    {
        env.WriteDefaultPlugin(entryType: "WuGesture.TestExtensions.MixedActionsExtension");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        var action = Assert.Single(snapshot.Actions);
        Assert.Equal("valid", action.Id);
        Assert.Equal("有效动作", action.DisplayName);
    }

    [Fact]
    public void Load_ApiVersionTooHigh_ReturnsApiUnsupported()
    {
        env.WriteDefaultPlugin(apiVersion: 2);
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.ApiUnsupported, snapshot.Status);
        Assert.Equal("apiUnsupported", snapshot.Status.ToWireString());
        Assert.Equal("测试扩展", snapshot.Name);
        Assert.True(snapshot.Enabled);
        Assert.NotNull(snapshot.Error);
        Assert.Empty(snapshot.Actions);
    }

    [Fact]
    public void Load_HostVersionTooOld_ReturnsHostTooOld()
    {
        env.WriteDefaultPlugin(minHostVersion: "1.18.0");
        using var manager = env.CreateManager(hostVersion: HostVersion);
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.HostTooOld, snapshot.Status);
        Assert.Equal("hostTooOld", snapshot.Status.ToWireString());
        Assert.Equal("测试扩展", snapshot.Name);
        Assert.Contains("1.18.0", snapshot.Error);
    }

    [Fact]
    public void Load_DebugHostVersionZero_LoadsPluginWithHighMinHostVersion()
    {
        env.WriteDefaultPlugin(minHostVersion: "99.0.0");
        using var manager = env.CreateManager(hostVersion: new Version(0, 0, 0));
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
    }

    [Fact]
    public void Load_MultiplePlugins_IsolatesFailuresAndSortsById()
    {
        env.WritePlugin("bad.extension", "{ broken json");
        env.WriteDefaultPlugin("good.extension");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshots = manager.GetSnapshots();
        Assert.Equal(2, snapshots.Count);
        Assert.Equal("bad.extension", snapshots[0].Id);
        Assert.Equal(ExtensionStatus.ManifestInvalid, snapshots[0].Status);
        Assert.Equal("good.extension", snapshots[1].Id);
        Assert.Equal(ExtensionStatus.Loaded, snapshots[1].Status);
        Assert.Equal(2, snapshots[1].Actions.Count);
    }

    [Fact]
    public void Load_DuplicateIds_KeepsFirstAndIgnoresLater()
    {
        var directory = env.WriteDefaultPlugin("dup.extension");
        var loggedEvents = new List<string>();
        using var manager = new ExtensionManager(
            env.ExtensionsDirectory,
            HostVersion,
            initiallyDisabledIds: null,
            log: (level, eventName, message, exception) => loggedEvents.Add(eventName),
            enumeratePluginDirectories: _ => [directory, directory]);

        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal("dup.extension", snapshot.Id);
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.Equal(1, loggedEvents.Count(eventName => eventName == "extension-loaded"));
        Assert.Equal(1, loggedEvents.Count(eventName => eventName == "extension-duplicate-id"));
    }

    [Fact]
    public void Load_InitiallyDisabledId_ShowsDisabledWithoutLoading()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager(initiallyDisabledIds: [ExtensionTestEnvironment.DefaultExtensionId]);
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Disabled, snapshot.Status);
        Assert.Equal("disabled", snapshot.Status.ToWireString());
        Assert.False(snapshot.Enabled);
        Assert.Equal("测试扩展", snapshot.Name);
        Assert.Null(snapshot.Error);
        Assert.Empty(snapshot.Actions);
        Assert.Equal(ExtensionTestEnvironment.DefaultExtensionId, Assert.Single(manager.DisabledIds));
        Assert.Empty(env.MarkerLines);
    }

    [Fact]
    public void Load_OtherPluginDirectoryEntriesAreSortedById()
    {
        env.WriteDefaultPlugin("zeta.extension");
        env.WriteDefaultPlugin("alpha.extension");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshots = manager.GetSnapshots();
        Assert.Equal(["alpha.extension", "zeta.extension"], snapshots.Select(snapshot => snapshot.Id));
    }

    [Fact]
    public void Reload_KeepsDisabledStateAndLoadsNewPlugin()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager(initiallyDisabledIds: [ExtensionTestEnvironment.DefaultExtensionId]);
        manager.Load();
        env.WriteDefaultPlugin("second.extension");

        var changed = manager.Reload();

        Assert.True(changed);
        var snapshots = manager.GetSnapshots();
        Assert.Equal(["second.extension", ExtensionTestEnvironment.DefaultExtensionId], snapshots.Select(snapshot => snapshot.Id));
        Assert.Equal(ExtensionStatus.Loaded, snapshots[0].Status);
        Assert.True(snapshots[0].Enabled);
        Assert.Equal(ExtensionStatus.Disabled, snapshots[1].Status);
        Assert.False(snapshots[1].Enabled);
        Assert.Equal([ExtensionTestEnvironment.DefaultExtensionId], manager.DisabledIds);
        Assert.Empty(env.MarkerLines);
    }

    [Fact]
    public void Reload_PicksUpNewPluginAndDisposesPreviousInstance()
    {
        using var manager = env.CreateManager();
        manager.Load();
        Assert.Empty(manager.GetSnapshots());

        env.WriteDefaultPlugin();
        Assert.True(manager.Reload());
        Assert.Equal(ExtensionStatus.Loaded, Assert.Single(manager.GetSnapshots()).Status);

        Assert.False(manager.Reload());
        Assert.Equal(ExtensionStatus.Loaded, Assert.Single(manager.GetSnapshots()).Status);
        Assert.Equal(["disposed"], env.MarkerLines);
    }

    [Fact]
    public void Reload_NoChanges_ReturnsFalse()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        Assert.Equal(ExtensionStatus.Loaded, Assert.Single(manager.GetSnapshots()).Status);

        Assert.False(manager.Reload());
        Assert.Equal(ExtensionStatus.Loaded, Assert.Single(manager.GetSnapshots()).Status);
    }

    [Fact]
    public void Reload_MissingDirectory_ReturnsFalse()
    {
        var missingDirectory = Path.Combine(env.ExtensionsDirectory, "missing");
        using var manager = new ExtensionManager(missingDirectory, HostVersion);
        manager.Load();

        Assert.False(manager.Reload());
        Assert.Empty(manager.GetSnapshots());
    }

    [Fact]
    public void Reload_DisposedManager_ReturnsFalse()
    {
        env.WriteDefaultPlugin();
        var manager = env.CreateManager();
        manager.Load();
        manager.Dispose();

        Assert.False(manager.Reload());
        Assert.Empty(manager.GetSnapshots());
    }

    [Fact]
    public void Reload_SameVersionContentReplaced_ReturnsTrue()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        var snapshot = Assert.Single(manager.GetSnapshots());

        // 清单不变（同 id / 同版本），只替换目录内文件内容；快照相同但文件指纹变化。
        var directory = Path.Combine(env.ExtensionsDirectory, ExtensionTestEnvironment.DefaultExtensionId);
        File.WriteAllText(Path.Combine(directory, "notes.txt"), "替换后的内容");

        Assert.True(manager.Reload());
        var reloaded = Assert.Single(manager.GetSnapshots());
        Assert.Equal(snapshot.Id, reloaded.Id);
        Assert.Equal(snapshot.Version, reloaded.Version);
        Assert.Equal(ExtensionStatus.Loaded, reloaded.Status);
    }

    [Fact]
    public void Reload_ManifestVersionChanged_ReturnsTrue()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        Assert.Equal("1.0.0", Assert.Single(manager.GetSnapshots()).Version);

        var updatedManifest = ExtensionTestEnvironment.BuildManifest(version: "1.0.1");
        env.WritePlugin(ExtensionTestEnvironment.DefaultExtensionId, updatedManifest, copyAssembly: false);

        Assert.True(manager.Reload());
        Assert.Equal("1.0.1", Assert.Single(manager.GetSnapshots()).Version);
    }

    [Fact]
    public void Reload_AfterToggleDisabled_KeepsDisabledStateAndReturnsFalse()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        Assert.True(manager.SetEnabled(ExtensionTestEnvironment.DefaultExtensionId, enabled: false));

        Assert.False(manager.Reload());
        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Disabled, snapshot.Status);
        Assert.False(snapshot.Enabled);
    }

    [Fact]
    public void SetEnabled_UnknownId_ReturnsFalse()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();

        Assert.False(manager.SetEnabled("missing.extension", enabled: false));
        Assert.False(manager.SetEnabled("missing.extension", enabled: true));
    }

    [Fact]
    public void Load_ManifestKeywords_AreCarriedInSnapshot()
    {
        var json = ExtensionTestEnvironment.MutateManifest(node =>
            node["keywords"] = new JsonArray("  自动隐藏  ", "任务栏", "", "任务栏", "TAIL"));
        env.WritePlugin(ExtensionTestEnvironment.DefaultExtensionId, json);
        using var manager = env.CreateManager();

        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.Equal(["自动隐藏", "任务栏", "TAIL"], snapshot.Keywords);
    }

    [Fact]
    public void Load_InitiallyDisabledExtension_KeepsKeywordsInDisabledSnapshot()
    {
        var json = ExtensionTestEnvironment.MutateManifest(node =>
            node["keywords"] = new JsonArray("手势", "任务栏"));
        env.WritePlugin(ExtensionTestEnvironment.DefaultExtensionId, json);
        using var manager = env.CreateManager(initiallyDisabledIds: [ExtensionTestEnvironment.DefaultExtensionId]);

        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Disabled, snapshot.Status);
        Assert.False(snapshot.Enabled);
        Assert.Equal(["手势", "任务栏"], snapshot.Keywords);
        Assert.Empty(env.MarkerLines);
    }

    [Fact]
    public void Load_ManifestWithoutKeywords_ReturnsEmptyKeywordList()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();

        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.Empty(snapshot.Keywords);
    }
}
