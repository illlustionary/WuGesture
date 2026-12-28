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
    private void PreviewGestureHint()
    {
        try
        {
            if (!CanUseUi())
            {
                return;
            }

            // 用当前已保存/生效配置在鼠标所在位置弹出一条真实手势提示（示例动作名 + 方向箭头）。
            var form = EnsureMouseTrailForm();
            form.Preload();
            form.ShowGestureHint("示例手势", Cursor.Position, autoHide: true, "↗");
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void PreviewLevelOsd(string json)
    {
        try
        {
            var message = JsonSerializer.Deserialize<PreviewLevelOsdWebMessage>(json, WebMessageJson.Options);
            if (string.Equals(message?.Kind, "brightness", StringComparison.OrdinalIgnoreCase))
            {
                LevelOsdOverlay.ShowBrightnessPreview(62);
            }
            else
            {
                LevelOsdOverlay.ShowVolumePreview(72);
            }
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void DiagnoseBrightness()
    {
        // 同一时间只跑一次诊断；前端在等待结果期间也会禁用按钮，这里再兜底防止并发点击。
        if (Interlocked.Exchange(ref brightnessDiagnosticRunning, 1) != 0)
        {
            return;
        }

        _ = Task.Run(() =>
        {
            string payload;
            try
            {
                var displays = BrightnessController.Shared.DiagnoseAll();
                payload = WebViewOutboundPayloadFactory.BrightnessDiagnostic(displays);
                AppLogger.Information(
                    "MainForm",
                    "brightness-diagnostic-completed",
                    $"Diagnosed {displays.Count} monitor(s) for brightness support.");
            }
            catch (Exception exception)
            {
                AppLogger.Warning(
                    "MainForm",
                    "brightness-diagnostic-failed",
                    $"Brightness diagnostics failed: {exception.Message}",
                    exception);
                payload = WebViewOutboundPayloadFactory.BrightnessDiagnosticFailed($"亮度检测失败：{exception.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref brightnessDiagnosticRunning, 0);
            }

            // 探测在后台线程完成，回发 WebView 消息统一切回 UI 线程。
            BeginInvokeSafe(() => TryPostWebMessage(payload));
        });
    }

    private void StartOverlayPositioning(string json)
    {
        try
        {
            var message = JsonSerializer.Deserialize<StartOverlayPositioningWebMessage>(json, WebMessageJson.Options);
            if (!OverlayPositioningTargets.TryParse(message?.Target, out var target))
            {
                PostConfigResult(false, "无法识别要定位的浮层。");
                return;
            }

            if (loadedConfig is null || !CanUseUi())
            {
                return;
            }

            var (offsetX, offsetY) = OverlayPositioningTargets.GetOffsets(loadedConfig.Config.UiSettings, target);
            var form = EnsureMouseTrailForm();
            if (!form.BeginOverlayPositioning(target, offsetX, offsetY, out var error))
            {
                PostConfigResult(false, $"无法开始浮层定位：{error}");
            }
        }
        catch (Exception exception)
        {
            PostConfigResult(false, exception.Message);
        }
    }

    private void StopOverlayPositioning()
    {
        mouseTrailForm?.CompleteOverlayPositioning();
    }

    private void OnOverlayPositioningChanged(object? sender, OverlayPositioningChangedEventArgs e)
    {
        var update = e.Update;
        TryPostWebMessage(WebViewOutboundPayloadFactory.OverlayPositioning(
            OverlayPositioningTargets.ToWire(update.Target),
            OverlayPositioningPhases.ToWire(update.Phase),
            update.OffsetX,
            update.OffsetY));

        if (update.Phase != OverlayPositioningPhase.Ended || loadedConfig is null)
        {
            return;
        }

        var uiSettings = loadedConfig.Config.UiSettings;
        var (currentX, currentY) = OverlayPositioningTargets.GetOffsets(uiSettings, update.Target);
        if (currentX == update.OffsetX && currentY == update.OffsetY)
        {
            return;
        }

        OverlayPositioningTargets.SetOffsets(uiSettings, update.Target, update.OffsetX, update.OffsetY);
        configurationCoordinator.SaveCurrent();
    }

    private MouseTrailForm EnsureMouseTrailForm()
    {
        if (mouseTrailForm is { IsDisposed: false })
        {
            return mouseTrailForm;
        }

        mouseTrailForm?.Dispose();
        mouseTrailForm = new MouseTrailForm();
        mouseTrailForm.PresentationFailed += OnMouseTrailPresentationFailed;
        mouseTrailForm.ScreenGeometryChanged += OnMouseTrailScreenGeometryChanged;
        mouseTrailForm.PositioningChanged += OnOverlayPositioningChanged;
        if (loadedConfig is not null)
        {
            mouseTrailForm.ApplySettings(loadedConfig.Config.UiSettings.MouseTrail);
            mouseTrailForm.ApplyOverlayAppearance(loadedConfig.Config.UiSettings.Appearance);
            mouseTrailForm.ApplyHintSettings(loadedConfig.Config.UiSettings.GestureHint);
            mouseTrailForm.ApplyLevelOsdSettings(loadedConfig.Config.UiSettings.LevelOsd);
        }

        return mouseTrailForm;
    }

    private void ShowLevelOsd(LevelOsdRequest request)
    {
        if (!CanUseUi())
        {
            return;
        }

        EnsureMouseTrailForm().ShowLevelOsd(request);
    }

    private void ShowBrightnessUnsupportedHint(Point anchor)
    {
        if (!CanUseUi())
        {
            return;
        }

        // 亮度调节失败不能静默：即使手势提示开关关闭，也复用现有手势提示样式在动作发生处提示一次。
        EnsureMouseTrailForm().ShowGestureHint(BrightnessChannelPolicy.UnsupportedMessage, anchor, autoHide: true);
    }

    private void DisposeMouseTrailForm()
    {
        if (mouseTrailForm is null)
        {
            return;
        }

        if (!mouseTrailForm.IsDisposed)
        {
            mouseTrailForm.PresentationFailed -= OnMouseTrailPresentationFailed;
            mouseTrailForm.ScreenGeometryChanged -= OnMouseTrailScreenGeometryChanged;
            mouseTrailForm.PositioningChanged -= OnOverlayPositioningChanged;
            mouseTrailForm.Close();
            mouseTrailForm.Dispose();
        }

        mouseTrailForm = null;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        // 显示器拓扑变化后，按屏探测出的 DDC/WMI 能力缓存必须失效重探。
        BrightnessController.Shared.InvalidateCache();
        ScheduleOverlayRecovery("display-settings-changed");
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            // Right after a resume the cursor sample can be bogus: GetCursorPos fails and WinForms falls
            // back to (0, 0), which is the top-left corner, so ignore edge actions while settling.
            edgeActionService?.SuppressFor(TimeSpan.FromSeconds(2));
            gestureService?.SuppressEdgeClicksFor(TimeSpan.FromSeconds(2));
            ScheduleOverlayRecovery("power-resume");
        }
    }

    private void OnMouseTrailPresentationFailed(object? sender, EventArgs e)
    {
        ScheduleOverlayRecovery("layered-window-present-failed");
    }

    private void OnMouseTrailScreenGeometryChanged(object? sender, EventArgs e)
    {
        // The overlay covers the whole virtual screen and caches both that rectangle and a DIB sized to it.
        // On a DPI change only the monitor the overlay sits on reports WM_DPICHANGED, so recover from the
        // overlay's own notification as well as from the main window.
        ScheduleOverlayRecovery("overlay-dpi-changed");
    }

    private void ScheduleOverlayRecovery(string reason)
    {
        if (mouseTrailForm is null || !CanUseUi() ||
            Interlocked.Exchange(ref overlayRecoveryScheduled, 1) != 0)
        {
            return;
        }

        try
        {
            BeginInvoke(() =>
            {
                try
                {
                    if (!CanUseUi() || mouseTrailForm is null)
                    {
                        return;
                    }

                    AppLogger.Information("MainForm", "overlay-recreated", $"Recreating the transparent overlay. Reason: {reason}.");
                    if (mouseTrailForm.IsOverlayPositioningActive)
                    {
                        mouseTrailForm.CancelOverlayPositioning();
                    }

                    DisposeMouseTrailForm();
                    if (loadedConfig is not null && HasEnabledOverlay(loadedConfig.Config.UiSettings))
                    {
                        EnsureMouseTrailForm().Preload();
                    }
                }
                finally
                {
                    Volatile.Write(ref overlayRecoveryScheduled, 0);
                }
            });
        }
        catch (InvalidOperationException)
        {
            Volatile.Write(ref overlayRecoveryScheduled, 0);
        }
    }

    private static bool HasEnabledOverlay(GestureUiSettings uiSettings)
    {
        return IsFeatureEnabled(uiSettings.MouseTrail.Enabled) ||
               IsFeatureEnabled(uiSettings.GestureHint.Enabled) ||
               IsFeatureEnabled(uiSettings.LevelOsd.Enabled);
    }

    private static bool IsFeatureEnabled(bool? enabled)
    {
        return enabled != false;
    }
}
