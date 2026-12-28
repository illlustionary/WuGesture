using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class BrightnessChannelPolicyTests
{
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
}
