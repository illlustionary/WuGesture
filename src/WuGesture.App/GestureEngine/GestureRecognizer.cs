using System.Drawing;

namespace WuGesture.App.GestureEngine;

internal sealed class GestureRecognizer
{
    private readonly bool[] diagonalStrokes = new bool[GestureRuntimeDefaults.MaxGestureSteps];
    private GestureRecognizerSettings settings = GestureSensitivityProfiles.Standard;
    private double dpiScale = 1.0;

    // 阈值以逻辑单位（DIP）配置在 settings 中，返回给调用方的距离统一为当前 DPI 下的物理像素。
    public int MinimumGestureDistance => (int)Math.Round(settings.MinimumGestureDistance * dpiScale);

    private double EffectiveMovePixels => settings.EffectiveMove * dpiScale;

    private double MinimumTurnDistancePixels => settings.MinimumTurnDistance * dpiScale;

    private double FirstStabilizeDistancePixels => EffectiveMovePixels * 2.0;

    public void ApplyDpiScale(double scale)
    {
        dpiScale = GestureDpiScale.Normalize(scale);
    }

    public void ApplySensitivity(int percent)
    {
        settings = GestureSensitivityProfiles.Resolve(percent);
    }

    /// <summary>
    /// 按当前规则库重建每一笔是否需要斜向量化：只有规则里真正出现斜向方向的位置才启用
    /// 8 方向识别，其余位置保持 4 方向（正交）判定，避免把直线误判成相邻斜向。
    /// </summary>
    public void ApplyRulePatterns(IEnumerable<IReadOnlyList<GestureDirection>> patterns)
    {
        Array.Clear(diagonalStrokes);
        foreach (var pattern in patterns)
        {
            for (var index = 0; index < pattern.Count && index < diagonalStrokes.Length; index++)
            {
                if (IsDiagonal(pattern[index]))
                {
                    diagonalStrokes[index] = true;
                }
            }
        }
    }

    public bool RequiresDiagonalAt(int strokeIndex)
    {
        return strokeIndex >= 0 &&
               strokeIndex < diagonalStrokes.Length &&
               diagonalStrokes[strokeIndex];
    }

    public IReadOnlyList<GestureDirection> Recognize(IReadOnlyList<Point> points)
    {
        if (points.Count < 2)
        {
            return [];
        }

        var effectivePoints = BuildEffectivePoints(points);
        if (effectivePoints.Count < 2)
        {
            return [];
        }

        var directions = new List<GestureDirection>();
        var segmentStart = effectivePoints[0];
        var stableSegmentEnd = segmentStart;
        GestureDirection? activeDirection = null;
        Point? turnStart = null;
        var firstStrokeStabilized = false;

        for (var i = 1; i < effectivePoints.Count; i++)
        {
            var current = effectivePoints[i];
            if (activeDirection is null)
            {
                if (Distance(segmentStart, current) < EffectiveMovePixels)
                {
                    continue;
                }

                activeDirection = ToDirection(current.X - segmentStart.X, current.Y - segmentStart.Y, 0);
                stableSegmentEnd = current;
                // 首个有效采样点已越过稳定窗口时直接锁定，长首段行为与原先一致。
                if (Distance(segmentStart, current) >= FirstStabilizeDistancePixels)
                {
                    firstStrokeStabilized = true;
                }

                continue;
            }

            if (directions.Count == 0 && !firstStrokeStabilized)
            {
                // 首段暂定：在稳定窗口内始终按“起点→当前点”的整体向量重新量化首方向，
                // 避免单个 24px 采样点的起手抖动把整条直线锁错；达到稳定距离后才锁定并允许转向判定。
                // 取舍：短于约 2×EffectiveMove 的首段会与起手抖动不可区分而被并入首方向
                // （与 WGestures/WinShun 的容差思路一致）。
                // 若指针回到起点 EffectiveMove 内，整体向量已不可靠（例如短距离折返），
                // 此时交回既有容差/转向判定处理。
                if (Distance(segmentStart, current) >= EffectiveMovePixels)
                {
                    activeDirection = ToDirection(current.X - segmentStart.X, current.Y - segmentStart.Y, 0);
                    stableSegmentEnd = current;
                    turnStart = null;
                    if (Distance(segmentStart, current) >= FirstStabilizeDistancePixels)
                    {
                        firstStrokeStabilized = true;
                    }

                    continue;
                }
            }

            var activeAngle = DirectionToAngle(activeDirection.Value);
            // Compare the new movement with the last stable point so long first strokes
            // do not hide a short, valid turn.
            var segmentAngle = ToAngle(stableSegmentEnd, current);
            if (AngleDistance(segmentAngle, activeAngle) <= settings.DirectionTolerance)
            {
                turnStart = null;
                stableSegmentEnd = current;
                continue;
            }

            turnStart ??= stableSegmentEnd;
            if (Distance(turnStart.Value, current) < MinimumTurnDistancePixels)
            {
                continue;
            }

            var turnAngle = ToAngle(turnStart.Value, current);
            // 仅当规则要求下一笔画使用斜向时才放宽转向门槛：正交↔斜向的方向变化恰为 45°，
            // 需要低于 45° 的门槛（同时保留噪声余量），否则 Standard=55°/Strict=70° 的
            // TurnAngle 永远无法触发第二段斜向。正交规则的转向仍使用 settings.TurnAngle，
            // 行为保持不变。注意 Standard/Strict 下 DirectionTolerance 为 35°/25°（小于 45°），
            // 而 Relaxed 极端档 DirectionTolerance 为 55° 会把 45° 变化视为同向，
            // 属于现有灵敏度设计，本次不调整。
            // AddDirection 之后 directions.Count 自增 1 并传给 ToDirection 作为新笔画索引，
            // 因此即将开始的下一笔画索引为 directions.Count + 1。
            var nextStrokeIndex = directions.Count + 1;
            var turnAngleThreshold = RequiresDiagonalAt(nextStrokeIndex)
                ? Math.Min(settings.TurnAngle, GestureRuntimeDefaults.MinimumDiagonalTurnAngle)
                : settings.TurnAngle;
            if (AngleDistance(turnAngle, activeAngle) < turnAngleThreshold)
            {
                continue;
            }

            AddDirection(directions, activeDirection.Value);
            if (directions.Count >= GestureRuntimeDefaults.MaxGestureSteps)
            {
                return directions.ToArray();
            }

            segmentStart = turnStart.Value;
            stableSegmentEnd = current;
            activeDirection = ToDirection(current.X - segmentStart.X, current.Y - segmentStart.Y, directions.Count);
            turnStart = null;
        }

        if (activeDirection is not null)
        {
            AddDirection(directions, activeDirection.Value);
        }

        return directions.ToArray();
    }

    private List<Point> BuildEffectivePoints(IReadOnlyList<Point> points)
    {
        var effectivePoints = new List<Point> { points[0] };
        var lastEffectivePoint = points[0];

        for (var i = 1; i < points.Count; i++)
        {
            var current = points[i];
            if (Distance(lastEffectivePoint, current) < EffectiveMovePixels)
            {
                continue;
            }

            effectivePoints.Add(current);
            lastEffectivePoint = current;
        }

        var lastPoint = points[^1];
        if (lastPoint != lastEffectivePoint &&
            Distance(lastEffectivePoint, lastPoint) >= MinimumTurnDistancePixels)
        {
            effectivePoints.Add(lastPoint);
        }

        return effectivePoints;
    }

    private static void AddDirection(List<GestureDirection> directions, GestureDirection direction)
    {
        if (directions.Count == 0 || directions[^1] != direction)
        {
            directions.Add(direction);
        }
    }

    private GestureDirection ToDirection(int dx, int dy, int completedStrokeCount)
    {
        return RequiresDiagonalAt(completedStrokeCount)
            ? ToEightDirection(dx, dy)
            : ToCardinalDirection(dx, dy);
    }

    private static GestureDirection ToEightDirection(int dx, int dy)
    {
        var angle = Math.Atan2(dy, dx) * 180.0 / Math.PI;
        var normalized = NormalizePositiveAngle(angle + 22.5);
        var sector = (int)(normalized / 45.0) % 8;

        return sector switch
        {
            0 => GestureDirection.Right,
            1 => GestureDirection.DownRight,
            2 => GestureDirection.Down,
            3 => GestureDirection.DownLeft,
            4 => GestureDirection.Left,
            5 => GestureDirection.UpLeft,
            6 => GestureDirection.Up,
            _ => GestureDirection.UpRight
        };
    }

    private static GestureDirection ToCardinalDirection(int dx, int dy)
    {
        if (Math.Abs(dx) > Math.Abs(dy))
        {
            return dx >= 0 ? GestureDirection.Right : GestureDirection.Left;
        }

        return dy >= 0 ? GestureDirection.Down : GestureDirection.Up;
    }

    private static bool IsDiagonal(GestureDirection direction)
    {
        return direction is GestureDirection.UpRight
            or GestureDirection.DownRight
            or GestureDirection.DownLeft
            or GestureDirection.UpLeft;
    }

    private static double DirectionToAngle(GestureDirection direction)
    {
        return direction switch
        {
            GestureDirection.Right => 0.0,
            GestureDirection.DownRight => 45.0,
            GestureDirection.Down => 90.0,
            GestureDirection.DownLeft => 135.0,
            GestureDirection.Left => 180.0,
            GestureDirection.UpLeft => -135.0,
            GestureDirection.Up => -90.0,
            GestureDirection.UpRight => -45.0,
            _ => 0.0
        };
    }

    private static double ToAngle(Point start, Point end)
    {
        return Math.Atan2(end.Y - start.Y, end.X - start.X) * 180.0 / Math.PI;
    }

    private static double Distance(Point a, Point b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private static double AngleDistance(double angle, double expected)
    {
        return Math.Abs(NormalizeAngle(angle - expected));
    }

    private static double NormalizeAngle(double angle)
    {
        angle %= 360.0;
        if (angle > 180.0)
        {
            angle -= 360.0;
        }
        else if (angle < -180.0)
        {
            angle += 360.0;
        }

        return angle;
    }

    private static double NormalizePositiveAngle(double angle)
    {
        angle %= 360.0;
        if (angle < 0.0)
        {
            angle += 360.0;
        }

        return angle;
    }
}
