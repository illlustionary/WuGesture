using System.Drawing;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class GestureTrackingControllerTests
{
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
}
