using WuGesture.App;
using WuGesture.App.Extensions;
using WuGesture.Extensibility;

namespace WuGesture.App.Tests.Extensions;

[Collection("Extensions")]
public sealed class ExtensionManagerUninstallTests : IDisposable
{
    private readonly ExtensionTestEnvironment env = new();

    public void Dispose()
    {
        env.Dispose();
    }

    [Fact]
    public void Uninstall_LoadedExtension_RemovesEntryDisposesInstanceAndDeletesDirectory()
    {
        var directory = env.WriteDefaultPlugin();
        var loggedEvents = new List<(AppLogLevel Level, string EventName, string Message)>();
        using var manager = env.CreateManager(
            log: (level, eventName, message, exception) => loggedEvents.Add((level, eventName, message)));
        manager.Load();
        var id = ExtensionTestEnvironment.DefaultExtensionId;
        Assert.Equal(ExtensionStatus.Loaded, Assert.Single(manager.GetSnapshots()).Status);

        var uninstalled = manager.Uninstall(id, out var error);

        Assert.True(uninstalled);
        Assert.Equal("", error);
        Assert.False(Directory.Exists(directory));
        Assert.Empty(manager.GetSnapshots());
        Assert.Empty(manager.DisabledIds);
        Assert.Equal(["disposed"], env.MarkerLines);
        Assert.False(manager.TryExecute(id, "echo", new ExtensionActionContext(), out var executeError));
        Assert.Contains("未找到扩展", executeError);

        var log = Assert.Single(loggedEvents, entry => entry.EventName == "extension-uninstalled");
        Assert.Equal(AppLogLevel.Information, log.Level);
        Assert.Contains(id, log.Message);
        Assert.Contains(directory, log.Message);
        Assert.DoesNotContain(loggedEvents, entry => entry.EventName == "extension-uninstall-failed");

        // 卸载后重载不应再发现已删除的扩展目录。
        manager.Reload();
        Assert.Empty(manager.GetSnapshots());
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public void Uninstall_UnknownId_ReturnsFalseAndKeepsExistingExtensions()
    {
        var directory = env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();

        var uninstalled = manager.Uninstall("missing.extension", out var error);

        Assert.False(uninstalled);
        Assert.Contains("未找到扩展", error);
        Assert.Contains("missing.extension", error);
        Assert.True(Directory.Exists(directory));
        Assert.Equal(ExtensionStatus.Loaded, Assert.Single(manager.GetSnapshots()).Status);
        Assert.Empty(env.MarkerLines);
    }

    [Fact]
    public void Uninstall_EmptyManager_ReturnsFalseWithNotFoundError()
    {
        using var manager = env.CreateManager();

        Assert.False(manager.Uninstall("missing.extension", out var error));
        Assert.Contains("未找到扩展", error);
    }

    [Fact]
    public void Uninstall_IdMatchingIsCaseInsensitive()
    {
        var directory = env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();

        var uninstalled = manager.Uninstall("TEST.Extension", out var error);

        Assert.True(uninstalled);
        Assert.Equal("", error);
        Assert.False(Directory.Exists(directory));
        Assert.Empty(manager.GetSnapshots());
    }

    [Fact]
    public void Uninstall_DisabledExtension_ClearsDisabledIdsAndDeletesDirectory()
    {
        var directory = env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        var id = ExtensionTestEnvironment.DefaultExtensionId;
        Assert.True(manager.SetEnabled(id, enabled: false));
        Assert.Equal([id], manager.DisabledIds);

        var uninstalled = manager.Uninstall(id, out var error);

        Assert.True(uninstalled);
        Assert.Equal("", error);
        Assert.Empty(manager.DisabledIds);
        Assert.Empty(manager.GetSnapshots());
        Assert.False(Directory.Exists(directory));
        Assert.Equal(["disposed"], env.MarkerLines);
    }

    [Fact]
    public void Uninstall_InitiallyDisabledExtension_ClearsDisabledIdIgnoringCase()
    {
        var directory = env.WriteDefaultPlugin();
        using var manager = env.CreateManager(initiallyDisabledIds: ["TEST.Extension"]);
        manager.Load();
        Assert.Equal(["TEST.Extension"], manager.DisabledIds);

        var uninstalled = manager.Uninstall(ExtensionTestEnvironment.DefaultExtensionId, out var error);

        Assert.True(uninstalled);
        Assert.Equal("", error);
        Assert.Empty(manager.DisabledIds);
        Assert.Empty(manager.GetSnapshots());
        Assert.False(Directory.Exists(directory));
        Assert.Empty(env.MarkerLines);
    }

    [Fact]
    public void Uninstall_AfterDispose_ReturnsFalseWithDisposedError()
    {
        var directory = env.WriteDefaultPlugin();
        var manager = env.CreateManager();
        manager.Load();
        manager.Dispose();

        var uninstalled = manager.Uninstall(ExtensionTestEnvironment.DefaultExtensionId, out var error);

        Assert.False(uninstalled);
        Assert.Equal("扩展系统已释放", error);
        Assert.True(Directory.Exists(directory));
    }

    [Fact]
    public void Uninstall_OneOfMultiplePlugins_RemovesOnlyTarget()
    {
        var removedDirectory = env.WriteDefaultPlugin("alpha.extension");
        var keptDirectory = env.WriteDefaultPlugin("zeta.extension");
        using var manager = env.CreateManager();
        manager.Load();
        Assert.Equal(2, manager.GetSnapshots().Count);

        var uninstalled = manager.Uninstall("alpha.extension", out var error);

        Assert.True(uninstalled);
        Assert.Equal("", error);
        Assert.False(Directory.Exists(removedDirectory));
        Assert.True(Directory.Exists(keptDirectory));
        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal("zeta.extension", snapshot.Id);
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.True(manager.TryExecute("zeta.extension", "echo", new ExtensionActionContext(), out var executeError));
        Assert.Equal("", executeError);
        Assert.Contains("echo:1:0:0:0", env.MarkerLines);
    }

    [Fact]
    public void Uninstall_InvalidManifestEntry_RemovesEntryAndDeletesDirectory()
    {
        var directory = env.WritePlugin("broken.extension", "{ broken json");
        using var manager = env.CreateManager();
        manager.Load();
        Assert.Equal(ExtensionStatus.ManifestInvalid, Assert.Single(manager.GetSnapshots()).Status);

        var uninstalled = manager.Uninstall("broken.extension", out var error);

        Assert.True(uninstalled);
        Assert.Equal("", error);
        Assert.Empty(manager.GetSnapshots());
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public void Uninstall_DirectoryAlreadyMissing_RemovesEntryAndReturnsTrue()
    {
        // 未加载程序集的条目，目录可在卸载前被外部删除；此时仍应移除条目并视为卸载成功。
        var directory = env.WritePlugin("broken.extension", "{ broken json", copyAssembly: false);
        using var manager = env.CreateManager();
        manager.Load();
        Directory.Delete(directory, recursive: true);

        var uninstalled = manager.Uninstall("broken.extension", out var error);

        Assert.True(uninstalled);
        Assert.Equal("", error);
        Assert.Empty(manager.GetSnapshots());
    }
}
