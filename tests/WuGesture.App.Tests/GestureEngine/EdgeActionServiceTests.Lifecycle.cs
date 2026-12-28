using System.Collections.Concurrent;
using System.Drawing;
using WuGesture.App.Configuration;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class EdgeActionServiceTests
{
    [Fact]
    public void Lifecycle_UpdateStopAndDisposeBeforeStartAreSafeAndDisposedServiceIsInert()
    {
        var executedCount = 0;
        var service = CreateService(
            [CornerAction(GestureConfigContract.EdgeLocations.TopLeft)],
            execute: _ =>
            {
                Interlocked.Increment(ref executedCount);
                return Success();
            },
            getCorner: _ => EdgeLocation.TopLeft);

        service.UpdateActions([CornerAction(GestureConfigContract.EdgeLocations.TopLeft)]);
        service.UpdateExcludedApplications([]);
        service.UpdateFullscreenBehavior(true);
        service.Stop();
        service.Dispose();
        service.Dispose();

        service.ProcessCursor(CornerPoint);
        Assert.False(service.ProcessWheel(LeftEdgePoint, 120));
        Assert.Equal(0, Volatile.Read(ref executedCount));
    }

    [Fact]
    public void Dispose_SkipsAlreadyPostedExecutionAndEvents()
    {
        var posted = new List<Action>();
        var executedCount = 0;
        var failures = 0;
        var service = CreateService(
            [CornerAction(GestureConfigContract.EdgeLocations.TopLeft)],
            execute: _ =>
            {
                Interlocked.Increment(ref executedCount);
                return new EdgeActionExecutionResult(false, "测试动作", new InvalidOperationException("boom"));
            },
            post: posted.Add,
            getCorner: _ => EdgeLocation.TopLeft);
        service.EdgeActionFailed += (_, _) => failures++;

        service.ProcessCursor(CornerPoint);
        Assert.Single(posted);
        Assert.Equal(0, Volatile.Read(ref executedCount));

        service.Dispose();
        foreach (var action in posted)
        {
            action();
        }

        Assert.Equal(0, Volatile.Read(ref executedCount));
        Assert.Equal(0, failures);
    }

    [Fact]
    public void ProcessWheel_RepeatedMatchesExecuteTwiceAndComplete()
    {
        var wheel = WheelAction();
        using var executedTwice = new ManualResetEventSlim(false);
        var executedCount = 0;
        using var service = CreateService(
            [wheel],
            execute: _ =>
            {
                if (Interlocked.Increment(ref executedCount) >= 2)
                {
                    executedTwice.Set();
                }

                return Success();
            },
            getEdge: _ => EdgeLocation.Left);

        service.ProcessCursor(InsidePoint);
        Assert.True(service.ProcessWheel(LeftEdgePoint, 120));
        Assert.True(service.ProcessWheel(LeftEdgePoint, 120));

        Assert.True(executedTwice.Wait(TimeSpan.FromSeconds(5)), "two wheel actions were not executed");
        Assert.Equal(2, Volatile.Read(ref executedCount));
    }
}
