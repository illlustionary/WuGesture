using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureConfigNormalizerTests
{
    private static readonly JsonSerializerOptions UiJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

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
    public void Normalize_ClampsOutOfRangeUiValuesToTheirBounds()
    {
        var config = new GestureConfig();
        config.UiSettings.GestureHint.DisplayDurationMs = -1;
        config.UiSettings.GestureHint.HorizontalPadding = 999;
        config.UiSettings.GestureSensitivity.Percent = 500;
        config.UiSettings.LevelOsd.Volume.CornerRadius = 500;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(0, config.UiSettings.GestureHint.DisplayDurationMs);
        Assert.Equal(64, config.UiSettings.GestureHint.HorizontalPadding);
        Assert.Equal(200, config.UiSettings.GestureSensitivity.Percent);
        Assert.Equal(210, config.UiSettings.LevelOsd.Volume.CornerRadius);
    }

    [Theory]
    [InlineData(-100, 0)]
    [InlineData(0, 0)]
    [InlineData(300, 300)]
    [InlineData(5000, 5000)]
    [InlineData(5001, 5000)]
    [InlineData(10000, 5000)]
    public void Normalize_ClampsLevelOsdDisplayDurationToZeroThroughFiveThousand(int input, int expected)
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.Volume.DisplayDurationMs = input;
        config.UiSettings.LevelOsd.Brightness.DisplayDurationMs = input;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.LevelOsd.Volume.DisplayDurationMs);
        Assert.Equal(expected, config.UiSettings.LevelOsd.Brightness.DisplayDurationMs);
    }

    [Fact]
    public void Normalize_DefaultsLevelOsdDisplayDurationToThreeHundred()
    {
        var normalized = GestureConfigNormalizer.Normalize(new GestureConfig());

        Assert.Equal(300, normalized.UiSettings.LevelOsd.Volume.DisplayDurationMs);
        Assert.Equal(300, normalized.UiSettings.LevelOsd.Brightness.DisplayDurationMs);
    }

    [Fact]
    public void Normalize_ClampsHintHeightPercentToTwoThroughTwentyFive()
    {
        var config = new GestureConfig();
        config.UiSettings.GestureHint.HeightPercent = 1;

        GestureConfigNormalizer.Normalize(config);
        Assert.Equal(2, config.UiSettings.GestureHint.HeightPercent);

        config.UiSettings.GestureHint.HeightPercent = 26;
        GestureConfigNormalizer.Normalize(config);
        Assert.Equal(25, config.UiSettings.GestureHint.HeightPercent);

        config.UiSettings.GestureHint.HeightPercent = 99;
        GestureConfigNormalizer.Normalize(config);
        Assert.Equal(25, config.UiSettings.GestureHint.HeightPercent);

        config.UiSettings.GestureHint.HeightPercent = 25;
        GestureConfigNormalizer.Normalize(config);
        Assert.Equal(25, config.UiSettings.GestureHint.HeightPercent);
    }

    [Fact]
    public void Normalize_ClampsHintHorizontalPaddingToZeroThroughSixtyFour()
    {
        var config = new GestureConfig();
        config.UiSettings.GestureHint.HorizontalPadding = -5;

        GestureConfigNormalizer.Normalize(config);
        Assert.Equal(0, config.UiSettings.GestureHint.HorizontalPadding);
    }

    [Fact]
    public void Normalize_KeepsCornerRadiusWithinHalfOfTheOsdSize()
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.Volume.Width = 120;
        config.UiSettings.LevelOsd.Volume.HeightPercent = 50;
        config.UiSettings.LevelOsd.Volume.CornerRadius = 50;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(50, config.UiSettings.LevelOsd.Volume.CornerRadius);
    }

    [Theory]
    [InlineData("#ff112233", "#112233")]
    [InlineData("#FFBDBDBD", "#BDBDBD")]
    [InlineData("#FF87CEEB", "#87CEEB")]
    public void Normalize_StripsTheOpaqueAlphaPrefixFromTrailColors(string source, string expected)
    {
        var config = new GestureConfig();
        config.UiSettings.MouseTrail.InactiveColor = $" {source} ";
        config.UiSettings.MouseTrail.ActiveColor = source;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.MouseTrail.InactiveColor);
        Assert.Equal(expected, config.UiSettings.MouseTrail.ActiveColor);
    }

    [Fact]
    public void Normalize_FallsBackToTheDefaultTrailColorWhenBlank()
    {
        var config = new GestureConfig();
        config.UiSettings.MouseTrail.ActiveColor = "  ";

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(new MouseTrailUiSettings().ActiveColor, config.UiSettings.MouseTrail.ActiveColor);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("SYSTEM")]
    public void Normalize_NormalizesInvalidAppearanceThemeToSystem(string theme)
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.Theme = theme));

        Assert.Equal(GestureConfigContract.AppearanceThemes.System, config.UiSettings.Appearance.Theme);
    }

    [Theory]
    [InlineData("fluent")]
    [InlineData(" FLUENT ")]
    public void Normalize_AcceptsFluentOverlayAppearanceTheme(string theme)
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui =>
            {
                ui.GestureHint.AppearanceTheme = theme;
                ui.LevelOsd.Volume.AppearanceTheme = theme;
            }));

        Assert.Equal(GestureConfigContract.OverlayAppearanceThemes.Fluent, config.UiSettings.GestureHint.AppearanceTheme);
        Assert.Equal(GestureConfigContract.OverlayAppearanceThemes.Fluent, config.UiSettings.LevelOsd.Volume.AppearanceTheme);
    }

    [Theory]
    [InlineData(0, 4)]
    [InlineData(20, 20)]
    [InlineData(200, 80)]
    public void Normalize_ClampsSidebarRevealDistance(int source, int expected)
    {
        var config = new GestureConfig();
        config.UiSettings.Sidebar.RevealDistance = source;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.Sidebar.RevealDistance);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(5, 5)]
    [InlineData(16, 16)]
    [InlineData(40, 16)]
    public void Normalize_ClampsEdgeClickThickness(int source, int expected)
    {
        var config = new GestureConfig();
        config.UiSettings.AppBehavior.EdgeClickThickness = source;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.AppBehavior.EdgeClickThickness);
    }

    [Fact]
    public void Normalize_FallsBackForUnknownContractValues()
    {
        var config = new GestureConfig();
        config.UiSettings.AppBehavior.CloseButtonBehavior = "unknown";
        config.UiSettings.AppBehavior.StartMode = "sometimes";
        config.UiSettings.AppBehavior.TargetWindowMode = "somewhere";
        config.UiSettings.AppBehavior.WebViewRelease = "someday";
        config.UiSettings.AppBehavior.WebViewReleaseMinutes = 5000;
        config.UiSettings.Appearance.Theme = "neon";
        config.UiSettings.Update.Source = "GitHub";

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(
            GestureConfigContract.CloseButtonBehaviors.MinimizeToTray,
            config.UiSettings.AppBehavior.CloseButtonBehavior);
        Assert.Equal(
            GestureConfigContract.AppStartModes.Normal,
            config.UiSettings.AppBehavior.StartMode);
        Assert.Equal(
            GestureConfigContract.WindowTargetModes.StartWindow,
            config.UiSettings.AppBehavior.TargetWindowMode);
        Assert.Equal(
            GestureConfigContract.WebViewReleaseModes.Immediate,
            config.UiSettings.AppBehavior.WebViewRelease);
        Assert.Equal(1440, config.UiSettings.AppBehavior.WebViewReleaseMinutes);
        Assert.Equal(GestureConfigContract.AppearanceThemes.System, config.UiSettings.Appearance.Theme);
        Assert.Equal(GestureConfigContract.UpdateSources.GitHub, config.UiSettings.Update.Source);
    }

    [Theory]
    [InlineData(GestureConfigContract.WebViewReleaseModes.FiveMinutes, 5)]
    [InlineData(GestureConfigContract.WebViewReleaseModes.TenMinutes, 10)]
    [InlineData(GestureConfigContract.WebViewReleaseModes.ThirtyMinutes, 30)]
    [InlineData(GestureConfigContract.WebViewReleaseModes.Custom, 90)]
    [InlineData(GestureConfigContract.WebViewReleaseModes.Never, 1)]
    public void Normalize_KeepsKnownWebViewReleaseModes(string mode, int minutes)
    {
        var config = new GestureConfig();
        config.UiSettings.AppBehavior.WebViewRelease = mode;
        config.UiSettings.AppBehavior.WebViewReleaseMinutes = minutes;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(mode, config.UiSettings.AppBehavior.WebViewRelease);
        Assert.Equal(minutes, config.UiSettings.AppBehavior.WebViewReleaseMinutes);
    }

    [Fact]
    public void Normalize_FallsBackForUnknownAppearanceColorSettings()
    {
        var config = new GestureConfig();
        config.UiSettings.Appearance.ColorSource = "wallpaper";
        config.UiSettings.Appearance.SeedColor = "#12345";
        config.UiSettings.Appearance.SchemeVariant = "rainbow";

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(
            GestureConfigContract.AppearanceColorSources.Preset,
            config.UiSettings.Appearance.ColorSource);
        Assert.Equal("#529EF1", config.UiSettings.Appearance.SeedColor);
        Assert.Equal(
            GestureConfigContract.AppearanceSchemeVariants.TonalSpot,
            config.UiSettings.Appearance.SchemeVariant);
    }

    [Fact]
    public void Normalize_FallsBackToDefaultUiStyleWhenMissingOrNull()
    {
        var config = new GestureConfig();

        GestureConfigNormalizer.Normalize(config);
        Assert.Equal(GestureConfigContract.AppearanceUiStyles.Default, config.UiSettings.Appearance.UiStyle);

        var withNull = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.UiStyle = null!));
        Assert.Equal(GestureConfigContract.AppearanceUiStyles.Default, withNull.UiSettings.Appearance.UiStyle);
    }

    [Theory]
    [InlineData("default", "default")]
    [InlineData(" DEFAULT ", "default")]
    [InlineData("line", "line")]
    [InlineData(" FILLED ", "filled")]
    [InlineData("Auto", "auto")]
    public void Normalize_AcceptsValidAppearanceIconVariants(string source, string expected)
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.IconVariant = source));

        Assert.Equal(expected, config.UiSettings.Appearance.IconVariant);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("outline")]
    [InlineData("filled-icon")]
    [InlineData("线条")]
    public void Normalize_FallsBackToDefaultForInvalidAppearanceIconVariant(string source)
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.IconVariant = source));

        Assert.Equal(GestureConfigContract.IconVariants.Default, config.UiSettings.Appearance.IconVariant);
    }

    [Fact]
    public void Normalize_FallsBackToDefaultWhenAppearanceIconVariantIsNull()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.IconVariant = null!));

        Assert.Equal(GestureConfigContract.IconVariants.Default, config.UiSettings.Appearance.IconVariant);
    }

    [Theory]
    [InlineData("fluent", "fluent")]
    [InlineData("  Expressive-2  ", "expressive-2")]
    [InlineData("my-style-2", "my-style-2")]
    public void Normalize_PreservesWellFormedUiStyleIds(string source, string expected)
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.UiStyle = source));

        Assert.Equal(expected, config.UiSettings.Appearance.UiStyle);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad style")]
    [InlineData("bad_style")]
    [InlineData("bad/style")]
    [InlineData("风格")]
    public void Normalize_FallsBackForMalformedUiStyleIds(string source)
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.UiStyle = source));

        Assert.Equal(GestureConfigContract.AppearanceUiStyles.Default, config.UiSettings.Appearance.UiStyle);
    }

    [Fact]
    public void Normalize_FallsBackForOverlongUiStyleId()
    {
        var config = GestureConfigNormalizer.Normalize(
            TestData.ConfigWithUi(ui => ui.Appearance.UiStyle = new string('a', 33)));

        Assert.Equal(GestureConfigContract.AppearanceUiStyles.Default, config.UiSettings.Appearance.UiStyle);
    }

    [Theory]
    [InlineData("#529ef1", "#529EF1")]
    [InlineData("5af", "#55AAFF")]
    [InlineData(" #009688 ", "#009688")]
    [InlineData("#GGGGGG", "#529EF1")]
    public void Normalize_ValidatesSeedColor(string source, string expected)
    {
        var config = new GestureConfig();
        config.UiSettings.Appearance.SeedColor = source;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.Appearance.SeedColor);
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

        var config = new GestureConfig();
        config.UiSettings.Extensions.Disabled = [" Test.Ext ", "", "   ", "test.ext", "other.ext", "OTHER.EXT"];

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(["Test.Ext", "other.ext"], config.UiSettings.Extensions.Disabled);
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

    [Fact]
    public void Normalize_ClampsMouseTrailAndGestureHintNumbersToEditorLimits()
    {
        var config = new GestureConfig();
        config.UiSettings.MouseTrail.InactiveThickness = 120f;
        config.UiSettings.MouseTrail.ActiveThickness = -4f;
        config.UiSettings.MouseTrail.InactiveOpacity = 220;
        config.UiSettings.MouseTrail.ActiveOpacity = -10;
        config.UiSettings.GestureHint.FontFamily = "  ";
        config.UiSettings.GestureHint.FontSize = 400f;
        config.UiSettings.GestureHint.CornerRadius = -30f;
        config.UiSettings.GestureHint.BackgroundOpacity = 400;

        GestureConfigNormalizer.Normalize(config);

        var mouseTrail = config.UiSettings.MouseTrail;
        Assert.Equal(20f, mouseTrail.InactiveThickness);
        Assert.Equal(1f, mouseTrail.ActiveThickness);
        Assert.Equal(100, mouseTrail.InactiveOpacity);
        Assert.Equal(0, mouseTrail.ActiveOpacity);

        var gestureHint = config.UiSettings.GestureHint;
        Assert.Equal(new GestureHintUiSettings().FontFamily, gestureHint.FontFamily);
        Assert.Equal(48f, gestureHint.FontSize);
        // 旧语义：CornerRadius <= 0 视为跟随预设并回退默认 16。
        Assert.True(gestureHint.CornerRadiusFollowPreset);
        Assert.Equal(16f, gestureHint.CornerRadius);
        Assert.Equal(100, gestureHint.BackgroundOpacity);
    }

    [Fact]
    public void Normalize_NormalizesGestureHintCornerRadiusFollowPreset()
    {
        var defaults = DefaultGestureConfig.Create().UiSettings.GestureHint;
        Assert.True(defaults.CornerRadiusFollowPreset);
        Assert.Equal(16f, defaults.CornerRadius);

        // 旧配置显式 0 哨兵：跟随预设，圆角回退默认 16。
        var legacyFollow = new GestureConfig();
        legacyFollow.UiSettings.GestureHint.CornerRadiusFollowPreset = null;
        legacyFollow.UiSettings.GestureHint.CornerRadius = 0f;
        GestureConfigNormalizer.Normalize(legacyFollow);
        Assert.True(legacyFollow.UiSettings.GestureHint.CornerRadiusFollowPreset);
        Assert.Equal(16f, legacyFollow.UiSettings.GestureHint.CornerRadius);

        // 旧配置自定义正值：不跟随预设，保留数值。
        var legacyCustom = new GestureConfig();
        legacyCustom.UiSettings.GestureHint.CornerRadiusFollowPreset = null;
        legacyCustom.UiSettings.GestureHint.CornerRadius = 44f;
        GestureConfigNormalizer.Normalize(legacyCustom);
        Assert.False(legacyCustom.UiSettings.GestureHint.CornerRadiusFollowPreset);
        Assert.Equal(44f, legacyCustom.UiSettings.GestureHint.CornerRadius);

        // 明确跟随预设时保留数值，圆角为 0 时回退默认 16。
        var explicitFollow = new GestureConfig();
        explicitFollow.UiSettings.GestureHint.CornerRadiusFollowPreset = true;
        explicitFollow.UiSettings.GestureHint.CornerRadius = 0f;
        GestureConfigNormalizer.Normalize(explicitFollow);
        Assert.True(explicitFollow.UiSettings.GestureHint.CornerRadiusFollowPreset);
        Assert.Equal(16f, explicitFollow.UiSettings.GestureHint.CornerRadius);

        // 明确不跟随预设时允许 0（直角）并夹紧到 0–80。
        var explicitCustom = new GestureConfig();
        explicitCustom.UiSettings.GestureHint.CornerRadiusFollowPreset = false;
        explicitCustom.UiSettings.GestureHint.CornerRadius = 0f;
        GestureConfigNormalizer.Normalize(explicitCustom);
        Assert.False(explicitCustom.UiSettings.GestureHint.CornerRadiusFollowPreset);
        Assert.Equal(0f, explicitCustom.UiSettings.GestureHint.CornerRadius);

        explicitCustom.UiSettings.GestureHint.CornerRadius = 200f;
        GestureConfigNormalizer.Normalize(explicitCustom);
        Assert.Equal(80f, explicitCustom.UiSettings.GestureHint.CornerRadius);
    }

    [Fact]
    public void Normalize_NormalizesLevelOsdCornerRadiusFollowPreset()
    {
        var defaults = DefaultGestureConfig.Create().UiSettings.LevelOsd;
        Assert.True(defaults.Volume.CornerRadiusFollowPreset);
        Assert.True(defaults.Brightness.CornerRadiusFollowPreset);
        Assert.Equal(20, defaults.Volume.CornerRadius);
        Assert.Equal(20, defaults.Brightness.CornerRadius);

        // 旧配置显式 0 哨兵：跟随预设，圆角回退默认 20。
        var legacyFollow = new GestureConfig();
        legacyFollow.UiSettings.LevelOsd.Volume.CornerRadiusFollowPreset = null;
        legacyFollow.UiSettings.LevelOsd.Volume.CornerRadius = 0;
        GestureConfigNormalizer.Normalize(legacyFollow);
        Assert.True(legacyFollow.UiSettings.LevelOsd.Volume.CornerRadiusFollowPreset);
        Assert.Equal(20, legacyFollow.UiSettings.LevelOsd.Volume.CornerRadius);

        // 旧配置自定义正值：不跟随预设，保留数值。
        var legacyCustom = new GestureConfig();
        legacyCustom.UiSettings.LevelOsd.Brightness.CornerRadiusFollowPreset = null;
        legacyCustom.UiSettings.LevelOsd.Brightness.CornerRadius = 36;
        GestureConfigNormalizer.Normalize(legacyCustom);
        Assert.False(legacyCustom.UiSettings.LevelOsd.Brightness.CornerRadiusFollowPreset);
        Assert.Equal(36, legacyCustom.UiSettings.LevelOsd.Brightness.CornerRadius);

        // 明确不跟随预设时允许 0（直角），超过 210 夹紧。
        var explicitCustom = new GestureConfig();
        explicitCustom.UiSettings.LevelOsd.Volume.CornerRadiusFollowPreset = false;
        explicitCustom.UiSettings.LevelOsd.Volume.CornerRadius = 0;
        GestureConfigNormalizer.Normalize(explicitCustom);
        Assert.False(explicitCustom.UiSettings.LevelOsd.Volume.CornerRadiusFollowPreset);
        Assert.Equal(0, explicitCustom.UiSettings.LevelOsd.Volume.CornerRadius);

        explicitCustom.UiSettings.LevelOsd.Volume.CornerRadius = 500;
        GestureConfigNormalizer.Normalize(explicitCustom);
        Assert.Equal(210, explicitCustom.UiSettings.LevelOsd.Volume.CornerRadius);
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(49, 50)]
    [InlineData(50, 50)]
    [InlineData(100, 100)]
    [InlineData(200, 200)]
    [InlineData(201, 200)]
    [InlineData(999, 200)]
    public void Normalize_ClampsLevelOsdHeightPercentToFiftyThroughTwoHundred(int input, int expected)
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.Volume.HeightPercent = input;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(expected, config.UiSettings.LevelOsd.Volume.HeightPercent);
    }

    [Theory]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{\"autoSize\":false,\"width\":333,\"height\":240}}}}", false, 333)]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{\"autoSize\":true,\"width\":222}}}}", true, 222)]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{\"width\":222}}}}", true, 222)]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{}}}}", true, 210)]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{\"autoWidth\":false,\"width\":444}}}}", false, 444)]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{\"autoWidth\":false,\"autoSize\":true,\"width\":444}}}}", false, 444)]
    [InlineData("{\"uiSettings\":{\"levelOsd\":{\"volume\":{\"autoWidth\":true,\"autoSize\":false,\"width\":444}}}}", true, 444)]
    public void Normalize_MapsLegacyOsdAutoSizeToAutoWidthAndDropsLegacyFields(
        string json,
        bool expectedAutoWidth,
        int expectedWidth)
    {
        var config = JsonSerializer.Deserialize<GestureConfig>(json, UiJsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize test config.");

        GestureConfigNormalizer.Normalize(config);

        var volume = config.UiSettings.LevelOsd.Volume;
        Assert.NotNull(volume.AutoWidth);
        Assert.Equal(expectedAutoWidth, volume.AutoWidth.Value);
        Assert.Equal(expectedWidth, volume.Width);
        Assert.Equal(100, volume.HeightPercent);
        Assert.Null(volume.LegacyAutoSize);

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(config, UiJsonOptions));
        var volumeJson = document.RootElement
            .GetProperty("uiSettings")
            .GetProperty("levelOsd")
            .GetProperty("volume");
        Assert.Equal(expectedAutoWidth, volumeJson.GetProperty("autoWidth").GetBoolean());
        Assert.Equal(100, volumeJson.GetProperty("heightPercent").GetInt32());
        Assert.False(volumeJson.TryGetProperty("autoSize", out _));
        Assert.False(volumeJson.TryGetProperty("height", out _));
    }

    [Fact]
    public void Normalize_DefaultsBothOsdCardsToAutoWidthTrueAndHeightPercentHundred()
    {
        var config = GestureConfigNormalizer.Normalize(new GestureConfig());

        Assert.True(config.UiSettings.LevelOsd.Volume.AutoWidth);
        Assert.Equal(100, config.UiSettings.LevelOsd.Volume.HeightPercent);
        Assert.Null(config.UiSettings.LevelOsd.Volume.LegacyAutoSize);
        Assert.True(config.UiSettings.LevelOsd.Brightness.AutoWidth);
        Assert.Equal(100, config.UiSettings.LevelOsd.Brightness.HeightPercent);
        Assert.Null(config.UiSettings.LevelOsd.Brightness.LegacyAutoSize);
    }

    [Fact]
    public void Normalize_KeepsGestureHintEasterEggEnabledDefaultTrueAndUserFalse()
    {
        Assert.True(new GestureHintUiSettings().EasterEggEnabled);
        Assert.True(DefaultGestureConfig.Create().UiSettings.GestureHint.EasterEggEnabled);
        Assert.True(new GestureConfig().UiSettings.GestureHint.EasterEggEnabled);

        var config = new GestureConfig();
        config.UiSettings.GestureHint.EasterEggEnabled = false;
        GestureConfigNormalizer.Normalize(config);
        Assert.False(config.UiSettings.GestureHint.EasterEggEnabled);

        var missingFieldConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>("{}");
        Assert.NotNull(missingFieldConfig);
        GestureConfigNormalizer.Normalize(missingFieldConfig);
        Assert.True(missingFieldConfig.UiSettings.GestureHint.EasterEggEnabled);
    }

    [Fact]
    public void Normalize_KeepsGestureHintEasterEggSoundEnabledDefaultFalseAndUserTrue()
    {
        var jsonOptions = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        Assert.False(new GestureHintUiSettings().EasterEggSoundEnabled);
        Assert.False(DefaultGestureConfig.Create().UiSettings.GestureHint.EasterEggSoundEnabled);
        Assert.False(new GestureConfig().UiSettings.GestureHint.EasterEggSoundEnabled);

        var config = new GestureConfig();
        config.UiSettings.GestureHint.EasterEggSoundEnabled = true;
        GestureConfigNormalizer.Normalize(config);
        Assert.True(config.UiSettings.GestureHint.EasterEggSoundEnabled);

        var missingFieldConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>(
            "{\"uiSettings\":{\"gestureHint\":{\"easterEggEnabled\":true}}}",
            jsonOptions);
        Assert.NotNull(missingFieldConfig);
        GestureConfigNormalizer.Normalize(missingFieldConfig);
        Assert.False(missingFieldConfig.UiSettings.GestureHint.EasterEggSoundEnabled);
        Assert.True(missingFieldConfig.UiSettings.GestureHint.EasterEggEnabled);

        var explicitFalseConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>(
            "{\"uiSettings\":{\"gestureHint\":{\"easterEggSoundEnabled\":false}}}",
            jsonOptions);
        Assert.NotNull(explicitFalseConfig);
        GestureConfigNormalizer.Normalize(explicitFalseConfig);
        Assert.False(explicitFalseConfig.UiSettings.GestureHint.EasterEggSoundEnabled);

        var explicitTrueConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>(
            "{\"uiSettings\":{\"gestureHint\":{\"easterEggSoundEnabled\":true}}}",
            jsonOptions);
        Assert.NotNull(explicitTrueConfig);
        GestureConfigNormalizer.Normalize(explicitTrueConfig);
        Assert.True(explicitTrueConfig.UiSettings.GestureHint.EasterEggSoundEnabled);
    }

    [Fact]
    public void Normalize_KeepsAppearanceHideTitleBarDefaultFalseAndUserTrue()
    {
        var jsonOptions = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        Assert.False(new AppearanceUiSettings().HideTitleBar);
        Assert.False(DefaultGestureConfig.Create().UiSettings.Appearance.HideTitleBar);
        Assert.False(new GestureConfig().UiSettings.Appearance.HideTitleBar);

        var config = new GestureConfig();
        config.UiSettings.Appearance.HideTitleBar = true;
        GestureConfigNormalizer.Normalize(config);
        Assert.True(config.UiSettings.Appearance.HideTitleBar);

        var missingFieldConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>(
            "{\"uiSettings\":{\"appearance\":{\"theme\":\"dark\"}}}",
            jsonOptions);
        Assert.NotNull(missingFieldConfig);
        GestureConfigNormalizer.Normalize(missingFieldConfig);
        Assert.False(missingFieldConfig.UiSettings.Appearance.HideTitleBar);
        Assert.Equal(GestureConfigContract.AppearanceThemes.Dark, missingFieldConfig.UiSettings.Appearance.Theme);

        var explicitFalseConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>(
            "{\"uiSettings\":{\"appearance\":{\"hideTitleBar\":false}}}",
            jsonOptions);
        Assert.NotNull(explicitFalseConfig);
        GestureConfigNormalizer.Normalize(explicitFalseConfig);
        Assert.False(explicitFalseConfig.UiSettings.Appearance.HideTitleBar);

        var explicitTrueConfig = System.Text.Json.JsonSerializer.Deserialize<GestureConfig>(
            "{\"uiSettings\":{\"appearance\":{\"hideTitleBar\":true}}}",
            jsonOptions);
        Assert.NotNull(explicitTrueConfig);
        GestureConfigNormalizer.Normalize(explicitTrueConfig);
        Assert.True(explicitTrueConfig.UiSettings.Appearance.HideTitleBar);
    }

    [Fact]
    public void Normalize_ClampsEachOsdCardIndependentlyAndKeepsBrightnessAccentDefault()
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.Volume.OffsetX = 9000;
        config.UiSettings.LevelOsd.Volume.OffsetY = -9000;
        config.UiSettings.LevelOsd.Volume.Width = 300;
        config.UiSettings.LevelOsd.Volume.HeightPercent = 240;
        config.UiSettings.LevelOsd.Volume.AutoWidth = false;
        config.UiSettings.LevelOsd.Volume.TextScale = 999;
        config.UiSettings.LevelOsd.Volume.IconScale = 1;
        config.UiSettings.LevelOsd.Volume.CornerRadius = 22;
        config.UiSettings.LevelOsd.Brightness.OffsetX = -5000;
        config.UiSettings.LevelOsd.Brightness.OffsetY = 5000;
        config.UiSettings.LevelOsd.Brightness.AccentColor = "  ";
        config.UiSettings.LevelOsd.Brightness.BackgroundOpacity = -10;

        GestureConfigNormalizer.Normalize(config);

        var volume = config.UiSettings.LevelOsd.Volume;
        var brightness = config.UiSettings.LevelOsd.Brightness;
        Assert.Equal(2000, volume.OffsetX);
        Assert.Equal(-2000, volume.OffsetY);
        Assert.False(volume.AutoWidth);
        Assert.Equal(300, volume.Width);
        Assert.Equal(200, volume.HeightPercent);
        Assert.Equal(22, volume.CornerRadius);
        Assert.False(volume.CornerRadiusFollowPreset);
        Assert.Null(volume.LegacyAutoSize);
        Assert.Equal(400, volume.TextScale);
        Assert.Equal(25, volume.IconScale);
        Assert.Equal(-2000, brightness.OffsetX);
        Assert.Equal(2000, brightness.OffsetY);
        Assert.Equal("#FFC828", brightness.AccentColor);
        Assert.Equal(0, brightness.BackgroundOpacity);
        // 修改音量卡片不会影响亮度卡片的其它字段。
        Assert.True(brightness.AutoWidth);
        Assert.Equal(210, brightness.Width);
        Assert.Equal(100, brightness.HeightPercent);
        Assert.Null(brightness.LegacyAutoSize);
    }

    [Fact]
    public void Normalize_KeepsGestureHintShowGesturePathDefaultingToTrue()
    {
        Assert.True(new GestureHintUiSettings().ShowGesturePath);

        var defaults = GestureConfigNormalizer.Normalize(new GestureConfig());
        Assert.True(defaults.UiSettings.GestureHint.ShowGesturePath);

        var config = new GestureConfig();
        config.UiSettings.GestureHint.ShowGesturePath = false;
        var normalized = GestureConfigNormalizer.Normalize(config);
        Assert.False(normalized.UiSettings.GestureHint.ShowGesturePath);
    }

    [Fact]
    public void Normalize_FillsMissingCardsWithDefaults()
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.Volume = null!;
        config.UiSettings.LevelOsd.Brightness = null!;

        var normalized = GestureConfigNormalizer.Normalize(config);

        Assert.Equal("#64C8FF", normalized.UiSettings.LevelOsd.Volume.AccentColor);
        Assert.Equal("#FFC828", normalized.UiSettings.LevelOsd.Brightness.AccentColor);
        Assert.True(normalized.UiSettings.LevelOsd.Volume.AutoWidth);
        Assert.Equal(100, normalized.UiSettings.LevelOsd.Volume.HeightPercent);
        Assert.Null(normalized.UiSettings.LevelOsd.Volume.LegacyAutoSize);
        Assert.True(normalized.UiSettings.LevelOsd.Volume.CornerRadiusFollowPreset);
        Assert.Equal(20, normalized.UiSettings.LevelOsd.Volume.CornerRadius);
        Assert.Equal(24, normalized.UiSettings.LevelOsd.Volume.ClassicRowGap);
        Assert.Equal(100, normalized.UiSettings.LevelOsd.Brightness.TextScale);
    }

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
