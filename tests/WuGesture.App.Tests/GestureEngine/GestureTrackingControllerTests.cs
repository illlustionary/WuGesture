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

    private static GestureTrackingController CreateController(GestureMatcher matcher)
    {
        var actionExecutor = new ActionExecutor();
        var inputCapture = new GestureInputCapture(_ => true);
        var edgeClickController = new EdgeClickController(
            actionExecutor,
            action => action(),
            () => false,
            () => false);
        var controller = new GestureTrackingController(
            matcher,
            new EmptyScopeContextProvider(),
            actionExecutor,
            edgeClickController,
            inputCapture,
            action => action(),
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
