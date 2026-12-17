using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class UnmatchedHintFeedbackTests
{
    [Fact]
    public void FirstEasterEgg_PlaysMappedClipOnce_AndDirectionChangesDoNotReplay()
    {
        var player = new FakeAudioPlayer();
        using var feedback = new UnmatchedHintFeedback(player, _ => 0);

        var first = feedback.ResolveUnmatched(1, BuildPattern(21));
        var second = feedback.ResolveUnmatched(1, BuildPattern(22));
        var third = feedback.ResolveUnmatched(1, BuildPattern(30));

        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[0], first.Text);
        Assert.Equal(first.Text, second.Text);
        Assert.Equal(first.Text, third.Text);
        Assert.True(first.IsNewEasterEggPhrase);
        Assert.False(second.IsNewEasterEggPhrase);
        Assert.False(third.IsNewEasterEggPhrase);
        Assert.Equal([UnmatchedHintAudioClip.IntentionalTrouble], player.PlayedClips);
        Assert.Equal(0, player.StopCount);
        Assert.True(feedback.IsAudioActive);
    }

    [Fact]
    public void SecondPhrase_MapsToItsOwnClip()
    {
        var player = new FakeAudioPlayer();
        using var feedback = new UnmatchedHintFeedback(player, _ => 1);

        var content = feedback.ResolveUnmatched(1, BuildPattern(21));

        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[1], content.Text);
        Assert.Equal([UnmatchedHintAudioClip.WhatAreYouDoing], player.PlayedClips);
    }

    [Fact]
    public void NewSession_PlaysAgain_EvenWhenSamePhraseIsDrawn()
    {
        var player = new FakeAudioPlayer();
        using var feedback = new UnmatchedHintFeedback(player, _ => 0);

        feedback.ResolveUnmatched(1, BuildPattern(21));
        feedback.Reset();
        var nextSession = feedback.ResolveUnmatched(2, BuildPattern(21));

        Assert.True(nextSession.IsNewEasterEggPhrase);
        Assert.Equal(
            [UnmatchedHintAudioClip.IntentionalTrouble, UnmatchedHintAudioClip.IntentionalTrouble],
            player.PlayedClips);
        Assert.Equal(1, player.StopCount);
    }

    [Fact]
    public void NewSessionWithoutExplicitReset_StopsOldAudioAndPlaysNewPhrase()
    {
        var player = new FakeAudioPlayer();
        var index = 0;
        using var feedback = new UnmatchedHintFeedback(player, _ => index++);

        var first = feedback.ResolveUnmatched(1, BuildPattern(21));
        var second = feedback.ResolveUnmatched(2, BuildPattern(21));

        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[0], first.Text);
        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[1], second.Text);
        Assert.Equal(
            [UnmatchedHintAudioClip.IntentionalTrouble, UnmatchedHintAudioClip.WhatAreYouDoing],
            player.PlayedClips);
        Assert.Equal(1, player.StopCount);
    }

    [Fact]
    public void Reset_StopsAudioAndRepicksPhraseForSameSession()
    {
        var player = new FakeAudioPlayer();
        var randomCalls = 0;
        using var feedback = new UnmatchedHintFeedback(player, _ => randomCalls++);

        feedback.ResolveUnmatched(1, BuildPattern(21));
        feedback.Reset();

        Assert.Equal(1, player.StopCount);
        Assert.False(feedback.IsAudioActive);

        var afterReset = feedback.ResolveUnmatched(1, BuildPattern(21));
        Assert.True(afterReset.IsNewEasterEggPhrase);
        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[1], afterReset.Text);
        Assert.Equal(2, randomCalls);
        Assert.Equal(2, player.PlayedClips.Count);
    }

    [Fact]
    public void DirectionPreview_DoesNotPlay_AndStopsActiveAudioOnSessionChange()
    {
        var player = new FakeAudioPlayer();
        using var feedback = new UnmatchedHintFeedback(player, _ => 0);

        var arrows = feedback.ResolveUnmatched(1, BuildPattern(20));
        Assert.False(arrows.IsEasterEggPhrase);
        Assert.Empty(player.PlayedClips);
        Assert.Equal(0, player.StopCount);

        feedback.ResolveUnmatched(1, BuildPattern(21));
        Assert.Single(player.PlayedClips);

        var nextSessionArrows = feedback.ResolveUnmatched(2, BuildPattern(5));
        Assert.False(nextSessionArrows.IsEasterEggPhrase);
        Assert.Equal(1, player.StopCount);
        Assert.False(feedback.IsAudioActive);
        Assert.Single(player.PlayedClips);
    }

    [Fact]
    public void EasterEggDisabled_ReturnsArrows_DoesNotPlay_AndStopsActiveAudio()
    {
        var player = new FakeAudioPlayer();
        var randomCalls = 0;
        using var feedback = new UnmatchedHintFeedback(player, _ => randomCalls++);

        var disabledFromStart = feedback.ResolveUnmatched(1, BuildPattern(21), easterEggEnabled: false);
        Assert.False(disabledFromStart.IsEasterEggPhrase);
        Assert.Equal(OverlayMetrics.ToDirectionSymbols(BuildPattern(21)), disabledFromStart.Text);
        Assert.Empty(player.PlayedClips);
        Assert.Equal(0, randomCalls);
        Assert.False(feedback.IsAudioActive);

        var enabled = feedback.ResolveUnmatched(1, BuildPattern(21));
        Assert.True(enabled.IsEasterEggPhrase);
        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[0], enabled.Text);
        Assert.Equal(1, randomCalls);
        Assert.Single(player.PlayedClips);
        Assert.True(feedback.IsAudioActive);

        var disabledMidSession = feedback.ResolveUnmatched(1, BuildPattern(22), easterEggEnabled: false);
        Assert.False(disabledMidSession.IsEasterEggPhrase);
        Assert.Equal(OverlayMetrics.ToDirectionSymbols(BuildPattern(22)), disabledMidSession.Text);
        Assert.Equal(1, player.StopCount);
        Assert.False(feedback.IsAudioActive);
        Assert.Single(player.PlayedClips);
        Assert.Equal(1, randomCalls);

        var reEnabled = feedback.ResolveUnmatched(1, BuildPattern(23));
        Assert.True(reEnabled.IsEasterEggPhrase);
        Assert.True(reEnabled.IsNewEasterEggPhrase);
        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[1], reEnabled.Text);
        Assert.Equal(2, randomCalls);
        Assert.Equal(2, player.PlayedClips.Count);
        Assert.True(feedback.IsAudioActive);
    }

    [Fact]
    public void SoundDisabled_StillShowsFixedPhrase_DoesNotPlay_AndNextSessionWithSoundPlays()
    {
        var player = new FakeAudioPlayer();
        var randomCalls = 0;
        using var feedback = new UnmatchedHintFeedback(player, _ => randomCalls++);

        var first = feedback.ResolveUnmatched(1, BuildPattern(21), easterEggEnabled: true, soundEnabled: false);
        var second = feedback.ResolveUnmatched(1, BuildPattern(22), easterEggEnabled: true, soundEnabled: false);

        Assert.True(first.IsEasterEggPhrase);
        Assert.True(first.IsNewEasterEggPhrase);
        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[0], first.Text);
        Assert.True(second.IsEasterEggPhrase);
        Assert.Equal(first.Text, second.Text);
        Assert.Equal(0, second.EasterEggPhraseIndex);
        Assert.False(second.IsNewEasterEggPhrase);
        Assert.Equal(1, randomCalls);
        Assert.Empty(player.PlayedClips);
        Assert.Equal(0, player.StopCount);
        Assert.False(feedback.IsAudioActive);

        var nextSession = feedback.ResolveUnmatched(2, BuildPattern(21), easterEggEnabled: true, soundEnabled: true);

        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[1], nextSession.Text);
        Assert.True(nextSession.IsNewEasterEggPhrase);
        Assert.Equal(2, randomCalls);
        Assert.Equal([UnmatchedHintAudioClip.WhatAreYouDoing], player.PlayedClips);
        Assert.True(feedback.IsAudioActive);
    }

    [Fact]
    public void SoundDisabledMidSession_StopsActiveAudio_KeepsPhrase_AndOnlyNextSessionPlays()
    {
        var player = new FakeAudioPlayer();
        var randomCalls = 0;
        using var feedback = new UnmatchedHintFeedback(player, _ => randomCalls++);

        var playing = feedback.ResolveUnmatched(1, BuildPattern(21));
        Assert.Single(player.PlayedClips);
        Assert.True(feedback.IsAudioActive);

        var muted = feedback.ResolveUnmatched(1, BuildPattern(22), easterEggEnabled: true, soundEnabled: false);
        Assert.True(muted.IsEasterEggPhrase);
        Assert.Equal(playing.Text, muted.Text);
        Assert.False(muted.IsNewEasterEggPhrase);
        Assert.Equal(1, player.StopCount);
        Assert.False(feedback.IsAudioActive);
        Assert.Single(player.PlayedClips);
        Assert.Equal(1, randomCalls);

        // 同一会话重新开启音效不要求立刻重播当前手势，也不改变已选短语。
        var reEnabledSameSession = feedback.ResolveUnmatched(1, BuildPattern(23), easterEggEnabled: true, soundEnabled: true);
        Assert.True(reEnabledSameSession.IsEasterEggPhrase);
        Assert.Equal(playing.Text, reEnabledSameSession.Text);
        Assert.False(reEnabledSameSession.IsNewEasterEggPhrase);
        Assert.Single(player.PlayedClips);
        Assert.False(feedback.IsAudioActive);
        Assert.Equal(1, randomCalls);

        // 下一笔手势重新抽取并播放。
        var nextSession = feedback.ResolveUnmatched(2, BuildPattern(21), easterEggEnabled: true, soundEnabled: true);
        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[1], nextSession.Text);
        Assert.True(nextSession.IsNewEasterEggPhrase);
        Assert.Equal(
            [UnmatchedHintAudioClip.IntentionalTrouble, UnmatchedHintAudioClip.WhatAreYouDoing],
            player.PlayedClips);
        Assert.True(feedback.IsAudioActive);
    }

    [Fact]
    public void EasterEggDisabled_OverridesSoundEnabled_ReturnsArrowsWithoutPlaying()
    {
        var player = new FakeAudioPlayer();
        var randomCalls = 0;
        using var feedback = new UnmatchedHintFeedback(player, _ => randomCalls++);

        var content = feedback.ResolveUnmatched(1, BuildPattern(21), easterEggEnabled: false, soundEnabled: true);

        Assert.False(content.IsEasterEggPhrase);
        Assert.Equal(OverlayMetrics.ToDirectionSymbols(BuildPattern(21)), content.Text);
        Assert.Empty(player.PlayedClips);
        Assert.Equal(0, randomCalls);
        Assert.False(feedback.IsAudioActive);
    }

    [Fact]
    public void Dispose_StopsAudioAndDisposesPlayer_IsIdempotent()
    {
        var player = new FakeAudioPlayer();
        var feedback = new UnmatchedHintFeedback(player, _ => 0);
        feedback.ResolveUnmatched(1, BuildPattern(21));

        feedback.Dispose();
        feedback.Dispose();

        Assert.Equal(1, player.StopCount);
        Assert.Equal(1, player.DisposeCount);
        Assert.False(feedback.IsAudioActive);
        Assert.Equal("", feedback.ResolveUnmatched(2, BuildPattern(21)).Text);
    }

    private static IReadOnlyList<GestureDirection> BuildPattern(int count)
    {
        GestureDirection[] directions =
        [
            GestureDirection.Up,
            GestureDirection.UpRight,
            GestureDirection.Right,
            GestureDirection.DownRight,
            GestureDirection.Down,
            GestureDirection.DownLeft,
            GestureDirection.Left,
            GestureDirection.UpLeft
        ];
        return Enumerable.Range(0, count).Select(index => directions[index % directions.Length]).ToArray();
    }

    private sealed class FakeAudioPlayer : IUnmatchedHintAudioPlayer
    {
        public List<UnmatchedHintAudioClip> PlayedClips { get; } = [];

        public int StopCount { get; private set; }

        public int DisposeCount { get; private set; }

        public void Play(UnmatchedHintAudioClip clip)
        {
            PlayedClips.Add(clip);
        }

        public void Stop()
        {
            StopCount++;
        }

        public void Dispose()
        {
            DisposeCount++;
        }
    }
}
