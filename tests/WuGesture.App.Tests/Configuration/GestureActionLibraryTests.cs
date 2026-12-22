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

    [Fact]
    public void NormalizeCommand_TrimsExtensionIds()
    {
        var action = TestData.Extension("  test.extension  ", "  hide  ");

        GestureActionLibrary.NormalizeCommand(action);

        Assert.Equal("test.extension", action.ExtensionId);
        Assert.Equal("hide", action.ExtensionActionId);
    }

    [Fact]
    public void IsEmpty_TreatsExtensionIdAsConfigured()
    {
        Assert.False(GestureActionLibrary.IsEmpty(TestData.Extension("test.extension", "hide")));
        Assert.False(GestureActionLibrary.IsEmpty(TestData.Extension("test.extension", "")));
        Assert.True(GestureActionLibrary.IsEmpty(TestData.Extension("", "hide")));
        Assert.True(GestureActionLibrary.IsEmpty(new GestureActionConfig()));
        Assert.True(GestureActionLibrary.IsEmpty(null));
    }

    [Fact]
    public void Normalize_PromotesExtensionActionsAndDeduplicatesEqualCommands()
    {
        var normalized = GestureConfigNormalizer.Normalize(TestData.Config(
            TestData.Rule(["Left"], TestData.Extension("test.extension", "hide"), actionName: "隐藏任务栏"),
            TestData.Rule(["Right"], TestData.Extension(" test.extension ", " hide "), actionName: "隐藏任务栏")));

        var definition = Assert.Single(normalized.Actions);
        Assert.Equal(GestureConfigContract.ActionTypes.Extension, definition.Type);
        Assert.Equal("test.extension", definition.ExtensionId);
        Assert.Equal("hide", definition.ExtensionActionId);
        Assert.Equal(definition.Id, normalized.Rules[0].ActionId);
        Assert.Equal(definition.Id, normalized.Rules[1].ActionId);
        Assert.Equal("test.extension", normalized.Rules[1].Action.ExtensionId);
        Assert.Equal("hide", normalized.Rules[1].Action.ExtensionActionId);
    }

    [Fact]
    public void Normalize_SeparatesLibraryEntriesForDifferentExtensionActions()
    {
        var normalized = GestureConfigNormalizer.Normalize(TestData.Config(
            TestData.Rule(["Left"], TestData.Extension("test.extension", "hide"), actionName: "任务栏"),
            TestData.Rule(["Right"], TestData.Extension("test.extension", "show"), actionName: "任务栏"),
            TestData.Rule(["Up"], TestData.Extension("other.extension", "hide"), actionName: "任务栏")));

        Assert.Equal(3, normalized.Actions.Count);
        Assert.Equal(3, normalized.Rules.Select(rule => rule.ActionId).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Normalize_KeepsExtensionLibraryEntryWithoutCheckingExtensionAvailability()
    {
        var config = TestData.Config(TestData.Rule(["Left"], actionName: "隐藏任务栏", actionId: "act_extension"));
        config.Actions.Add(new GestureActionDefinition
        {
            Id = "act_extension",
            Name = "隐藏任务栏",
            Type = GestureConfigContract.ActionTypes.Extension,
            ExtensionId = "missing.extension",
            ExtensionActionId = "hide"
        });

        var normalized = GestureConfigNormalizer.Normalize(config);

        var library = Assert.Single(normalized.Actions);
        Assert.Equal("act_extension", library.Id);
        Assert.Equal("missing.extension", library.ExtensionId);
        Assert.Equal("hide", library.ExtensionActionId);
        Assert.Equal("act_extension", normalized.Rules[0].ActionId);
        Assert.Equal("missing.extension", normalized.Rules[0].Action.ExtensionId);
        Assert.Equal("hide", normalized.Rules[0].Action.ExtensionActionId);
        Assert.Equal("隐藏任务栏", normalized.Rules[0].ActionName);
    }
}
