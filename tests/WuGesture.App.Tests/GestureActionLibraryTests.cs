using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureActionLibraryTests
{
    [Fact]
    public void Normalize_PromotesInlineActionsAndKeepsBindingNames()
    {
        var config = new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig
                {
                    Scope = GestureConfigContract.Scopes.Global,
                    Pattern = ["Left"],
                    ActionName = "返回",
                    Action = new GestureActionConfig
                    {
                        Type = GestureConfigContract.ActionTypes.Hotkey,
                        Keys = ["Alt", "Left"]
                    }
                },
                new GestureRuleConfig
                {
                    Scope = GestureConfigContract.Scopes.Global,
                    Pattern = ["Right"],
                    ActionName = "前进",
                    Action = new GestureActionConfig
                    {
                        Type = GestureConfigContract.ActionTypes.Hotkey,
                        Keys = ["Alt", "Right"]
                    }
                }
            ]
        };

        var normalized = GestureConfigNormalizer.Normalize(config);

        Assert.Equal(2, normalized.Actions.Count);
        Assert.All(normalized.Rules, rule => Assert.StartsWith(GestureActionLibrary.IdPrefix, rule.ActionId));
        Assert.Equal("返回", normalized.Rules[0].ActionName);
        Assert.Equal("返回", normalized.Actions.Single(action => action.Id == normalized.Rules[0].ActionId).Name);
        Assert.Equal(["Alt", "Left"], normalized.Rules[0].Action.Keys);
    }

    [Fact]
    public void Normalize_ReusesOneEntryForEqualCommandsAndNames()
    {
        var rule = new GestureRuleConfig
        {
            Scope = GestureConfigContract.Scopes.Global,
            Pattern = ["Left"],
            ActionName = "返回",
            Action = new GestureActionConfig
            {
                Type = GestureConfigContract.ActionTypes.Hotkey,
                Keys = ["Alt", "Left"]
            }
        };

        var normalized = GestureConfigNormalizer.Normalize(new GestureConfig
        {
            Rules = [rule, CloneRule(rule)]
        });

        Assert.Single(normalized.Actions);
        Assert.Equal(normalized.Rules[0].ActionId, normalized.Rules[1].ActionId);
    }

    [Fact]
    public void Normalize_KeepsDifferentNamesAsSeparateEntries()
    {
        var rule = new GestureRuleConfig
        {
            Scope = GestureConfigContract.Scopes.Global,
            Pattern = ["Left"],
            ActionName = "返回",
            Action = new GestureActionConfig
            {
                Type = GestureConfigContract.ActionTypes.Hotkey,
                Keys = ["Alt", "Left"]
            }
        };
        var renamed = CloneRule(rule);
        renamed.ActionName = "后退";

        var normalized = GestureConfigNormalizer.Normalize(new GestureConfig
        {
            Rules = [rule, renamed]
        });

        Assert.Equal(2, normalized.Actions.Count);
        Assert.NotEqual(normalized.Rules[0].ActionId, normalized.Rules[1].ActionId);
    }

    [Fact]
    public void Normalize_ResolvesTheLibraryEntryIntoTheInlineMirror()
    {
        var normalized = GestureConfigNormalizer.Normalize(new GestureConfig
        {
            Actions =
            [
                new GestureActionDefinition
                {
                    Id = "act_library",
                    Name = "任务视图",
                    Type = GestureConfigContract.ActionTypes.Hotkey,
                    Keys = ["Win", "Tab"]
                }
            ],
            Rules =
            [
                new GestureRuleConfig
                {
                    Scope = GestureConfigContract.Scopes.Global,
                    Pattern = ["Left"],
                    ActionName = "切换任务",
                    ActionId = "act_library"
                }
            ]
        });

        var library = Assert.Single(normalized.Actions);
        Assert.Equal("act_library", library.Id);
        Assert.Equal(["Win", "Tab"], normalized.Rules[0].Action.Keys);
        Assert.Equal("act_library", normalized.Rules[0].ActionId);
    }

    [Fact]
    public void Normalize_RepairsABrokenReferenceFromTheInlineAction()
    {
        var normalized = GestureConfigNormalizer.Normalize(new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig
                {
                    Scope = GestureConfigContract.Scopes.Global,
                    Pattern = ["Left"],
                    ActionName = "返回",
                    ActionId = "act_missing",
                    Action = new GestureActionConfig
                    {
                        Type = GestureConfigContract.ActionTypes.Hotkey,
                        Keys = ["Alt", "Left"]
                    }
                }
            ]
        });

        Assert.Single(normalized.Actions);
        Assert.NotEqual("act_missing", normalized.Rules[0].ActionId);
        Assert.Equal(normalized.Actions[0].Id, normalized.Rules[0].ActionId);
        Assert.Equal(["Alt", "Left"], normalized.Rules[0].Action.Keys);
    }

    [Fact]
    public void Normalize_DoesNotCreateEntriesForEmptyHotkeyBindings()
    {
        var normalized = GestureConfigNormalizer.Normalize(new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig
                {
                    Scope = GestureConfigContract.Scopes.Global,
                    Pattern = ["Left"],
                    ActionName = "未设置"
                }
            ]
        });

        Assert.Empty(normalized.Actions);
        Assert.Equal("", normalized.Rules[0].ActionId);
    }

    [Fact]
    public void Normalize_IsIdempotent()
    {
        var config = new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig
                {
                    Scope = GestureConfigContract.Scopes.Global,
                    Pattern = ["Left"],
                    ActionName = "返回",
                    Action = new GestureActionConfig
                    {
                        Type = GestureConfigContract.ActionTypes.Hotkey,
                        Keys = ["Alt", "Left"]
                    }
                }
            ]
        };

        var first = GestureConfigNormalizer.Normalize(config);
        var firstId = first.Rules[0].ActionId;
        var second = GestureConfigNormalizer.Normalize(first);

        Assert.Single(second.Actions);
        Assert.Equal(firstId, second.Rules[0].ActionId);
        Assert.Equal(first.Actions[0].Id, second.Actions[0].Id);
    }

    [Fact]
    public void Normalize_KeepsEdgeActionDisplayNames()
    {
        var normalized = GestureConfigNormalizer.Normalize(new GestureConfig
        {
            EdgeActions =
            [
                new EdgeActionConfig
                {
                    TriggerType = GestureConfigContract.EdgeTriggerTypes.Corner,
                    Location = GestureConfigContract.EdgeLocations.TopLeft,
                    ActionName = "",
                    Action = new GestureActionConfig
                    {
                        Type = GestureConfigContract.ActionTypes.Hotkey,
                        Keys = ["Win", "Tab"]
                    }
                }
            ]
        });

        var edge = Assert.Single(normalized.EdgeActions);
        Assert.StartsWith(GestureActionLibrary.IdPrefix, edge.ActionId);
        Assert.Equal("", edge.ActionName);
        Assert.Equal(["Win", "Tab"], edge.Action.Keys);
    }

    private static GestureRuleConfig CloneRule(GestureRuleConfig source)
    {
        return new GestureRuleConfig
        {
            Scope = source.Scope,
            MouseButton = source.MouseButton,
            ModifierButtons = [.. source.ModifierButtons],
            Pattern = [.. source.Pattern],
            WheelModifier = source.WheelModifier,
            ExecuteOnWheel = source.ExecuteOnWheel,
            ActionName = source.ActionName,
            ActionId = source.ActionId,
            Action = new GestureActionConfig
            {
                Type = source.Action.Type,
                Keys = [.. source.Action.Keys],
                Operation = source.Action.Operation,
                Amount = source.Action.Amount,
                Path = source.Action.Path,
                Arguments = [.. source.Action.Arguments]
            }
        };
    }
}
