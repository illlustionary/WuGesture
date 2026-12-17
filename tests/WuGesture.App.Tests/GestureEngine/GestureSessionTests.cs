using System.Drawing;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureSessionTests
{
    [Fact]
    public void Start_ResetsTheSessionAndCollectsTheStartPoint()
    {
        var session = new GestureSession();

        session.Start(42, new Point(10, 20));

        Assert.Equal(42, session.Id);
        Assert.True(session.IsTracking);
        Assert.False(session.IsCompleting);
        Assert.Null(session.PreviewActionName);
        var point = Assert.Single(session.Points);
        Assert.Equal(new Point(10, 20), point);
    }

    [Fact]
    public void BeginCompleting_LeavesOnlyTheMatchingSessionCompletable()
    {
        var session = new GestureSession();
        session.Start(7, new Point(0, 0));
        session.Append(new Point(5, 5));

        session.BeginCompleting();

        Assert.False(session.IsTracking);
        Assert.True(session.IsCompleting);
        Assert.True(session.CanComplete(7));
        Assert.False(session.CanComplete(8));

        session.Complete(8);
        Assert.Equal(7, session.Id);

        session.Complete(7);
        Assert.Equal(0, session.Id);
        Assert.False(session.IsCompleting);
        Assert.Empty(session.Points);
    }

    [Fact]
    public void Cancel_ClearsTheSession()
    {
        var session = new GestureSession();
        session.Start(3, new Point(1, 1));
        session.Append(new Point(2, 2));

        session.Cancel();

        Assert.Equal(0, session.Id);
        Assert.False(session.IsTracking);
        Assert.False(session.IsCompleting);
        Assert.Empty(session.Points);
    }

    [Fact]
    public void ShouldPublishProgress_OnlyReportsChanges()
    {
        var session = new GestureSession();
        session.Start(1, new Point(0, 0));
        var path = new List<Point> { new(0, 0) };
        var pattern = new List<GestureDirection> { GestureDirection.Down };

        Assert.True(session.ShouldPublishProgress(pattern, path, force: false));
        Assert.False(session.ShouldPublishProgress(pattern, path, force: false));
        Assert.True(session.ShouldPublishProgress(pattern, path, force: true));

        pattern.Add(GestureDirection.Right);

        Assert.True(session.ShouldPublishProgress(pattern, path, force: false));
    }

    [Fact]
    public void ShouldPublishProgress_KeepsItsOwnSnapshot()
    {
        var session = new GestureSession();
        session.Start(1, new Point(0, 0));
        var path = new List<Point> { new(0, 0) };
        var pattern = new List<GestureDirection> { GestureDirection.Down };
        session.ShouldPublishProgress(pattern, path, force: false);

        path.Add(new Point(1, 1));
        pattern.Add(GestureDirection.Left);

        Assert.False(session.ShouldPublishProgress(
            new List<GestureDirection> { GestureDirection.Down },
            new List<Point> { new(0, 0) },
            force: false));
    }

    [Fact]
    public void ClearPreview_ReturnsAndResetsThePreviewSession()
    {
        var session = new GestureSession();
        session.PreviewActionName = "最大化";
        session.PreviewSessionId = 9;

        Assert.Equal(9, session.ClearPreview());
        Assert.Null(session.PreviewActionName);
        Assert.Equal(0, session.PreviewSessionId);

        session.PreviewActionName = "最小化";
        session.PreviewSessionId = 9;

        Assert.Equal(4, session.ClearPreview(4));
        Assert.Null(session.PreviewActionName);
        Assert.Equal(0, session.PreviewSessionId);
    }

    [Fact]
    public void TryBeginPreview_StoresAndUpdatesTheRulePatternSnapshot()
    {
        var session = new GestureSession();
        session.Start(5, new Point(0, 0));
        var pattern = new List<GestureDirection> { GestureDirection.Right };

        Assert.True(session.TryBeginPreview(5, "音量+", pattern));
        Assert.Equal([GestureDirection.Right], session.PreviewRulePattern);
        Assert.True(session.IsRulePreviewActive(5));
        Assert.False(session.IsRulePreviewActive(6));

        // The stored sequence is a snapshot and ignores later mutations of the caller's list.
        pattern.Add(GestureDirection.Down);
        Assert.Equal([GestureDirection.Right], session.PreviewRulePattern);

        // Same rule name with a newer path: no re-render, but the fallback snapshot is updated.
        Assert.False(session.TryBeginPreview(5, "音量+", pattern));
        Assert.Equal([GestureDirection.Right, GestureDirection.Down], session.PreviewRulePattern);
    }

    [Fact]
    public void PreviewRulePattern_IsClearedByDirectionPreviewClearPreviewStartAndCancel()
    {
        var session = new GestureSession();
        var rulePattern = new List<GestureDirection> { GestureDirection.Right };
        session.Start(5, new Point(0, 0));

        Assert.True(session.TryBeginPreview(5, "音量+", rulePattern));
        Assert.NotEmpty(session.PreviewRulePattern);

        Assert.True(session.TryBeginDirectionPreview(5, new List<GestureDirection> { GestureDirection.Up }));
        Assert.Empty(session.PreviewRulePattern);
        Assert.False(session.IsRulePreviewActive(5));

        Assert.True(session.TryBeginPreview(5, "音量+", rulePattern));
        Assert.True(session.HasPreview);
        session.ClearPreview();
        Assert.Empty(session.PreviewRulePattern);
        Assert.False(session.IsRulePreviewActive(5));

        Assert.True(session.TryBeginPreview(5, "音量+", rulePattern));
        session.Cancel();
        Assert.Empty(session.PreviewRulePattern);
        Assert.False(session.IsRulePreviewActive(5));

        session.Start(6, new Point(0, 0));
        Assert.Empty(session.PreviewRulePattern);
        Assert.True(session.TryBeginPreview(6, "音量+", rulePattern));
        session.Start(7, new Point(0, 0));
        Assert.Empty(session.PreviewRulePattern);
        Assert.False(session.IsRulePreviewActive(6));
    }

    [Fact]
    public void TryBeginPreview_SkipsAnUnchangedPreviewAndRestartsAfterClear()
    {
        var session = new GestureSession();
        session.Start(5, new Point(0, 0));

        Assert.True(session.TryBeginPreview(5, "音量+"));
        Assert.Equal("音量+", session.PreviewActionName);
        Assert.Equal(5, session.PreviewSessionId);
        Assert.False(session.TryBeginPreview(5, "音量+"));

        Assert.True(session.TryBeginPreview(5, "音量-"));

        session.ClearPreview();
        Assert.True(session.TryBeginPreview(5, "音量+"));
    }

    [Fact]
    public void TryBeginDirectionPreview_SkipsUnchangedPatternAndSwitchesBetweenRuleAndDirection()
    {
        var session = new GestureSession();
        session.Start(5, new Point(0, 0));
        var pattern = new List<GestureDirection> { GestureDirection.Right };

        Assert.False(session.HasPreview);
        Assert.True(session.TryBeginDirectionPreview(5, pattern));
        Assert.True(session.HasPreview);
        Assert.Null(session.PreviewActionName);
        Assert.Equal(pattern, session.PreviewDirectionPattern);
        Assert.False(session.TryBeginDirectionPreview(5, new List<GestureDirection> { GestureDirection.Right }));

        pattern.Add(GestureDirection.Up);
        Assert.True(session.TryBeginDirectionPreview(5, pattern));

        Assert.True(session.TryBeginPreview(5, "音量+"));
        Assert.Equal("音量+", session.PreviewActionName);
        Assert.Null(session.PreviewDirectionPattern);
        Assert.True(session.HasPreview);

        Assert.True(session.TryBeginDirectionPreview(5, pattern));
        Assert.Null(session.PreviewActionName);
        Assert.Equal(pattern, session.PreviewDirectionPattern);

        Assert.Equal(5, session.ClearPreview());
        Assert.False(session.HasPreview);
        Assert.Null(session.PreviewActionName);
        Assert.Null(session.PreviewDirectionPattern);
    }
}
