using System.Text.Json.Nodes;
using WuGesture.App;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

public sealed partial class ExtensionManagerLoadingTests
{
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
}
