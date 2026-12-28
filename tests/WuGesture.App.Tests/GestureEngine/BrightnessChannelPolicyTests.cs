using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class BrightnessChannelPolicyTests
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
}
