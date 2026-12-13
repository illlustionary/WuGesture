using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureConfigNormalizerTests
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
    }

    [Fact]
    public void Normalize_TrimsRuleArgumentsAndDropsEmptyOnes()
    {
        var config = new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig
                {
                    Action = new GestureActionConfig
                    {
                        Type = GestureConfigContract.ActionTypes.Program,
                        Path = @"  C:\Tools\a.exe ",
                        Arguments = [" --flag ", "", "   "]
                    }
                }
            ]
        };

        GestureConfigNormalizer.Normalize(config);

        var action = config.Rules[0].Action;
        Assert.Equal(@"C:\Tools\a.exe", action.Path);
        var argument = Assert.Single(action.Arguments);
        Assert.Equal("--flag", argument);
    }

    [Fact]
    public void Normalize_KeepsPatternAndNormalizesWheelModifier()
    {
        var config = new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig { WheelModifier = " DOWN ", Pattern = ["Up"], ExecuteOnWheel = true },
                new GestureRuleConfig { WheelModifier = "sideways", Pattern = ["Left"], ExecuteOnWheel = true },
                new GestureRuleConfig { Pattern = null!, ExecuteOnWheel = true }
            ]
        };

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
        var config = new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig
                {
                    MouseButton = " LEFT ",
                    ModifierButtons = ["middle", "left", "right", "middle", "unknown", " left "],
                    Pattern = ["Up"]
                },
                new GestureRuleConfig
                {
                    MouseButton = "middle",
                    ModifierButtons = ["middle", "right", "LEFT"],
                    Pattern = ["Down"]
                }
            ]
        };

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(GestureConfigContract.MouseButtons.Right, config.Rules[0].MouseButton);
        Assert.Equal(["left", "middle"], config.Rules[0].ModifierButtons);
        Assert.Equal(GestureConfigContract.MouseButtons.Middle, config.Rules[1].MouseButton);
        Assert.Equal(["left", "right"], config.Rules[1].ModifierButtons);
    }

    [Fact]
    public void Normalize_KeepsLegacyMultiStrokeDiagonalRules()
    {
        var config = new GestureConfig
        {
            Rules =
            [
                new GestureRuleConfig
                {
                    Pattern = ["UpLeft", "Down"],
                    ActionName = "旧对角线"
                }
            ]
        };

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
        config.UiSettings.GestureHint.WidthPercent = 5;
        config.UiSettings.GestureSensitivity.Percent = 500;
        config.UiSettings.LevelOsd.CornerRadius = 500;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(0, config.UiSettings.GestureHint.DisplayDurationMs);
        Assert.Equal(10, config.UiSettings.GestureHint.WidthPercent);
        Assert.Equal(200, config.UiSettings.GestureSensitivity.Percent);
        Assert.Equal(95, config.UiSettings.LevelOsd.CornerRadius);
    }

    [Fact]
    public void Normalize_KeepsCornerRadiusWithinHalfOfTheOsdSize()
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.Width = 120;
        config.UiSettings.LevelOsd.Height = 100;
        config.UiSettings.LevelOsd.CornerRadius = 50;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(50, config.UiSettings.LevelOsd.CornerRadius);
    }

    [Fact]
    public void Normalize_StripsTheOpaqueAlphaPrefixFromTrailColors()
    {
        var config = new GestureConfig();
        config.UiSettings.MouseTrail.InactiveColor = " #ff112233 ";
        config.UiSettings.MouseTrail.ActiveColor = "  ";

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal("#112233", config.UiSettings.MouseTrail.InactiveColor);
        Assert.Equal(new MouseTrailUiSettings().ActiveColor, config.UiSettings.MouseTrail.ActiveColor);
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
        Assert.Equal(0f, gestureHint.CornerRadius);
        Assert.Equal(100, gestureHint.BackgroundOpacity);
    }
}
