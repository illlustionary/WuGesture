using System.Drawing;

namespace WuGesture.App.Tests;

[Collection("OverlayRendering")]
public sealed class OverlayFluentTests
{
    private static readonly Rectangle Screen = new(0, 0, 800, 600);

    [Theory]
    [InlineData("fluent", "default", "Fluent")]
    [InlineData(" FLUENT ", "expressive", "Fluent")]
    [InlineData("follow", "fluent", "Fluent")]
    [InlineData("follow", " FLUENT ", "Fluent")]
    [InlineData("follow", "expressive", "Expressive")]
    [InlineData("follow", "default", "Classic")]
    [InlineData("follow", null, "Classic")]
    [InlineData("minimal", "fluent", "Minimal")]
    [InlineData("classic", "fluent", "Classic")]
    [InlineData("unknown", "fluent", "Fluent")]
    public void ResolveCardStyle_MapsFluentAndKeepsExistingMappings(
        string theme,
        string? uiStyle,
        string expectedStyle)
    {
        Assert.Equal(
            Enum.Parse<OverlayCardStyle>(expectedStyle),
            OverlayThemePalette.ResolveCardStyle(theme, uiStyle));
    }

    [Theory]
    [InlineData("fluent", "fluent")]
    [InlineData(" FLUENT ", "fluent")]
    [InlineData("minimal", "minimal")]
    [InlineData("unknown", "follow")]
    public void NormalizeTheme_AcceptsFluentAndFallsBackToFollow(string value, string expected)
    {
        Assert.Equal(expected, OverlayThemePalette.NormalizeTheme(value));
    }

    [Fact]
    public void FluentMetrics_MatchWebPresetsAndKeepExistingStyles()
    {
        Assert.Equal((300, 56), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Fluent));
        Assert.Equal(8, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Fluent));
        Assert.Equal((48, 8), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Fluent));

        Assert.Equal((260, 120), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Classic));
        Assert.Equal((240, 220), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Expressive));
        Assert.Equal((300, 64), OverlayMetrics.GetLevelOsdPreset(OverlayCardStyle.Minimal));
        Assert.Equal(20, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Classic));
        Assert.Equal(32, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Expressive));
        Assert.Equal(32, OverlayMetrics.GetLevelOsdPresetCornerRadius(OverlayCardStyle.Minimal));
        Assert.Equal((64, 16), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Classic));
        Assert.Equal((88, 32), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Expressive));
        Assert.Equal((56, 28), OverlayMetrics.GetGestureHintPreset(OverlayCardStyle.Minimal));
    }

    [Fact]
    public void FluentLevelOsdColors_UsePaletteOnlyForFollow()
    {
        var appearance = CreateAppearance(uiStyle: "fluent", theme: "light");
        var volume = OverlayThemePalette.ResolveLevelOsdColors(
            new LevelOsdCardUiSettings { AppearanceTheme = "follow", BackgroundOpacity = 80 },
            appearance,
            useDark: false,
            LevelOsdKind.Volume);
        var brightness = OverlayThemePalette.ResolveLevelOsdColors(
            new LevelOsdCardUiSettings { AppearanceTheme = "follow", BackgroundOpacity = 80 },
            appearance,
            useDark: false,
            LevelOsdKind.Brightness);

        // follow 解析为 Fluent：低对比表面取 surface 与 surface-container-high 的中间调，alpha 按配置透明度缩放。
        var expectedSurface = OverlayColor.Mix(Color.FromArgb(0xF8, 0xF9, 0xFF), Color.FromArgb(0xE7, 0xE8, 0xEE), 0.42);
        Assert.Equal(204, volume.Surface.A);
        Assert.Equal(expectedSurface.R, volume.Surface.R);
        Assert.Equal(expectedSurface.G, volume.Surface.G);
        Assert.Equal(expectedSurface.B, volume.Surface.B);
        Assert.Equal(Color.FromArgb(0x38, 0x60, 0x8F), volume.Accent);
        Assert.Equal(Color.FromArgb(0x6C, 0x56, 0x77), brightness.Accent);
        Assert.Equal(Color.FromArgb(0x19, 0x1C, 0x20), volume.OnSurface);
        Assert.Equal(Color.FromArgb(0x43, 0x47, 0x4E), volume.OnSurfaceVariant);

        // 显式 fluent 不再强制取用色板，而是完整走自定义颜色字段（含 BadgeContainer 等角色）。
        var explicitSettings = new LevelOsdCardUiSettings
        {
            AppearanceTheme = "fluent",
            BackgroundColor = "#203040",
            BackgroundOpacity = 100,
            TextColor = "#F0F0F0",
            TrackColor = "#445566",
            AccentColor = "#112233"
        };
        var explicitFluent = OverlayThemePalette.ResolveLevelOsdColors(
            explicitSettings,
            appearance,
            useDark: false,
            LevelOsdKind.Volume);
        var explicitBrightnessSettings = new LevelOsdCardUiSettings
        {
            AppearanceTheme = "fluent",
            BackgroundColor = "#203040",
            BackgroundOpacity = 100,
            TextColor = "#F0F0F0",
            TrackColor = "#445566",
            AccentColor = "#AABBCC"
        };
        var explicitBrightness = OverlayThemePalette.ResolveLevelOsdColors(
            explicitBrightnessSettings,
            appearance,
            useDark: false,
            LevelOsdKind.Brightness);
        var customSurface = Color.FromArgb(0x20, 0x30, 0x40);
        var volumeAccent = Color.FromArgb(0x11, 0x22, 0x33);
        Assert.Equal(customSurface.ToArgb(), explicitFluent.Surface.ToArgb());
        Assert.Equal(Color.FromArgb(0xF0, 0xF0, 0xF0), explicitFluent.OnSurface);
        Assert.Equal(Color.FromArgb(0x44, 0x55, 0x66), explicitFluent.Track);
        Assert.Equal(volumeAccent, explicitFluent.Accent);
        Assert.Equal(Color.FromArgb(0xAA, 0xBB, 0xCC), explicitBrightness.Accent);
        Assert.Equal(OverlayColor.Mix(customSurface, volumeAccent, 0.24d), explicitFluent.AccentContainer);
        Assert.Equal(volumeAccent, explicitFluent.OnAccentContainer);
        Assert.Equal(OverlayColor.Mix(customSurface, volumeAccent, 0.14d), explicitFluent.BadgeContainer);
        Assert.Equal(volumeAccent, explicitFluent.OnBadgeContainer);

        var explicitHint = OverlayThemePalette.ResolveGestureHintColors(
            new GestureHintUiSettings
            {
                AppearanceTheme = "fluent",
                BackgroundColor = "#101820",
                BackgroundOpacity = 100,
                TextColor = "#F0F0F0"
            },
            appearance,
            useDark: false);
        var hintSurface = Color.FromArgb(0x10, 0x18, 0x20);
        var hintText = Color.FromArgb(0xF0, 0xF0, 0xF0);
        Assert.Equal(hintSurface.ToArgb(), explicitHint.Surface.ToArgb());
        Assert.Equal(hintText, explicitHint.OnSurface);
        Assert.Equal(OverlayColor.Mix(hintSurface, hintText, 0.18d), explicitHint.AccentContainer);
        Assert.Equal(OverlayColor.Mix(hintSurface, hintText, 0.12d), explicitHint.BadgeContainer);
        Assert.Equal(hintText, explicitHint.OnBadgeContainer);
    }

    [Fact]
    public void FluentColors_FallBackToCustomColorsWithoutPalette()
    {
        var appearance = new AppearanceUiSettings { UiStyle = "fluent", Theme = "light" };
        var osd = OverlayThemePalette.ResolveLevelOsdColors(
            new LevelOsdCardUiSettings
            {
                AppearanceTheme = "fluent",
                BackgroundColor = "#203040",
                BackgroundOpacity = 100,
                AccentColor = "#112233",
                TextColor = "#FFFFFF",
                TrackColor = "#445566"
            },
            appearance,
            useDark: false,
            LevelOsdKind.Volume);
        Assert.Equal(Color.FromArgb(0x20, 0x30, 0x40), Color.FromArgb(osd.Surface.ToArgb()));
        Assert.Equal(Color.FromArgb(0x11, 0x22, 0x33), osd.Accent);
        Assert.Equal(Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF), osd.OnSurface);

        var hint = OverlayThemePalette.ResolveGestureHintColors(
            new GestureHintUiSettings
            {
                AppearanceTheme = "fluent",
                BackgroundColor = "#101820",
                BackgroundOpacity = 100,
                TextColor = "#F0F0F0"
            },
            appearance,
            useDark: false);
        Assert.Equal(Color.FromArgb(0x10, 0x18, 0x20), Color.FromArgb(hint.Surface.ToArgb()));
        Assert.Equal(Color.FromArgb(0xF0, 0xF0, 0xF0), hint.OnSurface);
    }

    [Fact]
    public void FluentHintColors_UseDarkPaletteRoles()
    {
        var appearance = CreateAppearance(uiStyle: "fluent", theme: "dark");
        var colors = OverlayThemePalette.ResolveGestureHintColors(
            new GestureHintUiSettings { AppearanceTheme = "follow", BackgroundOpacity = 100 },
            appearance,
            useDark: true);
        Assert.Equal(Color.FromArgb(0xE1, 0xE2, 0xE8), colors.OnSurface);
        Assert.Equal(Color.FromArgb(0xC3, 0xC6, 0xCF), colors.OnSurfaceVariant);
        Assert.Equal(Color.FromArgb(0xA2, 0xC9, 0xFE), colors.Accent);
    }

    [Fact]
    public void FluentLevelOsdRenderer_UsesPresetSizeAndEightPixelRadius()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings { AppearanceTheme = "fluent", AutoWidth = true }
        });
        Assert.Equal((300, 56), renderer.GetEffectiveSize());

        var bounds = new Rectangle(0, 0, 300, 56);
        Assert.Equal(8f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Fluent));

        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings { AppearanceTheme = "fluent", AutoWidth = true, CornerRadius = 12 }
        });
        Assert.Equal(12f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Fluent));
    }

    [Fact]
    public void FluentGestureHintRenderer_UsesDefaultHeightPercentAndPresetRadius()
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings { AppearanceTheme = "fluent" });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
        var bounds = renderer.ResolveBounds(graphics, Screen, Screen);

        // 默认高度百分比 5：600 高工作区约 30px，不再被造型预设高度 48 吞掉。
        Assert.Equal(30, bounds.Height);
        Assert.Equal(8f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Fluent));
        Assert.True(bounds.Width >= 140);
    }

    [Fact]
    public void FluentPreview_MatchesFinalSizeAndDrawsInsideBounds()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings { AppearanceTheme = "fluent", AutoWidth = true }
        });
        renderer.ApplyAppearance(CreateAppearance(uiStyle: "fluent", theme: "light"));
        var workArea = new Rectangle(0, 0, 1920, 1040);
        var previewBounds = renderer.ComputePreviewBounds(workArea, workArea, 0, 0);
        Assert.Equal(new Size(300, 56), previewBounds.Size);

        using var bitmap = new Bitmap(workArea.Width, workArea.Height);
        using var graphics = Graphics.FromImage(bitmap);
        renderer.RenderPreview(graphics, previewBounds, LevelOsdKind.Volume, 72);
        Assert.True(CountNonTransparentPixels(bitmap, Rectangle.Inflate(previewBounds, 4, 4)) > 0);
        Assert.Equal(0, CountNonTransparentPixels(bitmap, new Rectangle(0, 0, workArea.Width, previewBounds.Top - 4)));
    }

    [Fact]
    public void FluentHintRenderer_PreviewBoundsAndFinalBoundsShareSize()
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings { AppearanceTheme = "follow" });
        renderer.ApplyAppearance(CreateAppearance(uiStyle: "fluent", theme: "light"));
        renderer.Show("触发的规则", new Point(400, 300), autoHide: false, "↗");
        var finalBounds = renderer.ResolveBounds(graphics, Screen, Screen);
        var previewBounds = renderer.ResolvePreviewBounds(graphics, Screen, Screen, 0, 0);

        Assert.Equal(finalBounds.Size, previewBounds.Size);
        renderer.RenderPreview(graphics, previewBounds);
        Assert.True(CountNonTransparentPixels(bitmap, Rectangle.Inflate(previewBounds, 4, 4)) > 0);
    }

    private static AppearanceUiSettings CreateAppearance(string uiStyle, string theme)
    {
        return new AppearanceUiSettings
        {
            UiStyle = uiStyle,
            Theme = theme,
            OverlayPalette = new OverlayPaletteUiSettings
            {
                Light = new OverlayPaletteColorsUiSettings
                {
                    Surface = "#F8F9FF",
                    OnSurface = "#191C20",
                    OnSurfaceVariant = "#43474E",
                    SurfaceContainerHigh = "#E7E8EE",
                    Primary = "#38608F",
                    OnPrimary = "#FFFFFF",
                    PrimaryContainer = "#D2E4FF",
                    OnPrimaryContainer = "#1D4875",
                    SecondaryContainer = "#D7E3F8",
                    OnSecondaryContainer = "#3C4858",
                    Tertiary = "#6C5677",
                    OnTertiary = "#FFFFFF",
                    TertiaryContainer = "#F4D9FF",
                    OnTertiaryContainer = "#533F5F"
                },
                Dark = new OverlayPaletteColorsUiSettings
                {
                    Surface = "#111418",
                    OnSurface = "#E1E2E8",
                    OnSurfaceVariant = "#C3C6CF",
                    SurfaceContainerHigh = "#272A2F",
                    Primary = "#A2C9FE",
                    OnPrimary = "#00325A",
                    PrimaryContainer = "#1D4875",
                    OnPrimaryContainer = "#D2E4FF",
                    SecondaryContainer = "#3C4858",
                    OnSecondaryContainer = "#D7E3F8",
                    Tertiary = "#D8BDE4",
                    OnTertiary = "#3C2947",
                    TertiaryContainer = "#533F5F",
                    OnTertiaryContainer = "#F4D9FF"
                }
            }
        };
    }

    private static int CountNonTransparentPixels(Bitmap bitmap, Rectangle searchBounds)
    {
        var count = 0;
        for (var y = Math.Max(0, searchBounds.Top); y < Math.Min(bitmap.Height, searchBounds.Bottom); y++)
        {
            for (var x = Math.Max(0, searchBounds.Left); x < Math.Min(bitmap.Width, searchBounds.Right); x++)
            {
                if (bitmap.GetPixel(x, y).A > 0)
                {
                    count++;
                }
            }
        }

        return count;
    }
}
