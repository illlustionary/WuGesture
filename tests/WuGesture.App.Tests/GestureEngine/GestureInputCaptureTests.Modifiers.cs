using System.Drawing;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class GestureInputCaptureTests
{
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
}
