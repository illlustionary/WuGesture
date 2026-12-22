using System.Drawing;
using WuGesture.App.Extensions;
using WuGesture.App.GestureEngine;
using WuGesture.App.Tests.Extensions;
using WuGesture.Extensibility;

namespace WuGesture.App.Tests;

/// <summary>
/// ActionExecutor 的扩展动作派发测试。ExtensionRuntime.Manager 与假插件标记路径都是进程级状态，
/// 因此加入禁止并行的 Extensions 集合，并在每个用例前保存、结束时恢复静态入口。
/// </summary>
[Collection("Extensions")]
public sealed class ActionExecutorExtensionTests : IDisposable
{
    private readonly ExtensionTestEnvironment env = new();
    private readonly ExtensionManager? previousManager = ExtensionRuntime.Manager;

    public void Dispose()
    {
        // 清理临时目录前先置空静态入口，避免残留的 Manager 引用阻碍插件程序集与目录释放。
        var managerToRestore = previousManager;
        ExtensionRuntime.Manager = null;
        try
        {
            env.Dispose();
        }
        finally
        {
            ExtensionRuntime.Manager = managerToRestore;
        }
    }

    [Fact]
    public void Execute_ExtensionAction_InvokesPluginWithTargetWindowAndLocation()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var rule = new GestureRule(
            [GestureDirection.Left],
            GestureConfigContract.Scopes.Global,
            "回显",
            new ExtensionAction(ExtensionTestEnvironment.DefaultExtensionId, "echo"));

        new ActionExecutor().Execute(rule, new IntPtr(0x1234), location: new Point(321, 654));

        Assert.Contains($"echo:1:{0x1234}:321:654", env.MarkerLines);
    }

    [Fact]
    public void Execute_ExtensionAction_MissingExtension_ThrowsWithError()
    {
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var rule = new GestureRule(
            [GestureDirection.Left],
            GestureConfigContract.Scopes.Global,
            "缺失扩展",
            new ExtensionAction("missing.extension", "echo"));

        var exception = Assert.Throws<InvalidOperationException>(
            () => new ActionExecutor().Execute(rule, IntPtr.Zero, location: new Point(1, 2)));

        Assert.Contains("未找到扩展", exception.Message);
        Assert.Contains("missing.extension", exception.Message);
    }

    [Fact]
    public void Execute_ExtensionAction_PluginThrows_ThrowsWithoutBreakingManager()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var rule = new GestureRule(
            [GestureDirection.Left],
            GestureConfigContract.Scopes.Global,
            "失败动作",
            new ExtensionAction(ExtensionTestEnvironment.DefaultExtensionId, "fail"));

        var exception = Assert.Throws<InvalidOperationException>(
            () => new ActionExecutor().Execute(rule, IntPtr.Zero, location: new Point(1, 2)));

        Assert.Contains("fail action threw", exception.Message);
        var snapshot = Assert.Single(manager.GetSnapshots());
        Assert.Equal(ExtensionStatus.Loaded, snapshot.Status);
        Assert.True(manager.TryExecute(
            ExtensionTestEnvironment.DefaultExtensionId,
            "echo",
            new ExtensionActionContext(),
            out _));
    }

    [Fact]
    public void Execute_ExtensionAction_DisabledExtension_ThrowsWithDisabledError()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager(
            initiallyDisabledIds: [ExtensionTestEnvironment.DefaultExtensionId]);
        manager.Load();
        ExtensionRuntime.Manager = manager;
        var rule = new GestureRule(
            [GestureDirection.Left],
            GestureConfigContract.Scopes.Global,
            "回显",
            new ExtensionAction(ExtensionTestEnvironment.DefaultExtensionId, "echo"));

        var exception = Assert.Throws<InvalidOperationException>(
            () => new ActionExecutor().Execute(rule, IntPtr.Zero, location: new Point(1, 2)));

        Assert.Contains("禁用", exception.Message);
        Assert.Contains(ExtensionTestEnvironment.DefaultExtensionId, exception.Message);
        Assert.Empty(env.MarkerLines);
    }

    [Fact]
    public void Execute_ExtensionAction_WithoutRuntimeManager_ThrowsNotInitialized()
    {
        var previous = ExtensionRuntime.Manager;
        try
        {
            ExtensionRuntime.Manager = null;
            var rule = new GestureRule(
                [GestureDirection.Left],
                GestureConfigContract.Scopes.Global,
                "回显",
                new ExtensionAction(ExtensionTestEnvironment.DefaultExtensionId, "echo"));

            var exception = Assert.Throws<InvalidOperationException>(
                () => new ActionExecutor().Execute(rule, IntPtr.Zero, location: new Point(1, 2)));

            Assert.Contains("扩展系统未初始化", exception.Message);
        }
        finally
        {
            ExtensionRuntime.Manager = previous;
        }
    }
}
