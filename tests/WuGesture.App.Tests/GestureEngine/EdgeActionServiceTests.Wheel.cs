using System.Collections.Concurrent;
using System.Drawing;
using WuGesture.App.Configuration;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class EdgeActionServiceTests
{
    [Fact]
    public void ProcessWheel_MatchingDirectionSwallowsRunsActionAndRequestsHint()
    {
        var wheel = WheelAction(
            GestureConfigContract.WheelDirections.Up,
            actionName: "左边缘上滚",
            hintEnabled: true);
        var hints = new List<EdgeScrollHintEventArgs>();
        using var executed = new ManualResetEventSlim(false);
        var executedCount = 0;
        using var service = CreateService(
            [wheel],
            execute: _ =>
            {
                Interlocked.Increment(ref executedCount);
                executed.Set();
                return Success();
            },
            getEdge: _ => EdgeLocation.Left);
        service.EdgeScrollHintRequested += (_, args) => hints.Add(args);

        service.ProcessCursor(InsidePoint);
        var handled = service.ProcessWheel(LeftEdgePoint, 120);

        Assert.True(handled);
        Assert.True(executed.Wait(TimeSpan.FromSeconds(5)), "matching wheel action was not executed");
        Assert.Equal(1, Volatile.Read(ref executedCount));
        var hint = Assert.Single(hints);
        Assert.Equal(EdgeActionNameFormatter.GetHintName(wheel), hint.ActionName);
        Assert.Equal(LeftEdgePoint, hint.Location);
        Assert.Equal(GestureConfigContract.ActionTypes.Window, hint.ActionType);
        Assert.Equal(true, hint.HintEnabled);
    }

    [Fact]
    public void ProcessWheel_HintDisabledStillSwallowsAndExecutesWithoutHint()
    {
        var wheel = WheelAction(hintEnabled: false);
        var hintCount = 0;
        using var executed = new ManualResetEventSlim(false);
        var executedCount = 0;
        using var service = CreateService(
            [wheel],
            execute: _ =>
            {
                Interlocked.Increment(ref executedCount);
                executed.Set();
                return Success();
            },
            getEdge: _ => EdgeLocation.Left);
        service.EdgeScrollHintRequested += (_, _) => hintCount++;

        service.ProcessCursor(InsidePoint);
        var handled = service.ProcessWheel(LeftEdgePoint, 120);

        Assert.True(handled);
        Assert.True(executed.Wait(TimeSpan.FromSeconds(5)), "wheel action with hint disabled was not executed");
        Assert.Equal(1, Volatile.Read(ref executedCount));
        Assert.Equal(0, hintCount);
    }

    [Fact]
    public void ProcessWheel_MismatchedDisabledOrNonEdgeDoesNotSwallowOrExecute()
    {
        var wheel = WheelAction(GestureConfigContract.WheelDirections.Up);
        var executedCount = 0;
        var hintCount = 0;
        var edge = EdgeLocation.Left;
        using var service = CreateService(
            [wheel],
            execute: _ =>
            {
                Interlocked.Increment(ref executedCount);
                return Success();
            },
            getEdge: _ => edge);
        service.EdgeScrollHintRequested += (_, _) => hintCount++;

        service.ProcessCursor(InsidePoint);

        Assert.False(service.ProcessWheel(LeftEdgePoint, -120));

        edge = EdgeLocation.None;
        Assert.False(service.ProcessWheel(LeftEdgePoint, 120));

        edge = EdgeLocation.Left;
        wheel.Enabled = false;
        Assert.False(service.ProcessWheel(LeftEdgePoint, 120));

        Assert.Equal(0, Volatile.Read(ref executedCount));
        Assert.Equal(0, hintCount);
    }

    [Fact]
    public void ProcessCursor_FrictionRequiresConfiguredReversalsAndResetsAfterLeavingEdge()
    {
        var friction = FrictionAction(GestureConfigContract.EdgeLocations.Left, frictionCount: 2);
        var executed = new List<EdgeActionConfig>();
        var now = FixedNow;
        var distanceToEdge = 0;
        using var service = CreateService(
            [friction],
            execute: config =>
            {
                executed.Add(config);
                return Success();
            },
            getFrictionEdge: _ => EdgeLocation.Left,
            getFrictionDistanceToEdge: (_, _) => distanceToEdge,
            utcNow: () => now);

        service.ProcessCursor(new Point(2, 100));
        Assert.Empty(executed);

        now = FixedNow.AddMilliseconds(100);
        service.ProcessCursor(new Point(2, 160));
        Assert.Empty(executed);

        now = FixedNow.AddMilliseconds(200);
        service.ProcessCursor(new Point(2, 100));
        var first = Assert.Single(executed);
        Assert.Same(friction, first);

        service.ProcessCursor(new Point(2, 100));
        Assert.Single(executed);

        distanceToEdge = EdgeActionRuntimeDefaults.FrictionResetDistance;
        service.ProcessCursor(new Point(2, 100));
        distanceToEdge = 0;

        now = FixedNow.AddMilliseconds(300);
        service.ProcessCursor(new Point(2, 100));
        now = FixedNow.AddMilliseconds(400);
        service.ProcessCursor(new Point(2, 160));
        Assert.Single(executed);
        now = FixedNow.AddMilliseconds(500);
        service.ProcessCursor(new Point(2, 100));
        Assert.Equal(2, executed.Count);
    }
}
