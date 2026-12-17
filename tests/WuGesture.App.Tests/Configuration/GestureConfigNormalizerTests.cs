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
        config.UiSettings.GestureHint.WidthPercent = 5;
        config.UiSettings.GestureSensitivity.Percent = 500;
        config.UiSettings.LevelOsd.Volume.CornerRadius = 500;

        GestureConfigNormalizer.Normalize(config);

        Assert.Equal(0, config.UiSettings.GestureHint.DisplayDurationMs);
        Assert.Equal(10, config.UiSettings.GestureHint.WidthPercent);
        Assert.Equal(200, config.UiSettings.GestureSensitivity.Percent);
        Assert.Equal(210, config.UiSettings.LevelOsd.Volume.CornerRadius);
    }

    [Fact]
    public void Normalize_KeepsCornerRadiusWithinHalfOfTheOsdSize()
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.Volume.Width = 120;
        config.UiSettings.LevelOsd.Volume.Height = 100;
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
    public void Normalize_ClampsEachOsdCardIndependentlyAndKeepsBrightnessAccentDefault()
    {
        var config = new GestureConfig();
        config.UiSettings.LevelOsd.Volume.OffsetX = 9000;
        config.UiSettings.LevelOsd.Volume.OffsetY = -9000;
        config.UiSettings.LevelOsd.Volume.Width = 300;
        config.UiSettings.LevelOsd.Volume.Height = 240;
        config.UiSettings.LevelOsd.Volume.AutoSize = false;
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
        Assert.False(volume.AutoSize);
        Assert.Equal(300, volume.Width);
        Assert.Equal(240, volume.Height);
        Assert.Equal(22, volume.CornerRadius);
        Assert.Equal(400, volume.TextScale);
        Assert.Equal(25, volume.IconScale);
        Assert.Equal(-2000, brightness.OffsetX);
        Assert.Equal(2000, brightness.OffsetY);
        Assert.Equal("#FFC828", brightness.AccentColor);
        Assert.Equal(0, brightness.BackgroundOpacity);
        // 修改音量卡片不会影响亮度卡片的其它字段。
        Assert.True(brightness.AutoSize);
        Assert.Equal(210, brightness.Width);
        Assert.Equal(190, brightness.Height);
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
        Assert.True(normalized.UiSettings.LevelOsd.Volume.AutoSize);
        Assert.Equal(24, normalized.UiSettings.LevelOsd.Volume.ClassicRowGap);
        Assert.Equal(100, normalized.UiSettings.LevelOsd.Brightness.TextScale);
    }

}
