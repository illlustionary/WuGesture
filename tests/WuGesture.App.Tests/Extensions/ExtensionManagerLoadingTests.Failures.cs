using System.Text.Json.Nodes;
using WuGesture.App;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

public sealed partial class ExtensionManagerLoadingTests
{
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
        env.WriteDefaultPlugin(entryType: "WuGesture.ExtensionTestFixtures.DoesNotExist");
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
        env.WriteDefaultPlugin(entryType: "WuGesture.ExtensionTestFixtures.NotAnExtension");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.EntryNotFound, snapshot.Status);
        Assert.NotNull(snapshot.Error);
    }

    [Fact]
    public void Load_ThrowingConstructor_ReturnsInitFailed()
    {
        env.WriteDefaultPlugin(entryType: "WuGesture.ExtensionTestFixtures.ThrowingCtorExtension");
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
        env.WriteDefaultPlugin(entryType: "WuGesture.ExtensionTestFixtures.ThrowingGetActionsExtension");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.InitFailed, snapshot.Status);
        Assert.Contains("get actions failed", snapshot.Error);
    }

    [Fact]
    public void Load_NullActions_ReturnsLoadedWithNoActions()
    {
        env.WriteDefaultPlugin(entryType: "WuGesture.ExtensionTestFixtures.NullActionsExtension");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.Empty(snapshot.Actions);
    }

    [Fact]
    public void Load_MixedActions_SkipsInvalidAndDuplicateActions()
    {
        env.WriteDefaultPlugin(entryType: "WuGesture.ExtensionTestFixtures.MixedActionsExtension");
        using var manager = env.CreateManager();
        manager.Load();

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        var action = Assert.Single(snapshot.Actions);
        Assert.Equal("valid", action.Id);
        Assert.Equal("有效动作", action.DisplayName);
    }
}
