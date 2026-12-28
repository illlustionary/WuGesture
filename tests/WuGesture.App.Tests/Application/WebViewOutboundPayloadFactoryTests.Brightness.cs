using System.Text.Json;
using WuGesture.App;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class WebViewOutboundPayloadFactoryTests
{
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
}
