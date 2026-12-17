using System.Drawing;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureTrackingControllerTests
{
    private const int GestureDistance = 200;

    [Fact]
    public void UnmatchedMove_PostsDirectionPreview_AndDeduplicatesSameDirection()
    {
        var previews = new List<GestureRecognizedEventArgs>();
        var controller = CreateController(new GestureMatcher([]));
        controller.PreviewMatched += (_, args) => previews.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(GestureDistance, 0), GestureModifierButtons.None, 0);

        var first = Assert.Single(previews);
        Assert.True(first.IsUnmatchedDirectionPreview);
        Assert.Equal(string.Empty, first.ActionName);
        Assert.Equal([GestureDirection.Right], first.Pattern);

        // Same direction keeps the existing arrow hint without re-rendering.
        controller.ProcessMove(new Point(GestureDistance + 40, 0), GestureModifierButtons.None, 0);
        Assert.Single(previews);

        controller.ProcessMove(new Point(GestureDistance + 40, -GestureDistance), GestureModifierButtons.None, 0);
        Assert.Equal(2, previews.Count);
        Assert.True(previews[1].IsUnmatchedDirectionPreview);
        Assert.Equal([GestureDirection.Right, GestureDirection.Up], previews[1].Pattern);
    }

    [Fact]
    public void MatchedRule_StillPostsRulePreviewInsteadOfDirectionPreview()
    {
        var rule = CreateRule([GestureDirection.Right], "测试动作");
        var previews = new List<GestureRecognizedEventArgs>();
        var controller = CreateController(new GestureMatcher([rule]));
        controller.PreviewMatched += (_, args) => previews.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(GestureDistance, 0), GestureModifierButtons.None, 0);

        var preview = Assert.Single(previews);
        Assert.False(preview.IsUnmatchedDirectionPreview);
        Assert.Equal(rule.ActionName, preview.ActionName);
        Assert.Equal([GestureDirection.Right], preview.Pattern);
    }

    [Fact]
    public void StickyModifier_SwitchesBetweenDirectionPreviewAndRulePreview()
    {
        var rule = CreateRule([GestureDirection.Right], "修饰动作", GestureModifierButtons.Left);
        var previews = new List<GestureRecognizedEventArgs>();
        var controller = CreateController(new GestureMatcher([rule]));
        controller.PreviewMatched += (_, args) => previews.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(GestureDistance, 0), GestureModifierButtons.None, 0);
        Assert.True(Assert.Single(previews).IsUnmatchedDirectionPreview);

        controller.ProcessModifiersChanged(GestureModifierButtons.Left);
        Assert.Equal(2, previews.Count);
        Assert.False(previews[1].IsUnmatchedDirectionPreview);
        Assert.Equal(rule.ActionName, previews[1].ActionName);

        controller.ProcessModifiersChanged(GestureModifierButtons.None);
        Assert.Equal(3, previews.Count);
        Assert.True(previews[2].IsUnmatchedDirectionPreview);
    }

    [Fact]
    public void RecordingMove_DoesNotPostDirectionPreview()
    {
        var previews = new List<GestureRecognizedEventArgs>();
        var controller = CreateController(new GestureMatcher([]));
        controller.PreviewMatched += (_, args) => previews.Add(args);

        controller.StartTracking(new GestureStartInput(
            new Point(0, 0),
            GestureInputButton.Right,
            GestureModifierButtons.None,
            0,
            "recording-1"));
        controller.ProcessMove(new Point(GestureDistance, 0), GestureModifierButtons.None, 0);

        Assert.Empty(previews);
    }

    [Fact]
    public void UnmatchedWheelNotch_ClearsDirectionPreview()
    {
        var previews = new List<GestureRecognizedEventArgs>();
        var cleared = new List<GesturePreviewClearedEventArgs>();
        var controller = CreateController(new GestureMatcher([]));
        controller.PreviewMatched += (_, args) => previews.Add(args);
        controller.PreviewCleared += (_, args) => cleared.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(GestureDistance, 0), GestureModifierButtons.None, 0);
        Assert.True(Assert.Single(previews).IsUnmatchedDirectionPreview);
        cleared.Clear();

        controller.ProcessWheel(GestureRuntimeDefaults.WheelNotchDelta);

        Assert.Single(cleared);
        controller.ProcessMove(new Point(GestureDistance, -GestureDistance), GestureModifierButtons.None, 0);
        Assert.Single(previews);
    }

    [Fact]
    public void UnmatchedRelease_StillPublishesFinalProgressWithoutRecognizingARule()
    {
        var progress = new List<GestureProgressEventArgs>();
        var recognized = new List<string>();
        var controller = CreateController(new GestureMatcher([]));
        controller.ProgressChanged += (_, args) => progress.Add(args);
        controller.Recognized += (_, args) => recognized.Add(args.ActionName);

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(GestureDistance, 0), GestureModifierButtons.None, 0);
        controller.ProcessEnd(
            new Point(GestureDistance, 0),
            GestureInputButton.Right,
            GestureModifierButtons.None);

        Assert.Empty(recognized);
        var released = Assert.Single(progress, item => !item.IsTracking);
        Assert.True(released.Path.Count >= 2);
        Assert.Equal([GestureDirection.Right], released.Pattern);
    }

    [Fact]
    public void LongUnmatchedMove_PostsDirectionPreviewAndEasterEggContentPastTwentyDirections()
    {
        var previews = new List<GestureRecognizedEventArgs>();
        var controller = CreateController(new GestureMatcher([]));
        controller.PreviewMatched += (_, args) => previews.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        foreach (var point in BuildZigzagPath(21).Skip(1))
        {
            controller.ProcessMove(point, GestureModifierButtons.None, 0);
        }

        var last = previews[^1];
        Assert.True(last.IsUnmatchedDirectionPreview);
        Assert.Equal(21, last.Pattern.Count);
        Assert.Contains(UnmatchedGestureHint.Resolve(last.Pattern, _ => 0).Text, UnmatchedGestureHint.EasterEggPhrases);
        Assert.Equal(21, previews.Count);
    }

    [Fact]
    public void TwentyDirectionsUnmatchedPreview_StillShowsDirectionSymbols()
    {
        var previews = new List<GestureRecognizedEventArgs>();
        var controller = CreateController(new GestureMatcher([]));
        controller.PreviewMatched += (_, args) => previews.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        foreach (var point in BuildZigzagPath(20).Skip(1))
        {
            controller.ProcessMove(point, GestureModifierButtons.None, 0);
        }

        var last = previews[^1];
        Assert.True(last.IsUnmatchedDirectionPreview);
        Assert.Equal(20, last.Pattern.Count);
        var content = UnmatchedGestureHint.Resolve(last.Pattern, _ => throw new InvalidOperationException("20 方向不应抽取彩蛋"));
        Assert.False(content.IsEasterEggPhrase);
        Assert.Equal(OverlayMetrics.ToDirectionSymbols(last.Pattern), content.Text);
    }

    [Fact]
    public void MatchedRule_StillShowsRulePreviewForLongPattern()
    {
        var pattern = BuildZigzagDirections(21);
        var rule = CreateRule(pattern, "超长规则动作");
        var previews = new List<GestureRecognizedEventArgs>();
        var controller = CreateController(new GestureMatcher([rule]));
        controller.PreviewMatched += (_, args) => previews.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        foreach (var point in BuildZigzagPath(21).Skip(1))
        {
            controller.ProcessMove(point, GestureModifierButtons.None, 0);
        }

        var last = previews[^1];
        Assert.False(last.IsUnmatchedDirectionPreview);
        Assert.Equal(rule.ActionName, last.ActionName);
        Assert.Equal(21, last.Pattern.Count);
    }

    [Fact]
    public void ShortMatchedTrajectory_StillExecutesPreviewedRuleOnRelease()
    {
        var rule = CreateRule([GestureDirection.Right], "短轨迹动作");
        var previews = new List<GestureRecognizedEventArgs>();
        var recognized = new List<GestureRecognizedEventArgs>();
        var progress = new List<GestureProgressEventArgs>();
        var controller = CreateController(new GestureMatcher([rule]));
        controller.PreviewMatched += (_, args) => previews.Add(args);
        controller.Recognized += (_, args) => recognized.Add(args);
        controller.ProgressChanged += (_, args) => progress.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        // 30px is below the default 45px minimum gesture distance but above the recognizer's
        // EffectiveMove threshold, so the rule preview is already shown while drawing.
        controller.ProcessMove(new Point(30, 0), GestureModifierButtons.None, 0);

        var preview = Assert.Single(previews);
        Assert.False(preview.IsUnmatchedDirectionPreview);
        Assert.Equal(rule.ActionName, preview.ActionName);
        Assert.Equal([GestureDirection.Right], preview.Pattern);

        controller.ProcessEnd(new Point(30, 0), GestureInputButton.Right, GestureModifierButtons.None);

        var executed = Assert.Single(recognized);
        Assert.Equal(rule.ActionName, executed.ActionName);
        Assert.Equal([GestureDirection.Right], executed.Pattern);
        Assert.True(executed.Path.Count >= 2);
        Assert.DoesNotContain(progress, item => !item.IsTracking);
    }

    [Fact]
    public void ShortUnmatchedTrajectory_KeepsClickFallbackWithoutExecutingRules()
    {
        var rule = CreateRule([GestureDirection.Left], "不匹配动作");
        var previews = new List<GestureRecognizedEventArgs>();
        var recognized = new List<GestureRecognizedEventArgs>();
        var progress = new List<GestureProgressEventArgs>();
        var deferred = new List<Action>();
        var deferPosts = false;
        var controller = CreateController(
            new GestureMatcher([rule]),
            action =>
            {
                if (deferPosts)
                {
                    deferred.Add(action);
                }
                else
                {
                    action();
                }
            });
        controller.PreviewMatched += (_, args) => previews.Add(args);
        controller.Recognized += (_, args) => recognized.Add(args);
        controller.ProgressChanged += (_, args) => progress.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(30, 0), GestureModifierButtons.None, 0);
        Assert.True(Assert.Single(previews).IsUnmatchedDirectionPreview);

        deferPosts = true;
        controller.ProcessEnd(new Point(30, 0), GestureInputButton.Right, GestureModifierButtons.None);

        // The short unmatched branch posts the final empty-pattern progress followed by the
        // replay-click callback. Only run the progress callback so tests never synthesize a
        // real mouse click; a wrongly matched rule would post a single callback instead.
        Assert.Equal(2, deferred.Count);
        deferred[0]();

        var released = Assert.Single(progress, item => !item.IsTracking);
        Assert.Empty(released.Pattern);
        Assert.Empty(recognized);
    }

    [Fact]
    public void MatchedPreview_WhenReleasePointAddsADirection_StillExecutesPreviewedRule()
    {
        var rule = CreateRule([GestureDirection.Right], "回退动作");
        var previews = new List<GestureRecognizedEventArgs>();
        var recognized = new List<GestureRecognizedEventArgs>();
        var controller = CreateController(new GestureMatcher([rule]));
        controller.PreviewMatched += (_, args) => previews.Add(args);
        controller.Recognized += (_, args) => recognized.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(GestureDistance, 0), GestureModifierButtons.None, 0);
        var preview = Assert.Single(previews);
        Assert.False(preview.IsUnmatchedDirectionPreview);
        Assert.Equal(rule.ActionName, preview.ActionName);

        // Appending the release point adds an Up stroke, so the final recognized pattern is
        // [Right, Up] and no longer matches the [Right] rule; the visible preview must win.
        controller.ProcessEnd(new Point(GestureDistance, -120), GestureInputButton.Right, GestureModifierButtons.None);

        var executed = Assert.Single(recognized);
        Assert.Equal(rule.ActionName, executed.ActionName);
        Assert.Equal([GestureDirection.Right], executed.Pattern);
        Assert.Equal(new Point(GestureDistance, -120), executed.Path[^1]);
    }

    [Fact]
    public void MatchedPreview_SameRuleNameRePreview_UpdatesPatternUsedByFallback()
    {
        var firstRule = CreateRule([GestureDirection.Right], "同名动作");
        var secondRule = CreateRule([GestureDirection.Right, GestureDirection.Down], "同名动作");
        var previews = new List<GestureRecognizedEventArgs>();
        var recognized = new List<GestureRecognizedEventArgs>();
        var controller = CreateController(new GestureMatcher([firstRule, secondRule]));
        controller.PreviewMatched += (_, args) => previews.Add(args);
        controller.Recognized += (_, args) => recognized.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(GestureDistance, 0), GestureModifierButtons.None, 0);
        controller.ProcessMove(new Point(GestureDistance, GestureDistance), GestureModifierButtons.None, 0);

        // Same visible rule name: no second preview event, but the preview pattern moves on.
        var preview = Assert.Single(previews);
        Assert.Equal("同名动作", preview.ActionName);
        Assert.Equal([GestureDirection.Right], preview.Pattern);

        controller.ProcessEnd(
            new Point(GestureDistance * 2, GestureDistance),
            GestureInputButton.Right,
            GestureModifierButtons.None);

        var executed = Assert.Single(recognized);
        Assert.Equal("同名动作", executed.ActionName);
        Assert.Equal([GestureDirection.Right, GestureDirection.Down], executed.Pattern);
    }

    [Fact]
    public void MatchedPreview_FollowedByUnmatchedDirectionPreview_DoesNotExecutePreviousRule()
    {
        var rule = CreateRule([GestureDirection.Right], "已失效动作");
        var previews = new List<GestureRecognizedEventArgs>();
        var recognized = new List<GestureRecognizedEventArgs>();
        var progress = new List<GestureProgressEventArgs>();
        var controller = CreateController(new GestureMatcher([rule]));
        controller.PreviewMatched += (_, args) => previews.Add(args);
        controller.Recognized += (_, args) => recognized.Add(args);
        controller.ProgressChanged += (_, args) => progress.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(GestureDistance, 0), GestureModifierButtons.None, 0);
        Assert.Equal(rule.ActionName, Assert.Single(previews).ActionName);

        controller.ProcessMove(new Point(GestureDistance, GestureDistance), GestureModifierButtons.None, 0);
        var directionPreview = previews[^1];
        Assert.True(directionPreview.IsUnmatchedDirectionPreview);
        Assert.Equal([GestureDirection.Right, GestureDirection.Down], directionPreview.Pattern);

        controller.ProcessEnd(
            new Point(GestureDistance, GestureDistance),
            GestureInputButton.Right,
            GestureModifierButtons.None);

        Assert.Empty(recognized);
        var released = Assert.Single(progress, item => !item.IsTracking);
        Assert.Equal([GestureDirection.Right, GestureDirection.Down], released.Pattern);
    }

    [Fact]
    public void MatchedPreview_ClearedByCancel_DoesNotExecutePreviousRule()
    {
        var rule = CreateRule([GestureDirection.Right], "取消动作");
        var previews = new List<GestureRecognizedEventArgs>();
        var recognized = new List<GestureRecognizedEventArgs>();
        var controller = CreateController(new GestureMatcher([rule]));
        controller.PreviewMatched += (_, args) => previews.Add(args);
        controller.Recognized += (_, args) => recognized.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(GestureDistance, 0), GestureModifierButtons.None, 0);
        Assert.Equal(rule.ActionName, Assert.Single(previews).ActionName);

        controller.SetPaused(true);
        controller.ProcessEnd(new Point(GestureDistance, -120), GestureInputButton.Right, GestureModifierButtons.None);

        Assert.Empty(recognized);
    }

    [Fact]
    public void MatchedPreview_WhenReleaseModifiersNoLongerMatch_DoesNotFallbackExecute()
    {
        var rule = CreateRule([GestureDirection.Right], "修饰回退动作", GestureModifierButtons.Left);
        var previews = new List<GestureRecognizedEventArgs>();
        var recognized = new List<GestureRecognizedEventArgs>();
        var controller = CreateController(new GestureMatcher([rule]));
        controller.PreviewMatched += (_, args) => previews.Add(args);
        controller.Recognized += (_, args) => recognized.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(GestureDistance, 0), GestureModifierButtons.Left, 0);
        Assert.Equal(rule.ActionName, Assert.Single(previews).ActionName);

        controller.ProcessEnd(new Point(GestureDistance, -120), GestureInputButton.Right, GestureModifierButtons.None);

        Assert.Empty(recognized);
    }

    private static List<Point> BuildZigzagPath(int directionCount)
    {
        var points = new List<Point> { new(0, 0), new(120, 0) };
        var y = 0;
        for (var index = 1; index < directionCount; index++)
        {
            y += index % 2 == 1 ? 80 : -80;
            points.Add(new Point(120, y));
        }

        return points;
    }

    private static IReadOnlyList<GestureDirection> BuildZigzagDirections(int directionCount)
    {
        var directions = new List<GestureDirection> { GestureDirection.Right };
        for (var index = 1; index < directionCount; index++)
        {
            directions.Add(index % 2 == 1 ? GestureDirection.Down : GestureDirection.Up);
        }

        return directions;
    }

    private static GestureStartInput Start(GestureInputButton button)
    {
        return new GestureStartInput(
            new Point(0, 0),
            button,
            GestureModifierButtons.None,
            0,
            null);
    }

    private static GestureRule CreateRule(
        IReadOnlyList<GestureDirection> pattern,
        string actionName,
        GestureModifierButtons modifierButtons = GestureModifierButtons.None)
    {
        return new GestureRule(
            pattern,
            "global",
            actionName,
            new NoopAction(),
            GestureMouseButton.Right)
        {
            ModifierButtons = modifierButtons
        };
    }

    private static GestureTrackingController CreateController(GestureMatcher matcher, Action<Action>? post = null)
    {
        var actionExecutor = new ActionExecutor();
        var inputCapture = new GestureInputCapture(_ => true);
        post ??= action => action();
        var edgeClickController = new EdgeClickController(
            actionExecutor,
            post,
            () => false,
            () => false);
        var controller = new GestureTrackingController(
            matcher,
            new EmptyScopeContextProvider(),
            actionExecutor,
            edgeClickController,
            inputCapture,
            post,
            () => false);
        controller.UpdateTargetWindowMode(GestureConfigContract.WindowTargetModes.CurrentWindow);
        return controller;
    }

    private sealed record NoopAction : GestureAction;

    private sealed class EmptyScopeContextProvider : IGestureScopeContextProvider
    {
        public GestureScopeContext GetCurrentContext() => GestureScopeContext.Empty;

        public GestureScopeContext GetContextForWindow(IntPtr window) => GestureScopeContext.Empty;
    }
}
