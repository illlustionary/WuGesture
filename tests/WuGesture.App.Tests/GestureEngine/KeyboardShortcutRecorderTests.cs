using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class KeyboardShortcutRecorderTests
{
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const uint LlkInjected = 0x00000010;

    [Fact]
    public void Start_InstallsHookOnceAcrossRepeatedStarts()
    {
        using var context = RecorderContext.Create();

        context.Recorder.Start("req-1");
        context.Recorder.Start("req-2");

        Assert.Equal(1, context.SetHookCalls);
        Assert.Empty(context.Unhooked);
    }

    [Fact]
    public void Start_WhenDisposed_DoesNotInstallHook()
    {
        var context = RecorderContext.Create();
        context.Recorder.Dispose();

        context.Recorder.Start("req");

        Assert.Equal(0, context.SetHookCalls);
    }

    [Fact]
    public void Start_WhenHookInstallFails_ThrowsWin32Exception()
    {
        using var context = RecorderContext.Create();
        context.FailHookInstall = true;

        Assert.Throws<Win32Exception>(() => context.Recorder.Start("req"));

        Assert.Equal(
            context.NextResult,
            context.Recorder.ProcessHookMessage(0, WmKeyDown, (int)Keys.A));
    }

    [Fact]
    public void Stop_ClearsRecordingStateAndUnhooks()
    {
        using var context = RecorderContext.Create();
        context.Recorder.Start("req");
        context.Recorder.ProcessHookMessage(0, WmKeyDown, (int)Keys.A);

        context.Recorder.Stop();

        Assert.Equal([context.HookId], context.Unhooked);
        Assert.Empty(context.Recorded);
        Assert.Equal(
            context.NextResult,
            context.Recorder.ProcessHookMessage(0, WmKeyUp, (int)Keys.A));
        Assert.Single(context.NextCalls);
    }

    [Fact]
    public void Dispose_UnhooksOnlyOnce()
    {
        var context = RecorderContext.Create();
        context.Recorder.Start("req");

        context.Recorder.Dispose();
        context.Recorder.Dispose();
        context.Recorder.Stop();

        Assert.Equal([context.HookId], context.Unhooked);
    }

    [Fact]
    public void HookMessage_BeforeStartOrWithNegativeCode_PassesThrough()
    {
        using var context = RecorderContext.Create();

        var beforeStart = context.Recorder.ProcessHookMessage(0, WmKeyDown, (int)Keys.A);
        context.Recorder.Start("req");
        var negative = context.Recorder.ProcessHookMessage(-1, WmKeyDown, (int)Keys.A);

        Assert.Equal(context.NextResult, beforeStart);
        Assert.Equal(context.NextResult, negative);
        Assert.Equal(2, context.NextCalls.Count);
        Assert.Equal(IntPtr.Zero, context.NextCalls[0].HookId);
        Assert.Equal(context.HookId, context.NextCalls[1].HookId);
        Assert.Equal(WmKeyDown, context.NextCalls[0].WParam.ToInt32());
        Assert.Equal(-1, context.NextCalls[1].NCode);
    }
}
