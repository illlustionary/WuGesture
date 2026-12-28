using System.Drawing;
using System.Text.Json;
using WuGesture.App;
using WuGesture.App.Extensions;
using WuGesture.App.Tests.Extensions;

namespace WuGesture.App.Tests;

public sealed partial class ExtensionCoordinatorTests
{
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
}
