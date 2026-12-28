using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class ActionDispatcherTests
{
    private static readonly IntPtr InvalidWindow = new(0x7FFF1234);

    [Fact]
    public void Dispatch_UnresolvedStartWindow_ReturnsStartWindowUnresolvedWithoutPosting()
    {
        var posted = new List<Action>();
        var dispatcher = CreateDispatcher(post: posted.Add);

        var backgroundResult = dispatcher.Dispatch(
            CreateRule(new HotkeyAction([Keys.Escape])),
            usesStartWindow: true,
            startWindow: IntPtr.Zero,
            sessionId: 1,
            path: [new Point(10, 20)],
            pattern: [GestureDirection.Right]);
        var immediateResult = dispatcher.Dispatch(
            CreateRule(new NoopAction()),
            usesStartWindow: true,
            startWindow: IntPtr.Zero,
            sessionId: 2,
            path: [],
            pattern: [GestureDirection.Right]);

        Assert.Equal(ActionDispatchOutcome.StartWindowUnresolved, backgroundResult.Outcome);
        Assert.Equal(backgroundResult.TargetCheckedAt, backgroundResult.ForegroundActivatedAt);
        Assert.Equal(ActionDispatchOutcome.StartWindowUnresolved, immediateResult.Outcome);
        Assert.Equal(immediateResult.TargetCheckedAt, immediateResult.ForegroundActivatedAt);
        Assert.Empty(posted);
    }

    [Fact]
    public void Dispatch_WindowControlToNonApplicationWindow_IsIgnored()
    {
        var dispatcher = CreateDispatcher();

        var result = dispatcher.Dispatch(
            CreateRule(new WindowControlAction(WindowControlOperation.Minimize)),
            usesStartWindow: true,
            startWindow: InvalidWindow,
            sessionId: 3,
            path: [],
            pattern: [GestureDirection.Right]);

        Assert.Equal(ActionDispatchOutcome.NonApplicationWindowControlIgnored, result.Outcome);
        Assert.Equal(result.TargetCheckedAt, result.ForegroundActivatedAt);
    }

    [Fact]
    public void Dispatch_NonBackgroundAction_ExecutesSynchronously()
    {
        var posted = new List<Action>();
        var dispatcher = CreateDispatcher(post: posted.Add);

        var result = dispatcher.Dispatch(
            CreateRule(new NoopAction()),
            usesStartWindow: false,
            startWindow: IntPtr.Zero,
            sessionId: 4,
            path: [new Point(1, 2)],
            pattern: [GestureDirection.Right]);

        Assert.Equal(ActionDispatchOutcome.Executed, result.Outcome);
        Assert.True(result.ForegroundActivatedAt >= result.TargetCheckedAt);
        Assert.Empty(posted);
    }

    [Fact]
    public void Dispatch_BackgroundActionFailure_PostsActionFailedWithContext()
    {
        using var posted = new ManualResetEventSlim(false);
        GestureActionFailedEventArgs? failedArgs = null;
        var dispatcher = CreateDispatcher(post: action =>
        {
            action();
            posted.Set();
        });
        dispatcher.ActionFailed += (_, args) => failedArgs = args;
        var path = new[] { new Point(12, 34), new Point(56, 78) };
        var pattern = new[] { GestureDirection.Right, GestureDirection.Up };
        var rule = CreateRule(
            new ProgramAction(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing.exe"), []),
            "不存在的程序");

        var result = dispatcher.Dispatch(
            rule,
            usesStartWindow: true,
            startWindow: InvalidWindow,
            sessionId: 42,
            path: path,
            pattern: pattern);

        Assert.Equal(ActionDispatchOutcome.Dispatched, result.Outcome);
        Assert.True(posted.Wait(TimeSpan.FromSeconds(5)), "background failure callback was not posted");
        var args = Assert.IsType<GestureActionFailedEventArgs>(failedArgs);
        Assert.Equal(42, args.SessionId);
        Assert.Same(path, args.Path);
        Assert.Same(pattern, args.Pattern);
        Assert.Equal("不存在的程序", args.ActionName);
        Assert.IsType<Win32Exception>(args.Exception);
    }

    [Fact]
    public void Dispatch_WhenDisposed_SkipsQueuedBackgroundActionWithoutFailure()
    {
        using var disposedChecked = new ManualResetEventSlim(false);
        var postCalls = 0;
        var failures = 0;
        var dispatcher = CreateDispatcher(
            post: action =>
            {
                Interlocked.Increment(ref postCalls);
                action();
            },
            isDisposed: () =>
            {
                disposedChecked.Set();
                return true;
            });
        dispatcher.ActionFailed += (_, _) => failures++;
        var rule = CreateRule(new ProgramAction(
            Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing.exe"),
            []));

        var result = dispatcher.Dispatch(
            rule,
            usesStartWindow: true,
            startWindow: InvalidWindow,
            sessionId: 9,
            path: [],
            pattern: [GestureDirection.Right]);

        Assert.Equal(ActionDispatchOutcome.Dispatched, result.Outcome);
        Assert.True(disposedChecked.Wait(TimeSpan.FromSeconds(5)), "queued background action was not processed");
        Assert.Equal(0, Volatile.Read(ref postCalls));
        Assert.Equal(0, failures);
    }

    [Fact]
    public void DescribeOutcome_KeepsDiagnosticStrings()
    {
        Assert.Equal("completed", new ActionDispatchResult(ActionDispatchOutcome.Executed, 1, 2).DescribeOutcome());
        Assert.Equal("dispatched", new ActionDispatchResult(ActionDispatchOutcome.Dispatched, 1, 2).DescribeOutcome());
        Assert.Equal(
            "non-application-window-control-ignored",
            new ActionDispatchResult(ActionDispatchOutcome.NonApplicationWindowControlIgnored, 1, 2).DescribeOutcome());
        Assert.Equal(
            "start-window-unresolved",
            new ActionDispatchResult(ActionDispatchOutcome.StartWindowUnresolved, 1, 2).DescribeOutcome());
    }

    private static ActionDispatcher CreateDispatcher(
        Action<Action>? post = null,
        Func<bool>? isDisposed = null)
    {
        return new ActionDispatcher(
            new ActionExecutor(),
            post ??= action => action(),
            isDisposed ?? (() => false));
    }

    private static GestureRule CreateRule(GestureAction action, string actionName = "测试动作")
    {
        return new GestureRule(
            [GestureDirection.Right],
            "global",
            actionName,
            action,
            GestureMouseButton.Right);
    }

    private sealed record NoopAction : GestureAction;
}
