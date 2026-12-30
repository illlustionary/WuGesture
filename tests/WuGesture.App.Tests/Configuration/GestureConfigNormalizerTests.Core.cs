using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class GestureConfigNormalizerTests
{
    [Fact]
    public void Normalize_FillsMissingSections()
    {
        var config = GestureConfigNormalizer.Normalize(null);

        Assert.NotNull(config.Rules);
        Assert.NotNull(config.Applications);
        Assert.NotNull(config.Categories);
        Assert.NotNull(config.EdgeActions);
        Assert.NotNull(config.UiSettings);
        Assert.NotNull(config.UiSettings.LevelOsd);
        Assert.NotNull(config.UiSettings.AppBehavior);
        Assert.NotNull(config.UiSettings.Appearance);
        Assert.Equal(GestureConfigContract.AppearanceThemes.System, config.UiSettings.Appearance.Theme);
        Assert.Equal(
            GestureConfigContract.AppearanceUiStyles.Default,
            config.UiSettings.Appearance.UiStyle);
        Assert.Equal(
            GestureConfigContract.IconVariants.Default,
            config.UiSettings.Appearance.IconVariant);

        // 只缺外观段的配置应得到同样的回退值。
        var partial = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance = null!));
        Assert.Equal(GestureConfigContract.AppearanceThemes.System, partial.UiSettings.Appearance.Theme);
        Assert.Equal(
            GestureConfigContract.AppearanceUiStyles.Default,
            partial.UiSettings.Appearance.UiStyle);
        Assert.Equal(
            GestureConfigContract.IconVariants.Default,
            partial.UiSettings.Appearance.IconVariant);
    }

    [Fact]
    public void Normalize_TrimsRuleArgumentsAndDropsEmptyOnes()
    {
        var config = TestData.Config(
            TestData.Rule([], TestData.Program(@"  C:\Tools\a.exe ", " --flag ", "", "   ")));

        GestureConfigNormalizer.Normalize(config);

        var action = config.Rules[0].Action;
        Assert.Equal(@"C:\Tools\a.exe", action.Path);
        var argument = Assert.Single(action.Arguments);
        Assert.Equal("--flag", argument);
    }

    [Fact]
    public void Normalize_KeepsPatternAndNormalizesWheelModifier()
    {
        var config = TestData.Config(
            TestData.Rule(["Up"], wheelModifier: " DOWN ", executeOnWheel: true),
            TestData.Rule(["Left"], wheelModifier: "sideways", executeOnWheel: true),
            new GestureRuleConfig { Pattern = null!, ExecuteOnWheel = true });

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(GestureConfigContract.WheelDirections.Down, config.Rules[0].WheelModifier);
        Assert.Equal(["Up"], config.Rules[0].Pattern);
        Assert.True(config.Rules[0].ExecuteOnWheel);
        Assert.Equal("", config.Rules[1].WheelModifier);
        Assert.Equal(["Left"], config.Rules[1].Pattern);
        Assert.False(config.Rules[1].ExecuteOnWheel);
        Assert.Empty(config.Rules[2].Pattern);
        Assert.False(config.Rules[2].ExecuteOnWheel);
    }

    [Fact]
    public void Normalize_NormalizesTriggerAndModifierButtons()
    {
        var config = TestData.Config(
            TestData.Rule(
                ["Up"],
                mouseButton: " LEFT ",
                modifierButtons: ["middle", "left", "right", "middle", "unknown", " left "]),
            TestData.Rule(
                ["Down"],
                mouseButton: "middle",
                modifierButtons: ["middle", "right", "LEFT"]));

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(GestureConfigContract.MouseButtons.Right, config.Rules[0].MouseButton);
        Assert.Equal(["left", "middle"], config.Rules[0].ModifierButtons);
        Assert.Equal(GestureConfigContract.MouseButtons.Middle, config.Rules[1].MouseButton);
        Assert.Equal(["left", "right"], config.Rules[1].ModifierButtons);
    }

    [Fact]
    public void Normalize_KeepsLegacyMultiStrokeDiagonalRules()
    {
        var config = TestData.Config(
            TestData.Rule(["UpLeft", "Down"], actionName: "旧对角线"));

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(["UpLeft", "Down"], config.Rules[0].Pattern);
    }

    [Fact]
    public void Normalize_TrimsAndDeduplicatesCategories()
    {
        var config = new GestureConfig { Categories = [" 工具 ", "", "工具", "浏览器"] };

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(2, config.Categories.Count);
        Assert.Equal("工具", config.Categories[0]);
        Assert.Equal("浏览器", config.Categories[1]);
    }

    [Fact]
    public void Normalize_DeduplicatesApplicationCategoriesIgnoringCase()
    {
        var config = new GestureConfig
        {
            Applications =
            [
                new GestureApplicationConfig { Name = "a.exe", Categories = ["Tools", " tools ", ""] }
            ]
        };

        GestureConfigNormalizer.Normalize(config);

        var category = Assert.Single(config.Applications[0].Categories);
        Assert.Equal("Tools", category);
    }

    [Fact]
    public void Normalize_CleansExcludedApplications()
    {
        var config = new GestureConfig();
        config.UiSettings.AppBehavior.ExcludedApplications =
        [
            new ExcludedApplicationConfig { Name = " notepad.exe ", Path = " ", DisplayName = " " },
            new ExcludedApplicationConfig { Name = "notepad", DisplayName = "记事本" },
            new ExcludedApplicationConfig { Name = @" C:\Tools\code.exe ", DisplayName = "Visual Studio Code" },
            new ExcludedApplicationConfig { Name = " ", Path = " " }
        ];

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(2, config.UiSettings.AppBehavior.ExcludedApplications.Count);
        var notepad = config.UiSettings.AppBehavior.ExcludedApplications[0];
        Assert.Equal("notepad", notepad.Name);
        Assert.Equal("notepad", notepad.DisplayName);
        var code = config.UiSettings.AppBehavior.ExcludedApplications[1];
        Assert.Equal("code", code.Name);
        Assert.Equal("Visual Studio Code", code.DisplayName);
    }

    [Fact]
    public void Normalize_PreservesExcludedApplicationSwitchesAndDefaultsMissingDisableGestures()
    {
        var config = new GestureConfig();
        config.UiSettings.AppBehavior.ExcludedApplications =
        [
            new ExcludedApplicationConfig { Name = "notepad" },
            new ExcludedApplicationConfig { Name = "code", DisableGestures = false, DisableEdgeActions = true },
            new ExcludedApplicationConfig { Name = "edge-only", DisableGestures = false, DisableEdgeActions = false }
        ];

        GestureConfigNormalizer.Normalize(config);

        var applications = config.UiSettings.AppBehavior.ExcludedApplications;
        Assert.Equal(3, applications.Count);
        Assert.True(applications[0].DisableGestures);
        Assert.False(applications[0].DisableEdgeActions);
        Assert.False(applications[1].DisableGestures);
        Assert.True(applications[1].DisableEdgeActions);
        Assert.False(applications[2].DisableGestures);
        Assert.False(applications[2].DisableEdgeActions);
    }

    [Fact]
    public void Normalize_FillsMissingExtensionSettingsAndNormalizesDisabledIds()
    {
        var missing = GestureConfigNormalizer.Normalize(TestData.ConfigWithUi(ui => ui.Extensions = null!));
        Assert.NotNull(missing.UiSettings.Extensions);
        Assert.Empty(missing.UiSettings.Extensions.Disabled);
        Assert.False(missing.UiSettings.Extensions.HideTaskbarOnLaunch);

        var config = new GestureConfig();
        config.UiSettings.Extensions.Disabled = [" Test.Ext ", "", "   ", "test.ext", "other.ext", "OTHER.EXT"];
        config.UiSettings.Extensions.HideTaskbarOnLaunch = true;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(["Test.Ext", "other.ext"], config.UiSettings.Extensions.Disabled);
        Assert.True(config.UiSettings.Extensions.HideTaskbarOnLaunch);
    }

    [Fact]
    public void Normalize_KeepsIncompleteExtensionConfigInsteadOfDroppingIt()
    {
        var config = TestData.Config(TestData.Rule(
            ["Up"],
            TestData.Extension(" test.extension ", " "),
            actionName: "待补充"));

        var normalized = GestureConfigNormalizer.Normalize(config);

        var definition = Assert.Single(normalized.Actions);
        Assert.Equal(GestureConfigContract.ActionTypes.Extension, definition.Type);
        Assert.Equal("test.extension", definition.ExtensionId);
        Assert.Equal("", definition.ExtensionActionId);
        Assert.Equal(definition.Id, normalized.Rules[0].ActionId);
        var action = normalized.Rules[0].Action;
        Assert.Equal("test.extension", action.ExtensionId);
        Assert.Equal("", action.ExtensionActionId);
        Assert.Null(GestureConfigMapper.ToAction(action));
    }

    [Fact]
    public void Normalize_TrimsWebDavSettingsButKeepsThePassword()
    {
        var config = new GestureConfig();
        config.UiSettings.WebDav.Address = "  https://dav.example.com ";
        config.UiSettings.WebDav.UserName = " me ";
        config.UiSettings.WebDav.Password = " secret ";
        config.UiSettings.WebDav.RemotePath = " /backup ";

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal("https://dav.example.com", config.UiSettings.WebDav.Address);
        Assert.Equal("me", config.UiSettings.WebDav.UserName);
        Assert.Equal(" secret ", config.UiSettings.WebDav.Password);
        Assert.Equal("/backup", config.UiSettings.WebDav.RemotePath);
    }

}
