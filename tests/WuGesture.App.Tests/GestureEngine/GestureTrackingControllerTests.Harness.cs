using System.Drawing;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class GestureTrackingControllerTests
{
    private static List<Point> BuildZigzagPath(int directionCount)
    {
        var points = new List<Point> { new(0, 0), new(120, 0) };
        var y = 0;
        for (var index = 1; index < directionCount; index++)
        {
            y += index % 2 == 1 ? 80 : -80;
            points.Add(new Point(120, y));
        }

        return points;
    }

    private static IReadOnlyList<GestureDirection> BuildZigzagDirections(int directionCount)
    {
        var directions = new List<GestureDirection> { GestureDirection.Right };
        for (var index = 1; index < directionCount; index++)
        {
            directions.Add(index % 2 == 1 ? GestureDirection.Down : GestureDirection.Up);
        }

        return directions;
    }

    private static GestureStartInput Start(GestureInputButton button)
    {
        return new GestureStartInput(
            new Point(0, 0),
            button,
            GestureModifierButtons.None,
            0,
            null);
    }

    private static GestureRule CreateRule(
        IReadOnlyList<GestureDirection> pattern,
        string actionName,
        GestureModifierButtons modifierButtons = GestureModifierButtons.None)
    {
        return new GestureRule(
            pattern,
            "global",
            actionName,
            new NoopAction(),
            GestureMouseButton.Right)
        {
            ModifierButtons = modifierButtons
        };
    }

    private static GestureTrackingController CreateController(
        GestureMatcher matcher,
        Action<Action>? post = null,
        Func<Point, double>? dpiScaleProvider = null)
    {
        var actionExecutor = new ActionExecutor();
        var inputCapture = new GestureInputCapture(_ => true);
        post ??= action => action();
        var edgeClickController = new EdgeClickController(
            actionExecutor,
            post,
            () => false,
            () => false);
        var controller = new GestureTrackingController(
            matcher,
            new EmptyScopeContextProvider(),
            actionExecutor,
            edgeClickController,
            inputCapture,
            post,
            () => false,
            dpiScaleProvider);
        controller.UpdateTargetWindowMode(GestureConfigContract.WindowTargetModes.CurrentWindow);
        return controller;
    }

    private sealed record NoopAction : GestureAction;

    private sealed class EmptyScopeContextProvider : IGestureScopeContextProvider
    {
        public GestureScopeContext GetCurrentContext() => GestureScopeContext.Empty;

        public GestureScopeContext GetContextForWindow(IntPtr window) => GestureScopeContext.Empty;
    }
}
