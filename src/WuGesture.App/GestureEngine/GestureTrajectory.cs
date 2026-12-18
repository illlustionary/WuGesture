using System.Drawing;

namespace WuGesture.App.GestureEngine;

/// <summary>
/// 手势轨迹 SVG 预览的归一化工具：把录制得到的屏幕坐标轨迹映射到 1000×1000 的 SVG 画布，
/// 只用于界面展示与配置保存，不参与手势识别、匹配或动作执行。
/// </summary>
internal static class GestureTrajectory
{
    /// <summary>SVG viewBox 边长，归一化后的坐标为 0..1000 的整数格点。</summary>
    internal const int CanvasSize = 1000;

    /// <summary>画布四周留白，避免轨迹贴住预览边缘。</summary>
    internal const int Padding = 70;

    /// <summary>单条轨迹最多保留的采样点数。</summary>
    internal const int MaxPointCount = 512;

    private const double UsableSize = CanvasSize - Padding * 2;

    /// <summary>
    /// 把录制轨迹归一化到画布：按所有点的包围盒取较长边等比缩放（X/Y 使用同一系数），
    /// 在画布中居中且不翻转 Y 轴。保留全部录制采样点，只有点数超过
    /// <see cref="MaxPointCount"/> 时才等距抽样并保留首尾点；少于 2 个点或所有点重合时返回空数组。
    /// </summary>
    public static int[][] Normalize(IReadOnlyList<Point>? points)
    {
        if (points is null || points.Count < 2)
        {
            return [];
        }

        var minX = double.MaxValue;
        var maxX = double.MinValue;
        var minY = double.MaxValue;
        var maxY = double.MinValue;
        foreach (var point in points)
        {
            if (point.X < minX)
            {
                minX = point.X;
            }

            if (point.X > maxX)
            {
                maxX = point.X;
            }

            if (point.Y < minY)
            {
                minY = point.Y;
            }

            if (point.Y > maxY)
            {
                maxY = point.Y;
            }
        }

        var width = maxX - minX;
        var height = maxY - minY;
        var span = Math.Max(width, height);
        if (span <= 0)
        {
            // 所有采样点重合，没有可绘制的形状。
            return [];
        }

        var scale = UsableSize / span;
        var offsetX = Padding + (UsableSize - width * scale) / 2;
        var offsetY = Padding + (UsableSize - height * scale) / 2;
        var sampled = Resample(points, MaxPointCount);
        var result = new int[sampled.Count][];
        for (var index = 0; index < sampled.Count; index++)
        {
            var point = sampled[index];
            // 先减去包围盒最小值再缩放，避免大坐标相减时溢出或丢失精度；Y 轴方向保持不变。
            var x = ((double)point.X - minX) * scale + offsetX;
            var y = ((double)point.Y - minY) * scale + offsetY;
            result[index] =
            [
                ToCanvasCoordinate(x),
                ToCanvasCoordinate(y)
            ];
        }

        return result;
    }

    /// <summary>
    /// 规范化配置中保存的轨迹点：过滤 null 与长度不为 2 的项，坐标夹紧到 0..1000，
    /// 合并连续重复点；有效点少于 2 个时返回 null（序列化时省略该字段），
    /// 超过 <see cref="MaxPointCount"/> 时等距抽样并保留首尾点。
    /// </summary>
    public static List<int[]>? NormalizeStoredPoints(IReadOnlyList<int[]?>? points)
    {
        if (points is null)
        {
            return null;
        }

        var normalized = new List<int[]>(points.Count);
        foreach (var point in points)
        {
            if (point is null || point.Length != 2)
            {
                continue;
            }

            var x = Math.Clamp(point[0], 0, CanvasSize);
            var y = Math.Clamp(point[1], 0, CanvasSize);
            if (normalized.Count > 0 && normalized[^1][0] == x && normalized[^1][1] == y)
            {
                continue;
            }

            normalized.Add([x, y]);
        }

        if (normalized.Count < 2)
        {
            return null;
        }

        return Resample(normalized, MaxPointCount);
    }

    /// <summary>超过上限时等距抽样，索引按首尾对齐，保证第一个和最后一个点一定保留。</summary>
    private static List<T> Resample<T>(IReadOnlyList<T> items, int maxCount)
    {
        if (items.Count <= maxCount)
        {
            return [.. items];
        }

        var result = new List<T>(maxCount);
        var lastIndex = items.Count - 1;
        for (var index = 0; index < maxCount; index++)
        {
            var sourceIndex = (int)Math.Round(
                index * lastIndex / (double)(maxCount - 1),
                MidpointRounding.AwayFromZero);
            result.Add(items[sourceIndex]);
        }

        return result;
    }

    private static int ToCanvasCoordinate(double value)
    {
        var rounded = Math.Round(value, MidpointRounding.AwayFromZero);
        return (int)Math.Clamp(rounded, 0d, CanvasSize);
    }
}
