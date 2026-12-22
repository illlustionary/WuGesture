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
        var recognizer = CreateRecognizer([GestureDirection.DownRight]);

        var result = recognizer.Recognize([new Point(0, 0), new Point(100, 100)]);

        Assert.Equal([GestureDirection.DownRight], result);
    }

    [Fact]
    public void Recognize_KeepsDiagonalFirstStrokeWhenRuleRequiresIt()
    {
        var recognizer = CreateRecognizer([GestureDirection.UpRight, GestureDirection.Down]);

        var result = recognizer.Recognize(
        [
            new Point(0, 0),
            new Point(100, -100),
            new Point(100, 100)
        ]);

        Assert.Equal([GestureDirection.UpRight, GestureDirection.Down], result);
    }

    [Fact]
    public void Recognize_DetectsFortyFiveDegreeDiagonalTurnWhenRuleNeedsDiagonal()
    {
        var recognizer = CreateRecognizer([GestureDirection.Right, GestureDirection.DownRight]);

        var result = recognizer.Recognize(
        [
            new Point(0, 0),
            new Point(100, 0),
            new Point(200, 100)
        ]);

        Assert.Equal([GestureDirection.Right, GestureDirection.DownRight], result);
    }

    [Fact]
    public void Recognize_DoesNotSplitFortyFiveDegreeTurnWhenRulesAreCardinalOnly()
    {
        var recognizer = CreateRecognizer([GestureDirection.Right, GestureDirection.Down]);

        var result = recognizer.Recognize(
        [
            new Point(0, 0),
            new Point(100, 0),
            new Point(200, 100)
        ]);

        Assert.Equal([GestureDirection.Right], result);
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
    public void ApplyDpiScale_ScalesEffectiveMoveAndMinimumGestureDistance()
    {
        var recognizer = new GestureRecognizer();

        recognizer.ApplyDpiScale(2.0);

        Assert.Equal(90, recognizer.MinimumGestureDistance);
        Assert.Empty(recognizer.Recognize([new Point(0, 0), new Point(40, 0)]));
        Assert.Equal([GestureDirection.Right], recognizer.Recognize([new Point(0, 0), new Point(60, 0)]));

        recognizer.ApplyDpiScale(1.0);

        Assert.Equal(45, recognizer.MinimumGestureDistance);
        Assert.Equal([GestureDirection.Right], recognizer.Recognize([new Point(0, 0), new Point(30, 0)]));
    }

    [Fact]
    public void Recognize_UsesTheOverallStartVectorInsteadOfTheFirstSample()
    {
        var recognizer = CreateRecognizer([GestureDirection.UpRight]);

        var result = recognizer.Recognize(
        [
            new Point(0, 0),
            new Point(17, -17),
            new Point(50, 0),
            new Point(100, 2)
        ]);

        Assert.Equal([GestureDirection.Right], result);
    }

    [Fact]
    public void Recognize_CorrectsTheFirstStrokeWithinTheStabilizationWindow()
    {
        var recognizer = CreateRecognizer([GestureDirection.DownRight]);

        var result = recognizer.Recognize(
        [
            new Point(0, 0),
            new Point(17, -17),
            new Point(41, 7),
            new Point(70, 10),
            new Point(100, 10)
        ]);

        Assert.Equal([GestureDirection.Right], result);
    }

    [Fact]
    public void Recognize_CorrectsTheFirstStrokeWithinTheRelaxedStabilizationWindow()
    {
        var recognizer = CreateRecognizer([GestureDirection.UpRight]);
        recognizer.ApplySensitivity(200);

        var result = recognizer.Recognize(
        [
            new Point(0, 0),
            new Point(9, -9),
            new Point(20, 2),
            new Point(40, 4)
        ]);

        Assert.Equal([GestureDirection.Right], result);
    }

    [Fact]
    public void Recognize_UsesCardinalDirectionsWhenRulesDoNotNeedDiagonals()
    {
        var cardinalRecognizer = CreateRecognizer([GestureDirection.Right]);
        var diagonalRecognizer = CreateRecognizer([GestureDirection.DownRight]);

        var cardinalResult = cardinalRecognizer.Recognize([new Point(0, 0), new Point(100, 60)]);
        var diagonalResult = diagonalRecognizer.Recognize([new Point(0, 0), new Point(100, 60)]);

        Assert.Equal([GestureDirection.Right], cardinalResult);
        Assert.Equal([GestureDirection.DownRight], diagonalResult);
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

    private static GestureRecognizer CreateRecognizer(params GestureDirection[][] patterns)
    {
        var recognizer = new GestureRecognizer();
        recognizer.ApplyRulePatterns(patterns.Select(pattern => (IReadOnlyList<GestureDirection>)pattern));
        return recognizer;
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
