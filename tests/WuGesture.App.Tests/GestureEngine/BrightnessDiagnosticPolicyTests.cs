using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class BrightnessDiagnosticPolicyTests
{
    [Fact]
    public void Evaluate_WritableDdcSelectsDdcAndReportsCurrentBrightness()
    {
        var decision = BrightnessDiagnosticPolicy.Evaluate(new BrightnessDiagnosticProbe(
            DdcProbeOutcome.Writable,
            DdcBrightness: 72,
            WmiMatched: true,
            WmiProbeOutcome.Writable,
            WmiBrightness: 40));

        Assert.Equal(BrightnessDiagnosticValues.ChannelDdc, decision.Channel);
        Assert.Equal(72, decision.CurrentBrightness);
        Assert.True(decision.Supported);
        Assert.Equal(BrightnessDiagnosticValues.DdcWritable, decision.DdcOutcome);
        Assert.Equal(BrightnessDiagnosticValues.WmiWritable, decision.WmiOutcome);
        Assert.Contains("DDC/CI", decision.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_WmiWriteBackVerifiedSelectsWmiWhenDdcIsNotWritable()
    {
        var decision = BrightnessDiagnosticPolicy.Evaluate(new BrightnessDiagnosticProbe(
            DdcProbeOutcome.Unusable,
            DdcBrightness: null,
            WmiMatched: true,
            WmiProbeOutcome.Writable,
            WmiBrightness: 80));

        Assert.Equal(BrightnessDiagnosticValues.ChannelWmi, decision.Channel);
        Assert.Equal(80, decision.CurrentBrightness);
        Assert.True(decision.Supported);
        Assert.Equal(BrightnessDiagnosticValues.DdcUnusable, decision.DdcOutcome);
        Assert.Equal(BrightnessDiagnosticValues.WmiWritable, decision.WmiOutcome);
        Assert.Contains("WMI", decision.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_WmiMatchedButWriteBackFailsIsUnsupportedAndKeepsReadableBrightness()
    {
        var decision = BrightnessDiagnosticPolicy.Evaluate(new BrightnessDiagnosticProbe(
            DdcProbeOutcome.ReadOnly,
            DdcBrightness: 55,
            WmiMatched: true,
            WmiProbeOutcome.WriteFailed,
            WmiBrightness: 50));

        Assert.Equal(BrightnessDiagnosticValues.ChannelUnsupported, decision.Channel);
        Assert.False(decision.Supported);
        Assert.Equal(55, decision.CurrentBrightness);
        Assert.Equal(BrightnessDiagnosticValues.DdcReadOnly, decision.DdcOutcome);
        Assert.Equal(BrightnessDiagnosticValues.WmiWriteFailed, decision.WmiOutcome);
        Assert.Contains("只读", decision.Reason, StringComparison.Ordinal);
        Assert.Contains("回读校验失败", decision.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_ExternalMonitorWithoutDdcReportsUnmatchedWmiAndFallbackBrightness()
    {
        var decision = BrightnessDiagnosticPolicy.Evaluate(new BrightnessDiagnosticProbe(
            DdcProbeOutcome.Unusable,
            DdcBrightness: null,
            WmiMatched: false,
            WmiProbeOutcome.Writable,
            WmiBrightness: 90));

        Assert.Equal(BrightnessDiagnosticValues.ChannelUnsupported, decision.Channel);
        Assert.False(decision.Supported);
        Assert.Null(decision.CurrentBrightness);
        Assert.Equal(BrightnessDiagnosticValues.WmiUnmatched, decision.WmiOutcome);
        Assert.Contains("不匹配内置屏", decision.Reason, StringComparison.Ordinal);
        Assert.Contains("DDC/CI", decision.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_WmiMatchedButUnreadableKeepsNullBrightnessAndExplainsWhy()
    {
        var decision = BrightnessDiagnosticPolicy.Evaluate(new BrightnessDiagnosticProbe(
            DdcProbeOutcome.Unusable,
            DdcBrightness: null,
            WmiMatched: true,
            WmiProbeOutcome.Unreadable,
            WmiBrightness: null));

        Assert.Equal(BrightnessDiagnosticValues.ChannelUnsupported, decision.Channel);
        Assert.False(decision.Supported);
        Assert.Null(decision.CurrentBrightness);
        Assert.Equal(BrightnessDiagnosticValues.WmiUnreadable, decision.WmiOutcome);
        Assert.Contains("无法读取当前亮度", decision.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_UnsupportedUsesDdcCurrentValueWhenReadableEvenThoughNotWritable()
    {
        var decision = BrightnessDiagnosticPolicy.Evaluate(new BrightnessDiagnosticProbe(
            DdcProbeOutcome.Unusable,
            DdcBrightness: 33,
            WmiMatched: false,
            WmiProbeOutcome.Unmatched,
            WmiBrightness: null));

        Assert.Equal(BrightnessDiagnosticValues.ChannelUnsupported, decision.Channel);
        Assert.Equal(33, decision.CurrentBrightness);
    }

    [Fact]
    public void Evaluate_ClampsBrightnessToPercentRange()
    {
        var decision = BrightnessDiagnosticPolicy.Evaluate(new BrightnessDiagnosticProbe(
            DdcProbeOutcome.Writable,
            DdcBrightness: 150,
            WmiMatched: false,
            WmiProbeOutcome.Unmatched,
            WmiBrightness: null));

        Assert.Equal(100, decision.CurrentBrightness);
    }

    [Fact]
    public void ToWireDdcOutcome_MapsProbeOutcome()
    {
        Assert.Equal("writable", BrightnessDiagnosticPolicy.ToWireDdcOutcome(DdcProbeOutcome.Writable));
        Assert.Equal("readonly", BrightnessDiagnosticPolicy.ToWireDdcOutcome(DdcProbeOutcome.ReadOnly));
        Assert.Equal("unusable", BrightnessDiagnosticPolicy.ToWireDdcOutcome(DdcProbeOutcome.Unusable));
    }

    [Fact]
    public void ToWireWmiOutcome_MapsProbeOutcome()
    {
        Assert.Equal("writable", BrightnessDiagnosticPolicy.ToWireWmiOutcome(WmiProbeOutcome.Writable));
        Assert.Equal("unmatched", BrightnessDiagnosticPolicy.ToWireWmiOutcome(WmiProbeOutcome.Unmatched));
        Assert.Equal("unreadable", BrightnessDiagnosticPolicy.ToWireWmiOutcome(WmiProbeOutcome.Unreadable));
        Assert.Equal("write-failed", BrightnessDiagnosticPolicy.ToWireWmiOutcome(WmiProbeOutcome.WriteFailed));
    }

    [Fact]
    public void ExtractModelId_ParsesDeviceInterfacePathAndWmiInstanceName()
    {
        const string deviceInterfacePath =
            @"\\?\DISPLAY#LEN9053#5&13f44d0d&1&UID256#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
        const string instanceName = @"DISPLAY\LEN9053\5&13f44d0d&1&UID256_0";

        Assert.Equal("LEN9053", BrightnessDiagnosticPolicy.ExtractModelId(deviceInterfacePath));
        Assert.Equal("LEN9053", BrightnessDiagnosticPolicy.ExtractModelId(instanceName));
        Assert.Equal("AUO1234", BrightnessDiagnosticPolicy.ExtractModelId(
            @"\\?\DISPLAY#AUO1234#4&1a2b3c4d&0&UID4353#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}"));
        Assert.Equal("DEL4098", BrightnessDiagnosticPolicy.ExtractModelId(@"DISPLAY\DEL4098\5&2f3a1c2&0&UID4352_1"));
    }

    [Fact]
    public void ExtractModelId_ReturnsEmptyForUnknownOrMalformedInput()
    {
        Assert.Equal(string.Empty, BrightnessDiagnosticPolicy.ExtractModelId(null));
        Assert.Equal(string.Empty, BrightnessDiagnosticPolicy.ExtractModelId("  "));
        Assert.Equal(string.Empty, BrightnessDiagnosticPolicy.ExtractModelId(@"MONITOR\LEN9053\{4d36e96e-e325-11ce-bfc1-08002be10318}\0001"));
        Assert.Equal(string.Empty, BrightnessDiagnosticPolicy.ExtractModelId(@"\\.\DISPLAY1"));
        Assert.Equal(string.Empty, BrightnessDiagnosticPolicy.ExtractModelId(@"\\?\DISPLAY#"));
    }

    [Fact]
    public void DecodeWmiIdString_StopsAtNullTerminatorAndTrims()
    {
        ushort[] manufacturer = ['L', 'e', 'n', 'o', 'v', 'o', 0, 'X'];
        ushort[] friendly = [' ', 'X', '1', ' ', 'C', 'a', 'r', 'b', 'o', 'n', ' ', 0];

        Assert.Equal("Lenovo", BrightnessDiagnosticPolicy.DecodeWmiIdString(manufacturer));
        Assert.Equal("X1 Carbon", BrightnessDiagnosticPolicy.DecodeWmiIdString(friendly));
        Assert.Equal(string.Empty, BrightnessDiagnosticPolicy.DecodeWmiIdString(null));
        Assert.Equal(string.Empty, BrightnessDiagnosticPolicy.DecodeWmiIdString([]));
        Assert.Equal(string.Empty, BrightnessDiagnosticPolicy.DecodeWmiIdString([0, 65]));
    }

    [Fact]
    public void ResolveDisplayName_PrefersWmiIdentityThenModelThenDeviceName()
    {
        const string deviceId =
            @"\\?\DISPLAY#LEN9053#5&13f44d0d&1&UID256#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";

        Assert.Equal(
            "Lenovo ThinkPad X1 Carbon",
            BrightnessDiagnosticPolicy.ResolveDisplayName("LEN9053", "Lenovo", "ThinkPad X1 Carbon", @"\\.\DISPLAY1", deviceId));
        Assert.Equal(
            "Lenovo LEN9053",
            BrightnessDiagnosticPolicy.ResolveDisplayName("LEN9053", "Lenovo", "", @"\\.\DISPLAY1", deviceId));
        Assert.Equal(
            "LEN9053",
            BrightnessDiagnosticPolicy.ResolveDisplayName("LEN9053", "", "", @"\\.\DISPLAY1", deviceId));
        Assert.Equal(
            "DEL4098",
            BrightnessDiagnosticPolicy.ResolveDisplayName("", "", "", @"\\.\DISPLAY2", @"\\?\DISPLAY#DEL4098#5&2f3a1c2&0&UID4352#{guid}"));
        Assert.Equal(
            @"\\.\DISPLAY1",
            BrightnessDiagnosticPolicy.ResolveDisplayName("", "", "", @"\\.\DISPLAY1", "not-a-device-id"));
    }

    [Fact]
    public void Sort_PrimaryDisplayFirstAndPreservesRelativeOrderForOthers()
    {
        var displays = new[]
        {
            new BrightnessDiagnosticDisplay { DeviceName = @"\\.\DISPLAY2", DisplayName = "B" },
            new BrightnessDiagnosticDisplay { DeviceName = @"\\.\DISPLAY1", DisplayName = "A", IsPrimary = true },
            new BrightnessDiagnosticDisplay { DeviceName = @"\\.\DISPLAY3", DisplayName = "C" },
            new BrightnessDiagnosticDisplay { DeviceName = @"\\.\DISPLAY4", DisplayName = "D", IsPrimary = true }
        };

        var sorted = BrightnessDiagnosticPolicy.Sort(displays);

        Assert.Equal(["A", "D", "B", "C"], sorted.Select(display => display.DisplayName));
    }
}
