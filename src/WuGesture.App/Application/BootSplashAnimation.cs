namespace WuGesture.App;

/// <summary>
/// 启动动画里与绘制无关的纯计算部分（时间轴、缓动、淡出进度），单独拆出来便于测试。
/// </summary>
internal static class BootSplashAnimation
{
    /// <summary>入场动画的总时长。加载再快也要播完这一段再收尾，避免动画被从中间切断。</summary>
    public const double IntroDurationMs = 1200;

    /// <summary>
    /// 淡出时长。太短会让整个动画看起来只是"闪一下"，这里保底半秒，让界面是慢慢浮出来的。
    /// </summary>
    public const double FadeDurationMs = 520;

    /// <summary>淡出时整体放大的比例，让消失过程不至于生硬。</summary>
    public const double FadeScaleGrowth = 0.045;

    /// <summary>返回时间段内的 0-1 进度。</summary>
    public static double Progress(double elapsedMs, double startMs, double durationMs)
    {
        if (durationMs <= 0 || elapsedMs <= startMs)
        {
            return 0;
        }

        return Math.Min(1, (elapsedMs - startMs) / durationMs);
    }

    public static double EaseOutCubic(double value)
    {
        var progress = Math.Clamp(value, 0, 1);
        var inverse = 1 - progress;
        return 1 - (inverse * inverse * inverse);
    }

    public static double EaseInOutCubic(double value)
    {
        var progress = Math.Clamp(value, 0, 1);
        return progress < 0.5
            ? 4 * progress * progress * progress
            : 1 - (Math.Pow(-2 * progress + 2, 3) / 2);
    }

    /// <summary>带回弹的缓动，用于金色三角"弹"出来。</summary>
    public static double EaseOutBack(double value, double overshoot = 1.70158)
    {
        var progress = Math.Clamp(value, 0, 1);
        var shift = progress - 1;
        return 1 + ((overshoot + 1) * shift * shift * shift) + (overshoot * shift * shift);
    }

    /// <summary>0 表示还没开始淡出，1 表示已经完全消失。</summary>
    public static double FadeProgress(double elapsedMs, double fadeStartedAtMs)
    {
        if (fadeStartedAtMs < 0)
        {
            return 0;
        }

        return Math.Clamp((elapsedMs - fadeStartedAtMs) / FadeDurationMs, 0, 1);
    }
}
