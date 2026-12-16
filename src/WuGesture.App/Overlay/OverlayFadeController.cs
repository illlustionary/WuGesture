namespace WuGesture.App;

/// <summary>
/// 覆盖层共用的“显示时长 → 淡出”计时模板：先运行显示计时器，到点后按 16ms 帧推进淡出进度，
/// 进度结束时请求隐藏。内容是否存在、淡出时长、透明度写回和重绘/隐藏回调都由持有者提供，
/// 因此手势提示气泡和音量/亮度 OSD 共用同一套时序。
/// </summary>
internal sealed class OverlayFadeController : IDisposable
{
    private const int FadeFrameIntervalMs = 16;

    private readonly System.Windows.Forms.Timer displayTimer = new();
    private readonly System.Windows.Forms.Timer fadeTimer = new() { Interval = FadeFrameIntervalMs };
    private readonly Func<bool> hasContent;
    private readonly Func<int> fadeDurationMs;
    private readonly Action<byte> setOpacity;
    private readonly Action requestRedraw;
    private readonly Action requestHide;
    private long fadeStartedAt;

    public OverlayFadeController(
        Func<bool> hasContent,
        Func<int> fadeDurationMs,
        Action<byte> setOpacity,
        Action requestRedraw,
        Action requestHide)
    {
        this.hasContent = hasContent;
        this.fadeDurationMs = fadeDurationMs;
        this.setOpacity = setOpacity;
        this.requestRedraw = requestRedraw;
        this.requestHide = requestHide;
        displayTimer.Tick += OnDisplayTimerTick;
        fadeTimer.Tick += OnFadeTimerTick;
    }

    /// <summary>显示计时器或淡出计时器仍在运行。</summary>
    public bool IsTiming => displayTimer.Enabled || fadeTimer.Enabled;

    /// <summary>正在等待自动隐藏（尚未开始淡出）。</summary>
    public bool IsAutoHideScheduled => displayTimer.Enabled;

    /// <summary>已经进入淡出阶段。</summary>
    public bool IsFading => fadeTimer.Enabled;

    public void ScheduleAutoHide(int durationMs)
    {
        displayTimer.Interval = Math.Max(1, durationMs);
        displayTimer.Start();
    }

    /// <summary>重新开始自动隐藏计时，用于滚轮或连续更新时延长显示。</summary>
    public void RestartAutoHide(int durationMs)
    {
        displayTimer.Stop();
        ScheduleAutoHide(durationMs);
    }

    public void Stop()
    {
        displayTimer.Stop();
        fadeTimer.Stop();
    }

    public void Dispose()
    {
        Stop();
        displayTimer.Tick -= OnDisplayTimerTick;
        displayTimer.Dispose();
        fadeTimer.Tick -= OnFadeTimerTick;
        fadeTimer.Dispose();
    }

    private void OnDisplayTimerTick(object? sender, EventArgs e)
    {
        displayTimer.Stop();
        var duration = fadeDurationMs();
        if (!hasContent() || duration <= 0)
        {
            requestHide();
            return;
        }

        fadeStartedAt = Environment.TickCount64;
        fadeTimer.Start();
    }

    private void OnFadeTimerTick(object? sender, EventArgs e)
    {
        if (!hasContent())
        {
            requestHide();
            return;
        }

        var elapsed = Environment.TickCount64 - fadeStartedAt;
        var progress = Math.Min(1d, elapsed / (double)fadeDurationMs());
        setOpacity((byte)Math.Round(255d * (1d - progress)));
        requestRedraw();

        if (progress >= 1d)
        {
            requestHide();
        }
    }
}
