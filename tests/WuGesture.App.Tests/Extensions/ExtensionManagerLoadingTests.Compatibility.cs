using System.Text.Json.Nodes;
using WuGesture.App;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

public sealed partial class ExtensionManagerLoadingTests
{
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
}
