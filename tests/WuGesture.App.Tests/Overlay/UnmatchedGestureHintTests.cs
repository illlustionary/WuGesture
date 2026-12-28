using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class UnmatchedGestureHintTests
{
    [Fact]
    public void EasterEggPhrases_AreTheConfirmedHardcodedPool()
    {
        Assert.Equal(
            ["你干嘛~哈哈~哎哟~", "ciallo~(∠ ω< )⌒ ★"],
            UnmatchedGestureHint.EasterEggPhrases);
    }

    [Fact]
    public void Resolve_TwentyDirections_ReturnsDirectionSymbols()
    {
        var pattern = BuildPattern(UnmatchedGestureHint.EasterEggDirectionThreshold);

        var content = UnmatchedGestureHint.Resolve(pattern, _ => throw new InvalidOperationException("不应抽取彩蛋"));

        Assert.False(content.IsEasterEggPhrase);
        Assert.Equal(OverlayMetrics.ToDirectionSymbols(pattern), content.Text);
        Assert.False(UnmatchedGestureHint.IsEasterEggPattern(pattern));
    }

    [Fact]
    public void Resolve_TwentyOneDirections_ReturnsPhraseFromHardcodedPool()
    {
        var pattern = BuildPattern(UnmatchedGestureHint.EasterEggDirectionThreshold + 1);

        for (var attempt = 0; attempt < 20; attempt++)
        {
            var content = UnmatchedGestureHint.Resolve(pattern);

            Assert.True(content.IsEasterEggPhrase);
            Assert.Contains(content.Text, UnmatchedGestureHint.EasterEggPhrases);
            Assert.True(UnmatchedGestureHint.IsEasterEggPattern(pattern));
        }
    }

    [Fact]
    public void Resolve_InjectedRandomIndex_SelectsExpectedPhrase()
    {
        var pattern = BuildPattern(UnmatchedGestureHint.EasterEggDirectionThreshold + 5);
        var requestedCount = -1;

        var first = UnmatchedGestureHint.Resolve(pattern, count =>
        {
            requestedCount = count;
            return 0;
        });
        var second = UnmatchedGestureHint.Resolve(pattern, _ => 1);
        var clamped = UnmatchedGestureHint.Resolve(pattern, _ => 99);

        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases.Count, requestedCount);
        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[0], first.Text);
        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[1], second.Text);
        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[^1], clamped.Text);
        Assert.True(first.IsEasterEggPhrase);
        Assert.True(second.IsEasterEggPhrase);
    }

    [Fact]
    public void Resolve_EmptyPattern_ReturnsEmpty()
    {
        var content = UnmatchedGestureHint.Resolve([], _ => throw new InvalidOperationException("不应抽取彩蛋"));

        Assert.Equal("", content.Text);
        Assert.False(content.IsEasterEggPhrase);
        Assert.False(UnmatchedGestureHint.IsEasterEggPattern(null));
    }

    [Fact]
    public void Session_SameSession_KeepsFirstPhraseAcrossDirectionChanges()
    {
        var randomCalls = 0;
        var session = new UnmatchedGestureHintSession(count =>
        {
            randomCalls++;
            Assert.Equal(UnmatchedGestureHint.EasterEggPhrases.Count, count);
            return 0;
        });

        var first = session.Resolve(1, BuildPattern(21));
        var second = session.Resolve(1, BuildPattern(22));
        var third = session.Resolve(1, BuildPattern(25));

        Assert.Equal(1, randomCalls);
        Assert.True(first.IsEasterEggPhrase);
        Assert.True(first.IsNewEasterEggPhrase);
        Assert.Equal(0, first.EasterEggPhraseIndex);
        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[0], first.Text);

        Assert.False(second.IsNewEasterEggPhrase);
        Assert.Equal(first.Text, second.Text);
        Assert.Equal(first.EasterEggPhraseIndex, second.EasterEggPhraseIndex);
        Assert.False(third.IsNewEasterEggPhrase);
        Assert.Equal(first.Text, third.Text);
    }

    [Fact]
    public void Session_NewSession_RandomizesAgain()
    {
        var randomCalls = 0;
        var session = new UnmatchedGestureHintSession(_ => randomCalls++ % 2);

        var firstSession = session.Resolve(1, BuildPattern(21));
        var secondSession = session.Resolve(2, BuildPattern(21));

        Assert.Equal(2, randomCalls);
        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[0], firstSession.Text);
        Assert.Equal(UnmatchedGestureHint.EasterEggPhrases[1], secondSession.Text);
        Assert.True(firstSession.IsNewEasterEggPhrase);
        Assert.True(secondSession.IsNewEasterEggPhrase);
    }

    [Fact]
    public void Session_DirectionSymbolsDoNotConsumeRandom_AndResetRepicksPhrase()
    {
        var randomCalls = 0;
        var session = new UnmatchedGestureHintSession(_ =>
        {
            randomCalls++;
            return 0;
        });

        var arrows = session.Resolve(1, BuildPattern(UnmatchedGestureHint.EasterEggDirectionThreshold));
        Assert.False(arrows.IsEasterEggPhrase);
        Assert.Equal(OverlayMetrics.ToDirectionSymbols(BuildPattern(20)), arrows.Text);
        Assert.Equal(0, randomCalls);
        Assert.False(session.HasSelectedPhrase);

        var firstPhrase = session.Resolve(1, BuildPattern(21));
        Assert.Equal(1, randomCalls);
        Assert.True(firstPhrase.IsNewEasterEggPhrase);

        session.Reset();
        Assert.False(session.HasSelectedPhrase);
        Assert.Equal(0, session.CurrentSessionId);

        var afterReset = session.Resolve(1, BuildPattern(21));
        Assert.Equal(2, randomCalls);
        Assert.True(afterReset.IsNewEasterEggPhrase);
        Assert.Equal(firstPhrase.Text, afterReset.Text);
    }

    [Fact]
    public void Session_EasterEggDisabled_ReturnsArrowsAndDoesNotKeepPhraseState()
    {
        var randomCalls = 0;
        var session = new UnmatchedGestureHintSession(_ =>
        {
            randomCalls++;
            return 0;
        });

        var disabledFromStart = session.Resolve(1, BuildPattern(21), easterEggEnabled: false);
        Assert.False(disabledFromStart.IsEasterEggPhrase);
        Assert.Equal(OverlayMetrics.ToDirectionSymbols(BuildPattern(21)), disabledFromStart.Text);
        Assert.Equal(0, randomCalls);
        Assert.False(session.HasSelectedPhrase);

        var enabled = session.Resolve(1, BuildPattern(21));
        Assert.True(enabled.IsEasterEggPhrase);
        Assert.True(enabled.IsNewEasterEggPhrase);
        Assert.Equal(1, randomCalls);

        var disabledMidSession = session.Resolve(1, BuildPattern(22), easterEggEnabled: false);
        Assert.False(disabledMidSession.IsEasterEggPhrase);
        Assert.Equal(OverlayMetrics.ToDirectionSymbols(BuildPattern(22)), disabledMidSession.Text);
        Assert.Equal(1, randomCalls);
        Assert.False(session.HasSelectedPhrase);

        var reEnabled = session.Resolve(1, BuildPattern(23));
        Assert.True(reEnabled.IsEasterEggPhrase);
        Assert.True(reEnabled.IsNewEasterEggPhrase);
        Assert.Equal(2, randomCalls);
    }

    [Fact]
    public void Session_EmptyPattern_ResetsOnSessionChangeWithoutDrawingRandom()
    {
        var randomCalls = 0;
        var session = new UnmatchedGestureHintSession(_ =>
        {
            randomCalls++;
            return 0;
        });

        session.Resolve(1, BuildPattern(21));
        var empty = session.Resolve(2, []);

        Assert.Equal(1, randomCalls);
        Assert.Equal("", empty.Text);
        Assert.False(empty.IsEasterEggPhrase);
        Assert.Equal(2, session.CurrentSessionId);
        Assert.False(session.HasSelectedPhrase);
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
}
