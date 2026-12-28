using System.Drawing;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class BrightnessControllerTests
{
    private const string BuiltInDeviceId =
        @"\\?\DISPLAY#LEN9053#5&13f44d0d&1&UID256#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
    private const string BuiltInInstanceName = @"DISPLAY\LEN9053\5&13f44d0d&1&UID256_0";
    private const string ExternalDeviceId =
        @"\\?\DISPLAY#DEL4098#5&2f3a1c2&0&UID9999#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";

    [Fact]
    public void Adjust_NoMonitorAtAnchor_ReturnsUnsupportedWithoutTouchingHardware()
    {
        var hardware = new FakeBrightnessHardware();
        var (controller, sleeps) = CreateController(hardware);

        var result = controller.Adjust(new Point(12, 34), 10);

        Assert.Equal(
            new BrightnessAdjustmentResult(false, 0, BrightnessChannel.Unsupported),
            result);
        Assert.Equal([new Point(12, 34)], hardware.Anchors);
        Assert.Empty(hardware.OpenedSessions);
        Assert.Empty(hardware.WmiInstanceNameQueries);
        Assert.Empty(sleeps);
    }

    [Fact]
    public void Adjust_DdcWritable_AppliesDeltaAndUsesCacheAcrossCalls()
    {
        var physicalHandle = new IntPtr(0x201);
        var hardware = CreateDefaultTargetHardware();
        var current = 50u;
        hardware.OpenPhysicalMonitorsHandler = _ => new FakePhysicalMonitorSession(IntPtr.Zero, physicalHandle);
        hardware.ReadDdcHandler = handle => handle == physicalHandle
            ? new DdcReadResult(true, 0, current, 100)
            : new DdcReadResult(false, 0, 0, 0);
        hardware.SetDdcHandler = (_, brightness) =>
        {
            current = brightness;
            return true;
        };
        var (controller, sleeps) = CreateController(hardware);

        var first = controller.Adjust(new Point(10, 20), 10);
        var second = controller.Adjust(new Point(10, 20), 10);

        Assert.Equal(new BrightnessAdjustmentResult(true, 60, BrightnessChannel.Ddc), first);
        Assert.Equal(new BrightnessAdjustmentResult(true, 70, BrightnessChannel.Ddc), second);
        Assert.Equal([50u, 60u, 70u], hardware.DdcWrites.Select(write => write.Brightness));
        Assert.All(hardware.DdcWrites, write => Assert.Equal(physicalHandle, write.Handle));
        Assert.All(hardware.DdcReadHandles, handle => Assert.Equal(physicalHandle, handle));
        Assert.Equal(3, hardware.OpenedSessions.Count);
        Assert.All(hardware.OpenedSessions, session => Assert.Equal(1, session.DisposeCount));
        Assert.Empty(hardware.WmiInstanceNameQueries);
        Assert.Empty(sleeps);
    }

    [Fact]
    public void Adjust_InvalidateCache_ForcesChannelReprobe()
    {
        var physicalHandle = new IntPtr(0x201);
        var hardware = CreateDefaultTargetHardware();
        var current = 50u;
        hardware.OpenPhysicalMonitorsHandler = _ => new FakePhysicalMonitorSession(physicalHandle);
        hardware.ReadDdcHandler = _ => new DdcReadResult(true, 0, current, 100);
        hardware.SetDdcHandler = (_, brightness) =>
        {
            current = brightness;
            return true;
        };
        var (controller, _) = CreateController(hardware);

        var first = controller.Adjust(new Point(10, 20), 10);
        var second = controller.Adjust(new Point(10, 20), 10);
        controller.InvalidateCache();
        var third = controller.Adjust(new Point(10, 20), 10);

        Assert.Equal(60, first.Level);
        Assert.Equal(70, second.Level);
        Assert.Equal(80, third.Level);
        Assert.Equal([50u, 60u, 70u, 70u, 80u], hardware.DdcWrites.Select(write => write.Brightness));
        Assert.Equal(5, hardware.OpenedSessions.Count);
        Assert.All(hardware.OpenedSessions, session => Assert.Equal(1, session.DisposeCount));
    }

    [Fact]
    public void Adjust_DdcWriteFailsWithDelayedReadback_FallsBackToWmiAfterReprobe()
    {
        var physicalHandle = new IntPtr(0x201);
        var hardware = CreateDefaultTargetHardware();
        ConfigureWmiMatch(hardware, BuiltInInstanceName);
        var ddcReads = new Queue<DdcReadResult>([
            new(true, 0, 50, 100),
            new(true, 0, 50, 100),
            new(true, 0, 50, 100),
            .. Enumerable.Repeat(new DdcReadResult(true, 0, 50, 100), 7),
            new(true, 0, 50, 100)
        ]);
        var ddcWrites = new Queue<bool>([true, true, false]);
        hardware.OpenPhysicalMonitorsHandler = _ => new FakePhysicalMonitorSession(physicalHandle);
        hardware.ReadDdcHandler = _ => ddcReads.Dequeue();
        hardware.SetDdcHandler = (_, _) => ddcWrites.Dequeue();
        var wmiReads = new Queue<int?>([40, 60]);
        hardware.ReadWmiBrightnessHandler = _ => wmiReads.Dequeue();
        hardware.SetWmiBrightnessHandler = (_, _) => new BrightnessWmiWriteResult(0);
        var (controller, sleeps) = CreateController(hardware);

        var result = controller.Adjust(new Point(10, 20), 20);

        Assert.Equal(new BrightnessAdjustmentResult(true, 60, BrightnessChannel.Wmi), result);
        Assert.Equal([50u, 70u, 50u], hardware.DdcWrites.Select(write => write.Brightness));
        Assert.Empty(ddcReads);
        Assert.Empty(ddcWrites);
        Assert.Empty(wmiReads);
        var wmiWrite = Assert.Single(hardware.WmiWrites);
        Assert.Equal(BuiltInDeviceId, wmiWrite.DeviceId);
        Assert.Equal(60, wmiWrite.Level);
        Assert.Equal(2, hardware.WmiBrightnessReads.Count);
        Assert.Equal(Enumerable.Repeat(30, 6), sleeps);
        Assert.Equal(3, hardware.OpenedSessions.Count);
        Assert.All(hardware.OpenedSessions, session => Assert.Equal(1, session.DisposeCount));
    }

    [Fact]
    public void Adjust_DdcWriteFailsAndReprobeStillSelectsDdc_ReturnsUnsupportedWithoutWmiRetry()
    {
        var physicalHandle = new IntPtr(0x201);
        var hardware = CreateDefaultTargetHardware();
        var ddcReads = new Queue<DdcReadResult>([
            new(true, 0, 50, 100),
            new(true, 0, 50, 100),
            new(true, 0, 50, 100),
            .. Enumerable.Repeat(new DdcReadResult(true, 0, 50, 100), 7),
            new(true, 0, 50, 100),
            new(true, 0, 50, 100)
        ]);
        hardware.OpenPhysicalMonitorsHandler = _ => new FakePhysicalMonitorSession(physicalHandle);
        hardware.ReadDdcHandler = _ => ddcReads.Dequeue();
        hardware.SetDdcHandler = (_, _) => true;
        var (controller, sleeps) = CreateController(hardware);

        var result = controller.Adjust(new Point(10, 20), 20);

        Assert.Equal(
            new BrightnessAdjustmentResult(false, 0, BrightnessChannel.Unsupported),
            result);
        Assert.Equal([50u, 70u, 50u], hardware.DdcWrites.Select(write => write.Brightness));
        Assert.Empty(ddcReads);
        Assert.Empty(hardware.WmiInstanceNameQueries);
        Assert.Empty(hardware.WmiBrightnessReads);
        Assert.Equal(Enumerable.Repeat(30, 6), sleeps);
        Assert.Equal(3, hardware.OpenedSessions.Count);
    }

    [Fact]
    public void Adjust_WmiFallback_PollsStaleReadbackAndClampsNextLevel()
    {
        var hardware = CreateDefaultTargetHardware();
        ConfigureWmiMatch(hardware, BuiltInInstanceName);
        var wmiReads = new Queue<int?>([90, 90, 100]);
        hardware.ReadWmiBrightnessHandler = _ => wmiReads.Dequeue();
        hardware.SetWmiBrightnessHandler = (_, _) => new BrightnessWmiWriteResult(null);
        var (controller, sleeps) = CreateController(hardware);

        var result = controller.Adjust(new Point(1, 2), 20);

        Assert.Equal(new BrightnessAdjustmentResult(true, 100, BrightnessChannel.Wmi), result);
        var write = Assert.Single(hardware.WmiWrites);
        Assert.Equal(BuiltInDeviceId, write.DeviceId);
        Assert.Equal(100, write.Level);
        Assert.Empty(wmiReads);
        Assert.Equal(3, hardware.WmiBrightnessReads.Count);
        Assert.Equal([35], sleeps);
    }

    [Fact]
    public void Adjust_WmiExplicitFailure_ReturnsUnsupportedWithoutRetryingReadback()
    {
        var hardware = CreateDefaultTargetHardware();
        ConfigureWmiMatch(hardware, BuiltInInstanceName);
        hardware.ReadWmiBrightnessHandler = _ => 50;
        hardware.SetWmiBrightnessHandler = (_, _) => new BrightnessWmiWriteResult(5);
        var (controller, sleeps) = CreateController(hardware);

        var result = controller.Adjust(new Point(1, 2), 10);

        Assert.Equal(
            new BrightnessAdjustmentResult(false, 0, BrightnessChannel.Unsupported),
            result);
        Assert.Single(hardware.WmiBrightnessReads);
        var write = Assert.Single(hardware.WmiWrites);
        Assert.Equal(60, write.Level);
        Assert.Empty(sleeps);
    }

    [Fact]
    public void Adjust_WmiUnreadable_ReturnsUnsupportedWithoutWriting()
    {
        var hardware = CreateDefaultTargetHardware();
        ConfigureWmiMatch(hardware, BuiltInInstanceName);
        hardware.ReadWmiBrightnessHandler = _ => null;
        var (controller, _) = CreateController(hardware);

        var result = controller.Adjust(new Point(1, 2), 10);

        Assert.Equal(
            new BrightnessAdjustmentResult(false, 0, BrightnessChannel.Unsupported),
            result);
        Assert.Single(hardware.WmiBrightnessReads);
        Assert.Empty(hardware.WmiWrites);
    }

    [Fact]
    public void Adjust_WmiReadbackNeverMatches_FailsAtRetryLimit()
    {
        var hardware = CreateDefaultTargetHardware();
        ConfigureWmiMatch(hardware, BuiltInInstanceName);
        hardware.ReadWmiBrightnessHandler = _ => 50;
        hardware.SetWmiBrightnessHandler = (_, _) => new BrightnessWmiWriteResult(null);
        var (controller, sleeps) = CreateController(hardware);

        var result = controller.Adjust(new Point(1, 2), 10);

        Assert.Equal(
            new BrightnessAdjustmentResult(false, 0, BrightnessChannel.Unsupported),
            result);
        Assert.Equal(BrightnessChannelPolicy.WmiReadbackMaxAttempts + 1, hardware.WmiBrightnessReads.Count);
        Assert.Equal(BrightnessChannelPolicy.WmiReadbackMaxAttempts - 1, sleeps.Count);
        Assert.All(sleeps, milliseconds => Assert.Equal(BrightnessChannelPolicy.WmiReadbackPollIntervalMilliseconds, milliseconds));
        Assert.Single(hardware.WmiWrites);
    }

    [Fact]
    public void Adjust_WmiException_IsCaughtAndReturnsUnsupported()
    {
        var hardware = CreateDefaultTargetHardware();
        ConfigureWmiMatch(hardware, BuiltInInstanceName);
        hardware.ReadWmiBrightnessHandler = _ => 50;
        hardware.SetWmiBrightnessHandler = (_, _) => throw new InvalidOperationException("wmi write failed");
        var (controller, _) = CreateController(hardware);

        var result = controller.Adjust(new Point(1, 2), 10);

        Assert.Equal(
            new BrightnessAdjustmentResult(false, 0, BrightnessChannel.Unsupported),
            result);
        Assert.Single(hardware.WmiWrites);
    }

    [Fact]
    public void Adjust_WmiProbeFailure_IsCaughtAsUnmatched()
    {
        var hardware = CreateDefaultTargetHardware();
        hardware.ReadWmiInstanceNamesHandler = _ => throw new InvalidOperationException("wmi unavailable");
        var (controller, _) = CreateController(hardware);

        var result = controller.Adjust(new Point(1, 2), 10);

        Assert.Equal(
            new BrightnessAdjustmentResult(false, 0, BrightnessChannel.Unsupported),
            result);
        Assert.Empty(hardware.WmiBrightnessReads);
        Assert.Empty(hardware.WmiWrites);
    }
}
