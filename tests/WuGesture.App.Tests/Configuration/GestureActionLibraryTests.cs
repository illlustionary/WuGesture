using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureActionLibraryTests
{
    [Fact]
    public void Normalize_PromotesInlineActionsAndKeepsBindingNames()
    {
        var config = TestData.Config(
            TestData.Rule(["Left"], TestData.Hotkey("Alt", "Left"), actionName: "返回"),
            TestData.Rule(["Right"], TestData.Hotkey("Alt", "Right"), actionName: "前进"));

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
        var normalized = GestureConfigNormalizer.Normalize(TestData.Config(
            TestData.Rule(["Left"], TestData.Hotkey("Alt", "Left"), actionName: "返回"),
            TestData.Rule(["Left"], TestData.Hotkey("Alt", "Left"), actionName: "返回")));

        Assert.Single(normalized.Actions);
        Assert.Equal(normalized.Rules[0].ActionId, normalized.Rules[1].ActionId);
    }

    [Fact]
    public void Normalize_KeepsDifferentNamesAsSeparateEntries()
    {
        var normalized = GestureConfigNormalizer.Normalize(TestData.Config(
            TestData.Rule(["Left"], TestData.Hotkey("Alt", "Left"), actionName: "返回"),
            TestData.Rule(["Left"], TestData.Hotkey("Alt", "Left"), actionName: "后退")));

        Assert.Equal(2, normalized.Actions.Count);
        Assert.NotEqual(normalized.Rules[0].ActionId, normalized.Rules[1].ActionId);
    }

    [Fact]
    public void Normalize_ResolvesTheLibraryEntryIntoTheInlineMirror()
    {
        var config = TestData.Config(TestData.Rule(["Left"], actionName: "切换任务", actionId: "act_library"));
        config.Actions.Add(new GestureActionDefinition
        {
            Id = "act_library",
            Name = "任务视图",
            Type = GestureConfigContract.ActionTypes.Hotkey,
            Keys = ["Win", "Tab"]
        });

        var normalized = GestureConfigNormalizer.Normalize(config);

        var library = Assert.Single(normalized.Actions);
        Assert.Equal("act_library", library.Id);
        Assert.Equal(["Win", "Tab"], normalized.Rules[0].Action.Keys);
        Assert.Equal("act_library", normalized.Rules[0].ActionId);
    }

    [Fact]
    public void Normalize_RepairsABrokenReferenceFromTheInlineAction()
    {
        var normalized = GestureConfigNormalizer.Normalize(TestData.Config(
            TestData.Rule(
                ["Left"],
                TestData.Hotkey("Alt", "Left"),
                actionName: "返回",
                actionId: "act_missing")));

        Assert.Single(normalized.Actions);
        Assert.NotEqual("act_missing", normalized.Rules[0].ActionId);
        Assert.Equal(normalized.Actions[0].Id, normalized.Rules[0].ActionId);
        Assert.Equal(["Alt", "Left"], normalized.Rules[0].Action.Keys);
    }

    [Fact]
    public void Normalize_DoesNotCreateEntriesForEmptyHotkeyBindings()
    {
        var normalized = GestureConfigNormalizer.Normalize(TestData.Config(
            TestData.Rule(["Left"], actionName: "未设置")));

        Assert.Empty(normalized.Actions);
        Assert.Equal("", normalized.Rules[0].ActionId);
    }

    [Fact]
    public void Normalize_IsIdempotent()
    {
        var config = TestData.Config(
            TestData.Rule(["Left"], TestData.Hotkey("Alt", "Left"), actionName: "返回"));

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
        var normalized = GestureConfigNormalizer.Normalize(TestData.ConfigWithEdgeActions(
            TestData.Edge(
                GestureConfigContract.EdgeTriggerTypes.Corner,
                GestureConfigContract.EdgeLocations.TopLeft,
                TestData.Hotkey("Win", "Tab"))));

        var edge = Assert.Single(normalized.EdgeActions);
        Assert.StartsWith(GestureActionLibrary.IdPrefix, edge.ActionId);
        Assert.Equal("", edge.ActionName);
        Assert.Equal(["Win", "Tab"], edge.Action.Keys);
    }
}
