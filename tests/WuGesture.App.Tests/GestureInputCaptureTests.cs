using System.Drawing;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureInputCaptureTests
{
    private static MouseHookEventArgs At(int x, int y) => new(new Point(x, y));

    [Fact]
    public void HandleButtonDown_CapturesTheButtonAndRaisesStart()
    {
        var capture = new GestureInputCapture(_ => true);
        var started = new List<(Point Location, GestureInputButton Button)>();
        capture.GestureStarted += (location, button, _, _, _) => started.Add((location, button));

        var args = At(10, 20);

        capture.HandleButtonDown(args, GestureInputButton.Middle);

        Assert.True(args.Handled);
        var start = Assert.Single(started);
        Assert.Equal(new Point(10, 20), start.Location);
        Assert.Equal(GestureInputButton.Middle, start.Button);
    }

    [Fact]
    public void HandleButtonDown_IsIgnoredWhenTheGateRejectsTheLocation()
    {
        var capture = new GestureInputCapture(_ => false);
        var started = 0;
        capture.GestureStarted += (_, _, _, _, _) => started++;

        var args = At(0, 0);

        capture.HandleButtonDown(args, GestureInputButton.Right);

        Assert.False(args.Handled);
        Assert.Equal(0, started);
    }

    [Fact]
    public void SetPaused_StopsCapturingUntilItIsTurnedOff()
    {
        var capture = new GestureInputCapture(_ => true);
        capture.SetPaused(true);

        var pausedRelease = At(0, 0);
        capture.HandleButtonDown(pausedRelease, GestureInputButton.Right);
        Assert.False(pausedRelease.Handled);

        capture.SetPaused(false);
        var resumedRelease = At(0, 0);
        capture.HandleButtonDown(resumedRelease, GestureInputButton.Right);
        Assert.True(resumedRelease.Handled);
    }

    [Fact]
    public void SetRecordingRequest_AllowsCapturingWhilePaused()
    {
        var capture = new GestureInputCapture(_ => false);
        capture.SetPaused(true);
        capture.SetRecordingRequest("recording-1");
        string? receivedId = null;
        capture.GestureStarted += (_, _, _, _, id) => receivedId = id;

        var args = At(3, 4);

        capture.HandleButtonDown(args, GestureInputButton.Right);

        Assert.True(args.Handled);
        Assert.Equal("recording-1", receivedId);
    }

    [Fact]
    public void HandleMove_OnlyRaisesWhileAButtonIsDown()
    {
        var capture = new GestureInputCapture(_ => true);
        var moves = new List<Point>();
        capture.GestureMoved += (location, _, _) => moves.Add(location);

        capture.HandleMove(At(1, 1));
        Assert.Empty(moves);

        capture.HandleButtonDown(At(2, 2), GestureInputButton.Right);
        capture.HandleMove(At(3, 3));

        var move = Assert.Single(moves);
        Assert.Equal(new Point(3, 3), move);
    }

    [Fact]
    public void HandleButtonUp_RaisesEndAndConsumesTheRelease()
    {
        var capture = new GestureInputCapture(_ => true);
        GestureInputButton? ended = null;
        capture.GestureEnded += (_, button, _) => ended = button;

        capture.HandleButtonDown(At(0, 0), GestureInputButton.Right);
        var releaseArgs = At(5, 5);

        capture.HandleButtonUp(releaseArgs, GestureInputButton.Right);

        Assert.True(releaseArgs.Handled);
        Assert.Equal(GestureInputButton.Right, ended!.Value);
    }

    [Fact]
    public void SetPaused_DuringTracking_SwallowsThePendingRelease()
    {
        var capture = new GestureInputCapture(_ => true);
        var endedCount = 0;
        capture.GestureEnded += (_, _, _) => endedCount++;

        capture.HandleButtonDown(At(0, 0), GestureInputButton.Right);
        capture.SetPaused(true);

        var releaseArgs = At(0, 0);
        capture.HandleButtonUp(releaseArgs, GestureInputButton.Right);

        Assert.True(releaseArgs.Handled);
        Assert.Equal(0, endedCount);

        capture.SetPaused(false);
        var secondDown = At(0, 0);
        capture.HandleButtonDown(secondDown, GestureInputButton.Right);
        Assert.True(secondDown.Handled);
    }

    [Fact]
    public void HandleButtonDown_WithAnotherButton_BecomesAStickyModifier()
    {
        var capture = new GestureInputCapture(_ => true);
        var ended = new List<(GestureInputButton Button, GestureModifierButtons Modifiers)>();
        capture.GestureEnded += (_, button, modifiers) => ended.Add((button, modifiers));

        capture.HandleButtonDown(At(0, 0), GestureInputButton.Right);
        var middleDown = At(0, 0);
        capture.HandleButtonDown(middleDown, GestureInputButton.Middle);

        Assert.True(middleDown.Handled);

        var middleRelease = At(0, 0);
        capture.HandleButtonUp(middleRelease, GestureInputButton.Middle);
        Assert.True(middleRelease.Handled);
        Assert.Empty(ended);

        var rightRelease = At(0, 0);
        capture.HandleButtonUp(rightRelease, GestureInputButton.Right);
        Assert.True(rightRelease.Handled);
        var gesture = Assert.Single(ended);
        Assert.Equal(GestureInputButton.Right, gesture.Button);
        Assert.Equal(GestureModifierButtons.Middle, gesture.Modifiers);
    }

    [Fact]
    public void HandleButtonDown_LeftAfterTrigger_IsSwallowedAndSticky()
    {
        var capture = new GestureInputCapture(_ => true);
        var modifiers = new List<GestureModifierButtons>();
        capture.GestureModifiersChanged += value => modifiers.Add(value);

        capture.HandleButtonDown(At(0, 0), GestureInputButton.Right);
        var leftDown = At(0, 0);
        capture.HandleButtonDown(leftDown, GestureInputButton.Left);
        var leftUp = At(0, 0);
        capture.HandleButtonUp(leftUp, GestureInputButton.Left);

        Assert.True(leftDown.Handled);
        Assert.True(leftUp.Handled);
        Assert.Equal([GestureModifierButtons.Left], modifiers);

        var rightUp = At(0, 0);
        capture.HandleButtonUp(rightUp, GestureInputButton.Right);
        Assert.True(rightUp.Handled);
    }

    [Fact]
    public void HandleButtonDown_LeftWithoutTrigger_IsPassedThrough()
    {
        var capture = new GestureInputCapture(_ => true);
        var started = 0;
        capture.GestureStarted += (_, _, _, _, _) => started++;

        var leftDown = At(0, 0);
        capture.HandleButtonDown(leftDown, GestureInputButton.Left);
        var leftUp = At(0, 0);
        capture.HandleButtonUp(leftUp, GestureInputButton.Left);

        Assert.False(leftDown.Handled);
        Assert.False(leftUp.Handled);
        Assert.Equal(0, started);
    }

    [Fact]
    public void HandleButtonDown_LeftHeldBeforeTrigger_IsNotAModifierAndItsReleaseIsPassedThrough()
    {
        var capture = new GestureInputCapture(_ => true);
        var ended = new List<GestureModifierButtons>();
        capture.GestureEnded += (_, _, modifiers) => ended.Add(modifiers);

        var leftDown = At(0, 0);
        capture.HandleButtonDown(leftDown, GestureInputButton.Left);
        capture.HandleButtonDown(At(0, 0), GestureInputButton.Right);

        var leftUp = At(0, 0);
        capture.HandleButtonUp(leftUp, GestureInputButton.Left);
        capture.HandleButtonUp(At(0, 0), GestureInputButton.Right);

        Assert.False(leftDown.Handled);
        Assert.False(leftUp.Handled);
        Assert.Equal([GestureModifierButtons.None], ended);
    }

    [Fact]
    public void HandleButtonUp_AfterGestureEnd_KeepsSwallowingModifierRelease()
    {
        var capture = new GestureInputCapture(_ => true);

        capture.HandleButtonDown(At(0, 0), GestureInputButton.Right);
        capture.HandleButtonDown(At(0, 0), GestureInputButton.Left);
        capture.HandleButtonUp(At(0, 0), GestureInputButton.Right);

        var leftUp = At(0, 0);
        capture.HandleButtonUp(leftUp, GestureInputButton.Left);

        Assert.True(leftUp.Handled);
    }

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
