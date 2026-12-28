using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class KeyboardShortcutRecorderTests
{
    [Theory]
    [InlineData(0x11, "Control")]
    [InlineData(0xA2, "Control")]
    [InlineData(0xA3, "Control")]
    [InlineData(0x10, "Shift")]
    [InlineData(0xA0, "Shift")]
    [InlineData(0xA1, "Shift")]
    [InlineData(0x12, "Alt")]
    [InlineData(0xA4, "Alt")]
    [InlineData(0xA5, "Alt")]
    [InlineData(0x5B, "Win")]
    [InlineData(0x5C, "Win")]
    [InlineData(0x41, "A")]
    public void SingleKey_MapsToConfigKeyName(int virtualKeyCode, string expected)
    {
        using var context = RecorderContext.Create();
        context.Recorder.Start("req");

        context.Recorder.ProcessHookMessage(0, WmKeyDown, virtualKeyCode);
        context.Recorder.ProcessHookMessage(0, WmKeyUp, virtualKeyCode);

        var recorded = Assert.Single(context.Recorded);
        Assert.Equal([expected], recorded.Keys);
    }

    [Fact]
    public void SysKeyMessages_AreRecorded()
    {
        using var context = RecorderContext.Create();
        context.Recorder.Start("req");

        context.Recorder.ProcessHookMessage(0, WmSysKeyDown, (int)Keys.B);
        context.Recorder.ProcessHookMessage(0, WmSysKeyUp, (int)Keys.B);

        var recorded = Assert.Single(context.Recorded);
        Assert.Equal(["B"], recorded.Keys);
    }

    [Fact]
    public void KeyNone_IsSwallowedWithoutRecordingOrPassingThrough()
    {
        using var context = RecorderContext.Create();
        context.Recorder.Start("req");

        var result = context.Recorder.ProcessHookMessage(0, WmKeyDown, (int)Keys.None);

        Assert.Equal(new IntPtr(1), result);
        Assert.Empty(context.Recorded);
        Assert.Empty(context.NextCalls);
    }

    [Fact]
    public void SynchronizationContextPost_DefersEventUntilPosted()
    {
        var synchronizationContext = new ManualSynchronizationContext();
        using var context = RecorderContext.Create(() => synchronizationContext);
        context.Recorder.Start("req-sync");

        context.Recorder.ProcessHookMessage(0, WmKeyDown, (int)Keys.A);
        context.Recorder.ProcessHookMessage(0, WmKeyUp, (int)Keys.A);

        Assert.Empty(context.Recorded);
        Assert.Equal(1, synchronizationContext.PendingCount);

        synchronizationContext.RunAll();

        var recorded = Assert.Single(context.Recorded);
        Assert.Equal("req-sync", recorded.RequestId);
        Assert.Equal(["A"], recorded.Keys);
    }
}
