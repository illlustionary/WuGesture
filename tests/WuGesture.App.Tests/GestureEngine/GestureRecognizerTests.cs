using System.Drawing;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureRecognizerTests
{
    [Fact]
    public void Recognize_ReturnsEmptyForMovementBelowTheEffectiveDistance()
    {
        var recognizer = new GestureRecognizer();

        var result = recognizer.Recognize([new Point(0, 0), new Point(20, 0)]);

        Assert.Empty(result);
    }

    [Fact]
    public void Recognize_PreservesEightDirectionsForASingleStroke()
    {
        var recognizer = new GestureRecognizer();

        var result = recognizer.Recognize([new Point(0, 0), new Point(100, 100)]);

        Assert.Equal([GestureDirection.DownRight], result);
    }

    [Fact]
    public void Recognize_NormalizesTheFirstDiagonalOfAMultiStrokeGesture()
    {
        var recognizer = new GestureRecognizer();

        var result = recognizer.Recognize(
        [
            new Point(0, 0),
            new Point(100, -60),
            new Point(100, 100)
        ]);

        Assert.Equal([GestureDirection.Right, GestureDirection.Down], result);
    }

    [Fact]
    public void ApplySensitivity_MakesShortMovementsRecognizableAtTheRelaxedProfile()
    {
        var recognizer = new GestureRecognizer();
        recognizer.ApplySensitivity(200);

        var result = recognizer.Recognize([new Point(0, 0), new Point(20, 0)]);

        Assert.Equal([GestureDirection.Right], result);
    }

    [Fact]
    public void Recognize_SupportsMoreThanTwentyDirections()
    {
        var recognizer = new GestureRecognizer();

        var result = recognizer.Recognize(BuildZigzagPath(24));

        Assert.True(
            result.Count > UnmatchedGestureHint.EasterEggDirectionThreshold,
            $"expected > {UnmatchedGestureHint.EasterEggDirectionThreshold} directions, got {result.Count}");
        Assert.Equal(GestureDirection.Right, result[0]);
        Assert.Equal(GestureDirection.Down, result[1]);
        Assert.Equal(GestureDirection.Up, result[2]);
    }

    [Fact]
    public void MaxGestureSteps_RemainsASafetyCapAboveTheEasterEggThreshold()
    {
        Assert.True(GestureRuntimeDefaults.MaxGestureSteps > UnmatchedGestureHint.EasterEggDirectionThreshold);
    }

    private static List<Point> BuildZigzagPath(int directionCount)
    {
        var points = new List<Point> { new(0, 0), new(120, 0) };
        var y = 0;
        for (var index = 1; index < directionCount; index++)
        {
            y += index % 2 == 1 ? 80 : -80;
            points.Add(new Point(120, y));
        }

        return points;
    }
}
