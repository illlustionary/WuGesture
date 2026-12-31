using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WuGesture.App.GestureEngine;

internal sealed partial class EdgeActionService : IDisposable
{
    private void OnMouseWheel(object? sender, MouseWheelHookEventArgs e)
    {
        if (!TryMatchWheelAction(e.Location, e.Delta, out var matched))
        {
            return;
        }

        // The hook must decide whether to swallow the native wheel event before returning.
        e.Handled = true;
        RequestWheelHint(matched, e.Location);
        EnqueueWheelAction(matched);
    }

    /// <summary>供测试直接驱动的边缘滚轮入口；返回是否匹配并吞掉该滚轮事件。</summary>
    internal bool ProcessWheel(Point location, int delta)
    {
        if (!TryMatchWheelAction(location, delta, out var matched))
        {
            return false;
        }

        RequestWheelHint(matched, location);
        EnqueueWheelAction(matched);
        return true;
    }

    private bool TryMatchWheelAction(
        Point location,
        int delta,
        [NotNullWhen(true)] out EdgeActionConfig? matched)
    {
        matched = null;
        if (disposed || paused || wheelActionsBlocked)
        {
            return false;
        }

        var edge = GetEdge(location);
        if (edge == EdgeLocation.None)
        {
            return false;
        }

        var wheelDirection = delta > 0
            ? GestureConfigContract.WheelDirections.Up
            : GestureConfigContract.WheelDirections.Down;
        matched = GetActions(GestureConfigContract.EdgeTriggerTypes.Wheel, edge)
            .FirstOrDefault(action => string.Equals(action.WheelDirection, wheelDirection, StringComparison.OrdinalIgnoreCase));
        return matched is not null;
    }

    private void RequestWheelHint(EdgeActionConfig config, Point location)
    {
        // A local "never" is final, so skip the UI work entirely. The global switch and the
        // OSD overlap check stay in the feedback coordinator, where UI settings live.
        if (config.HintEnabled == false)
        {
            return;
        }

        Post(() =>
        {
            if (disposed)
            {
                return;
            }

            EdgeScrollHintRequested?.Invoke(
                this,
                new EdgeScrollHintEventArgs(
                    EdgeActionNameFormatter.GetHintName(config, Volatile.Read(ref nameContext)),
                    location,
                    config.Action?.Type ?? "",
                    config.HintEnabled));
        });
    }

    private void EnqueueWheelAction(EdgeActionConfig config)
    {
        lock (wheelQueueLock)
        {
            if (wheelActionQueue.Last is { Value: var pending } && ReferenceEquals(pending.Config, config))
            {
                pending.Count++;
            }
            else
            {
                wheelActionQueue.AddLast(new WheelActionWorkItem(config));
            }

            if (wheelWorkerRunning)
            {
                return;
            }

            wheelWorkerRunning = true;
        }

        _ = Task.Run(ProcessWheelActionQueue);
    }

    private void ProcessWheelActionQueue()
    {
        while (true)
        {
            WheelActionWorkItem? workItem;
            lock (wheelQueueLock)
            {
                if (wheelActionQueue.Count == 0)
                {
                    wheelWorkerRunning = false;
                    return;
                }

                workItem = wheelActionQueue.First!.Value;
                wheelActionQueue.RemoveFirst();
            }

            if (disposed || paused || wheelActionsBlocked)
            {
                continue;
            }

            for (var index = 0; index < workItem.Count; index++)
            {
                if (disposed || paused || wheelActionsBlocked)
                {
                    break;
                }

                ExecuteCore(workItem.Config);
            }
        }
    }

    private sealed class WheelActionWorkItem
    {
        public WheelActionWorkItem(EdgeActionConfig config)
        {
            Config = config;
        }

        public EdgeActionConfig Config { get; }

        public int Count { get; set; } = 1;
    }
}
