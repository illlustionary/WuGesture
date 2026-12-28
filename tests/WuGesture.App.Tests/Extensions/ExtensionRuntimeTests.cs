using WuGesture.App.Extensions;
using WuGesture.Extensibility;

namespace WuGesture.App.Tests.Extensions;

[Collection("Extensions")]
public sealed class ExtensionRuntimeTests : IDisposable
{
    private readonly ExtensionTestEnvironment env = new();
    private readonly ExtensionManager? previousManager = ExtensionRuntime.Manager;

    public ExtensionRuntimeTests()
    {
        ExtensionRuntime.Manager = null;
    }

    public void Dispose()
    {
        ExtensionRuntime.Manager = previousManager;
        env.Dispose();
    }

    [Fact]
    public void TryExecute_WithoutManager_ReturnsNotInitializedError()
    {
        var succeeded = ExtensionRuntime.TryExecute(
            ExtensionTestEnvironment.DefaultExtensionId,
            "echo",
            new ExtensionActionContext(),
            out var error);

        Assert.False(succeeded);
        Assert.Equal("扩展系统未初始化", error);
    }

    [Fact]
    public void TryExecute_WithManager_DelegatesSuccessAndFailurePaths()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;

        var context = new ExtensionActionContext
        {
            TargetWindow = new IntPtr(4321),
            CursorX = 7,
            CursorY = 8
        };
        var succeeded = ExtensionRuntime.TryExecute(
            ExtensionTestEnvironment.DefaultExtensionId,
            "echo",
            context,
            out var successError);

        Assert.True(succeeded);
        Assert.Equal("", successError);
        Assert.Contains("echo:1:4321:7:8", env.MarkerLines);

        var failed = ExtensionRuntime.TryExecute(
            ExtensionTestEnvironment.DefaultExtensionId,
            "fail",
            new ExtensionActionContext(),
            out var failError);

        Assert.False(failed);
        Assert.Contains("fail action threw", failError);

        var missing = ExtensionRuntime.TryExecute(
            "missing.extension",
            "echo",
            new ExtensionActionContext(),
            out var missingError);

        Assert.False(missing);
        Assert.NotEqual("", missingError);
    }

    [Fact]
    public void Manager_RoundTripsAssignedInstanceAndNull()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();

        ExtensionRuntime.Manager = manager;
        Assert.Same(manager, ExtensionRuntime.Manager);

        ExtensionRuntime.Manager = null;
        Assert.Null(ExtensionRuntime.Manager);
    }
}
