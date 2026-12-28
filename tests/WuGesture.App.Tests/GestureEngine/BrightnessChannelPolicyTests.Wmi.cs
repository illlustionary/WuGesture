using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class BrightnessChannelPolicyTests
{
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
}
