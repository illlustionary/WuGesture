using System.Drawing;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureTrajectoryTests
{
    [Fact]
    public void Normalize_CentersAndScalesAHorizontalTwoPointLine()
    {
        var result = GestureTrajectory.Normalize([new Point(0, 500), new Point(100, 500)]);

        Assert.Equal(2, result.Length);
        Assert.Equal(new[] { 70, 500 }, result[0]);
        Assert.Equal(new[] { 930, 500 }, result[1]);
    }

    [Fact]
    public void Normalize_KeepsAspectRatioWithTheSameScaleFactorForBothAxes()
    {
        var source = new[] { new Point(10, 10), new Point(110, 10), new Point(110, 60) };

        var result = GestureTrajectory.Normalize(source);

        Assert.Equal(3, result.Length);
        Assert.Equal(new[] { 70, 285 }, result[0]);
        Assert.Equal(new[] { 930, 285 }, result[1]);
        Assert.Equal(new[] { 930, 715 }, result[2]);

        var sourceRatio = (source[1].X - source[0].X) / (double)(source[2].Y - source[0].Y);
        var normalizedWidth = result[1][0] - result[0][0];
        var normalizedHeight = result[2][1] - result[0][1];
        Assert.Equal(sourceRatio, normalizedWidth / (double)normalizedHeight, 3);
    }

    [Fact]
    public void Normalize_DoesNotFlipTheYAxis()
    {
        var source = new[] { new Point(0, 0), new Point(0, 100) };

        var result = GestureTrajectory.Normalize(source);

        Assert.Equal(new[] { 500, 70 }, result[0]);
        Assert.Equal(new[] { 500, 930 }, result[1]);
        // 原始 Y 更大的终点在画布上仍然位于下方（SVG 的 Y 轴向下）。
        Assert.True(result[1][1] > result[0][1]);
    }

    [Fact]
    public void Normalize_IsInvariantToTranslationAndUniformScaling()
    {
        var original = new[] { new Point(10, 20), new Point(60, 80), new Point(110, 40) };
        var moved = original
            .Select(point => new Point(
                (point.X - 10) * 3 + 5000,
                (point.Y - 20) * 3 - 2000))
            .ToArray();

        var originalResult = GestureTrajectory.Normalize(original);
        var movedResult = GestureTrajectory.Normalize(moved);

        Assert.Equal(3, originalResult.Length);
        Assert.Equal(originalResult.Length, movedResult.Length);
        for (var index = 0; index < originalResult.Length; index++)
        {
            Assert.Equal(originalResult[index], movedResult[index]);
        }
    }

    [Fact]
    public void Normalize_ResamplesOverlongTrajectoriesEquidistantlyAndKeepsEndpoints()
    {
        var source = Enumerable.Range(0, 2000)
            .Select(index => new Point(index, 0))
            .ToArray();

        var result = GestureTrajectory.Normalize(source);

        Assert.Equal(GestureTrajectory.MaxPointCount, result.Length);
        Assert.Equal(new[] { 70, 500 }, result[0]);
        Assert.Equal(new[] { 930, 500 }, result[^1]);
        for (var index = 1; index < result.Length; index++)
        {
            var gap = result[index][0] - result[index - 1][0];
            Assert.InRange(gap, 1, 2);
        }
    }

    [Fact]
    public void Normalize_KeepsAllSamplesWhenWithinThePointLimit()
    {
        var source = Enumerable.Range(0, 100)
            .Select(index => new Point(index, index % 7))
            .ToArray();

        var result = GestureTrajectory.Normalize(source);

        Assert.Equal(source.Length, result.Length);
    }

    [Fact]
    public void Normalize_ReturnsEmptyForMissingSingleOrCoincidentPoints()
    {
        Assert.Empty(GestureTrajectory.Normalize(null));
        Assert.Empty(GestureTrajectory.Normalize([]));
        Assert.Empty(GestureTrajectory.Normalize([new Point(10, 10)]));
        Assert.Empty(GestureTrajectory.Normalize([new Point(10, 10), new Point(10, 10)]));
        Assert.Empty(GestureTrajectory.Normalize(Enumerable.Repeat(new Point(5, 5), 700).ToArray()));
    }

    [Fact]
    public void Normalize_ClampsAllCoordinatesToTheCanvas()
    {
        var source = new[]
        {
            new Point(int.MinValue, int.MaxValue),
            new Point(int.MaxValue, int.MinValue)
        };

        var result = GestureTrajectory.Normalize(source);

        Assert.Equal(2, result.Length);
        foreach (var point in result)
        {
            Assert.InRange(point[0], 0, GestureTrajectory.CanvasSize);
            Assert.InRange(point[1], 0, GestureTrajectory.CanvasSize);
        }

        Assert.Equal(new[] { 70, 930 }, result[0]);
        Assert.Equal(new[] { 930, 70 }, result[1]);
    }
}
