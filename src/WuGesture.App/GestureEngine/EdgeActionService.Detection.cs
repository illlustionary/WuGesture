using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WuGesture.App.GestureEngine;

internal sealed partial class EdgeActionService : IDisposable
{
    private void HandleMouseLocation(Point location)
    {
        if (disposed || paused || IsSuppressed())
        {
            wheelActionsBlocked = true;
            ResetActiveState();
            return;
        }

        if (IsAnyMouseButtonPressed())
        {
            // A held button belongs to a gesture (or to the target app). Edge wheel actions must not fire
            // at the same time, otherwise one scroll triggers two different behaviours.
            wheelActionsBlocked = true;
            activeCorner = EdgeLocation.None;
            activeFrictionEdge = EdgeLocation.None;
            frictionTracker.Reset();
            return;
        }

        if (IsEdgeActionExcluded() || IsDisabledInFullscreen())
        {
            wheelActionsBlocked = true;
            ResetActiveState();
            return;
        }

        wheelActionsBlocked = false;

        var corner = GetCorner(location);
        var frictionEdge = GetFrictionEdge(location);
        if (corner == EdgeLocation.None)
        {
            activeCorner = EdgeLocation.None;
        }

        if (corner != EdgeLocation.None && activeCorner != corner)
        {
            activeCorner = corner;
            ExecuteFirst(GestureConfigContract.EdgeTriggerTypes.Corner, corner);
        }

        if (frictionEdge == EdgeLocation.None)
        {
            activeFrictionEdge = EdgeLocation.None;
            frictionTracker.Reset();
            return;
        }

        if (activeFrictionEdge != frictionEdge)
        {
            activeFrictionEdge = frictionEdge;
            frictionTracker.Begin(frictionEdge, location, UtcNow());
            return;
        }

        HandleFriction(frictionEdge, location);
    }

    private void HandleFriction(EdgeLocation edge, Point location)
    {
        var now = UtcNow();
        if (frictionTracker.IsTriggered)
        {
            if (frictionTracker.ShouldResetTriggered(
                    GetFrictionDistanceToEdge(edge, location),
                    now))
            {
                activeFrictionEdge = EdgeLocation.None;
                frictionTracker.Reset();
            }

            return;
        }

        if (!frictionTracker.TryRegisterDirectionChange(edge, location, now))
        {
            return;
        }

        foreach (var action in GetActions(GestureConfigContract.EdgeTriggerTypes.Friction, edge))
        {
            if (frictionTracker.Count >= Math.Max(1, action.FrictionCount))
            {
                frictionTracker.MarkTriggered();
                Execute(action);
                return;
            }
        }
    }

    private bool IsDisabledInFullscreen()
    {
        return disableEdgeActionsInFullscreen && IsFullscreenForegroundWindow();
    }

    private bool IsFullscreenForegroundWindow()
    {
        return dependencies.IsFullscreenForegroundWindow?.Invoke()
            ?? ForegroundWindowFullscreenDetector.IsFullscreenForegroundWindow();
    }

    private bool IsEdgeActionExcluded()
    {
        return dependencies.IsEdgeActionExcluded?.Invoke()
            ?? exclusionMatcher.IsEdgeActionExcluded();
    }

    private EdgeLocation GetCorner(Point location)
    {
        return dependencies.GetCorner?.Invoke(location) ?? EdgeHitTester.GetCorner(location);
    }

    private EdgeLocation GetFrictionEdge(Point location)
    {
        return dependencies.GetFrictionEdge?.Invoke(location) ?? EdgeHitTester.GetFrictionEdge(location);
    }

    private EdgeLocation GetEdge(Point location)
    {
        return dependencies.GetEdge?.Invoke(location) ?? EdgeHitTester.GetEdge(location);
    }

    private int GetFrictionDistanceToEdge(EdgeLocation edge, Point location)
    {
        return dependencies.GetFrictionDistanceToEdge?.Invoke(edge, location)
            ?? EdgeHitTester.GetFrictionDistanceToEdge(edge, location);
    }

    private DateTime UtcNow()
    {
        return dependencies.UtcNow?.Invoke() ?? DateTime.UtcNow;
    }

    /// <summary>供测试直接驱动的光标位置入口；与轮询线程共享状态锁。</summary>
    internal void ProcessCursor(Point location)
    {
        lock (stateLock)
        {
            HandleMouseLocation(location);
        }
    }

    private void ResetActiveState()
    {
        activeCorner = EdgeLocation.None;
        activeFrictionEdge = EdgeLocation.None;
        frictionTracker.Reset();
    }
}
