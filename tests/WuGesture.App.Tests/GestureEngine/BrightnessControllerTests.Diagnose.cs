using System.Drawing;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class BrightnessControllerTests
{
    [Fact]
    public void DiagnoseAll_NoActiveMonitors_ReturnsEmptyWithoutWmiQueries()
    {
        var hardware = new FakeBrightnessHardware();
        var (controller, _) = CreateController(hardware);

        var displays = controller.DiagnoseAll();

        Assert.Empty(displays);
        Assert.Empty(hardware.WmiInstanceNameQueries);
        Assert.Equal(0, hardware.WmiIdentityQueryCount);
        Assert.Empty(hardware.OpenedSessions);
    }

    [Fact]
    public void DiagnoseAll_EvaluatesMonitorsAndSortsPrimaryFirst()
    {
        var secondaryHandle = new IntPtr(0x201);
        var primaryHandle = new IntPtr(0x202);
        var ddcHandle = new IntPtr(0x203);
        var secondaryPhysical = new IntPtr(0xA1);
        var ddcPhysical = new IntPtr(0xC1);
        var hardware = new FakeBrightnessHardware();
        hardware.ActiveMonitors.AddRange([secondaryHandle, primaryHandle, ddcHandle]);
        hardware.MonitorInfos[secondaryHandle] = new BrightnessMonitorInfo(
            @"\\.\DISPLAY2",
            false,
            ExternalDeviceId);
        hardware.MonitorInfos[primaryHandle] = new BrightnessMonitorInfo(
            @"\\.\DISPLAY1",
            true,
            BuiltInDeviceId);
        hardware.MonitorInfos[ddcHandle] = new BrightnessMonitorInfo(
            @"\\.\DISPLAY3",
            false,
            @"\\?\DISPLAY#DEL4098#5&2f3a1c2&0&UID9998#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}");
        hardware.OpenPhysicalMonitorsHandler = handle =>
        {
            if (handle == secondaryHandle)
            {
                return new FakePhysicalMonitorSession(secondaryPhysical);
            }

            return handle == ddcHandle
                ? new FakePhysicalMonitorSession(ddcPhysical)
                : null;
        };
        hardware.ReadDdcHandler = handle => handle == secondaryPhysical
            ? new DdcReadResult(true, 0, 33, 100)
            : new DdcReadResult(true, 0, 40, 100);
        hardware.SetDdcHandler = (handle, _) => handle == ddcPhysical;
        hardware.ReadWmiInstanceNamesHandler = className => className switch
        {
            "WmiMonitorBrightness" => [BuiltInInstanceName],
            "WmiMonitorBrightnessMethods" => [BuiltInInstanceName],
            _ => []
        };
        hardware.ReadWmiIdentitiesHandler = () =>
            [new BrightnessWmiMonitorIdentity(BuiltInInstanceName, "Lenovo", "ThinkPad X1")];
        hardware.ReadWmiBrightnessHandler = _ => 70;
        hardware.SetWmiBrightnessHandler = (_, _) => new BrightnessWmiWriteResult(0);
        var (controller, _) = CreateController(hardware);

        var displays = controller.DiagnoseAll();

        Assert.Equal(
            [@"\\.\DISPLAY1", @"\\.\DISPLAY2", @"\\.\DISPLAY3"],
            displays.Select(display => display.DeviceName));

        var primary = displays[0];
        Assert.Equal("LEN9053", primary.ModelId);
        Assert.Equal("Lenovo ThinkPad X1", primary.DisplayName);
        Assert.True(primary.IsPrimary);
        Assert.True(primary.IsWmiMatched);
        Assert.Equal(BrightnessDiagnosticValues.ChannelWmi, primary.Channel);
        Assert.Equal(BrightnessDiagnosticValues.DdcUnusable, primary.DdcOutcome);
        Assert.Equal(BrightnessDiagnosticValues.WmiWritable, primary.WmiOutcome);
        Assert.Equal(70, primary.CurrentBrightness);
        Assert.True(primary.Supported);
        Assert.Contains("WMI", primary.Reason, StringComparison.Ordinal);

        var secondary = displays[1];
        Assert.Equal("DEL4098", secondary.ModelId);
        Assert.Equal("DEL4098", secondary.DisplayName);
        Assert.False(secondary.IsPrimary);
        Assert.False(secondary.IsWmiMatched);
        Assert.Equal(BrightnessDiagnosticValues.ChannelUnsupported, secondary.Channel);
        Assert.Equal(BrightnessDiagnosticValues.DdcReadOnly, secondary.DdcOutcome);
        Assert.Equal(BrightnessDiagnosticValues.WmiUnmatched, secondary.WmiOutcome);
        Assert.Equal(33, secondary.CurrentBrightness);
        Assert.False(secondary.Supported);

        var ddcDisplay = displays[2];
        Assert.Equal("DEL4098", ddcDisplay.ModelId);
        Assert.False(ddcDisplay.IsWmiMatched);
        Assert.Equal(BrightnessDiagnosticValues.ChannelDdc, ddcDisplay.Channel);
        Assert.Equal(BrightnessDiagnosticValues.DdcWritable, ddcDisplay.DdcOutcome);
        Assert.Equal(BrightnessDiagnosticValues.WmiUnmatched, ddcDisplay.WmiOutcome);
        Assert.Equal(40, ddcDisplay.CurrentBrightness);
        Assert.True(ddcDisplay.Supported);

        var wmiWrite = Assert.Single(hardware.WmiWrites);
        Assert.Equal(BuiltInDeviceId, wmiWrite.DeviceId);
        Assert.Equal(70, wmiWrite.Level);
        Assert.Equal(2, hardware.OpenedSessions.Count);
        Assert.All(hardware.OpenedSessions, session => Assert.Equal(1, session.DisposeCount));
    }

    [Fact]
    public void DiagnoseAll_ProbeDdcSkipsInvalidMonitorsAndReportsReadOnly()
    {
        var monitorHandle = new IntPtr(0x300);
        var invalidPhysical = new IntPtr(0x301);
        var readOnlyPhysical = new IntPtr(0x302);
        var hardware = new FakeBrightnessHardware();
        hardware.ActiveMonitors.Add(monitorHandle);
        hardware.MonitorInfos[monitorHandle] = new BrightnessMonitorInfo(
            @"\\.\DISPLAY4",
            false,
            ExternalDeviceId);
        hardware.OpenPhysicalMonitorsHandler = _ =>
            new FakePhysicalMonitorSession(IntPtr.Zero, invalidPhysical, readOnlyPhysical);
        hardware.ReadDdcHandler = handle => handle == readOnlyPhysical
            ? new DdcReadResult(true, 0, 25, 50)
            : new DdcReadResult(false, 0, 0, 0);
        hardware.SetDdcHandler = (_, _) => false;
        var (controller, _) = CreateController(hardware);

        var display = Assert.Single(controller.DiagnoseAll());

        Assert.Equal(BrightnessDiagnosticValues.ChannelUnsupported, display.Channel);
        Assert.Equal(BrightnessDiagnosticValues.DdcReadOnly, display.DdcOutcome);
        Assert.Equal(BrightnessDiagnosticValues.WmiUnmatched, display.WmiOutcome);
        Assert.Equal(50, display.CurrentBrightness);
        Assert.False(display.Supported);
        Assert.Equal("DEL4098", display.DisplayName);
        Assert.Equal([invalidPhysical, readOnlyPhysical], hardware.DdcReadHandles);
        Assert.Empty(hardware.WmiBrightnessReads);
        var session = Assert.Single(hardware.OpenedSessions);
        Assert.Equal(1, session.DisposeCount);
    }

    [Fact]
    public void DiagnoseAll_ProbeDdcWriteBackFailure_ReportsUnusableButKeepsReadableBrightness()
    {
        var monitorHandle = new IntPtr(0x400);
        var physicalHandle = new IntPtr(0x401);
        var hardware = new FakeBrightnessHardware();
        hardware.ActiveMonitors.Add(monitorHandle);
        hardware.MonitorInfos[monitorHandle] = new BrightnessMonitorInfo(
            @"\\.\DISPLAY5",
            false,
            ExternalDeviceId);
        hardware.OpenPhysicalMonitorsHandler = _ => new FakePhysicalMonitorSession(physicalHandle);
        var ddcReads = new Queue<DdcReadResult>([
            new(true, 0, 60, 100),
            new(true, 0, 30, 100)
        ]);
        hardware.ReadDdcHandler = _ => ddcReads.Dequeue();
        hardware.SetDdcHandler = (_, _) => true;
        var (controller, _) = CreateController(hardware);

        var display = Assert.Single(controller.DiagnoseAll());

        Assert.Equal(BrightnessDiagnosticValues.ChannelUnsupported, display.Channel);
        Assert.Equal(BrightnessDiagnosticValues.DdcUnusable, display.DdcOutcome);
        Assert.Equal(60, display.CurrentBrightness);
        Assert.False(display.Supported);
        Assert.Contains("DDC/CI", display.Reason, StringComparison.Ordinal);
        Assert.Empty(ddcReads);
        Assert.Empty(hardware.WmiBrightnessReads);
    }

    [Fact]
    public void DiagnoseAll_ProbeWmiReportsUnreadableAndWriteFailed()
    {
        const string secondDeviceId =
            @"\\?\DISPLAY#AUO1234#4&1a2b3c4d&0&UID4353#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
        const string secondInstanceName = @"DISPLAY\AUO1234\4&1a2b3c4d&0&UID4353_0";
        var firstHandle = new IntPtr(0x501);
        var secondHandle = new IntPtr(0x502);
        var hardware = new FakeBrightnessHardware();
        hardware.ActiveMonitors.AddRange([firstHandle, secondHandle]);
        hardware.MonitorInfos[firstHandle] = new BrightnessMonitorInfo(
            @"\\.\DISPLAY1",
            false,
            BuiltInDeviceId);
        hardware.MonitorInfos[secondHandle] = new BrightnessMonitorInfo(
            @"\\.\DISPLAY2",
            false,
            secondDeviceId);
        hardware.ReadWmiInstanceNamesHandler = className => className switch
        {
            "WmiMonitorBrightness" => [BuiltInInstanceName, secondInstanceName],
            "WmiMonitorBrightnessMethods" => [BuiltInInstanceName, secondInstanceName],
            _ => []
        };
        var secondReadCalls = 0;
        hardware.ReadWmiBrightnessHandler = deviceId =>
        {
            if (deviceId == BuiltInDeviceId)
            {
                return null;
            }

            secondReadCalls++;
            return secondReadCalls == 1 ? 80 : 60;
        };
        hardware.SetWmiBrightnessHandler = (_, _) => new BrightnessWmiWriteResult(0);
        var (controller, _) = CreateController(hardware);

        var displays = controller.DiagnoseAll();

        Assert.Equal(2, displays.Count);
        var unreadable = displays[0];
        Assert.True(unreadable.IsWmiMatched);
        Assert.Equal(BrightnessDiagnosticValues.ChannelUnsupported, unreadable.Channel);
        Assert.Equal(BrightnessDiagnosticValues.WmiUnreadable, unreadable.WmiOutcome);
        Assert.Null(unreadable.CurrentBrightness);
        Assert.False(unreadable.Supported);
        Assert.Contains("无法读取当前亮度", unreadable.Reason, StringComparison.Ordinal);

        var writeFailed = displays[1];
        Assert.True(writeFailed.IsWmiMatched);
        Assert.Equal(BrightnessDiagnosticValues.ChannelUnsupported, writeFailed.Channel);
        Assert.Equal(BrightnessDiagnosticValues.WmiWriteFailed, writeFailed.WmiOutcome);
        Assert.Equal(60, writeFailed.CurrentBrightness);
        Assert.False(writeFailed.Supported);
        Assert.Contains("回读校验失败", writeFailed.Reason, StringComparison.Ordinal);

        var write = Assert.Single(hardware.WmiWrites);
        Assert.Equal(secondDeviceId, write.DeviceId);
        Assert.Equal(80, write.Level);
        Assert.Equal(2, secondReadCalls);
    }

    [Fact]
    public void DiagnoseAll_WmiQueryFailures_AreCaughtAndReportedAsUnmatched()
    {
        var monitorHandle = new IntPtr(0x600);
        var hardware = new FakeBrightnessHardware();
        hardware.ActiveMonitors.Add(monitorHandle);
        hardware.MonitorInfos[monitorHandle] = new BrightnessMonitorInfo(
            @"\\.\DISPLAY1",
            true,
            BuiltInDeviceId);
        hardware.ReadWmiInstanceNamesHandler = _ => throw new InvalidOperationException("wmi unavailable");
        hardware.ReadWmiIdentitiesHandler = () => throw new InvalidOperationException("ids unavailable");
        var (controller, _) = CreateController(hardware);

        var display = Assert.Single(controller.DiagnoseAll());

        Assert.True(display.IsPrimary);
        Assert.False(display.IsWmiMatched);
        Assert.Equal(BrightnessDiagnosticValues.ChannelUnsupported, display.Channel);
        Assert.Equal(BrightnessDiagnosticValues.WmiUnmatched, display.WmiOutcome);
        Assert.Equal("LEN9053", display.DisplayName);
        Assert.Empty(hardware.WmiBrightnessReads);
    }

    [Fact]
    public void DiagnoseAll_WmiProbeException_IsReportedAsWriteFailed()
    {
        var monitorHandle = new IntPtr(0x700);
        var hardware = new FakeBrightnessHardware();
        hardware.ActiveMonitors.Add(monitorHandle);
        hardware.MonitorInfos[monitorHandle] = new BrightnessMonitorInfo(
            @"\\.\DISPLAY1",
            true,
            BuiltInDeviceId);
        ConfigureWmiMatch(hardware, BuiltInInstanceName);
        hardware.ReadWmiBrightnessHandler = _ => throw new InvalidOperationException("wmi probe failed");
        var (controller, _) = CreateController(hardware);

        var display = Assert.Single(controller.DiagnoseAll());

        Assert.True(display.IsWmiMatched);
        Assert.Equal(BrightnessDiagnosticValues.ChannelUnsupported, display.Channel);
        Assert.Equal(BrightnessDiagnosticValues.WmiWriteFailed, display.WmiOutcome);
        Assert.Null(display.CurrentBrightness);
        Assert.False(display.Supported);
        Assert.Single(hardware.WmiBrightnessReads);
    }

    [Fact]
    public void DiagnoseAll_DoesNotPopulateAdjustmentCapabilityCache()
    {
        var targetHandle = new IntPtr(0x800);
        var physicalHandle = new IntPtr(0x801);
        var hardware = CreateDefaultTargetHardware();
        hardware.MonitorFromPointResult = targetHandle;
        hardware.MonitorInfos[targetHandle] = new BrightnessMonitorInfo(
            @"\\.\DISPLAY1",
            true,
            BuiltInDeviceId);
        hardware.ActiveMonitors.Add(targetHandle);
        var current = 50u;
        hardware.OpenPhysicalMonitorsHandler = _ => new FakePhysicalMonitorSession(physicalHandle);
        hardware.ReadDdcHandler = _ => new DdcReadResult(true, 0, current, 100);
        hardware.SetDdcHandler = (_, brightness) =>
        {
            current = brightness;
            return true;
        };
        var (controller, _) = CreateController(hardware);

        var diagnosed = Assert.Single(controller.DiagnoseAll());
        var adjusted = controller.Adjust(new Point(10, 20), 10);

        Assert.Equal(BrightnessDiagnosticValues.ChannelDdc, diagnosed.Channel);
        Assert.Equal(new BrightnessAdjustmentResult(true, 60, BrightnessChannel.Ddc), adjusted);
        Assert.Equal([50u, 50u, 60u], hardware.DdcWrites.Select(write => write.Brightness));
        Assert.Equal(3, hardware.OpenedSessions.Count);
        Assert.All(hardware.OpenedSessions, session => Assert.Equal(1, session.DisposeCount));
    }
}
