using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class KeyboardShortcutRecorderTests
{
    [Fact]
    public void DisposedBeforePostedCallback_DoesNotRaiseEvent()
    {
        var synchronizationContext = new ManualSynchronizationContext();
        var context = RecorderContext.Create(() => synchronizationContext);
        context.Recorder.Start("req-sync");
        context.Recorder.ProcessHookMessage(0, WmKeyDown, (int)Keys.A);
        context.Recorder.ProcessHookMessage(0, WmKeyUp, (int)Keys.A);

        context.Recorder.Dispose();
        synchronizationContext.RunAll();

        Assert.Empty(context.Recorded);
        context.Dispose();
    }

    [Fact]
    public void ProcessHookCallback_ReadsNativePointerStructAndInjectedFlag()
    {
        using var context = RecorderContext.Create();
        context.Recorder.Start("native");

        var keyData = new NativeKeyboardHookData { VirtualKeyCode = (uint)Keys.A };
        Assert.Equal(new IntPtr(1), InvokeCallback(context.Recorder, 0, WmKeyDown, keyData));
        Assert.Equal(new IntPtr(1), InvokeCallback(context.Recorder, 0, WmKeyUp, keyData));

        var recorded = Assert.Single(context.Recorded);
        Assert.Equal("native", recorded.RequestId);
        Assert.Equal(["A"], recorded.Keys);

        context.Recorder.Start("native-injected");
        var injectedData = new NativeKeyboardHookData
        {
            VirtualKeyCode = (uint)Keys.A,
            Flags = LlkInjected
        };
        Assert.Equal(context.NextResult, InvokeCallback(context.Recorder, 0, WmKeyDown, injectedData));
        var call = Assert.Single(context.NextCalls);
        Assert.Equal(new IntPtr(WmKeyDown), call.WParam);
        Assert.Single(context.Recorded);
    }
}
