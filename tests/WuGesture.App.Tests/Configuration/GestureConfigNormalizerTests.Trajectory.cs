using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class GestureConfigNormalizerTests
{
    [Fact]
    public void Normalize_FiltersInvalidTrajectoryPointsAndClampsCoordinates()
    {
        var rule = TestData.Rule(["Up"]);
        rule.Trajectory =
        [
            [10, 20],
            null!,
            [5],
            [1, 2, 3],
            [-20, 1200],
            [1900, -5],
            [30, 40]
        ];
        var config = TestData.Config(rule);

        GestureConfigNormalizer.Normalize(config);

        var trajectory = config.Rules[0].Trajectory;
        Assert.NotNull(trajectory);
        Assert.Equal(4, trajectory!.Count);
        Assert.Equal(new[] { 10, 20 }, trajectory[0]);
        Assert.Equal(new[] { 0, 1000 }, trajectory[1]);
        Assert.Equal(new[] { 1000, 0 }, trajectory[2]);
        Assert.Equal(new[] { 30, 40 }, trajectory[3]);
    }

    [Fact]
    public void Normalize_CollapsesDuplicateTrajectoryPointsAndDropsTooShortTrajectories()
    {
        var duplicateRule = TestData.Rule(["Up"]);
        duplicateRule.Trajectory = [[10, 20], [10, 20], [30, 40], [30, 40]];
        var singleRule = TestData.Rule(["Down"]);
        singleRule.Trajectory = [[10, 20]];
        var emptyRule = TestData.Rule(["Left"]);
        emptyRule.Trajectory = [];
        var duplicateOnlyRule = TestData.Rule(["Right"]);
        duplicateOnlyRule.Trajectory = [[5, 5], [5, 5]];
        var missingRule = TestData.Rule(["Up"]);
        var config = TestData.Config(duplicateRule, singleRule, emptyRule, duplicateOnlyRule, missingRule);

        GestureConfigNormalizer.Normalize(config);

        var trajectory = config.Rules[0].Trajectory;
        Assert.NotNull(trajectory);
        Assert.Equal(2, trajectory!.Count);
        Assert.Equal(new[] { 10, 20 }, trajectory[0]);
        Assert.Equal(new[] { 30, 40 }, trajectory[1]);
        Assert.Null(config.Rules[1].Trajectory);
        Assert.Null(config.Rules[2].Trajectory);
        Assert.Null(config.Rules[3].Trajectory);
        Assert.Null(config.Rules[4].Trajectory);
    }

    [Fact]
    public void Normalize_ResamplesOverlongTrajectoryAndKeepsEndpoints()
    {
        var rule = TestData.Rule(["Up"]);
        rule.Trajectory = Enumerable.Range(0, 700)
            .Select(index => new[] { index, 1000 - index })
            .ToList();
        var config = TestData.Config(rule);

        GestureConfigNormalizer.Normalize(config);

        var trajectory = config.Rules[0].Trajectory;
        Assert.NotNull(trajectory);
        Assert.Equal(GestureTrajectory.MaxPointCount, trajectory!.Count);
        Assert.Equal(new[] { 0, 1000 }, trajectory[0]);
        Assert.Equal(new[] { 699, 301 }, trajectory[^1]);
    }

    [Fact]
    public void Normalize_SerializesTrajectoryAsCamelCaseAndOmitsNull()
    {
        var legacy = JsonSerializer.Deserialize<GestureConfig>(
            "{\"rules\":[{\"pattern\":[\"Up\"]}]}",
            UiJsonOptions);
        Assert.NotNull(legacy);
        GestureConfigNormalizer.Normalize(legacy);
        Assert.Null(legacy.Rules[0].Trajectory);

        var withTrajectory = TestData.Config(TestData.Rule(["Up"]));
        withTrajectory.Rules[0].Trajectory = [[70, 500], [930, 500]];
        var withoutTrajectory = TestData.Config(TestData.Rule(["Down"]));
        withoutTrajectory.Rules[0].Trajectory = [];

        GestureConfigNormalizer.Normalize(withTrajectory);
        GestureConfigNormalizer.Normalize(withoutTrajectory);

        using var withDocument = JsonDocument.Parse(JsonSerializer.Serialize(withTrajectory, UiJsonOptions));
        var trajectoryJson = withDocument.RootElement.GetProperty("rules")[0].GetProperty("trajectory");
        Assert.Equal(2, trajectoryJson.GetArrayLength());
        Assert.Equal(70, trajectoryJson[0][0].GetInt32());
        Assert.Equal(500, trajectoryJson[0][1].GetInt32());

        using var withoutDocument = JsonDocument.Parse(JsonSerializer.Serialize(withoutTrajectory, UiJsonOptions));
        Assert.False(withoutDocument.RootElement.GetProperty("rules")[0].TryGetProperty("trajectory", out _));
    }

}
