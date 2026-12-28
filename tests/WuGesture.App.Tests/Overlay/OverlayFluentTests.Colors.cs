using System.Drawing;

namespace WuGesture.App.Tests;

public sealed partial class OverlayFluentTests
{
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
}
