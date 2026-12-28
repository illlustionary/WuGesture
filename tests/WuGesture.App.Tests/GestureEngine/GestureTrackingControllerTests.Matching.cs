using System.Drawing;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class GestureTrackingControllerTests
{
    [Fact]
    public void ShortMatchedTrajectory_ShowsDirectionPreviewAndReplaysClickOnRelease()
    {
        var rule = CreateRule([GestureDirection.Right], "短轨迹动作");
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
        // 30px is below the default 45px minimum gesture distance but above the recognizer's
        // EffectiveMove threshold, so the direction is recognized yet the session is uncommitted.
        controller.ProcessMove(new Point(30, 0), GestureModifierButtons.None, 0);

        var preview = Assert.Single(previews);
        Assert.True(preview.IsUnmatchedDirectionPreview);
        Assert.Equal(string.Empty, preview.ActionName);
        Assert.Equal([GestureDirection.Right], preview.Pattern);

        deferPosts = true;
        controller.ProcessEnd(new Point(30, 0), GestureInputButton.Right, GestureModifierButtons.None);

        // The uncommitted branch publishes the final empty-pattern progress followed by the
        // replay-click callback. Only run the progress callback so tests never synthesize a
        // real mouse click; a wrongly executed rule would post a single callback instead.
        Assert.Equal(2, deferred.Count);
        deferred[0]();

        var released = Assert.Single(progress, item => !item.IsTracking);
        Assert.Empty(released.Pattern);
        Assert.Empty(recognized);
    }

    [Fact]
    public void HighDpiScale_ScalesMinimumGestureDistance()
    {
        var rule = CreateRule([GestureDirection.Right], "高 DPI 动作");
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
            },
            _ => 2.0);
        controller.PreviewMatched += (_, args) => previews.Add(args);
        controller.Recognized += (_, args) => recognized.Add(args);
        controller.ProgressChanged += (_, args) => progress.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        // At 200% DPI the 45 DIP commit threshold becomes 90 physical pixels, so 80px stays a click.
        controller.ProcessMove(new Point(80, 0), GestureModifierButtons.None, 0);

        var preview = Assert.Single(previews);
        Assert.True(preview.IsUnmatchedDirectionPreview);
        Assert.Equal([GestureDirection.Right], preview.Pattern);

        deferPosts = true;
        controller.ProcessEnd(new Point(80, 0), GestureInputButton.Right, GestureModifierButtons.None);
        Assert.Equal(2, deferred.Count);
        deferred[0]();

        var released = Assert.Single(progress, item => !item.IsTracking);
        Assert.Empty(released.Pattern);
        Assert.Empty(recognized);

        // The controller is reusable: the next session re-reads the DPI scale and resets state.
        deferPosts = false;
        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(100, 0), GestureModifierButtons.None, 0);

        var committedPreview = previews[^1];
        Assert.False(committedPreview.IsUnmatchedDirectionPreview);
        Assert.Equal(rule.ActionName, committedPreview.ActionName);
        Assert.Equal([GestureDirection.Right], committedPreview.Pattern);

        controller.ProcessEnd(new Point(100, 0), GestureInputButton.Right, GestureModifierButtons.None);

        var executed = Assert.Single(recognized);
        Assert.Equal(rule.ActionName, executed.ActionName);
        Assert.Equal([GestureDirection.Right], executed.Pattern);
    }

    [Fact]
    public void CommittedMatchedTrajectory_ExecutesRuleOnRelease()
    {
        var rule = CreateRule([GestureDirection.Right], "达标动作");
        var previews = new List<GestureRecognizedEventArgs>();
        var recognized = new List<GestureRecognizedEventArgs>();
        var controller = CreateController(new GestureMatcher([rule]));
        controller.PreviewMatched += (_, args) => previews.Add(args);
        controller.Recognized += (_, args) => recognized.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(60, 0), GestureModifierButtons.None, 0);

        var preview = Assert.Single(previews);
        Assert.False(preview.IsUnmatchedDirectionPreview);
        Assert.Equal(rule.ActionName, preview.ActionName);
        Assert.Equal([GestureDirection.Right], preview.Pattern);

        controller.ProcessEnd(new Point(60, 0), GestureInputButton.Right, GestureModifierButtons.None);

        var executed = Assert.Single(recognized);
        Assert.Equal(rule.ActionName, executed.ActionName);
        Assert.Equal([GestureDirection.Right], executed.Pattern);
        Assert.True(executed.Path.Count >= 2);
    }

    [Fact]
    public void Controller_AppliesRuleDiagonalRequirementsOnMatcherUpdate()
    {
        var cardinalRule = CreateRule([GestureDirection.Right], "正交");
        var previews = new List<GestureRecognizedEventArgs>();
        var recognized = new List<GestureRecognizedEventArgs>();
        var controller = CreateController(new GestureMatcher([cardinalRule]));
        controller.PreviewMatched += (_, args) => previews.Add(args);
        controller.Recognized += (_, args) => recognized.Add(args);

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(100, 60), GestureModifierButtons.None, 0);

        var firstPreview = Assert.Single(previews);
        Assert.False(firstPreview.IsUnmatchedDirectionPreview);
        Assert.Equal("正交", firstPreview.ActionName);
        Assert.Equal([GestureDirection.Right], firstPreview.Pattern);

        controller.ProcessEnd(new Point(100, 60), GestureInputButton.Right, GestureModifierButtons.None);

        var firstExecuted = Assert.Single(recognized);
        Assert.Equal("正交", firstExecuted.ActionName);
        Assert.Equal([GestureDirection.Right], firstExecuted.Pattern);

        controller.UpdateMatcher(new GestureMatcher(
        [
            CreateRule([GestureDirection.DownRight], "斜向"),
            CreateRule([GestureDirection.Right], "正交")
        ]));

        controller.StartTracking(Start(GestureInputButton.Right));
        controller.ProcessMove(new Point(100, 60), GestureModifierButtons.None, 0);

        var secondPreview = previews[^1];
        Assert.False(secondPreview.IsUnmatchedDirectionPreview);
        Assert.Equal("斜向", secondPreview.ActionName);
        Assert.Equal([GestureDirection.DownRight], secondPreview.Pattern);

        controller.ProcessEnd(new Point(100, 60), GestureInputButton.Right, GestureModifierButtons.None);

        Assert.Equal(2, recognized.Count);
        var secondExecuted = recognized[1];
        Assert.Equal("斜向", secondExecuted.ActionName);
        Assert.Equal([GestureDirection.DownRight], secondExecuted.Pattern);
    }

    [Fact]
    public void BackAndForthWithinMinimumDistance_ReplaysClickInsteadOfExecutingLongPatternRule()
    {
        var rule = CreateRule([GestureDirection.Right, GestureDirection.Left], "折返动作");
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
        // Total path length is 80px (>= 45px), but the farthest point from the start is only
        // 30px, so the session never commits even though the recognized pattern matches the rule.
        controller.ProcessMove(new Point(25, 0), GestureModifierButtons.None, 0);
        controller.ProcessMove(new Point(0, 0), GestureModifierButtons.None, 0);
        controller.ProcessMove(new Point(-30, 0), GestureModifierButtons.None, 0);

        var preview = previews[^1];
        Assert.True(preview.IsUnmatchedDirectionPreview);
        Assert.Equal([GestureDirection.Right, GestureDirection.Left], preview.Pattern);

        deferPosts = true;
        controller.ProcessEnd(new Point(-30, 0), GestureInputButton.Right, GestureModifierButtons.None);

        Assert.Equal(2, deferred.Count);
        deferred[0]();

        var released = Assert.Single(progress, item => !item.IsTracking);
        Assert.Empty(released.Pattern);
        Assert.Empty(recognized);
    }
}
