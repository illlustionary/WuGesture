using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WuGesture.App.Extensions;
using WuGesture.Extensibility;

namespace WuGesture.App.GestureEngine;

internal sealed partial class ActionExecutor
{
    private static void ExecuteVolumeControl(VolumeControlAction action)
    {
        if (!audioController.IsAvailable)
        {
            var key = action.Operation switch
            {
                VolumeControlOperation.Increase => Keys.VolumeUp,
                VolumeControlOperation.Decrease => Keys.VolumeDown,
                VolumeControlOperation.Mute => Keys.VolumeMute,
                _ => Keys.None
            };

            if (key != Keys.None)
            {
                ExecuteHotkey(new HotkeyAction([key]), IntPtr.Zero);
            }

            return;
        }

        if (action.Operation == VolumeControlOperation.Mute)
        {
            audioController.SetMute(!audioController.IsMuted);
        }
        else
        {
            if (audioController.IsMuted)
            {
                audioController.SetMute(false);
            }

            var current = audioController.GetMasterVolume();
            var delta = Math.Max(1, action.Amount) / 100f;
            var next = action.Operation == VolumeControlOperation.Increase
                ? current + delta
                : current - delta;
            audioController.SetMasterVolume(next);
        }

        var volume = (int)Math.Round(audioController.GetMasterVolume() * 100);
        LevelOsdOverlay.ShowVolume(volume, audioController.IsMuted);
    }

    private static void ExecuteBrightnessControl(BrightnessControlAction action, Point? location)
    {
        // 亮度队列在后台按目标屏探测并调节，必须在动作发生的瞬间（UI/派发线程）确定屏幕坐标，
        // 不能等后台线程再取鼠标位置。
        BrightnessAdjustmentQueue.Enqueue(action, location ?? CaptureCursorPosition());
    }
}
