using System.Windows.Forms;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureConfigMapperTests
{
    [Fact]
    public void ToRules_DropsRulesWithoutPatternOrWithInvalidValues()
    {
        var config = TestData.Config(
            TestData.Rule([]),
            TestData.Rule(["Down", "Sideways"]),
            TestData.Rule(["Down"], TestData.Window("explode")),
            TestData.Rule(["Down"], TestData.Hotkey("Control", "W")));

        var rules = GestureConfigMapper.ToRules(config);

        var rule = Assert.Single(rules);
        var direction = Assert.Single(rule.Pattern);
        Assert.Equal(GestureDirection.Down, direction);
        Assert.IsType<HotkeyAction>(rule.Action);
    }

    [Fact]
    public void ToRules_UsesTheKeyListAsTheDefaultActionName()
    {
        var config = TestData.Config(TestData.Rule(["Left"], TestData.Hotkey("Alt", "Left")));

        var rule = Assert.Single(GestureConfigMapper.ToRules(config));

        Assert.Equal("快捷键：Alt + ←", rule.ActionName);
        Assert.Equal(GestureConfigContract.Scopes.Global, rule.Scope);
        Assert.Equal(GestureMouseButton.Right, rule.MouseButton);
    }

    [Fact]
    public void ToRules_TrimsProgramPathAndArguments()
    {
        var config = TestData.Config(TestData.Rule(
            ["Up"],
            TestData.Program(@" C:\Tools\a.exe ", " --x ", "", "   "),
            mouseButton: GestureConfigContract.MouseButtons.Middle));

        var rule = Assert.Single(GestureConfigMapper.ToRules(config));
        var action = Assert.IsType<ProgramAction>(rule.Action);

        Assert.Equal(@"C:\Tools\a.exe", action.Path);
        var argument = Assert.Single(action.Arguments);
        Assert.Equal("--x", argument);
        Assert.Equal(GestureMouseButton.Middle, rule.MouseButton);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(-3, 5)]
    [InlineData(30, 30)]
    [InlineData(150, 100)]
    public void ToAction_ClampsTheVolumeAmount(int amount, int expected)
    {
        var config = TestData.Volume(GestureConfigContract.Operations.Increase, amount);

        var action = Assert.IsType<VolumeControlAction>(GestureConfigMapper.ToAction(config));

        Assert.Equal(VolumeControlOperation.Increase, action.Operation);
        Assert.Equal(expected, action.Amount);
    }

    [Fact]
    public void ToAction_RejectsIncompleteActions()
    {
        Assert.Null(GestureConfigMapper.ToAction(TestData.Hotkey()));
        Assert.Null(GestureConfigMapper.ToAction(TestData.Program("  ")));
        Assert.Null(GestureConfigMapper.ToAction(TestData.Window("explode")));
        Assert.Null(GestureConfigMapper.ToAction(new GestureActionConfig { Type = "nonsense" }));
    }

    [Fact]
    public void ToAction_MapsTrimmedExtensionFields()
    {
        var action = Assert.IsType<ExtensionAction>(
            GestureConfigMapper.ToAction(TestData.Extension("  test.extension  ", "  hide  ")));

        Assert.Equal("test.extension", action.ExtensionId);
        Assert.Equal("hide", action.ActionId);
    }

    [Fact]
    public void ToAction_RejectsIncompleteExtensionActions()
    {
        Assert.Null(GestureConfigMapper.ToAction(TestData.Extension("", "hide")));
        Assert.Null(GestureConfigMapper.ToAction(TestData.Extension("   ", "hide")));
        Assert.Null(GestureConfigMapper.ToAction(TestData.Extension("test.extension", "")));
        Assert.Null(GestureConfigMapper.ToAction(TestData.Extension("test.extension", "   ")));
        Assert.Null(GestureConfigMapper.ToAction(new GestureActionConfig
        {
            Type = GestureConfigContract.ActionTypes.Extension
        }));
    }

    [Fact]
    public void ToRules_UsesExtensionSummaryAsTheDefaultActionName()
    {
        var config = TestData.Config(TestData.Rule(
            ["Left"],
            TestData.Extension("test.extension", "hide")));

        var rule = Assert.Single(GestureConfigMapper.ToRules(config));

        Assert.Equal("扩展: test.extension/hide", rule.ActionName);
        Assert.IsType<ExtensionAction>(rule.Action);
    }

    [Fact]
    public void FromRules_WritesExtensionActionFields()
    {
        var rule = new GestureRule(
            [GestureDirection.Down],
            GestureConfigContract.Scopes.Global,
            "隐藏任务栏",
            new ExtensionAction("test.extension", "hide"));

        var config = GestureConfigMapper.FromRules([rule]);

        var action = Assert.Single(config.Rules).Action;
        Assert.Equal(GestureConfigContract.ActionTypes.Extension, action.Type);
        Assert.Equal("test.extension", action.ExtensionId);
        Assert.Equal("hide", action.ExtensionActionId);

        var mapped = Assert.IsType<ExtensionAction>(GestureConfigMapper.ToAction(action));
        Assert.Equal("test.extension", mapped.ExtensionId);
        Assert.Equal("hide", mapped.ActionId);
    }

    [Fact]
    public void ToRules_MapsModifierButtonsAndRemovesTheTrigger()
    {
        var config = TestData.Config(TestData.Rule(
            ["Up"],
            TestData.Hotkey("Control", "C"),
            mouseButton: GestureConfigContract.MouseButtons.Middle,
            modifierButtons: ["right", "left", "middle", "left", "unknown"]));

        var rule = Assert.Single(GestureConfigMapper.ToRules(config));

        Assert.Equal(GestureMouseButton.Middle, rule.MouseButton);
        Assert.Equal(GestureModifierButtons.Left | GestureModifierButtons.Right, rule.ModifierButtons);
    }

    [Fact]
    public void FromRules_WritesModifierButtonsInFixedOrder()
    {
        var rule = new GestureRule(
            [GestureDirection.Up],
            "global",
            "Test",
            new HotkeyAction([Keys.Control, Keys.C]))
        {
            ModifierButtons = GestureModifierButtons.Middle | GestureModifierButtons.Left
        };

        var config = GestureConfigMapper.FromRules([rule]);

        Assert.Equal(["left", "middle"], config.Rules[0].ModifierButtons);
    }

    [Fact]
    public void ToRules_FallsBackToRightForLeftOrUnknownTriggerButtons()
    {
        var config = TestData.Config(TestData.Rule(
            ["Up"],
            TestData.Hotkey("Escape"),
            mouseButton: GestureConfigContract.MouseButtons.Left));

        var rule = Assert.Single(GestureConfigMapper.ToRules(config));

        Assert.Equal(GestureMouseButton.Right, rule.MouseButton);
    }

    [Fact]
    public void FromRules_PreservesScopeButtonAndHotkey()
    {
        var rule = new GestureRule(
            [GestureDirection.Down, GestureDirection.Right],
            "category:工具",
            "关闭窗口",
            new HotkeyAction([Keys.Alt, Keys.F4]),
            GestureMouseButton.Middle);

        var config = GestureConfigMapper.FromRules([rule]);

        Assert.Equal(GestureConfigContract.Schema.CurrentVersion, config.SchemaVersion);
        var mapped = Assert.Single(config.Rules);
        Assert.Equal("category:工具", mapped.Scope);
        Assert.Equal(GestureConfigContract.MouseButtons.Middle, mapped.MouseButton);
        Assert.Equal(GestureConfigContract.ActionTypes.Hotkey, mapped.Action.Type);
        Assert.Equal(2, mapped.Action.Keys.Count);
        Assert.Equal("Alt", mapped.Action.Keys[0]);
        Assert.Equal("F4", mapped.Action.Keys[1]);
    }

    [Fact]
    public void FromRules_NormalizesVolumeAmountAndOperationNames()
    {
        var rule = new GestureRule(
            [GestureDirection.Up],
            GestureConfigContract.Scopes.Global,
            "音量",
            new VolumeControlAction(VolumeControlOperation.Mute, 0));

        var config = GestureConfigMapper.FromRules([rule]);

        var action = Assert.Single(config.Rules).Action;
        Assert.Equal(GestureConfigContract.ActionTypes.Volume, action.Type);
        Assert.Equal(GestureConfigContract.Operations.Mute, action.Operation);
        Assert.Equal(5, action.Amount);
    }

    [Fact]
    public void ToRules_MapsWheelModifierOnTopOfTheDirectionPattern()
    {
        var config = TestData.Config(TestData.Rule(
            ["Up", "Right"],
            TestData.Hotkey("Control", "Tab"),
            scope: "app:chrome",
            mouseButton: GestureConfigContract.MouseButtons.Middle,
            wheelModifier: "DOWN",
            executeOnWheel: true));

        var rule = Assert.Single(GestureConfigMapper.ToRules(config));

        Assert.Equal([GestureDirection.Up, GestureDirection.Right], rule.Pattern);
        Assert.Equal(GestureWheelDirection.Down, rule.WheelModifier);
        Assert.True(rule.ExecuteOnWheel);
        Assert.Equal(GestureMouseButton.Middle, rule.MouseButton);
        Assert.Equal("app:chrome", rule.Scope);
    }

    [Fact]
    public void ToRules_AllowsHoldAndScrollRulesWithoutADirectionPattern()
    {
        var config = TestData.Config(TestData.Rule(
            [],
            TestData.Volume(GestureConfigContract.Operations.Increase),
            wheelModifier: "up",
            executeOnWheel: true));

        var rule = Assert.Single(GestureConfigMapper.ToRules(config));

        Assert.Empty(rule.Pattern);
        Assert.Equal(GestureWheelDirection.Up, rule.WheelModifier);
        Assert.True(rule.ExecuteOnWheel);
    }

    [Fact]
    public void FromRules_WritesWheelModifierAndExecuteModeOnlyForWheelRules()
    {
        var repeat = new GestureRule([GestureDirection.Up], "global", "音量+", new VolumeControlAction(VolumeControlOperation.Increase, 5))
        {
            WheelModifier = GestureWheelDirection.Up,
            ExecuteOnWheel = true
        };
        var once = new GestureRule([], "global", "静音", new VolumeControlAction(VolumeControlOperation.Mute, 5))
        {
            WheelModifier = GestureWheelDirection.Down,
            ExecuteOnWheel = false
        };
        var direction = new GestureRule(
            [GestureDirection.Down],
            "global",
            "最小化",
            new WindowControlAction(WindowControlOperation.Minimize));

        var config = GestureConfigMapper.FromRules([repeat, once, direction]);

        Assert.Equal(GestureConfigContract.WheelDirections.Up, config.Rules[0].WheelModifier);
        Assert.True(config.Rules[0].ExecuteOnWheel);
        Assert.Equal(["Up"], config.Rules[0].Pattern);
        Assert.Equal(GestureConfigContract.WheelDirections.Down, config.Rules[1].WheelModifier);
        Assert.False(config.Rules[1].ExecuteOnWheel);
        Assert.Empty(config.Rules[1].Pattern);
        Assert.Equal("", config.Rules[2].WheelModifier);
        Assert.False(config.Rules[2].ExecuteOnWheel);
        Assert.Single(config.Rules[2].Pattern);
    }
}
