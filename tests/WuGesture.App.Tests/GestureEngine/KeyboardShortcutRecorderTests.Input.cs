using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class KeyboardShortcutRecorderTests
{
    [Fact]
    public void InjectedKeyEvent_IsPassedThroughAndNotRecorded()
    {
        using var context = RecorderContext.Create();
        context.Recorder.Start("req");

        var result = context.Recorder.ProcessHookMessage(0, WmKeyDown, (int)Keys.A, LlkInjected);
        context.Recorder.ProcessHookMessage(0, WmKeyUp, (int)Keys.A);

        Assert.Equal(context.NextResult, result);
        Assert.Empty(context.Recorded);
        var call = Assert.Single(context.NextCalls);
        Assert.Equal(new IntPtr(WmKeyDown), call.WParam);

        context.Recorder.ProcessHookMessage(0, WmKeyDown, (int)Keys.A);
        context.Recorder.ProcessHookMessage(0, WmKeyUp, (int)Keys.A);

        var recorded = Assert.Single(context.Recorded);
        Assert.Equal(["A"], recorded.Keys);
    }

    [Fact]
    public void KeyCombination_IsRecordedAfterAllKeysAreReleased()
    {
        using var context = RecorderContext.Create();
        context.Recorder.Start("req-1");

        Assert.Equal(new IntPtr(1), context.Recorder.ProcessHookMessage(0, WmKeyDown, (int)Keys.A));
        Assert.Empty(context.Recorded);
        Assert.Equal(new IntPtr(1), context.Recorder.ProcessHookMessage(0, WmKeyUp, (int)Keys.A));

        var recorded = Assert.Single(context.Recorded);
        Assert.Equal("req-1", recorded.RequestId);
        Assert.Equal(["A"], recorded.Keys);
        Assert.Equal([context.HookId], context.Unhooked);
    }

    [Fact]
    public void Modifiers_AreNormalizedDeduplicatedAndOrdered()
    {
        using var context = RecorderContext.Create();
        context.Recorder.Start("req");

        context.Recorder.ProcessHookMessage(0, WmKeyDown, 0xA2); // LControlKey
        context.Recorder.ProcessHookMessage(0, WmKeyDown, 0xA2);
        context.Recorder.ProcessHookMessage(0, WmKeyDown, 0xA1); // RShiftKey
        context.Recorder.ProcessHookMessage(0, WmKeyDown, (int)Keys.A);
        context.Recorder.ProcessHookMessage(0, WmKeyUp, (int)Keys.A);
        context.Recorder.ProcessHookMessage(0, WmKeyUp, 0xA1);
        context.Recorder.ProcessHookMessage(0, WmKeyUp, 0xA2);

        var recorded = Assert.Single(context.Recorded);
        Assert.Equal(["Control", "Shift", "A"], recorded.Keys);
    }
}
