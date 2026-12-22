namespace WuGesture.App.GestureEngine;

internal static class GestureRuntimeDefaults
{
    public const int MinimumPointDistance = 3;
    public const int MinimumGestureDistance = 45;
    // One physical wheel notch. High-resolution devices emit smaller deltas that are accumulated.
    public const int WheelNotchDelta = 120;
    // Matches WGestures: swallow leftover wheel events briefly after a gesture ends so they
    // cannot leak into the target application alongside an injected shortcut.
    public static readonly TimeSpan WheelSuppressionAfterGesture = TimeSpan.FromMilliseconds(300);
    public const double EffectiveMove = 24.0;
    public const double DiagonalTolerance = 22.5;
    public const double DirectionTolerance = 35.0;
    public const double TurnAngle = 55.0;
    // 正交↔斜向的方向变化恰为 45°，需要低于 45° 的转向门槛才能识别，同时保留噪声余量。
    public const double MinimumDiagonalTurnAngle = 40.0;
    public const double MinimumTurnDistance = 15.0;
    // 安全上限：识别本身是线性扫描，上限只用于防止异常超长路径无限制增长。
    // 必须大于未匹配彩蛋阈值（20 个方向），以便识别并展示超过 20 个方向的手势。
    public const int MaxGestureSteps = 64;
}

internal readonly record struct GestureRecognizerSettings(
    int MinimumGestureDistance,
    double EffectiveMove,
    double DirectionTolerance,
    double TurnAngle,
    double MinimumTurnDistance);

internal static class GestureSensitivityProfiles
{
    private static GestureRecognizerSettings Strict { get; } = new(
        70,
        36,
        25,
        70,
        24);

    internal static GestureRecognizerSettings Standard { get; } = new(
        GestureRuntimeDefaults.MinimumGestureDistance,
        GestureRuntimeDefaults.EffectiveMove,
        GestureRuntimeDefaults.DirectionTolerance,
        GestureRuntimeDefaults.TurnAngle,
        GestureRuntimeDefaults.MinimumTurnDistance);

    private static GestureRecognizerSettings Relaxed { get; } = new(
        18,
        8,
        55,
        40,
        4);

    public static GestureRecognizerSettings Resolve(int percent)
    {
        var normalized = Math.Clamp(percent, 0, 200);
        if (normalized <= 100)
        {
            return Interpolate(Strict, Standard, normalized / 100d);
        }

        return Interpolate(Standard, Relaxed, (normalized - 100) / 100d);
    }

    private static GestureRecognizerSettings Interpolate(
        GestureRecognizerSettings from,
        GestureRecognizerSettings to,
        double amount)
    {
        return new GestureRecognizerSettings(
            InterpolateInt(from.MinimumGestureDistance, to.MinimumGestureDistance, amount),
            InterpolateDouble(from.EffectiveMove, to.EffectiveMove, amount),
            InterpolateDouble(from.DirectionTolerance, to.DirectionTolerance, amount),
            InterpolateDouble(from.TurnAngle, to.TurnAngle, amount),
            InterpolateDouble(from.MinimumTurnDistance, to.MinimumTurnDistance, amount));
    }

    private static int InterpolateInt(int from, int to, double amount)
    {
        return (int)Math.Round(from + (to - from) * amount);
    }

    private static double InterpolateDouble(double from, double to, double amount)
    {
        return from + (to - from) * amount;
    }
}

internal static class EdgeActionRuntimeDefaults
{
    public const int EdgeThickness = 3;
    public const int ClickEdgeMinThickness = 1;
    public const int ClickEdgeMaxThickness = 16;
    public const int ClickEdgeThickness = 5;
    // A click must stay in place: move more than this and the edge click is cancelled.
    public const int ClickEdgeMaxMove = 6;
    public const int CornerSize = 18;
    public const int FrictionEdgeThickness = 16;
    public const int FrictionCornerExcludeSize = 100;
    public const int FrictionStepPixels = 60;
    public const int FrictionResetDistance = 50;
    public const int MousePollIntervalMs = 16;
    public static readonly TimeSpan FrictionMoveTimeout = TimeSpan.FromMilliseconds(1200);
    public static readonly TimeSpan FrictionTriggerResetTimeout = TimeSpan.FromMilliseconds(1500);
}
