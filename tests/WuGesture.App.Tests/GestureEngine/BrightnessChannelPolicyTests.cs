using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class BrightnessChannelPolicyTests
{
    [Fact]
    public void EvaluateDdcProbe_ReadOnlyMonitorIsNotWritable()
    {
        var outcome = BrightnessChannelPolicy.EvaluateDdcProbe(
            readSucceeded: true,
            hasValidRange: true,
            setSucceeded: false,
            readBackVerified: false);

        Assert.Equal(DdcProbeOutcome.ReadOnly, outcome);
    }

    [Fact]
    public void SelectChannel_ReadOnlyDdcNeverSelectsDdc()
    {
        Assert.Equal(BrightnessChannel.Wmi, BrightnessChannelPolicy.SelectChannel(DdcProbeOutcome.ReadOnly, wmiTargetMatched: true));
        Assert.Equal(BrightnessChannel.Unsupported, BrightnessChannelPolicy.SelectChannel(DdcProbeOutcome.ReadOnly, wmiTargetMatched: false));
    }

    [Fact]
    public void SelectChannel_WritableDdcTakesPriorityOverWmi()
    {
        Assert.Equal(BrightnessChannel.Ddc, BrightnessChannelPolicy.SelectChannel(DdcProbeOutcome.Writable, wmiTargetMatched: true));
        Assert.Equal(BrightnessChannel.Ddc, BrightnessChannelPolicy.SelectChannel(DdcProbeOutcome.Writable, wmiTargetMatched: false));
    }

    [Fact]
    public void EvaluateDdcProbe_WritableRequiresReadAndVerifiedWrite()
    {
        Assert.Equal(
            DdcProbeOutcome.Writable,
            BrightnessChannelPolicy.EvaluateDdcProbe(true, true, setSucceeded: true, readBackVerified: true));
        Assert.Equal(
            DdcProbeOutcome.Unusable,
            BrightnessChannelPolicy.EvaluateDdcProbe(true, true, setSucceeded: true, readBackVerified: false));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void EvaluateDdcProbe_ReadFailureOrInvalidRangeIsUnusable(bool readSucceeded, bool hasValidRange)
    {
        Assert.Equal(
            DdcProbeOutcome.Unusable,
            BrightnessChannelPolicy.EvaluateDdcProbe(readSucceeded, hasValidRange, setSucceeded: true, readBackVerified: true));
    }

    [Fact]
    public void SelectChannel_ExternalMonitorWithoutDdcDoesNotUseWmi()
    {
        Assert.Equal(
            BrightnessChannel.Unsupported,
            BrightnessChannelPolicy.SelectChannel(DdcProbeOutcome.Unusable, wmiTargetMatched: false));
    }

    [Fact]
    public void SelectChannel_NeitherAvailableIsUnsupportedWithMessage()
    {
        var channel = BrightnessChannelPolicy.SelectChannel(DdcProbeOutcome.Unusable, wmiTargetMatched: false);

        Assert.Equal(BrightnessChannel.Unsupported, channel);
        Assert.False(string.IsNullOrWhiteSpace(BrightnessChannelPolicy.UnsupportedMessage));
    }

    [Fact]
    public void SelectChannel_InternalMonitorWithWmiOnlySelectsWmi()
    {
        Assert.Equal(
            BrightnessChannel.Wmi,
            BrightnessChannelPolicy.SelectChannel(DdcProbeOutcome.ReadOnly, wmiTargetMatched: true));
    }

    [Theory]
    [InlineData(0u, 0u, 100u, 0u)]
    [InlineData(80u, 0u, 100u, 80u)]
    [InlineData(100u, 0u, 100u, 100u)]
    [InlineData(50u, 10u, 110u, 60u)]
    [InlineData(150u, 0u, 100u, 100u)]
    [InlineData(-10, 0u, 100u, 0u)]
    public void MapPercentToDdc_MapsAcrossDeviceRange(int level, uint min, uint max, uint expected)
    {
        Assert.Equal(expected, BrightnessChannelPolicy.MapPercentToDdc(level, min, max));
    }

    [Theory]
    [InlineData(0u, 0u, 100u, 0)]
    [InlineData(50u, 0u, 100u, 50)]
    [InlineData(100u, 0u, 100u, 100)]
    [InlineData(60u, 10u, 110u, 50)]
    [InlineData(150u, 0u, 100u, 100)]
    public void MapDdcToPercent_ClampsToDeviceRange(uint current, uint min, uint max, int expected)
    {
        Assert.Equal(expected, BrightnessChannelPolicy.MapDdcToPercent(current, min, max));
    }

    [Fact]
    public void ComputeNextLevel_UsesActualCurrentValueAndClamps()
    {
        // 外部用系统滑条把亮度从 80 改到 40 后，增量应以真实当前值 40 为基准而不是旧缓存。
        Assert.Equal(50, BrightnessChannelPolicy.ComputeNextLevel(40, 10));
        Assert.Equal(30, BrightnessChannelPolicy.ComputeNextLevel(40, -10));
        Assert.Equal(100, BrightnessChannelPolicy.ComputeNextLevel(95, 10));
        Assert.Equal(0, BrightnessChannelPolicy.ComputeNextLevel(5, -10));
    }

    [Fact]
    public void IsDdcReadbackAcceptable_ToleratesDeviceQuantization()
    {
        Assert.True(BrightnessChannelPolicy.IsDdcReadbackAcceptable(80, 80, 0, 100));
        Assert.True(BrightnessChannelPolicy.IsDdcReadbackAcceptable(80, 88, 0, 100));
        Assert.True(BrightnessChannelPolicy.IsDdcReadbackAcceptable(0, 1, 0, 10));
        Assert.False(BrightnessChannelPolicy.IsDdcReadbackAcceptable(80, 60, 0, 100));
    }

    [Theory]
    [InlineData(0u, 70, 70, true)]
    [InlineData(0u, 71, 70, true)]
    [InlineData(0u, 40, 70, false)]
    [InlineData(1u, 70, 70, false)]
    [InlineData(1u, 71, 70, false)]
    [InlineData(null, 70, 70, true)]
    [InlineData(null, 71, 70, true)]
    [InlineData(null, 40, 70, false)]
    public void IsWmiWriteSuccessful_ExplicitNonZeroFailsOtherwiseUsesReadback(
        uint? returnValue,
        int readBack,
        int expected,
        bool expectedSuccess)
    {
        // ReturnValue 为 null（部分系统/驱动不返回）不视为失败，以回读 CurrentBrightness 为准。
        Assert.Equal(expectedSuccess, BrightnessChannelPolicy.IsWmiWriteSuccessful(returnValue, readBack, expected));
    }

    [Fact]
    public void IsWmiWriteSuccessful_NullReturnValueWithMatchingReadbackSucceeds()
    {
        Assert.True(BrightnessChannelPolicy.IsWmiWriteSuccessful(null, 85, 85));
    }

    [Fact]
    public void IsWmiWriteSuccessful_ZeroReturnValueWithMatchingReadbackSucceeds()
    {
        Assert.True(BrightnessChannelPolicy.IsWmiWriteSuccessful(0, 85, 85));
    }

    [Fact]
    public void IsWmiWriteSuccessful_ExplicitNonZeroReturnValueFailsEvenWhenReadbackMatches()
    {
        Assert.False(BrightnessChannelPolicy.IsWmiWriteSuccessful(1, 85, 85));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(null)]
    public void IsWmiWriteSuccessful_MismatchedReadbackFails(uint? returnValue)
    {
        Assert.False(BrightnessChannelPolicy.IsWmiWriteSuccessful(returnValue, 40, 70));
    }

    [Fact]
    public void EvaluateWmiWriteAttempt_DelayedReadbackSucceedsAfterStaleValue()
    {
        // 本机实测：写 90 后首次回读仍是上一步旧值 95，第二次才跟上 90。
        Assert.Equal(ReadbackPollOutcome.Retry, BrightnessChannelPolicy.EvaluateWmiWriteAttempt(null, 95, 90, attempt: 1, maxAttempts: 15));
        Assert.Equal(ReadbackPollOutcome.Succeeded, BrightnessChannelPolicy.EvaluateWmiWriteAttempt(null, 90, 90, attempt: 2, maxAttempts: 15));

        // 旧值持续几次（低亮度步进慢）后最终匹配期望值即成功。
        Assert.Equal(ReadbackPollOutcome.Retry, BrightnessChannelPolicy.EvaluateWmiWriteAttempt(0, 80, 75, attempt: 1, maxAttempts: 15));
        Assert.Equal(ReadbackPollOutcome.Retry, BrightnessChannelPolicy.EvaluateWmiWriteAttempt(0, 80, 75, attempt: 2, maxAttempts: 15));
        Assert.Equal(ReadbackPollOutcome.Retry, BrightnessChannelPolicy.EvaluateWmiWriteAttempt(0, 77, 75, attempt: 3, maxAttempts: 15));
        Assert.Equal(ReadbackPollOutcome.Succeeded, BrightnessChannelPolicy.EvaluateWmiWriteAttempt(0, 75, 75, attempt: 4, maxAttempts: 15));
    }

    [Fact]
    public void EvaluateWmiWriteAttempt_SequenceStopsAtFirstMatchingReadback()
    {
        var result = EvaluateWmiSequence(
            returnValue: null,
            expected: 90,
            readBacks: [95, 95, 92, 90, 90, 90],
            maxAttempts: 15);

        Assert.Equal(ReadbackPollOutcome.Succeeded, result.Outcome);
        Assert.Equal(4, result.Attempts);
        Assert.Equal(90, result.LastReadBack);
    }

    [Fact]
    public void EvaluateWmiWriteAttempt_ExplicitNonZeroReturnValueFailsImmediately()
    {
        Assert.Equal(ReadbackPollOutcome.Failed, BrightnessChannelPolicy.EvaluateWmiWriteAttempt(1, 90, 90, attempt: 1, maxAttempts: 15));

        // 显式非 0 不进入重试：即使后续回读匹配也直接以第 1 次失败结束。
        var result = EvaluateWmiSequence(
            returnValue: 5,
            expected: 90,
            readBacks: [90, 90, 90],
            maxAttempts: 15);

        Assert.Equal(ReadbackPollOutcome.Failed, result.Outcome);
        Assert.Equal(1, result.Attempts);
    }

    [Fact]
    public void EvaluateWmiWriteAttempt_ReadbackNeverMatchesFailsAtRetryLimit()
    {
        // 回读始终停在旧值 95，不匹配期望 90，达到上限才判失败（不会无限重试）。
        var result = EvaluateWmiSequence(
            returnValue: null,
            expected: 90,
            readBacks: [95],
            maxAttempts: 4);

        Assert.Equal(ReadbackPollOutcome.Failed, result.Outcome);
        Assert.Equal(4, result.Attempts);
        Assert.Equal(95, result.LastReadBack);
    }

    [Fact]
    public void EvaluateWmiWriteAttempt_IntermediateReadbackIsNotTreatedAsSuccess()
    {
        // 95→92 虽已变化且介于旧值和期望 90 之间，但超出容差仍不算成功，最终超限判失败。
        var result = EvaluateWmiSequence(
            returnValue: 0,
            expected: 90,
            readBacks: [95, 92, 92, 92, 92],
            maxAttempts: 5);

        Assert.Equal(ReadbackPollOutcome.Failed, result.Outcome);
        Assert.Equal(5, result.Attempts);
        Assert.Equal(92, result.LastReadBack);
    }

    [Fact]
    public void EvaluateWmiWriteAttempt_NullReturnValueUsesReadbackDecision()
    {
        Assert.Equal(ReadbackPollOutcome.Succeeded, BrightnessChannelPolicy.EvaluateWmiWriteAttempt(null, 70, 70, attempt: 1, maxAttempts: 3));
        Assert.Equal(ReadbackPollOutcome.Succeeded, BrightnessChannelPolicy.EvaluateWmiWriteAttempt(null, 71, 70, attempt: 1, maxAttempts: 3));
        Assert.Equal(ReadbackPollOutcome.Retry, BrightnessChannelPolicy.EvaluateWmiWriteAttempt(null, 70, 75, attempt: 1, maxAttempts: 3));
        Assert.Equal(ReadbackPollOutcome.Failed, BrightnessChannelPolicy.EvaluateWmiWriteAttempt(null, 70, 75, attempt: 3, maxAttempts: 3));
    }

    [Fact]
    public void EvaluateWmiWriteAttempt_TransientReadFailureRetriesThenSucceeds()
    {
        var result = EvaluateWmiSequence(
            returnValue: null,
            expected: 80,
            readBacks: [null, 80],
            maxAttempts: 15);

        Assert.Equal(ReadbackPollOutcome.Succeeded, result.Outcome);
        Assert.Equal(2, result.Attempts);
        Assert.Equal(80, result.LastReadBack);
    }

    [Fact]
    public void EvaluateWmiWriteAttempt_PersistentReadFailureFailsAtRetryLimit()
    {
        var result = EvaluateWmiSequence(
            returnValue: null,
            expected: 80,
            readBacks: [null],
            maxAttempts: 3);

        Assert.Equal(ReadbackPollOutcome.Failed, result.Outcome);
        Assert.Equal(3, result.Attempts);
        Assert.Null(result.LastReadBack);
    }

    [Fact]
    public void ReadbackPollingBudgets_AreBoundedWithinTimeouts()
    {
        Assert.Equal(500, BrightnessChannelPolicy.WmiReadbackTimeoutMilliseconds);
        Assert.InRange(BrightnessChannelPolicy.WmiReadbackPollIntervalMilliseconds, 25, 40);
        Assert.Equal(15, BrightnessChannelPolicy.WmiReadbackMaxAttempts);
        Assert.True(
            (BrightnessChannelPolicy.WmiReadbackMaxAttempts - 1) * BrightnessChannelPolicy.WmiReadbackPollIntervalMilliseconds <=
            BrightnessChannelPolicy.WmiReadbackTimeoutMilliseconds);

        Assert.Equal(200, BrightnessChannelPolicy.DdcReadbackTimeoutMilliseconds);
        Assert.InRange(BrightnessChannelPolicy.DdcReadbackPollIntervalMilliseconds, 25, 40);
        Assert.Equal(7, BrightnessChannelPolicy.DdcReadbackMaxAttempts);
        Assert.True(
            (BrightnessChannelPolicy.DdcReadbackMaxAttempts - 1) * BrightnessChannelPolicy.DdcReadbackPollIntervalMilliseconds <=
            BrightnessChannelPolicy.DdcReadbackTimeoutMilliseconds);
    }

    [Fact]
    public void EvaluateDdcWriteAttempt_DelayedReadbackSucceedsWithinTolerance()
    {
        // 范围 0–100 容差为 10：旧值 60 与期望 80 相差 20 先重试，回读 82 落在容差内即成功。
        Assert.Equal(
            ReadbackPollOutcome.Retry,
            BrightnessChannelPolicy.EvaluateDdcWriteAttempt(readSucceeded: true, 60, 0, 100, expectedRaw: 80, attempt: 1, maxAttempts: 7));
        Assert.Equal(
            ReadbackPollOutcome.Succeeded,
            BrightnessChannelPolicy.EvaluateDdcWriteAttempt(readSucceeded: true, 82, 0, 100, expectedRaw: 80, attempt: 2, maxAttempts: 7));
    }

    [Fact]
    public void EvaluateDdcWriteAttempt_ReadFailureOrMismatchRetriesThenFailsAtLimit()
    {
        Assert.Equal(
            ReadbackPollOutcome.Retry,
            BrightnessChannelPolicy.EvaluateDdcWriteAttempt(readSucceeded: false, 0, 0, 100, expectedRaw: 80, attempt: 1, maxAttempts: 7));
        Assert.Equal(
            ReadbackPollOutcome.Retry,
            BrightnessChannelPolicy.EvaluateDdcWriteAttempt(readSucceeded: true, 60, 0, 100, expectedRaw: 80, attempt: 6, maxAttempts: 7));
        Assert.Equal(
            ReadbackPollOutcome.Failed,
            BrightnessChannelPolicy.EvaluateDdcWriteAttempt(readSucceeded: true, 60, 0, 100, expectedRaw: 80, attempt: 7, maxAttempts: 7));
        Assert.Equal(
            ReadbackPollOutcome.Failed,
            BrightnessChannelPolicy.EvaluateDdcWriteAttempt(readSucceeded: false, 0, 0, 100, expectedRaw: 80, attempt: 7, maxAttempts: 7));
    }

    private static (ReadbackPollOutcome Outcome, int Attempts, int? LastReadBack) EvaluateWmiSequence(
        uint? returnValue,
        int expected,
        IReadOnlyList<int?> readBacks,
        int maxAttempts)
    {
        int? lastReadBack = null;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            var readBack = readBacks[Math.Min(attempt - 1, readBacks.Count - 1)];
            if (readBack is not null)
            {
                lastReadBack = readBack;
            }

            var outcome = BrightnessChannelPolicy.EvaluateWmiWriteAttempt(returnValue, readBack, expected, attempt, maxAttempts);
            if (outcome != ReadbackPollOutcome.Retry)
            {
                return (outcome, attempt, lastReadBack);
            }
        }

        return (ReadbackPollOutcome.Failed, maxAttempts, lastReadBack);
    }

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
