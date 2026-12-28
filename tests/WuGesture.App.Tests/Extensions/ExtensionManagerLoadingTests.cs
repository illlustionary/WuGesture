using System.Text.Json.Nodes;
using WuGesture.App;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

[Collection("Extensions")]
public sealed partial class ExtensionManagerLoadingTests : IDisposable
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
}
