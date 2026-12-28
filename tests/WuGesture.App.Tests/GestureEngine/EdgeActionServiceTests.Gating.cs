using System.Collections.Concurrent;
using System.Drawing;
using WuGesture.App.Configuration;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class EdgeActionServiceTests
{
    [Fact]
    public void Gating_PausedBlocksCursorAndWheelUntilResumed()
    {
        var corner = CornerAction(GestureConfigContract.EdgeLocations.TopLeft);
        var wheel = WheelAction();
        var executed = new ConcurrentQueue<EdgeActionConfig>();
        using var service = CreateService(
            [corner, wheel],
            execute: config =>
            {
                executed.Enqueue(config);
                return Success();
            },
            getCorner: CornerAtTopLeft,
            getEdge: _ => EdgeLocation.Left);

        service.SetPaused(true);
        service.ProcessCursor(CornerPoint);
        Assert.Empty(executed);
        Assert.False(service.ProcessWheel(LeftEdgePoint, 120));

        service.SetPaused(false);
        service.ProcessCursor(CornerPoint);
        var item = Assert.Single(executed);
        Assert.Same(corner, item);
        Assert.True(service.ProcessWheel(LeftEdgePoint, 120));
    }

    [Fact]
    public void Gating_SuppressedBlocksCursorAndWheelUntilCleared()
    {
        var corner = CornerAction(GestureConfigContract.EdgeLocations.TopLeft);
        var wheel = WheelAction();
        var executed = new ConcurrentQueue<EdgeActionConfig>();
        using var service = CreateService(
            [corner, wheel],
            execute: config =>
            {
                executed.Enqueue(config);
                return Success();
            },
            getCorner: CornerAtTopLeft,
            getEdge: _ => EdgeLocation.Left);

        service.SuppressFor(TimeSpan.FromMinutes(1));
        service.ProcessCursor(CornerPoint);
        Assert.Empty(executed);
        Assert.False(service.ProcessWheel(LeftEdgePoint, 120));

        service.SuppressFor(TimeSpan.Zero);
        service.ProcessCursor(CornerPoint);
        var item = Assert.Single(executed);
        Assert.Same(corner, item);
        Assert.True(service.ProcessWheel(LeftEdgePoint, 120));
    }

    [Fact]
    public void Gating_PressedMouseButtonBlocksCursorAndWheelUntilReleased()
    {
        var corner = CornerAction(GestureConfigContract.EdgeLocations.TopLeft);
        var wheel = WheelAction();
        var executed = new ConcurrentQueue<EdgeActionConfig>();
        var buttonPressed = true;
        using var service = CreateService(
            [corner, wheel],
            execute: config =>
            {
                executed.Enqueue(config);
                return Success();
            },
            anyMouseButtonPressed: () => buttonPressed,
            getCorner: CornerAtTopLeft,
            getEdge: _ => EdgeLocation.Left);

        service.ProcessCursor(CornerPoint);
        Assert.Empty(executed);
        Assert.False(service.ProcessWheel(LeftEdgePoint, 120));

        buttonPressed = false;
        service.ProcessCursor(CornerPoint);
        var item = Assert.Single(executed);
        Assert.Same(corner, item);
        Assert.True(service.ProcessWheel(LeftEdgePoint, 120));
    }

    [Fact]
    public void Gating_ExcludedApplicationBlocksCursorAndWheelUntilCleared()
    {
        var corner = CornerAction(GestureConfigContract.EdgeLocations.TopLeft);
        var wheel = WheelAction();
        var executed = new ConcurrentQueue<EdgeActionConfig>();
        var excluded = false;
        using var service = CreateService(
            [corner, wheel],
            execute: config =>
            {
                executed.Enqueue(config);
                return Success();
            },
            isExcluded: () => excluded,
            getCorner: CornerAtTopLeft,
            getEdge: _ => EdgeLocation.Left);

        service.ProcessCursor(CornerPoint);
        Assert.Single(executed);

        excluded = true;
        service.UpdateExcludedApplications([]);
        Assert.False(service.ProcessWheel(LeftEdgePoint, 120));

        service.ProcessCursor(CornerPoint);
        Assert.Single(executed);

        excluded = false;
        service.ProcessCursor(CornerPoint);
        Assert.Equal(2, executed.Count);
        Assert.True(service.ProcessWheel(LeftEdgePoint, 120));
    }

    [Fact]
    public void Gating_FullscreenDisableBlocksCursorAndWheelUntilAllowed()
    {
        var corner = CornerAction(GestureConfigContract.EdgeLocations.TopLeft);
        var wheel = WheelAction();
        var executed = new ConcurrentQueue<EdgeActionConfig>();
        var fullscreen = false;
        using var service = CreateService(
            [corner, wheel],
            execute: config =>
            {
                executed.Enqueue(config);
                return Success();
            },
            isFullscreen: () => fullscreen,
            getCorner: CornerAtTopLeft,
            getEdge: _ => EdgeLocation.Left);

        service.ProcessCursor(CornerPoint);
        Assert.Single(executed);

        fullscreen = true;
        service.UpdateFullscreenBehavior(true);
        Assert.False(service.ProcessWheel(LeftEdgePoint, 120));

        service.ProcessCursor(CornerPoint);
        Assert.Single(executed);

        fullscreen = false;
        service.ProcessCursor(CornerPoint);
        Assert.Equal(2, executed.Count);
        Assert.True(service.ProcessWheel(LeftEdgePoint, 120));
    }
}
