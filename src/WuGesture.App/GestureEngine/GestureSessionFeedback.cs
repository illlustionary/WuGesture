using System.Drawing;

namespace WuGesture.App.GestureEngine;

/// <summary>
/// 会话反馈事件（预览命中、预览清除、进度变化）的发布通道：统一做 UI 线程投递、释放校验，
/// 以及跟踪进度的合并节流。会话状态与进度去重仍由 <see cref="GestureSession"/> 持有。
/// </summary>
internal sealed class GestureSessionFeedback
{
    private readonly GestureSession session;
    private readonly Action<Action> post;
    private readonly Func<bool> isDisposed;
    private GestureProgressEventArgs? pendingTrackingProgress;
    private int trackingProgressPostScheduled;

    public GestureSessionFeedback(GestureSession session, Action<Action> post, Func<bool> isDisposed)
    {
        this.session = session;
        this.post = post;
        this.isDisposed = isDisposed;
    }

    public event EventHandler<GestureRecognizedEventArgs>? PreviewMatched;

    public event EventHandler<GesturePreviewClearedEventArgs>? PreviewCleared;

    public event EventHandler<GestureProgressEventArgs>? ProgressChanged;

    public void PostPreview(
        long sessionId,
        IReadOnlyList<Point> path,
        IReadOnlyList<GestureDirection> pattern,
        string actionName)
    {
        post(() =>
        {
            if (!isDisposed())
            {
                PreviewMatched?.Invoke(this, new GestureRecognizedEventArgs(sessionId, path, pattern, actionName));
            }
        });
    }

    /// <summary>
    /// 发布“未匹配方向预览”：路径尚未命中任何规则时，提示弹窗只显示方向箭头。
    /// </summary>
    public void PostDirectionPreview(
        long sessionId,
        IReadOnlyList<Point> path,
        IReadOnlyList<GestureDirection> pattern)
    {
        post(() =>
        {
            if (!isDisposed())
            {
                PreviewMatched?.Invoke(
                    this,
                    new GestureRecognizedEventArgs(
                        sessionId,
                        path,
                        pattern,
                        string.Empty,
                        isUnmatchedDirectionPreview: true));
            }
        });
    }

    public void RaisePreviewCleared(long sessionId)
    {
        post(() =>
        {
            if (!isDisposed())
            {
                PreviewCleared?.Invoke(this, new GesturePreviewClearedEventArgs(sessionId));
            }
        });
    }

    public void ClearPreview(long? sessionId = null)
    {
        if (!session.HasPreview)
        {
            return;
        }

        var previewSessionId = session.ClearPreview(sessionId);
        RaisePreviewCleared(previewSessionId);
    }

    public void PublishProgress(
        long sessionId,
        IReadOnlyList<Point> path,
        IReadOnlyList<GestureDirection> pattern,
        bool isCurrentlyTracking,
        GestureMouseButton button,
        bool force = false,
        long? sourceTimestamp = null)
    {
        if (!session.ShouldPublishProgress(pattern, path, force))
        {
            return;
        }

        var progress = new GestureProgressEventArgs(
            sessionId,
            path,
            pattern,
            isCurrentlyTracking,
            button,
            sourceTimestamp,
            session.HasWheelActivity);
        if (isCurrentlyTracking && !force)
        {
            Volatile.Write(ref pendingTrackingProgress, progress);
            if (Interlocked.Exchange(ref trackingProgressPostScheduled, 1) == 0)
            {
                post(DispatchTrackingProgress);
            }

            return;
        }

        post(() =>
        {
            if (!isDisposed())
            {
                ProgressChanged?.Invoke(this, progress);
            }
        });
    }

    private void DispatchTrackingProgress()
    {
        var progress = Interlocked.Exchange(ref pendingTrackingProgress, null);
        Volatile.Write(ref trackingProgressPostScheduled, 0);
        if (!isDisposed() && progress is not null)
        {
            ProgressChanged?.Invoke(this, progress);
        }

        if (Volatile.Read(ref pendingTrackingProgress) is not null &&
            Interlocked.CompareExchange(ref trackingProgressPostScheduled, 1, 0) == 0)
        {
            post(DispatchTrackingProgress);
        }
    }
}
