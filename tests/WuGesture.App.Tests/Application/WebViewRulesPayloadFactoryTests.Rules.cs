using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class WebViewRulesPayloadFactoryTests
{
    [Fact]
    public void Create_IncludesWheelModifierAndTriggerModeForWheelRules()
    {
        var config = TestData.Config(TestData.Rule(
            ["Up", "Right"],
            TestData.Volume(GestureConfigContract.Operations.Increase),
            actionName: "音量 +",
            wheelModifier: GestureConfigContract.WheelDirections.Up,
            executeOnWheel: true));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var rule = document.RootElement.GetProperty("rules")[0];
        Assert.Equal(GestureConfigContract.WheelDirections.Up, rule.GetProperty("wheelModifier").GetString());
        Assert.True(rule.GetProperty("executeOnWheel").GetBoolean());
        Assert.Equal(["Up", "Right"], rule.GetProperty("pattern").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public void Create_KeepsHoldAndScrollRulesWithoutAPattern()
    {
        var config = TestData.Config(TestData.Rule(
            [],
            TestData.Volume(GestureConfigContract.Operations.Mute),
            actionName: "静音",
            wheelModifier: GestureConfigContract.WheelDirections.Down));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var rule = document.RootElement.GetProperty("rules")[0];
        Assert.Equal(GestureConfigContract.WheelDirections.Down, rule.GetProperty("wheelModifier").GetString());
        Assert.False(rule.GetProperty("executeOnWheel").GetBoolean());
        Assert.Equal(0, rule.GetProperty("pattern").GetArrayLength());
    }

    [Fact]
    public void Create_IncludesModifierButtons()
    {
        var config = TestData.Config(TestData.Rule(
            ["Up"],
            TestData.Hotkey("Control", "C"),
            actionName: "修饰",
            modifierButtons: [GestureConfigContract.MouseButtons.Left]));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var rule = document.RootElement.GetProperty("rules")[0];
        Assert.Equal(
            ["left"],
            rule.GetProperty("modifierButtons").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public void Create_IncludesTrajectoryAndUsesEmptyArrayWhenMissing()
    {
        var config = TestData.Config(
            TestData.Rule(["Up"], actionName: "上"),
            TestData.Rule(["Down"], actionName: "下"));
        config.Rules[0].Trajectory = [[70, 500], [930, 500]];
        config.Rules[1].Trajectory = [];
        var normalized = GestureConfigNormalizer.Normalize(config);

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(normalized)));

        var rules = document.RootElement.GetProperty("rules");
        var trajectory = rules[0].GetProperty("trajectory");
        Assert.Equal(2, trajectory.GetArrayLength());
        Assert.Equal([70, 500], trajectory[0].EnumerateArray().Select(item => item.GetInt32()));
        Assert.Equal([930, 500], trajectory[1].EnumerateArray().Select(item => item.GetInt32()));
        var missing = rules[1].GetProperty("trajectory");
        Assert.Equal(JsonValueKind.Array, missing.ValueKind);
        Assert.Equal(0, missing.GetArrayLength());
    }

    [Fact]
    public void Create_IncludesClickEdgeActionsWithMouseButtonAndProgram()
    {
        var config = TestData.ConfigWithEdgeActions(TestData.Edge(
            GestureConfigContract.EdgeTriggerTypes.Click,
            GestureConfigContract.EdgeLocations.Right,
            TestData.Program(@"C:\Tools\a.exe", "--flag"),
            mouseButton: GestureConfigContract.MouseButtons.Middle,
            actionName: "任务视图"));

        using var document = JsonDocument.Parse(WebViewRulesPayloadFactory.Create(TestData.Loaded(config)));

        var action = document.RootElement.GetProperty("edgeActions")[0];
        Assert.Equal("任务视图", action.GetProperty("actionName").GetString());
        Assert.Equal(GestureConfigContract.MouseButtons.Middle, action.GetProperty("mouseButton").GetString());
        Assert.Equal(@"C:\Tools\a.exe", action.GetProperty("action").GetProperty("path").GetString());
        Assert.Equal(
            ["--flag"],
            action.GetProperty("action").GetProperty("arguments").EnumerateArray().Select(item => item.GetString()));
    }
}
