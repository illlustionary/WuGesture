using System.Runtime.Loader;
using WuGesture.App;
using WuGesture.App.Extensions;
using WuGesture.Extensibility;

namespace WuGesture.App.Tests.Extensions;

[Collection("Extensions")]
public sealed class ExtensionLoaderTests : IDisposable
{
    private static readonly Version HostVersion = new(2, 0, 0);
    private readonly ExtensionTestEnvironment env = new();
    private readonly List<LogEntry> logs = [];

    public void Dispose()
    {
        env.Dispose();
    }

    [Fact]
    public void Load_ValidPlugin_ReturnsLoadedLoaderWithSnapshotsAndActions()
    {
        var (manifest, entryAssemblyPath) = PreparePlugin();

        var result = ExtensionLoader.Load(manifest, entryAssemblyPath, RecordLog);

        Assert.Equal(ExtensionStatus.Loaded, result.Status);
        Assert.Null(result.Error);
        var loader = Assert.IsType<ExtensionLoader>(result.Loader);
        using (loader)
        {
            Assert.NotNull(loader.Instance);
            Assert.Collection(
                loader.Actions,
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

            Assert.True(loader.TryGetAction("echo", out var echo));
            Assert.NotNull(echo);
            Assert.Equal("echo", echo.Id);
            Assert.False(loader.TryGetAction("ECHO", out var wrongCase));
            Assert.Null(wrongCase);
            Assert.False(loader.TryGetAction("missing", out var missing));
            Assert.Null(missing);
        }

        Assert.Empty(logs);
    }

    [Fact]
    public void Dispose_CallsInstanceDisposeUnloadsContextAndIsIdempotent()
    {
        var (manifest, entryAssemblyPath) = PreparePlugin();
        var result = ExtensionLoader.Load(manifest, entryAssemblyPath, RecordLog);
        var loader = Assert.IsType<ExtensionLoader>(result.Loader);
        var instance = Assert.IsAssignableFrom<IWuGestureExtension>(loader.Instance);
        var context = AssemblyLoadContext.GetLoadContext(instance.GetType().Assembly);
        Assert.NotNull(context);
        Assert.NotSame(AssemblyLoadContext.Default, context);
        Assert.Empty(env.MarkerLines);

        loader.Dispose();
        loader.Dispose();

        Assert.Equal(["disposed"], env.MarkerLines);
        Assert.Null(loader.Instance);
        Assert.Empty(loader.Actions);
        Assert.False(loader.TryGetAction("echo", out var action));
        Assert.Null(action);
        Assert.Empty(logs);
    }

    [Fact]
    public void Dispose_AsyncDisposablePlugin_CallsSyncThenAsyncDispose()
    {
        var (manifest, entryAssemblyPath) = PreparePlugin(
            entryType: "WuGesture.ExtensionTestFixtures.AsyncDisposableExtension");
        var result = ExtensionLoader.Load(manifest, entryAssemblyPath, RecordLog);
        var loader = Assert.IsType<ExtensionLoader>(result.Loader);

        loader.Dispose();

        Assert.Equal(["disposed-sync", "disposed-async"], env.MarkerLines);
        Assert.Empty(logs);
    }

    [Fact]
    public void Load_MissingEntryAssembly_LogsWarningAndReturnsLoadFailed()
    {
        var (manifest, entryAssemblyPath) = PreparePlugin(
            entryAssembly: "Missing.dll",
            copyAssembly: false);

        var result = ExtensionLoader.Load(manifest, entryAssemblyPath, RecordLog);

        Assert.Equal(ExtensionStatus.LoadFailed, result.Status);
        Assert.Null(result.Loader);
        Assert.Contains("Missing.dll", result.Error);
        var log = Assert.Single(logs);
        Assert.Equal(AppLogLevel.Warning, log.Level);
        Assert.Equal("extension-assembly-missing", log.EventName);
        Assert.Null(log.Exception);
    }

    [Fact]
    public void Load_CorruptEntryAssembly_LogsErrorAndReturnsLoadFailed()
    {
        var directory = env.WriteDefaultPlugin(copyAssembly: false);
        File.WriteAllText(
            Path.Combine(directory, ExtensionTestEnvironment.PluginAssemblyFileName),
            "not a managed assembly");
        var (manifest, entryAssemblyPath) = ParsePlugin(directory);

        var result = ExtensionLoader.Load(manifest, entryAssemblyPath, RecordLog);

        Assert.Equal(ExtensionStatus.LoadFailed, result.Status);
        Assert.Null(result.Loader);
        Assert.Contains("加载扩展程序集失败", result.Error);
        var log = Assert.Single(logs);
        Assert.Equal(AppLogLevel.Error, log.Level);
        Assert.Equal("extension-load-failed", log.EventName);
        Assert.NotNull(log.Exception);
    }

    [Fact]
    public void Load_UnknownEntryType_ReturnsEntryNotFound()
    {
        var (manifest, entryAssemblyPath) = PreparePlugin(
            entryType: "WuGesture.ExtensionTestFixtures.DoesNotExist");

        var result = ExtensionLoader.Load(manifest, entryAssemblyPath, RecordLog);

        Assert.Equal(ExtensionStatus.EntryNotFound, result.Status);
        Assert.Null(result.Loader);
        Assert.Contains("DoesNotExist", result.Error);
        Assert.Empty(logs);
    }

    [Fact]
    public void Load_EntryTypeNotImplementingContract_ReturnsEntryNotFound()
    {
        var (manifest, entryAssemblyPath) = PreparePlugin(
            entryType: "WuGesture.ExtensionTestFixtures.NotAnExtension");

        var result = ExtensionLoader.Load(manifest, entryAssemblyPath, RecordLog);

        Assert.Equal(ExtensionStatus.EntryNotFound, result.Status);
        Assert.Null(result.Loader);
        Assert.Contains(nameof(IWuGestureExtension), result.Error);
        Assert.Empty(logs);
    }

    [Fact]
    public void Load_ThrowingConstructor_ReturnsInitFailed()
    {
        var (manifest, entryAssemblyPath) = PreparePlugin(
            entryType: "WuGesture.ExtensionTestFixtures.ThrowingCtorExtension");

        var result = ExtensionLoader.Load(manifest, entryAssemblyPath, RecordLog);

        Assert.Equal(ExtensionStatus.InitFailed, result.Status);
        Assert.Null(result.Loader);
        Assert.Contains("ctor failed", result.Error);
        Assert.Empty(logs);
    }

    [Fact]
    public void Load_ThrowingGetActions_DisposesConstructedInstanceAndReturnsInitFailed()
    {
        var (manifest, entryAssemblyPath) = PreparePlugin(
            entryType: "WuGesture.ExtensionTestFixtures.ThrowingGetActionsDisposableExtension");

        var result = ExtensionLoader.Load(manifest, entryAssemblyPath, RecordLog);

        Assert.Equal(ExtensionStatus.InitFailed, result.Status);
        Assert.Null(result.Loader);
        Assert.Contains("get actions failed after init", result.Error);
        Assert.Equal(["disposed-after-getactions"], env.MarkerLines);
        Assert.Empty(logs);
    }

    [Fact]
    public void Load_MixedActions_SkipsInvalidAndDuplicateActions()
    {
        var (manifest, entryAssemblyPath) = PreparePlugin(
            entryType: "WuGesture.ExtensionTestFixtures.MixedActionsExtension");

        var result = ExtensionLoader.Load(manifest, entryAssemblyPath, RecordLog);

        Assert.Equal(ExtensionStatus.Loaded, result.Status);
        var loader = Assert.IsType<ExtensionLoader>(result.Loader);
        using (loader)
        {
            var action = Assert.Single(loader.Actions);
            Assert.Equal("valid", action.Id);
            Assert.Equal("有效动作", action.DisplayName);
            Assert.Equal("可用", action.Description);
            Assert.True(loader.TryGetAction("valid", out var instance));
            Assert.NotNull(instance);
        }

        Assert.Empty(logs);
    }

    [Fact]
    public void Load_NullActions_ReturnsLoadedWithEmptyActions()
    {
        var (manifest, entryAssemblyPath) = PreparePlugin(
            entryType: "WuGesture.ExtensionTestFixtures.NullActionsExtension");

        var result = ExtensionLoader.Load(manifest, entryAssemblyPath, RecordLog);

        Assert.Equal(ExtensionStatus.Loaded, result.Status);
        var loader = Assert.IsType<ExtensionLoader>(result.Loader);
        using (loader)
        {
            Assert.Empty(loader.Actions);
            Assert.False(loader.TryGetAction("anything", out var action));
            Assert.Null(action);
        }

        Assert.Empty(logs);
    }

    private (ExtensionManifest Manifest, string EntryAssemblyPath) PreparePlugin(
        string? entryType = null,
        string? entryAssembly = null,
        bool copyAssembly = true)
    {
        var directory = env.WriteDefaultPlugin(
            entryType: entryType ?? ExtensionTestEnvironment.DefaultEntryType,
            entryAssembly: entryAssembly ?? ExtensionTestEnvironment.PluginAssemblyFileName,
            copyAssembly: copyAssembly);
        return ParsePlugin(directory);
    }

    private (ExtensionManifest Manifest, string EntryAssemblyPath) ParsePlugin(string directory)
    {
        var manifestJson = File.ReadAllText(Path.Combine(directory, "extension.json"));
        var parseResult = ExtensionManifest.Parse(manifestJson, directory, HostVersion);
        Assert.True(parseResult.IsValid, parseResult.Error);
        return (parseResult.Manifest!, parseResult.EntryAssemblyPath!);
    }

    private void RecordLog(AppLogLevel level, string eventName, string message, Exception? exception)
    {
        logs.Add(new LogEntry(level, eventName, message, exception));
    }

    private sealed record LogEntry(
        AppLogLevel Level,
        string EventName,
        string Message,
        Exception? Exception);
}
