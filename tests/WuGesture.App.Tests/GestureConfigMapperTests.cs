using System.Windows.Forms;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureConfigMapperTests
{
    [Fact]
    public void ToRules_DropsRulesWithoutPatternOrWithInvalidValues()
    {
        var config = new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig { Pattern = [] },
                new GestureRuleConfig { Pattern = ["Down", "Sideways"] },
                new GestureRuleConfig
                {
                    Pattern = ["Down"],
                    Action = new GestureActionConfig { Type = GestureConfigContract.ActionTypes.Window, Operation = "explode" }
                },
                new GestureRuleConfig
                {
                    Pattern = ["Down"],
                    Action = new GestureActionConfig
                    {
                        Type = GestureConfigContract.ActionTypes.Hotkey,
                        Keys = ["Control", "W"]
                    }
                }
            ]
        };

        var rules = GestureConfigMapper.ToRules(config);

        var rule = Assert.Single(rules);
        var direction = Assert.Single(rule.Pattern);
        Assert.Equal(GestureDirection.Down, direction);
        Assert.IsType<HotkeyAction>(rule.Action);
    }

    [Fact]
    public void ToRules_UsesTheKeyListAsTheDefaultActionName()
    {
        var config = new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig
                {
                    Pattern = ["Left"],
                    Action = new GestureActionConfig
                    {
                        Type = GestureConfigContract.ActionTypes.Hotkey,
                        Keys = ["Alt", "Left"]
                    }
                }
            ]
        };

        var rule = Assert.Single(GestureConfigMapper.ToRules(config));

        Assert.Equal("Alt + Left", rule.ActionName);
        Assert.Equal(GestureConfigContract.Scopes.Global, rule.Scope);
        Assert.Equal(GestureMouseButton.Right, rule.MouseButton);
    }

    [Fact]
    public void ToRules_TrimsProgramPathAndArguments()
    {
        var config = new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig
                {
                    Pattern = ["Up"],
                    MouseButton = GestureConfigContract.MouseButtons.Middle,
                    Action = new GestureActionConfig
                    {
                        Type = GestureConfigContract.ActionTypes.Program,
                        Path = @" C:\Tools\a.exe ",
                        Arguments = [" --x ", "", "   "]
                    }
                }
            ]
        };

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
        var config = new GestureActionConfig
        {
            Type = GestureConfigContract.ActionTypes.Volume,
            Operation = GestureConfigContract.Operations.Increase,
            Amount = amount
        };

        var action = Assert.IsType<VolumeControlAction>(GestureConfigMapper.ToAction(config));

        Assert.Equal(VolumeControlOperation.Increase, action.Operation);
        Assert.Equal(expected, action.Amount);
    }

    [Fact]
    public void ToAction_RejectsIncompleteActions()
    {
        Assert.Null(GestureConfigMapper.ToAction(new GestureActionConfig
        {
            Type = GestureConfigContract.ActionTypes.Hotkey,
            Keys = []
        }));
        Assert.Null(GestureConfigMapper.ToAction(new GestureActionConfig
        {
            Type = GestureConfigContract.ActionTypes.Program,
            Path = "  "
        }));
        Assert.Null(GestureConfigMapper.ToAction(new GestureActionConfig
        {
            Type = GestureConfigContract.ActionTypes.Window,
            Operation = "explode"
        }));
        Assert.Null(GestureConfigMapper.ToAction(new GestureActionConfig
        {
            Type = "nonsense"
        }));
    }

    [Fact]
    public void ToRules_MapsModifierButtonsAndRemovesTheTrigger()
    {
        var config = new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig
                {
                    MouseButton = GestureConfigContract.MouseButtons.Middle,
                    ModifierButtons = ["right", "left", "middle", "left", "unknown"],
                    Pattern = ["Up"],
                    Action = new GestureActionConfig
                    {
                        Type = GestureConfigContract.ActionTypes.Hotkey,
                        Keys = ["Control", "C"]
                    }
                }
            ]
        };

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
        var config = new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig
                {
                    MouseButton = GestureConfigContract.MouseButtons.Left,
                    Pattern = ["Up"],
                    Action = new GestureActionConfig
                    {
                        Type = GestureConfigContract.ActionTypes.Hotkey,
                        Keys = ["Escape"]
                    }
                }
            ]
        };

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
        var config = new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig
                {
                    Scope = "app:chrome",
                    MouseButton = GestureConfigContract.MouseButtons.Middle,
                    Pattern = ["Up", "Right"],
                    WheelModifier = "DOWN",
                    ExecuteOnWheel = true,
                    Action = new GestureActionConfig
                    {
                        Type = GestureConfigContract.ActionTypes.Hotkey,
                        Keys = ["Control", "Tab"]
                    }
                }
            ]
        };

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
        var config = new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig
                {
                    Pattern = [],
                    WheelModifier = "up",
                    ExecuteOnWheel = true,
                    Action = new GestureActionConfig
                    {
                        Type = GestureConfigContract.ActionTypes.Volume,
                        Operation = GestureConfigContract.Operations.Increase
                    }
                }
            ]
        };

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
