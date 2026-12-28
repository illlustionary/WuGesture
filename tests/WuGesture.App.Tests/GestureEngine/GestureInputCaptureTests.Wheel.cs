using System.Drawing;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class GestureInputCaptureTests
{
    [Fact]
    public void Dispose_StopsCapturing()
    {
        var capture = new GestureInputCapture(_ => true);
        capture.Dispose();

        var args = At(0, 0);

        capture.HandleButtonDown(args, GestureInputButton.Right);

        Assert.False(args.Handled);
    }

    [Fact]
    public void ShouldCaptureWheel_OnlyWhileHeldAndAllowed()
    {
        var capture = new GestureInputCapture(_ => true);
        Assert.False(capture.ShouldCaptureWheel());

        capture.HandleButtonDown(At(0, 0), GestureInputButton.Right);
        Assert.True(capture.ShouldCaptureWheel());

        capture.SetWheelCaptureAllowed(false);
        Assert.False(capture.ShouldCaptureWheel());

        capture.SetWheelCaptureAllowed(true);
        capture.HandleButtonUp(At(0, 0), GestureInputButton.Right);
        Assert.False(capture.ShouldCaptureWheel());
    }

    [Fact]
    public void ShouldCaptureWheel_ConsumesWheelForEitherHeldButtonWithoutWheelRules()
    {
        var capture = new GestureInputCapture(_ => true);

        capture.HandleButtonDown(At(0, 0), GestureInputButton.Right);
        Assert.True(capture.ShouldCaptureWheel());
        capture.HandleButtonUp(At(0, 0), GestureInputButton.Right);

        capture.HandleButtonDown(At(0, 0), GestureInputButton.Middle);
        Assert.True(capture.ShouldCaptureWheel());
    }

    [Fact]
    public void ShouldCaptureWheel_IsDisabledWhileRecording()
    {
        var capture = new GestureInputCapture(_ => true);
        capture.SetRecordingRequest("recording-1");
        capture.HandleButtonDown(At(0, 0), GestureInputButton.Right);

        Assert.False(capture.ShouldCaptureWheel());

        capture.SetRecordingRequest(null);
        Assert.True(capture.ShouldCaptureWheel());
    }

    [Fact]
    public void ShouldCaptureWheel_IsDisabledWhenPaused()
    {
        var capture = new GestureInputCapture(_ => true);
        capture.HandleButtonDown(At(0, 0), GestureInputButton.Right);

        capture.SetPaused(true);

        Assert.False(capture.ShouldCaptureWheel());
    }

    [Fact]
    public void ShouldSuppressWheel_SwallowsTrailingNotchesOnlyWhileNoButtonIsHeld()
    {
        var capture = new GestureInputCapture(_ => true);
        Assert.False(capture.ShouldSuppressWheel());

        capture.SuppressWheelFor(TimeSpan.FromSeconds(5));
        Assert.True(capture.ShouldSuppressWheel());

        capture.HandleButtonDown(At(0, 0), GestureInputButton.Right);
        Assert.False(capture.ShouldSuppressWheel());

        capture.HandleButtonUp(At(0, 0), GestureInputButton.Right);
        Assert.True(capture.ShouldSuppressWheel());
    }
}
