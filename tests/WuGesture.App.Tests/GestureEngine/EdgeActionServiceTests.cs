using System.Collections.Concurrent;
using System.Drawing;
using WuGesture.App.Configuration;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class EdgeActionServiceTests
{
    private static readonly DateTime FixedNow = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Point CornerPoint = new(1, 1);
    private static readonly Point LeftEdgePoint = new(1, 400);
    private static readonly Point InsidePoint = new(600, 400);

    [Fact]
    public void ProcessCursor_CornerTriggersOncePerEntryAndAgainAfterLeaving()
    {
        var corner = CornerAction(GestureConfigContract.EdgeLocations.TopLeft);
        var executed = new List<EdgeActionConfig>();
        var currentCorner = EdgeLocation.TopLeft;
        using var service = CreateService(
            [corner],
            execute: config =>
            {
                executed.Add(config);
                return Success();
            },
            getCorner: _ => currentCorner);

        service.ProcessCursor(CornerPoint);
        service.ProcessCursor(CornerPoint);

        var first = Assert.Single(executed);
        Assert.Same(corner, first);

        currentCorner = EdgeLocation.None;
        service.ProcessCursor(InsidePoint);

        currentCorner = EdgeLocation.TopLeft;
        service.ProcessCursor(CornerPoint);

        Assert.Equal(2, executed.Count);
    }

    [Fact]
    public void ProcessCursor_FailedExecutionRaisesEdgeActionFailedWithSameException()
    {
        var action = CornerAction(GestureConfigContract.EdgeLocations.TopLeft, "失败角落动作");
        var error = new InvalidOperationException("boom");
        var failures = new List<EdgeActionFailedEventArgs>();
        var executed = 0;
        using var service = CreateService(
            [action],
            execute: _ =>
            {
                executed++;
                return new EdgeActionExecutionResult(false, "失败角落动作", error);
            },
            getCorner: _ => EdgeLocation.TopLeft);
        service.EdgeActionFailed += (_, args) => failures.Add(args);

        service.ProcessCursor(CornerPoint);

        Assert.Equal(1, executed);
        var failure = Assert.Single(failures);
        Assert.Equal("失败角落动作", failure.ActionName);
        Assert.Same(error, failure.Exception);
    }

    [Fact]
    public void ProcessCursor_SuccessfulOrErrorFreeExecutionDoesNotRaiseEdgeActionFailed()
    {
        var failures = new List<EdgeActionFailedEventArgs>();
        var executed = 0;
        var ignoredError = new InvalidOperationException("ignored");

        using (var service = CreateService(
            [CornerAction(GestureConfigContract.EdgeLocations.TopLeft)],
            execute: _ =>
            {
                executed++;
                return new EdgeActionExecutionResult(true, "测试动作", ignoredError);
            },
            getCorner: _ => EdgeLocation.TopLeft))
        {
            service.EdgeActionFailed += (_, args) => failures.Add(args);
            service.ProcessCursor(CornerPoint);
        }

        using (var service = CreateService(
            [CornerAction(GestureConfigContract.EdgeLocations.TopLeft)],
            execute: _ =>
            {
                executed++;
                return new EdgeActionExecutionResult(false, "测试动作", null);
            },
            getCorner: _ => EdgeLocation.TopLeft))
        {
            service.EdgeActionFailed += (_, args) => failures.Add(args);
            service.ProcessCursor(CornerPoint);
        }

        Assert.Equal(2, executed);
        Assert.Empty(failures);
    }
}
