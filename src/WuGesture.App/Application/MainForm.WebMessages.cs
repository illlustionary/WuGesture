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
    private void OnEdgeActionFailed(object? sender, EdgeActionFailedEventArgs e)
    {
        AppLogger.Error("MainForm", "edge-action-failed", $"Edge action failed: {e.ActionName}.", e.Exception);
        if (!CanUseUi())
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvokeSafe(() => OnEdgeActionFailed(sender, e));
            return;
        }

        var payload = WebViewOutboundPayloadFactory.EdgeActionFailed(e.ActionName, e.Exception.Message);

        TryPostWebMessage(payload);
    }

    private void OnHotkeyRecorded(object? sender, HotkeyRecordedEventArgs e)
    {
        if (!CanUseUi())
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvokeSafe(() => OnHotkeyRecorded(sender, e));
            return;
        }

        var payload = WebViewOutboundPayloadFactory.HotkeyRecorded(e.RequestId, e.Keys);

        TryPostWebMessage(payload);
    }

    private void PostStatus(string status)
    {
        var windowMaximized = WindowState == FormWindowState.Maximized;
        lastPostedWindowMaximized = windowMaximized;
        var payload = WebViewOutboundPayloadFactory.Status(
            status,
            AppPaths.IsPortable,
            AppPaths.ConfigDataDirectory,
            windowMaximized);

        TryPostWebMessage(payload);
    }

    private void PostRules()
    {
        if (loadedConfig is null)
        {
            return;
        }

        TryPostWebMessage(WebViewRulesPayloadFactory.Create(loadedConfig));
    }

    private void HandleWebMessage(string json)
    {
        if (!CanUseUi())
        {
            return;
        }

        webMessageRouter.Route(json);
    }

    private void HandleUiReady(string json)
    {
        if (webUiReadyCompletion is null)
        {
            // 用户手动刷新页面时也会收到，没有等待方就直接忽略。
            return;
        }

        webUiReadyCompletion.TrySetResult();
    }

    private void HandleStatusRequest(string? messageType)
    {
        if (!string.Equals(messageType, WebViewMessageTypes.GetStatus, StringComparison.Ordinal))
        {
            AppLogger.Warning(
                "MainForm",
                "unknown-message",
                $"Ignoring an unknown string WebView message: {messageType ?? "null"}.");
            return;
        }

        PostStatus(isUserPaused ? "paused" : "running");
        PostRules();
        extensionCoordinator.PostExtensions();
        hasWebUiLoaded = true;
        PostUpdateCompleted();
        updateCoordinator.PostPendingPrompt();
    }

    private void PostUpdateCompleted()
    {
        if (!isUpdateRestart || hasPostedUpdateCompleted)
        {
            return;
        }

        hasPostedUpdateCompleted = true;
        var version = AppIdentity.GetDisplayVersion();
        AppLogger.Information(
            "MainForm",
            "update-completed",
            $"Showing the About page after the update restart (current version: {version}).");
        TryPostWebMessage(WebViewOutboundPayloadFactory.UpdateCompleted(version));
    }

    private Dictionary<string, Action<string>> CreateWebMessageHandlers()
    {
        return new Dictionary<string, Action<string>>(StringComparer.Ordinal)
        {
            [WebViewMessageTypes.SelectApplication] = applicationPickerCoordinator.Select,
            [WebViewMessageTypes.PickApplicationWindow] = applicationPickerCoordinator.PickWindow,
            [WebViewMessageTypes.OpenApplicationFolder] = applicationPickerCoordinator.OpenFolder,
            [WebViewMessageTypes.OpenDataFolder] = _ => OpenDirectoryInExplorer(AppPaths.ConfigDataDirectory, "data-directory"),
            [WebViewMessageTypes.SetPortableMode] = SetPortableMode,
            [WebViewMessageTypes.StartGestureRecording] = StartGestureRecording,
            [WebViewMessageTypes.StopGestureRecording] = _ => StopGestureRecording(),
            [WebViewMessageTypes.SetGesturePaused] = SetGesturePaused,
            [WebViewMessageTypes.SetUserPaused] = SetUserPaused,
            [WebViewMessageTypes.StartHotkeyRecording] = StartHotkeyRecording,
            [WebViewMessageTypes.StopHotkeyRecording] = _ => hotkeyRecorder.Stop(),
            [WebViewMessageTypes.SaveRules] = configurationCoordinator.Save,
            [WebViewMessageTypes.WebDavTest] = configurationCoordinator.TestWebDavConnection,
            [WebViewMessageTypes.WebDavSave] = configurationCoordinator.SaveToWebDav,
            [WebViewMessageTypes.WebDavRestore] = configurationCoordinator.RestoreFromWebDav,
            [WebViewMessageTypes.ExportConfig] = configurationCoordinator.Export,
            [WebViewMessageTypes.ImportConfig] = _ => configurationCoordinator.Import(),
            [WebViewMessageTypes.ReloadRules] = _ => configurationCoordinator.Reload(),
            [WebViewMessageTypes.ResetRules] = _ => configurationCoordinator.Reset(),
            [WebViewMessageTypes.PreviewLevelOsd] = PreviewLevelOsd,
            [WebViewMessageTypes.PreviewGestureHint] = _ => PreviewGestureHint(),
            [WebViewMessageTypes.DiagnoseBrightness] = _ => DiagnoseBrightness(),
            [WebViewMessageTypes.StartOverlayPositioning] = StartOverlayPositioning,
            [WebViewMessageTypes.StopOverlayPositioning] = _ => StopOverlayPositioning(),
            [WebViewMessageTypes.UiReady] = HandleUiReady,
            [WebViewMessageTypes.CheckUpdate] = _ => updateCoordinator.CheckForUpdate(manual: true),
            [WebViewMessageTypes.StartUpdate] = _ => updateCoordinator.StartUpdate(),
            [WebViewMessageTypes.CancelUpdate] = _ => updateCoordinator.Cancel(),
            [WebViewMessageTypes.OpenUpdatePage] = _ => updateCoordinator.OpenReleasePage(),
            [WebViewMessageTypes.GetExtensions] = _ => extensionCoordinator.GetExtensions(),
            [WebViewMessageTypes.SetExtensionEnabled] = extensionCoordinator.SetExtensionEnabled,
            [WebViewMessageTypes.ReloadExtensions] = _ => extensionCoordinator.ReloadExtensions(),
            [WebViewMessageTypes.OpenExtensionsFolder] = extensionCoordinator.OpenExtensionsFolder,
            [WebViewMessageTypes.InvokeExtensionAction] = extensionCoordinator.InvokeExtensionAction,
            [WebViewMessageTypes.GetExtensionCatalog] = _ => extensionCoordinator.GetExtensionCatalog(),
            [WebViewMessageTypes.InstallExtension] = extensionCoordinator.InstallExtension,
            [WebViewMessageTypes.UninstallExtension] = extensionCoordinator.UninstallExtension,
            [WebViewMessageTypes.UpdateExtension] = extensionCoordinator.UpdateExtension
        };
    }
}
