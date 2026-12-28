using System.Collections.Concurrent;
using System.Drawing;
using WuGesture.App.Configuration;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class EdgeActionServiceTests
{
    private static EdgeActionConfig CornerAction(string location, string actionName = "")
    {
        return TestData.Edge(
            GestureConfigContract.EdgeTriggerTypes.Corner,
            location,
            TestData.Window(GestureConfigContract.Operations.Minimize),
            actionName: actionName);
    }

    private static EdgeActionConfig WheelAction(
        string direction = GestureConfigContract.WheelDirections.Up,
        string actionName = "边缘滚动动作",
        bool? hintEnabled = null)
    {
        return TestData.Edge(
            GestureConfigContract.EdgeTriggerTypes.Wheel,
            GestureConfigContract.EdgeLocations.Left,
            TestData.Window(GestureConfigContract.Operations.Minimize),
            wheelDirection: direction,
            actionName: actionName,
            hintEnabled: hintEnabled);
    }

    private static EdgeActionConfig FrictionAction(string location, int frictionCount)
    {
        var config = TestData.Edge(
            GestureConfigContract.EdgeTriggerTypes.Friction,
            location,
            TestData.Window(GestureConfigContract.Operations.Minimize));
        config.FrictionCount = frictionCount;
        return config;
    }

    private static EdgeLocation CornerAtTopLeft(Point location)
    {
        return location == CornerPoint ? EdgeLocation.TopLeft : EdgeLocation.None;
    }

    private static EdgeActionExecutionResult Success()
    {
        return new EdgeActionExecutionResult(true, "测试动作", null);
    }

    private static EdgeActionService CreateService(
        IEnumerable<EdgeActionConfig> actions,
        Func<EdgeActionConfig, EdgeActionExecutionResult>? execute = null,
        Action<Action>? post = null,
        Func<bool>? anyMouseButtonPressed = null,
        Func<bool>? isFullscreen = null,
        Func<bool>? isExcluded = null,
        Func<Point, EdgeLocation>? getCorner = null,
        Func<Point, EdgeLocation>? getFrictionEdge = null,
        Func<Point, EdgeLocation>? getEdge = null,
        Func<EdgeLocation, Point, int>? getFrictionDistanceToEdge = null,
        Func<DateTime>? utcNow = null)
    {
        return new EdgeActionService(
            actions,
            new EdgeActionServiceDependencies
            {
                Post = post ?? (static action => action()),
                AnyMouseButtonPressed = anyMouseButtonPressed ?? (static () => false),
                IsFullscreenForegroundWindow = isFullscreen ?? (static () => false),
                IsEdgeActionExcluded = isExcluded ?? (static () => false),
                GetCorner = getCorner ?? (static _ => EdgeLocation.None),
                GetFrictionEdge = getFrictionEdge ?? (static _ => EdgeLocation.None),
                GetEdge = getEdge ?? (static _ => EdgeLocation.None),
                GetFrictionDistanceToEdge = getFrictionDistanceToEdge ?? (static (_, _) => 0),
                Execute = execute ?? (static _ => Success()),
                UtcNow = utcNow ?? (static () => FixedNow)
            });
    }
}
