using System.Text.Json;
using WuGesture.App;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class WebViewOutboundPayloadFactoryTests
{
    [Fact]
    public void StatusAndSimpleFailureMessages_CarryTheirTypeAndFields()
    {
        using var status = Parse(WebViewOutboundPayloadFactory.Status("paused"));
        Assert.Equal(WebViewMessageTypes.Status, status.RootElement.GetProperty("type").GetString());
        Assert.Equal("paused", status.RootElement.GetProperty("status").GetString());

        using var edgeFailed = Parse(WebViewOutboundPayloadFactory.EdgeActionFailed("Edge", "boom"));
        Assert.Equal(WebViewMessageTypes.EdgeActionFailed, edgeFailed.RootElement.GetProperty("type").GetString());
        Assert.Equal("Edge", edgeFailed.RootElement.GetProperty("action").GetString());
        Assert.Equal("boom", edgeFailed.RootElement.GetProperty("error").GetString());

        using var hotkey = Parse(WebViewOutboundPayloadFactory.HotkeyRecorded("req-1", ["Ctrl", "C"]));
        Assert.Equal(WebViewMessageTypes.HotkeyRecorded, hotkey.RootElement.GetProperty("type").GetString());
        Assert.Equal("req-1", hotkey.RootElement.GetProperty("requestId").GetString());
        Assert.Equal(["Ctrl", "C"], hotkey.RootElement.GetProperty("keys").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public void Status_ExposesPortableModeAndDirectoryPaths()
    {
        using var status = Parse(WebViewOutboundPayloadFactory.Status(
            "running",
            isPortable: true,
            dataDirectory: "D:/WuGesture",
            windowMaximized: true));

        var root = status.RootElement;
        Assert.Equal(WebViewMessageTypes.Status, root.GetProperty("type").GetString());
        Assert.Equal("running", root.GetProperty("status").GetString());
        Assert.True(root.GetProperty("isPortable").GetBoolean());
        Assert.Equal("D:/WuGesture", root.GetProperty("dataDirectory").GetString());
        Assert.True(root.GetProperty("windowMaximized").GetBoolean());
        Assert.False(root.TryGetProperty("programDirectory", out _));

        using var normal = Parse(WebViewOutboundPayloadFactory.Status(
            "running",
            isPortable: false,
            dataDirectory: "D:/WuGesture"));
        Assert.False(normal.RootElement.GetProperty("windowMaximized").GetBoolean());

        using var simple = Parse(WebViewOutboundPayloadFactory.Status("paused"));
        Assert.False(simple.RootElement.GetProperty("windowMaximized").GetBoolean());
    }

    [Fact]
    public void WindowState_SerializesMaximizedFlag()
    {
        using var maximized = Parse(WebViewOutboundPayloadFactory.WindowState(true));
        Assert.Equal(WebViewMessageTypes.WindowState, maximized.RootElement.GetProperty("type").GetString());
        Assert.Equal("window-state", maximized.RootElement.GetProperty("type").GetString());
        Assert.True(maximized.RootElement.GetProperty("maximized").GetBoolean());

        using var restored = Parse(WebViewOutboundPayloadFactory.WindowState(false));
        Assert.Equal(WebViewMessageTypes.WindowState, restored.RootElement.GetProperty("type").GetString());
        Assert.False(restored.RootElement.GetProperty("maximized").GetBoolean());
    }

    [Fact]
    public void ConfigAndWebDavResults_KeepResultFieldNames()
    {
        using var config = Parse(WebViewOutboundPayloadFactory.ConfigResult(false, "保存配置失败：原因", "save"));
        Assert.Equal(WebViewMessageTypes.ConfigResult, config.RootElement.GetProperty("type").GetString());
        Assert.False(config.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("保存配置失败：原因", config.RootElement.GetProperty("message").GetString());
        Assert.Equal("save", config.RootElement.GetProperty("operation").GetString());

        using var webDav = Parse(WebViewOutboundPayloadFactory.WebDavResult("restore", true, "done"));
        Assert.Equal(WebViewMessageTypes.WebDavResult, webDav.RootElement.GetProperty("type").GetString());
        Assert.Equal("restore", webDav.RootElement.GetProperty("operation").GetString());
        Assert.True(webDav.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("done", webDav.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public void GestureMessages_SerializeRecordedPayloadAndFailurePayload()
    {
        using var recorded = Parse(WebViewOutboundPayloadFactory.GestureRecorded(
            "req-2",
            "right",
            ["left"],
            ["Up", "Right"],
            new[] { new[] { 10, 20 }, new[] { 930, 500 } }));
        Assert.Equal(WebViewMessageTypes.GestureRecorded, recorded.RootElement.GetProperty("type").GetString());
        Assert.Equal("req-2", recorded.RootElement.GetProperty("requestId").GetString());
        Assert.Equal("right", recorded.RootElement.GetProperty("button").GetString());
        Assert.Equal(["left"], recorded.RootElement.GetProperty("modifiers").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal(["Up", "Right"], recorded.RootElement.GetProperty("pattern").EnumerateArray().Select(item => item.GetString()));
        var trajectory = recorded.RootElement.GetProperty("trajectory").EnumerateArray().ToArray();
        Assert.Equal(2, trajectory.Length);
        Assert.Equal([10, 20], trajectory[0].EnumerateArray().Select(item => item.GetInt32()));
        Assert.Equal([930, 500], trajectory[1].EnumerateArray().Select(item => item.GetInt32()));

        using var emptyTrajectory = Parse(WebViewOutboundPayloadFactory.GestureRecorded(
            "req-2b",
            "right",
            [],
            [],
            []));
        var emptyTrajectoryElement = emptyTrajectory.RootElement.GetProperty("trajectory");
        Assert.Equal(JsonValueKind.Array, emptyTrajectoryElement.ValueKind);
        Assert.Equal(0, emptyTrajectoryElement.GetArrayLength());

        using var failed = Parse(WebViewOutboundPayloadFactory.GestureActionFailed(["Down"], "关闭窗口", "denied"));
        Assert.Equal(WebViewMessageTypes.GestureActionFailed, failed.RootElement.GetProperty("type").GetString());
        Assert.Equal(["Down"], failed.RootElement.GetProperty("pattern").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal("关闭窗口", failed.RootElement.GetProperty("action").GetString());
        Assert.Equal("denied", failed.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public void ApplicationSelected_SerializesPickerResult()
    {
        using var document = Parse(WebViewOutboundPayloadFactory.ApplicationSelected(
            "req-3",
            "notepad",
            "记事本",
            @"C:\Windows\notepad.exe",
            "工具",
            "data:image/png;base64,abc"));

        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.ApplicationSelected, root.GetProperty("type").GetString());
        Assert.Equal("req-3", root.GetProperty("requestId").GetString());
        Assert.Equal("notepad", root.GetProperty("name").GetString());
        Assert.Equal("记事本", root.GetProperty("displayName").GetString());
        Assert.Equal(@"C:\Windows\notepad.exe", root.GetProperty("path").GetString());
        Assert.Equal("工具", root.GetProperty("category").GetString());
        Assert.Equal("data:image/png;base64,abc", root.GetProperty("icon").GetString());
    }

    [Fact]
    public void UpdateMessages_CoverAvailableProgressAndStatusStates()
    {
        using var available = Parse(WebViewOutboundPayloadFactory.UpdateAvailable(
            "1.0.0",
            "v1.1.0",
            "github",
            "gitee",
            "notes",
            "2026-12-16",
            "https://example.com/release",
            "WuGesture-v1.1.0-windows-x64.zip",
            2048,
            true));
        var availableRoot = available.RootElement;
        Assert.Equal(WebViewMessageTypes.UpdateAvailable, availableRoot.GetProperty("type").GetString());
        Assert.Equal("1.0.0", availableRoot.GetProperty("currentVersion").GetString());
        Assert.Equal("v1.1.0", availableRoot.GetProperty("latestVersion").GetString());
        Assert.Equal("github", availableRoot.GetProperty("source").GetString());
        Assert.Equal("gitee", availableRoot.GetProperty("preferredSource").GetString());
        Assert.Equal("notes", availableRoot.GetProperty("notes").GetString());
        Assert.Equal("2026-12-16", availableRoot.GetProperty("publishedAt").GetString());
        Assert.Equal("https://example.com/release", availableRoot.GetProperty("htmlUrl").GetString());
        Assert.Equal("WuGesture-v1.1.0-windows-x64.zip", availableRoot.GetProperty("assetName").GetString());
        Assert.Equal(2048, availableRoot.GetProperty("assetSize").GetInt64());
        Assert.True(availableRoot.GetProperty("manual").GetBoolean());
        Assert.False(availableRoot.GetProperty("openAbout").GetBoolean());

        using var availableFromNotification = Parse(WebViewOutboundPayloadFactory.UpdateAvailable(
            "1.0.0",
            "v1.1.0",
            "github",
            "gitee",
            "notes",
            "2026-12-16",
            "https://example.com/release",
            "WuGesture-v1.1.0-windows-x64.zip",
            2048,
            false,
            openAbout: true));
        Assert.True(availableFromNotification.RootElement.GetProperty("openAbout").GetBoolean());

        using var progress = Parse(WebViewOutboundPayloadFactory.UpdateProgress("downloading", 42, 420, 1000));
        Assert.Equal(WebViewMessageTypes.UpdateProgress, progress.RootElement.GetProperty("type").GetString());
        Assert.Equal("downloading", progress.RootElement.GetProperty("phase").GetString());
        Assert.Equal(42, progress.RootElement.GetProperty("percent").GetInt32());
        Assert.Equal(420, progress.RootElement.GetProperty("receivedBytes").GetInt64());
        Assert.Equal(1000, progress.RootElement.GetProperty("totalBytes").GetInt64());

        using var none = Parse(WebViewOutboundPayloadFactory.UpdateNone("1.0.0"));
        Assert.Equal(WebViewMessageTypes.UpdateNone, none.RootElement.GetProperty("type").GetString());
        Assert.Equal("1.0.0", none.RootElement.GetProperty("currentVersion").GetString());

        using var error = Parse(WebViewOutboundPayloadFactory.UpdateError("network"));
        Assert.Equal(WebViewMessageTypes.UpdateError, error.RootElement.GetProperty("type").GetString());
        Assert.Equal("network", error.RootElement.GetProperty("message").GetString());

        using var failed = Parse(WebViewOutboundPayloadFactory.UpdateFailed("hash"));
        Assert.Equal(WebViewMessageTypes.UpdateFailed, failed.RootElement.GetProperty("type").GetString());
        Assert.Equal("hash", failed.RootElement.GetProperty("message").GetString());

        using var restarting = Parse(WebViewOutboundPayloadFactory.UpdateRestarting());
        Assert.Equal(WebViewMessageTypes.UpdateRestarting, restarting.RootElement.GetProperty("type").GetString());
        Assert.Equal("更新已准备就绪，WuGesture 正在重启。", restarting.RootElement.GetProperty("message").GetString());

        using var completed = Parse(WebViewOutboundPayloadFactory.UpdateCompleted("1.1.0"));
        Assert.Equal(WebViewMessageTypes.UpdateCompleted, completed.RootElement.GetProperty("type").GetString());
        Assert.Equal("1.1.0", completed.RootElement.GetProperty("version").GetString());
        Assert.Equal("已更新到 1.1.0。", completed.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public void BrightnessDiagnostic_SerializesPerDisplayResultsAndFailure()
    {
        using var document = Parse(WebViewOutboundPayloadFactory.BrightnessDiagnostic(
        [
            new BrightnessDiagnosticDisplay
            {
                DeviceName = @"\\.\DISPLAY1",
                DeviceId = @"\\?\DISPLAY#LEN9053#5&13f44d0d&1&UID256#{GUID}",
                ModelId = "LEN9053",
                DisplayName = "Lenovo ThinkPad X1 Carbon",
                IsPrimary = true,
                IsWmiMatched = true,
                WmiOutcome = BrightnessDiagnosticValues.WmiWritable,
                DdcOutcome = BrightnessDiagnosticValues.DdcUnusable,
                Channel = BrightnessDiagnosticValues.ChannelWmi,
                CurrentBrightness = 80,
                Supported = true,
                Reason = "DDC/CI 不可用；WMI 实例匹配内置屏且读写自检通过，可调节亮度。"
            },
            new BrightnessDiagnosticDisplay
            {
                DeviceName = @"\\.\DISPLAY2",
                DeviceId = @"\\?\DISPLAY#DEL4098#5&2f3a1c2&0&UID4352#{GUID}",
                ModelId = "DEL4098",
                DisplayName = "DEL4098",
                IsPrimary = false,
                IsWmiMatched = false,
                WmiOutcome = BrightnessDiagnosticValues.WmiUnmatched,
                DdcOutcome = BrightnessDiagnosticValues.DdcUnusable,
                Channel = BrightnessDiagnosticValues.ChannelUnsupported,
                CurrentBrightness = null,
                Supported = false,
                Reason = "未检测到可用的 DDC/CI 亮度接口；WMI 实例不匹配内置屏。"
            }
        ]));

        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.BrightnessDiagnostic, root.GetProperty("type").GetString());
        Assert.True(root.GetProperty("ok").GetBoolean());
        var displays = root.GetProperty("displays").EnumerateArray().ToArray();
        Assert.Equal(2, displays.Length);

        var first = displays[0];
        Assert.Equal(@"\\.\DISPLAY1", first.GetProperty("deviceName").GetString());
        Assert.Equal("LEN9053", first.GetProperty("modelId").GetString());
        Assert.Equal("Lenovo ThinkPad X1 Carbon", first.GetProperty("displayName").GetString());
        Assert.True(first.GetProperty("isPrimary").GetBoolean());
        Assert.True(first.GetProperty("isWmiMatched").GetBoolean());
        Assert.Equal("writable", first.GetProperty("wmiOutcome").GetString());
        Assert.Equal("unusable", first.GetProperty("ddcOutcome").GetString());
        Assert.Equal("wmi", first.GetProperty("channel").GetString());
        Assert.Equal(80, first.GetProperty("currentBrightness").GetInt32());
        Assert.True(first.GetProperty("supported").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(first.GetProperty("reason").GetString()));

        var second = displays[1];
        Assert.False(second.GetProperty("isPrimary").GetBoolean());
        Assert.False(second.GetProperty("supported").GetBoolean());
        Assert.Equal("unsupported", second.GetProperty("channel").GetString());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("currentBrightness").ValueKind);

        using var failed = Parse(WebViewOutboundPayloadFactory.BrightnessDiagnosticFailed("探测失败"));
        Assert.Equal(WebViewMessageTypes.BrightnessDiagnostic, failed.RootElement.GetProperty("type").GetString());
        Assert.False(failed.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal("探测失败", failed.RootElement.GetProperty("error").GetString());
        Assert.False(failed.RootElement.TryGetProperty("displays", out _));

        using var blank = Parse(WebViewOutboundPayloadFactory.BrightnessDiagnosticFailed("  "));
        Assert.False(string.IsNullOrWhiteSpace(blank.RootElement.GetProperty("error").GetString()));
    }

    [Fact]
    public void OverlayPositioning_SerializesTargetPhaseAndOffsets()
    {
        using var document = Parse(WebViewOutboundPayloadFactory.OverlayPositioning("gestureHint", "moved", 120, -80));

        var root = document.RootElement;
        Assert.Equal(WebViewMessageTypes.OverlayPositioning, root.GetProperty("type").GetString());
        Assert.Equal("gestureHint", root.GetProperty("target").GetString());
        Assert.Equal("moved", root.GetProperty("phase").GetString());
        Assert.Equal(120, root.GetProperty("offsetX").GetInt32());
        Assert.Equal(-80, root.GetProperty("offsetY").GetInt32());
    }

    private static JsonDocument Parse(string json)
    {
        return JsonDocument.Parse(json);
    }
}
