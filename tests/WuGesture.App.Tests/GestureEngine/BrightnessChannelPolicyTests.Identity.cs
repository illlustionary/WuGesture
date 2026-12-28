using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class BrightnessChannelPolicyTests
{
    [Fact]
    public void IsSameMonitorInstance_MatchesDeviceInterfaceNameWithWmiInstanceName()
    {
        // EnumDisplayDevicesW(..., EDD_GET_DEVICE_INTERFACE_NAME) 返回的接口路径与 WMI InstanceName 的真实形态。
        const string deviceInterfacePath =
            @"\\?\DISPLAY#LEN9053#5&13f44d0d&1&UID256#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
        const string instanceName = @"DISPLAY\LEN9053\5&13f44d0d&1&UID256_0";

        Assert.True(BrightnessChannelPolicy.IsSameMonitorInstance(deviceInterfacePath, instanceName));
        Assert.True(BrightnessChannelPolicy.IsSameMonitorInstance(instanceName, deviceInterfacePath));
        Assert.True(BrightnessChannelPolicy.IsSameMonitorInstance("  " + deviceInterfacePath.ToLowerInvariant() + "  ", instanceName));
        Assert.True(BrightnessChannelPolicy.IsSameMonitorInstance(deviceInterfacePath, instanceName + "\\"));
        Assert.True(BrightnessChannelPolicy.IsSameMonitorInstance(deviceInterfacePath, @"DISPLAY\LEN9053\5&13f44d0d&1&UID256"));
    }

    [Fact]
    public void IsSameMonitorInstance_MatchesMultipleVendorFormats()
    {
        const string guid = "{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";

        // 不同厂商/接口路径与 UID 的内置屏，接口路径应匹配对应 WMI InstanceName（_0 / _1 实例后缀均可）。
        Assert.True(BrightnessChannelPolicy.IsSameMonitorInstance(
            $@"\\?\DISPLAY#AUO1234#4&1a2b3c4d&0&UID4353#{guid}",
            @"DISPLAY\AUO1234\4&1a2b3c4d&0&UID4353_0"));
        Assert.True(BrightnessChannelPolicy.IsSameMonitorInstance(
            $@"\\?\DISPLAY#AUO1234#4&1a2b3c4d&0&UID4353#{guid}",
            @"DISPLAY\AUO1234\4&1a2b3c4d&0&UID4353_1"));
        Assert.True(BrightnessChannelPolicy.IsSameMonitorInstance(
            @"DISPLAY\DEL4098\5&2f3a1c2&0&UID4352_1",
            $@"\\?\DISPLAY#DEL4098#5&2f3a1c2&0&UID4352#{guid}"));

        // 外接屏：不同 UID 或不同接口路径（同一厂商）不得匹配。
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(
            $@"\\?\DISPLAY#DEL4098#5&2f3a1c2&0&UID4352#{guid}",
            @"DISPLAY\DEL4098\5&2f3a1c2&0&UID4353_1"));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(
            $@"\\?\DISPLAY#DEL4098#5&2f3a1c2&0&UID4352#{guid}",
            @"DISPLAY\DEL4098\5&9f8e7d6&0&UID4352_0"));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(
            $@"\\?\DISPLAY#DEL4098#5&2f3a1c2&0&UID4352#{guid}",
            @"DISPLAY\AUO1234\5&2f3a1c2&0&UID4352_0"));

        // 旧 PnP 设备 ID 与畸形/空值不匹配。
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(
            @"MONITOR\AUO1234\{4d36e96e-e325-11ce-bfc1-08002be10318}\0001",
            @"DISPLAY\AUO1234\4&1a2b3c4d&0&UID4353_0"));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance("not-a-device-id", @"DISPLAY\AUO1234\4&1a2b3c4d&0&UID4353_0"));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance("", ""));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(null, null));
    }

    [Fact]
    public void IsSameMonitorInstance_LegacyPnpDeviceIdDoesNotMatchWmiInstanceName()
    {
        // flags=0 返回的 PnP 设备 ID 与 WMI InstanceName 结构不同，不能误判为同一实例。
        const string legacyPnpDeviceId =
            @"MONITOR\LEN9053\{4d36e96e-e325-11ce-bfc1-08002be10318}\0003";
        const string instanceName = @"DISPLAY\LEN9053\5&13f44d0d&1&UID256_0";

        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(legacyPnpDeviceId, instanceName));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(instanceName, legacyPnpDeviceId));
    }

    [Fact]
    public void IsSameMonitorInstance_DoesNotMatchDifferentOrMissingIdentity()
    {
        const string deviceInterfacePath =
            @"\\?\DISPLAY#LEN9053#5&13f44d0d&1&UID256#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
        const string instanceName = @"DISPLAY\LEN9053\5&13f44d0d&1&UID256_0";
        const string otherMonitorInstance = @"DISPLAY\LEN9053\5&13f44d0d&1&UID257_0";

        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(deviceInterfacePath, otherMonitorInstance));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(instanceName, otherMonitorInstance));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(deviceInterfacePath, @"DISPLAY\DEL4098\5&1A2B0&0&UID4353_0"));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(deviceInterfacePath, null));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(null, instanceName));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance("", instanceName));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance("   ", instanceName));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(@"\\?\DISPLAY#LEN9053#5&13f44d0d&1&UID256#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}", "  "));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(@"\\?\DISPLAY#LEN9053#5&13f44d0d&1&UID256#", ""));
        Assert.False(BrightnessChannelPolicy.IsSameMonitorInstance(@"\", @"\"));
    }

    [Fact]
    public void MonitorCapabilityCache_KeysByMonitorIdentity()
    {
        var cache = new MonitorCapabilityCache();

        cache.Set("monitor-a", BrightnessChannel.Ddc);

        Assert.True(cache.TryGet("monitor-a", out var channel));
        Assert.Equal(BrightnessChannel.Ddc, channel);
        Assert.False(cache.TryGet("monitor-b", out _));
    }

    [Fact]
    public void MonitorCapabilityCache_InvalidateForcesReprobeForEveryMonitor()
    {
        var cache = new MonitorCapabilityCache();
        cache.Set("monitor-a", BrightnessChannel.Ddc);
        cache.Set("monitor-b", BrightnessChannel.Unsupported);

        cache.Invalidate();

        Assert.False(cache.TryGet("monitor-a", out _));
        Assert.False(cache.TryGet("monitor-b", out _));
        cache.Set("monitor-b", BrightnessChannel.Wmi);
        Assert.True(cache.TryGet("monitor-b", out var channel));
        Assert.Equal(BrightnessChannel.Wmi, channel);
    }

    [Fact]
    public void MonitorCapabilityCache_RemoveDropsSingleEntry()
    {
        var cache = new MonitorCapabilityCache();
        cache.Set("monitor-a", BrightnessChannel.Ddc);
        cache.Set("monitor-b", BrightnessChannel.Wmi);

        cache.Remove("monitor-a");

        Assert.False(cache.TryGet("monitor-a", out _));
        Assert.True(cache.TryGet("monitor-b", out var channel));
        Assert.Equal(BrightnessChannel.Wmi, channel);
    }
}
