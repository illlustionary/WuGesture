using System.ComponentModel;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Win32;
using WuGesture.App.Extensions;
using WuGesture.App.GestureEngine;
using WuGesture.App.Updater;

namespace WuGesture.App;

internal sealed partial class MainForm : Form
{
    private void SetPortableMode(string json)
    {
        var restartStarted = false;
        try
        {
            var message = JsonSerializer.Deserialize<SetPortableModeWebMessage>(json, WebMessageJson.Options);
            var enable = message?.Enabled ?? false;
            if (AppPaths.IsPortable == enable)
            {
                PostConfigResult(
                    true,
                    enable ? "当前已在便携模式。" : "当前已在使用默认数据目录。",
                    "portable-switch");
                return;
            }

            if (!PortableMode.TryRequestSwitch(enable, out var error))
            {
                PostConfigResult(false, error, "portable-switch");
                return;
            }

            if (!ApplicationRestart.TryStart(out var restartError))
            {
                PortableMode.CancelPendingSwitch();
                PostConfigResult(false, restartError, "portable-switch");
                return;
            }

            restartStarted = true;
            AppLogger.Information(
                "MainForm",
                "portable-switch-restart",
                $"Restarting to {(enable ? "enable" : "disable")} portable mode.");
            PostConfigResult(
                true,
                enable ? "即将重启并切换到便携模式。" : "即将重启并退出便携模式。",
                "portable-switch");
            RequestClose();
        }
        catch (Exception exception)
        {
            if (!restartStarted)
            {
                PortableMode.CancelPendingSwitch();
            }

            AppLogger.Error(
                "MainForm",
                "portable-switch-failed",
                "Unable to request the portable mode switch.",
                exception);
            PostConfigResult(false, $"切换便携模式失败：{exception.Message}", "portable-switch");
        }
    }

    private void OpenDirectoryInExplorer(string directory, string label)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                return;
            }

            Directory.CreateDirectory(directory);
            using var explorer = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                UseShellExecute = true,
                Arguments = $"\"{directory}\""
            });
            AppLogger.Information("MainForm", "directory-opened", $"Opened the {label} in Explorer: {directory}");
        }
        catch (Exception exception)
        {
            AppLogger.Warning("MainForm", "open-directory-failed", $"Unable to open the {label} in Explorer.", exception);
            PostConfigResult(false, $"无法打开目录：{exception.Message}", "open-folder");
        }
    }

    private void StartHotkeyRecording(string json)
    {
        try
        {
            var message = JsonSerializer.Deserialize<StartHotkeyRecordingWebMessage>(json, WebMessageJson.Options);
            hotkeyRecorder.Start(message?.RequestId ?? "");
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void SetGesturePaused(string json)
    {
        try
        {
            var message = JsonSerializer.Deserialize<SetGesturePausedWebMessage>(json, WebMessageJson.Options);
            isEditorPaused = message?.Paused ?? false;
            ApplyGesturePauseState();
            if (message?.Paused == true)
            {
                mouseTrailForm?.HideTrail();
            }
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void SetUserPaused(string json)
    {
        try
        {
            var message = JsonSerializer.Deserialize<SetGesturePausedWebMessage>(json, WebMessageJson.Options);
            SetUserPaused(message?.Paused ?? false);
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void StartGestureRecording(string json)
    {
        try
        {
            var message = JsonSerializer.Deserialize<StartGestureRecordingWebMessage>(json, WebMessageJson.Options);
            gestureService?.StartRecording(message?.RequestId ?? "");
            mouseTrailForm?.HideTrail();
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void StopGestureRecording()
    {
        gestureService?.StopRecording();
        mouseTrailForm?.HideTrail();
    }
}
