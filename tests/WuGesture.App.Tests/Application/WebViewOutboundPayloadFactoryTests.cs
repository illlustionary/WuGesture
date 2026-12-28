using System.Text.Json;
using WuGesture.App;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class WebViewOutboundPayloadFactoryTests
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
}
