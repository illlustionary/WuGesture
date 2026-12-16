namespace WuGesture.App.GestureEngine;

/// <summary>
/// 一次滚轮累计切出的整格数量与方向。低于一格的余量留在控制器里，供高精度滚轮继续累计。
/// </summary>
internal readonly record struct WheelNotchBurst(GestureWheelDirection Direction, int Count);

/// <summary>
/// 滚轮手势的状态机：累计物理刻度、切出整格、记住被滚轮规则冻结的方向路径，以及单次规则在
/// 松键时待执行的动作。识别、规则匹配、预览和动作执行仍由 <see cref="GestureService"/> 负责，
/// 这里只收敛滚轮相关的可变状态，让会话结束时能一次性复位。
/// </summary>
internal sealed class WheelGestureController
{
    /// <summary>一次滚轮回调最多触发 5 格，避免单个大 delta 灌满动作队列。</summary>
    private const int MaxNotchesPerBurst = 5;

    private GestureWheelDirection? accumulatorDirection;
    private int accumulator;
    private IReadOnlyList<GestureDirection>? lockedPattern;
    private GestureRule? releaseRule;

    /// <summary>方向路径一旦被滚轮规则锁定就不再变化，移动采样应直接跳过。</summary>
    public bool HasLockedPattern => lockedPattern is not null;

    /// <summary>单次滚轮规则在松键时要执行的动作；连续规则和未命中时为 null。</summary>
    public GestureRule? ReleaseRule
    {
        get => releaseRule;
        set => releaseRule = value;
    }

    /// <summary>
    /// 累计滚轮增量并切出整格；不足一格时返回 null。方向切换会丢弃同方向的旧余量，
    /// 与 WGestures 的“反向立刻生效”一致。
    /// </summary>
    public WheelNotchBurst? Accumulate(int delta)
    {
        if (delta == 0)
        {
            return null;
        }

        var direction = delta > 0 ? GestureWheelDirection.Up : GestureWheelDirection.Down;
        if (accumulatorDirection != direction)
        {
            accumulatorDirection = direction;
            accumulator = 0;
        }

        accumulator += Math.Abs(delta);
        var notches = accumulator / GestureRuntimeDefaults.WheelNotchDelta;
        if (notches <= 0)
        {
            return null;
        }

        // Keep the sub-notch remainder for high-resolution wheels.
        accumulator -= notches * GestureRuntimeDefaults.WheelNotchDelta;
        return new WheelNotchBurst(direction, Math.Min(notches, MaxNotchesPerBurst));
    }

    /// <summary>路径被滚轮规则锁定后返回锁定值，否则沿用本次识别结果。</summary>
    public IReadOnlyList<GestureDirection> ResolveOrRecognize(IReadOnlyList<GestureDirection> recognized)
    {
        return lockedPattern ?? recognized;
    }

    /// <summary>第一次命中滚轮规则时冻结方向路径，之后移动不再改变动作。</summary>
    public void Lock(IReadOnlyList<GestureDirection> pattern)
    {
        lockedPattern ??= pattern.ToArray();
    }

    public void Reset()
    {
        accumulatorDirection = null;
        accumulator = 0;
        lockedPattern = null;
        releaseRule = null;
    }
}
