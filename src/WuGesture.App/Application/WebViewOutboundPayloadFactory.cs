using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App;

/// <summary>
/// 宿主发往 WebView 的出站消息工厂：除结构复杂的 <c>rules</c> 载荷仍由
/// <see cref="WebViewRulesPayloadFactory"/> 生成外，状态、录制结果、配置结果、更新进度等消息统一在这里
/// 构造，字段名与前端 <c>WEBVIEW_MESSAGE_TYPES</c> 契约保持一致，避免调用方各自手写匿名对象导致漂移。
/// </summary>
internal static class WebViewOutboundPayloadFactory
{
    public static string EdgeActionFailed(string actionName, string error)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.EdgeActionFailed,
            action = actionName,
            error
        });
    }

    public static string HotkeyRecorded(string requestId, IReadOnlyList<string> keys)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.HotkeyRecorded,
            requestId,
            keys
        });
    }

    public static string Status(string status)
    {
        return Status(status, AppPaths.IsPortable, AppPaths.ConfigDataDirectory);
    }

    public static string Status(string status, bool isPortable, string dataDirectory, bool windowMaximized = false)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.Status,
            status,
            isPortable,
            dataDirectory,
            windowMaximized
        });
    }

    public static string WindowState(bool maximized)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.WindowState,
            maximized
        });
    }

    public static string UpdateCompleted(string version)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.UpdateCompleted,
            version,
            message = $"已更新到 {version}。"
        });
    }

    public static string ConfigResult(bool success, string message, string operation)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.ConfigResult,
            success,
            message,
            operation
        });
    }

    public static string WebDavResult(string operation, bool success, string message)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.WebDavResult,
            operation,
            success,
            message
        });
    }

    public static string OverlayPositioning(string target, string phase, int offsetX, int offsetY)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.OverlayPositioning,
            target,
            phase,
            offsetX,
            offsetY
        });
    }

    public static string BrightnessDiagnostic(IReadOnlyList<BrightnessDiagnosticDisplay> displays)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.BrightnessDiagnostic,
            ok = true,
            displays = displays.Select(display => new
            {
                deviceName = display.DeviceName,
                deviceId = display.DeviceId,
                modelId = display.ModelId,
                displayName = display.DisplayName,
                isPrimary = display.IsPrimary,
                isWmiMatched = display.IsWmiMatched,
                wmiOutcome = display.WmiOutcome,
                ddcOutcome = display.DdcOutcome,
                channel = display.Channel,
                currentBrightness = display.CurrentBrightness,
                supported = display.Supported,
                reason = display.Reason
            }).ToArray()
        });
    }

    public static string BrightnessDiagnosticFailed(string error)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.BrightnessDiagnostic,
            ok = false,
            error = string.IsNullOrWhiteSpace(error) ? "亮度检测失败，请查看日志了解详情。" : error
        });
    }

    public static string ApplicationSelected(
        string requestId,
        string name,
        string displayName,
        string path,
        string category,
        string icon)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.ApplicationSelected,
            requestId,
            name,
            displayName,
            path,
            category,
            icon
        });
    }

    public static string GestureRecorded(
        string requestId,
        string button,
        IReadOnlyList<string> modifiers,
        IReadOnlyList<string> pattern,
        IReadOnlyList<int[]> trajectory)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.GestureRecorded,
            requestId,
            button,
            modifiers,
            pattern,
            trajectory
        });
    }

    public static string GestureActionFailed(
        IReadOnlyList<string> pattern,
        string actionName,
        string error)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.GestureActionFailed,
            pattern,
            action = actionName,
            error
        });
    }

    public static string UpdateAvailable(
        string currentVersion,
        string latestVersion,
        string source,
        string preferredSource,
        string notes,
        string? publishedAt,
        string htmlUrl,
        string assetName,
        long assetSize,
        bool manual,
        bool openAbout = false)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.UpdateAvailable,
            currentVersion,
            latestVersion,
            source,
            preferredSource,
            notes,
            publishedAt,
            htmlUrl,
            assetName,
            assetSize,
            manual,
            openAbout
        });
    }

    public static string UpdateNone(string currentVersion)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.UpdateNone,
            currentVersion
        });
    }

    public static string UpdateError(string message)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.UpdateError,
            message
        });
    }

    public static string UpdateProgress(string phase, int percent, long receivedBytes, long totalBytes)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.UpdateProgress,
            phase,
            percent,
            receivedBytes,
            totalBytes
        });
    }

    public static string UpdateFailed(string message)
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.UpdateFailed,
            message
        });
    }

    public static string UpdateRestarting()
    {
        return Serialize(new
        {
            type = WebViewMessageTypes.UpdateRestarting,
            message = "更新已准备就绪，WuGesture 正在重启。"
        });
    }

    private static string Serialize<T>(T payload)
    {
        return JsonSerializer.Serialize(payload, WebMessageJson.Options);
    }
}
