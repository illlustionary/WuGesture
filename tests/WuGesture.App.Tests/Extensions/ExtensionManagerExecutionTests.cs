using System.Runtime.Loader;
using System.Text.Json.Nodes;
using WuGesture.App;
using WuGesture.App.Extensions;
using WuGesture.Extensibility;

namespace WuGesture.App.Tests.Extensions;

[Collection("Extensions")]
public sealed class ExtensionManagerExecutionTests : IDisposable
{
    private readonly ExtensionTestEnvironment env = new();

    public void Dispose()
    {
        env.Dispose();
    }

    [Fact]
    public void TryExecute_EchoAction_SucceedsWritesMarkerAndPassesContext()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();

        var toasts = new List<(string Message, int Duration)>();
        var context = new ExtensionActionContext
        {
            TargetWindow = new IntPtr(1234),
            CursorX = 10,
            CursorY = 20,
#pragma warning disable CS0618 // ShowToast 已标记 Obsolete；仍验证宿主原样透传上下文。
            ShowToast = (message, duration) => toasts.Add((message, duration))
#pragma warning restore CS0618
        };

        var succeeded = manager.TryExecute(ExtensionTestEnvironment.DefaultExtensionId, "echo", context, out var error);

        Assert.True(succeeded);
        Assert.Equal("", error);
        Assert.Contains("echo:1:1234:10:20", env.MarkerLines);
        var toast = Assert.Single(toasts);
        Assert.Equal("echo:1", toast.Message);
        Assert.Equal(1000, toast.Duration);

        var secondContext = new ExtensionActionContext { TargetWindow = new IntPtr(99), CursorX = -1, CursorY = 5 };
        Assert.True(manager.TryExecute(ExtensionTestEnvironment.DefaultExtensionId, "echo", secondContext, out _));
        Assert.Contains("echo:2:99:-1:5", env.MarkerLines);
    }

    [Fact]
    public void TryExecute_UnknownExtension_ReturnsFalseWithError()
    {
        using var manager = env.CreateManager();
        manager.Load();

        var succeeded = manager.TryExecute("missing.extension", "echo", new ExtensionActionContext(), out var error);

        Assert.False(succeeded);
        Assert.Contains("missing.extension", error);
    }

    [Fact]
    public void TryExecute_UnknownAction_ReturnsFalseWithError()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();

        var succeeded = manager.TryExecute(
            ExtensionTestEnvironment.DefaultExtensionId,
            "missing-action",
            new ExtensionActionContext(),
            out var error);

        Assert.False(succeeded);
        Assert.Contains("missing-action", error);
    }

    [Fact]
    public void TryExecute_FailingAction_ReturnsFalseWithoutThrowing()
    {
        env.WriteDefaultPlugin();
        var loggedEvents = new List<string>();
        using var manager = env.CreateManager(log: (level, eventName, message, exception) => loggedEvents.Add(eventName));
        manager.Load();

        var succeeded = manager.TryExecute(
            ExtensionTestEnvironment.DefaultExtensionId,
            "fail",
            new ExtensionActionContext(),
            out var error);

        Assert.False(succeeded);
        Assert.Contains("fail action threw", error);
        Assert.Contains("extension-execute-failed", loggedEvents);
    }

    [Fact]
    public void SetEnabled_DisablesAndDisposesThenReenableReloads()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        var id = ExtensionTestEnvironment.DefaultExtensionId;

        Assert.True(manager.SetEnabled(id, enabled: false));

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Disabled, snapshot.Status);
        Assert.False(snapshot.Enabled);
        Assert.Empty(snapshot.Actions);
        Assert.Null(snapshot.Error);
        Assert.Equal(["disposed"], env.MarkerLines);
        Assert.Equal(id, Assert.Single(manager.DisabledIds));
        Assert.False(manager.TryExecute(id, "echo", new ExtensionActionContext(), out var disabledError));
        Assert.Contains("禁用", disabledError);

        Assert.True(manager.SetEnabled(id, enabled: true));

        snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.True(snapshot.Enabled);
        Assert.Equal(2, snapshot.Actions.Count);
        Assert.Empty(manager.DisabledIds);
        Assert.True(manager.TryExecute(id, "echo", new ExtensionActionContext(), out var error));
        Assert.Equal("", error);
        Assert.Contains("echo:1:0:0:0", env.MarkerLines);
    }

    [Fact]
    public void SetEnabled_RetriesLoadFailedExtension()
    {
        var directory = env.WriteDefaultPlugin(copyAssembly: false);
        using var manager = env.CreateManager();
        manager.Load();
        var id = ExtensionTestEnvironment.DefaultExtensionId;
        Assert.Equal(ExtensionStatus.LoadFailed, Assert.Single(manager.GetSnapshots()).Status);

        File.Copy(
            Path.Combine(AppContext.BaseDirectory, ExtensionTestEnvironment.PluginAssemblyFileName),
            Path.Combine(directory, ExtensionTestEnvironment.PluginAssemblyFileName));

        Assert.True(manager.SetEnabled(id, enabled: true));

        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.True(snapshot.Enabled);
    }

    [Fact]
    public void Dispose_DisposesLoadedInstancesAndIsIdempotent()
    {
        env.WriteDefaultPlugin();
        var manager = env.CreateManager();
        manager.Load();
        var id = ExtensionTestEnvironment.DefaultExtensionId;
        Assert.Empty(env.MarkerLines);

        manager.Dispose();

        Assert.Equal(["disposed"], env.MarkerLines);
        Assert.Empty(manager.GetSnapshots());
        Assert.False(manager.TryExecute(id, "echo", new ExtensionActionContext(), out var error));
        Assert.Equal("扩展系统已释放", error);
        Assert.False(manager.SetEnabled(id, enabled: false));

        manager.Dispose();
        manager.Load();
        manager.Reload();
        Assert.Equal(["disposed"], env.MarkerLines);
        Assert.Empty(manager.GetSnapshots());
    }

    [Fact]
    public void DisableAfterReenable_DisposesEachLoadedInstance()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        var id = ExtensionTestEnvironment.DefaultExtensionId;

        Assert.True(manager.SetEnabled(id, enabled: false));
        Assert.True(manager.SetEnabled(id, enabled: true));
        Assert.True(manager.SetEnabled(id, enabled: false));

        Assert.Equal(2, env.MarkerLines.Count(line => line == "disposed"));
    }

    [Fact]
    public void ExtensionRuntime_WithoutManager_ReturnsNotInitialized()
    {
        var previous = ExtensionRuntime.Manager;
        try
        {
            ExtensionRuntime.Manager = null;

            Assert.False(
                ExtensionRuntime.TryExecute(
                    ExtensionTestEnvironment.DefaultExtensionId,
                    "echo",
                    new ExtensionActionContext(),
                    out var notInitializedError));
            Assert.Equal("扩展系统未初始化", notInitializedError);

            env.WriteDefaultPlugin();
            using var manager = env.CreateManager();
            manager.Load();
            ExtensionRuntime.Manager = manager;

            Assert.True(
                ExtensionRuntime.TryExecute(
                    ExtensionTestEnvironment.DefaultExtensionId,
                    "echo",
                    new ExtensionActionContext(),
                    out var executionError));
            Assert.Equal("", executionError);
        }
        finally
        {
            ExtensionRuntime.Manager = previous;
        }
    }

    [Fact]
    public void SetEnabled_DisableAndReenable_PreservesKeywords()
    {
        var json = ExtensionTestEnvironment.MutateManifest(node =>
            node["keywords"] = new JsonArray("手势", "任务栏"));
        env.WritePlugin(ExtensionTestEnvironment.DefaultExtensionId, json);
        using var manager = env.CreateManager();
        manager.Load();
        var id = ExtensionTestEnvironment.DefaultExtensionId;

        Assert.True(manager.SetEnabled(id, enabled: false));
        Assert.Equal(["手势", "任务栏"], Assert.Single(manager.GetSnapshots()).Keywords);

        Assert.True(manager.SetEnabled(id, enabled: true));
        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.Equal(["手势", "任务栏"], snapshot.Keywords);
    }

    [Fact]
    public void LoadedPlugin_ResolvesContractFromDefaultContextAndKeepsTypeIdentity()
    {
        var directory = env.WriteDefaultPlugin();
        var manifestJson = File.ReadAllText(Path.Combine(directory, "extension.json"));
        var parseResult = ExtensionManifest.Parse(manifestJson, directory, new Version(2, 0, 0));
        Assert.True(parseResult.IsValid);

        var loadResult = ExtensionLoader.Load(
            parseResult.Manifest!,
            parseResult.EntryAssemblyPath!,
            (level, eventName, message, exception) => { });
        Assert.Equal(ExtensionStatus.Loaded, loadResult.Status);
        using var loader = Assert.IsType<ExtensionLoader>(loadResult.Loader);

        var instance = Assert.IsAssignableFrom<IWuGestureExtension>(loader.Instance);
        var contractInterface = instance.GetType()
            .GetInterfaces()
            .Single(type => type.Name == nameof(IWuGestureExtension));
        Assert.Same(typeof(IWuGestureExtension), contractInterface);
        Assert.Same(typeof(IWuGestureExtension).Assembly, contractInterface.Assembly);
        Assert.Equal(
            AssemblyLoadContext.Default,
            AssemblyLoadContext.GetLoadContext(typeof(IWuGestureExtension).Assembly));

        var pluginContext = AssemblyLoadContext.GetLoadContext(instance.GetType().Assembly);
        Assert.NotNull(pluginContext);
        Assert.NotSame(AssemblyLoadContext.Default, pluginContext);

        Assert.True(loader.TryGetAction("echo", out var action));
        var echoAction = Assert.IsAssignableFrom<IExtensionAction>(action);
        var actionInterface = echoAction.GetType()
            .GetInterfaces()
            .Single(type => type.Name == nameof(IExtensionAction));
        Assert.Same(typeof(IExtensionAction), actionInterface);
        Assert.Equal(
            AssemblyLoadContext.Default,
            AssemblyLoadContext.GetLoadContext(actionInterface.Assembly));
    }
}
