using System.Drawing;

namespace WuGesture.App.GestureEngine;

/// <summary>
/// 把亮度调节放到后台串行队列执行并合并连续滚轮输入。增量只描述本次输入的累计步进，
/// 每次处理前由 <see cref="BrightnessController"/> 读取目标屏真实当前值，不再使用进程内亮度缓存。
/// </summary>
internal static class BrightnessAdjustmentQueue
{
    private static readonly object Sync = new();
    private static int pendingDelta;
    private static Point? pendingAnchor;
    private static bool running;

    /// <param name="action">亮度动作。</param>
    /// <param name="anchor">动作发生时手势/光标所在的屏幕坐标，用于定位目标显示器。</param>
    public static void Enqueue(BrightnessControlAction action, Point anchor)
    {
        var amount = Math.Max(1, action.Amount);
        var delta = action.Operation == BrightnessControlOperation.Decrease ? -amount : amount;

        lock (Sync)
        {
            pendingDelta += delta;
            pendingAnchor = anchor;
            if (running)
            {
                return;
            }

            running = true;
        }

        _ = Task.Run(ProcessPending);
    }

    private static void ProcessPending()
    {
        while (true)
        {
            int delta;
            Point anchor;
            lock (Sync)
            {
                delta = pendingDelta;
                anchor = pendingAnchor ?? default;
                pendingDelta = 0;
                pendingAnchor = null;
                if (delta == 0)
                {
                    running = false;
                    return;
                }
            }

            try
            {
                var result = BrightnessController.Shared.Adjust(anchor, delta);
                if (result.Applied)
                {
                    LevelOsdOverlay.ShowBrightness(result.Level);
                }
                else
                {
                    AppLogger.Warning(
                        "BrightnessAdjustmentQueue",
                        "brightness-unsupported",
                        $"System brightness adjustment is unsupported for the monitor at ({anchor.X},{anchor.Y}).");
                    LevelOsdOverlay.ShowBrightnessUnsupported(anchor);
                }
            }
            catch (Exception exception)
            {
                AppLogger.Warning(
                    "BrightnessAdjustmentQueue",
                    "brightness-adjust-failed",
                    $"Brightness adjustment failed at ({anchor.X},{anchor.Y}).",
                    exception);
                LevelOsdOverlay.ShowBrightnessUnsupported(anchor);
            }
        }
    }
}
