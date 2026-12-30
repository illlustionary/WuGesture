using System.Drawing;

namespace WuGesture.App.Tests;

[Collection("OverlayRendering")]
public sealed class LevelOsdShadowTests
{
    [Theory]
    [InlineData(0, 7, 29, 0, 20, 53)]
    [InlineData(0, 7, 29, 0, 0, 2)]
    [InlineData(0, 0, 0, 0, 20, 2)]
    [InlineData(0, 0, 0, 4, 20, 6)]
    [InlineData(-10, 12, 8, 4, 20, 30)]
    public void ShadowPadding_DerivesFromCssShadowFields(
        int offsetX,
        int offsetY,
        int blur,
        int spread,
        int opacity,
        int expectedPadding)
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(CreateSettings(
            shadowOffsetX: offsetX,
            shadowOffsetY: offsetY,
            shadowBlur: blur,
            shadowSpread: spread,
            shadowOpacity: opacity));

        Assert.Equal(expectedPadding, renderer.GetShadowPadding(LevelOsdKind.Volume));
        Assert.Equal(expectedPadding, renderer.GetShadowPadding(LevelOsdKind.Brightness));
    }

    [Fact]
    public void ShadowPadding_ScalesWithDpi()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1.5f);
        renderer.ApplySettings(CreateSettings());

        // 默认阴影 0/7/29/0、20%：最大偏移 10.5px + 0 扩散 + ceil(43.5 × 1.5) = 66px 模糊 + 2px 余量。
        Assert.Equal(79, renderer.GetShadowPadding(LevelOsdKind.Volume));
    }

    [Fact]
    public void GetDirtyBounds_ExpandsCardBoundsByShadowPadding()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(CreateSettings());
        var screenBounds = Screen.PrimaryScreen!.Bounds;
        var anchor = new Point(screenBounds.Left + 120, screenBounds.Top + 120);
        Assert.True(renderer.ShowAt(new LevelOsdRequest(LevelOsdKind.Volume, 50, false), anchor));

        var cardBounds = renderer.GetBounds(screenBounds);
        var dirtyBounds = renderer.GetDirtyBounds(screenBounds);

        Assert.NotNull(cardBounds);
        Assert.NotNull(dirtyBounds);
        Assert.Equal(Rectangle.Inflate(cardBounds!.Value, 53, 53), dirtyBounds!.Value);
    }

    [Fact]
    public void NoShadow_DrawsNothingOutsideCard()
    {
        using var zeroOpacity = RenderPreviewCard(out var bounds, shadowBlur: 24, shadowOpacity: 0);
        using var zeroBlurAndSpread = RenderPreviewCard(out _, shadowBlur: 0, shadowSpread: 0, shadowOpacity: 20);
        var outer = Rectangle.Inflate(bounds, 70, 70);
        var cardMargin = Rectangle.Inflate(bounds, 2, 2);

        Assert.True(CountNonTransparent(zeroOpacity, bounds) > 0);
        Assert.Equal(
            0,
            CountNonTransparent(zeroOpacity, outer) - CountNonTransparent(zeroOpacity, cardMargin));
        Assert.Equal(
            0,
            CountNonTransparent(zeroBlurAndSpread, outer) - CountNonTransparent(zeroBlurAndSpread, cardMargin));
    }

    [Fact]
    public void DefaultShadow_DrawsSoftLowOpacityShadowAndGrowsWithSpread()
    {
        using var standard = RenderPreviewCard(out var bounds);
        using var wider = RenderPreviewCard(out _, shadowSpread: 12);
        var outer = Rectangle.Inflate(bounds, 70, 70);
        var cardMargin = Rectangle.Inflate(bounds, 2, 2);

        var standardOutside = CountNonTransparent(standard, outer) - CountNonTransparent(standard, cardMargin);
        var widerOutside = CountNonTransparent(wider, outer) - CountNonTransparent(wider, cardMargin);

        Assert.True(standardOutside > 0);
        Assert.True(widerOutside > standardOutside);

        var hasSoftAlpha = false;
        for (var y = outer.Top; y < outer.Bottom; y++)
        {
            for (var x = outer.Left; x < outer.Right; x++)
            {
                if (cardMargin.Contains(x, y))
                {
                    continue;
                }

                var pixel = standard.GetPixel(x, y);
                if (pixel.A == 0)
                {
                    continue;
                }

                // 默认阴影不透明度 20%（alpha 约 51），模糊后仍保持半透明柔和边缘。
                Assert.InRange(pixel.A, 1, 60);
                hasSoftAlpha |= pixel.A < 51;
            }
        }

        Assert.True(hasSoftAlpha);
    }

    [Fact]
    public void Shadow_UsesConfiguredColorAndOpacity()
    {
        using var low = RenderPreviewCard(out var bounds, shadowBlur: 24, shadowSpread: 4, shadowOpacity: 20, shadowColor: "#FF0000");
        using var high = RenderPreviewCard(out _, shadowBlur: 24, shadowSpread: 4, shadowOpacity: 80, shadowColor: "#FF0000");
        var outer = Rectangle.Inflate(bounds, 70, 70);
        var cardMargin = Rectangle.Inflate(bounds, 2, 2);
        var lowAlphaSum = 0;
        var highAlphaSum = 0;
        var hasRedShadow = false;

        for (var y = outer.Top; y < outer.Bottom; y++)
        {
            for (var x = outer.Left; x < outer.Right; x++)
            {
                if (cardMargin.Contains(x, y))
                {
                    continue;
                }

                var lowPixel = low.GetPixel(x, y);
                lowAlphaSum += lowPixel.A;
                var highPixel = high.GetPixel(x, y);
                highAlphaSum += highPixel.A;
                if (highPixel.A < 8)
                {
                    continue;
                }

                Assert.True(
                    highPixel.R >= 240 && highPixel.R <= 255,
                    $"x={x}, y={y}, A={highPixel.A}, R={highPixel.R}, G={highPixel.G}, B={highPixel.B}");
                Assert.InRange(highPixel.G, 0, 12);
                Assert.InRange(highPixel.B, 0, 12);
                hasRedShadow = true;
            }
        }

        Assert.True(hasRedShadow);
        Assert.True(highAlphaSum > lowAlphaSum);
    }

    [Fact]
    public void ShadowBlur_ExtendsSoftEdgeBeyondHardShadow()
    {
        using var hard = RenderPreviewCard(
            out var bounds,
            shadowOffsetY: 0,
            shadowBlur: 0,
            shadowSpread: 8,
            shadowOpacity: 80,
            shadowColor: "#000000");
        using var soft = RenderPreviewCard(
            out _,
            shadowOffsetY: 0,
            shadowBlur: 24,
            shadowSpread: 8,
            shadowOpacity: 80,
            shadowColor: "#000000");
        var outer = Rectangle.Inflate(bounds, 70, 70);
        var nearCard = Rectangle.Inflate(bounds, 16, 16);

        var hardFar = CountNonTransparent(hard, outer) - CountNonTransparent(hard, nearCard);
        var softFar = CountNonTransparent(soft, outer) - CountNonTransparent(soft, nearCard);

        Assert.Equal(0, hardFar);
        Assert.True(softFar > 0);
    }

    [Fact]
    public void ShadowOffset_MovesShadowOutsideCardInConfiguredDirection()
    {
        using var downward = RenderPreviewCard(
            out var bounds,
            shadowOffsetX: 0,
            shadowOffsetY: 20,
            shadowBlur: 0,
            shadowSpread: 4,
            shadowOpacity: 80,
            shadowColor: "#000000");
        using var leftward = RenderPreviewCard(
            out _,
            shadowOffsetX: -20,
            shadowOffsetY: 0,
            shadowBlur: 0,
            shadowSpread: 4,
            shadowOpacity: 80,
            shadowColor: "#000000");
        var centerX = bounds.Left + (bounds.Width / 2);
        var centerY = bounds.Top + (bounds.Height / 2);

        Assert.Equal(0, downward.GetPixel(centerX, bounds.Top - 10).A);
        Assert.True(downward.GetPixel(centerX, bounds.Bottom + 12).A > 0);
        Assert.Equal(0, leftward.GetPixel(bounds.Right + 10, centerY).A);
        Assert.True(leftward.GetPixel(bounds.Left - 12, centerY).A > 0);
    }

    [Fact]
    public void ShareConfig_BrightnessUsesVolumeCardShapeShadowAndOwnAccentColor()
    {
        var volumeCard = new LevelOsdCardUiSettings
        {
            AppearanceTheme = "classic",
            AutoWidth = false,
            Width = 300,
            HeightPercent = 120,
            BackgroundColor = "#00FF00",
            BackgroundOpacity = 100,
            TextColor = "#FFFFFF",
            TrackColor = "#000000",
            AccentColor = "#0000FF",
            ShadowOffsetY = 12,
            ShadowBlur = 20,
            ShadowSpread = 4,
            ShadowOpacity = 50
        };
        var brightnessCard = new LevelOsdCardUiSettings
        {
            AppearanceTheme = "classic",
            AutoWidth = false,
            Width = 200,
            HeightPercent = 80,
            BackgroundColor = "#000000",
            BackgroundOpacity = 100,
            TextColor = "#FFFFFF",
            TrackColor = "#000000",
            AccentColor = "#FF0000",
            ShadowOffsetY = 0,
            ShadowBlur = 0,
            ShadowSpread = 0,
            ShadowOpacity = 0
        };

        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            ShareConfig = true,
            Volume = volumeCard,
            Brightness = brightnessCard
        });

        Assert.Equal(renderer.GetEffectiveSize(LevelOsdKind.Volume), renderer.GetEffectiveSize(LevelOsdKind.Brightness));
        Assert.Equal(renderer.GetShadowPadding(LevelOsdKind.Volume), renderer.GetShadowPadding(LevelOsdKind.Brightness));

        var bounds = new Rectangle(80, 80, renderer.GetEffectiveSize(LevelOsdKind.Brightness).Width, renderer.GetEffectiveSize(LevelOsdKind.Brightness).Height);
        using (var sharedBitmap = new Bitmap(bounds.Right + 80, bounds.Bottom + 80))
        using (var graphics = Graphics.FromImage(sharedBitmap))
        {
            renderer.RenderPreview(graphics, bounds, LevelOsdKind.Brightness, 72);
            Assert.True(CountRedAccentPixels(sharedBitmap, bounds) > 0);
        }

        renderer.ApplySettings(new LevelOsdUiSettings
        {
            ShareConfig = false,
            Volume = volumeCard,
            Brightness = brightnessCard
        });

        Assert.NotEqual(renderer.GetEffectiveSize(LevelOsdKind.Volume), renderer.GetEffectiveSize(LevelOsdKind.Brightness));
        Assert.NotEqual(renderer.GetShadowPadding(LevelOsdKind.Volume), renderer.GetShadowPadding(LevelOsdKind.Brightness));
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    [InlineData("minimal")]
    [InlineData("segmented")]
    [InlineData("ring")]
    public void Cards_DoNotPaintOuterBordersOrTopHighlights(string theme)
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        var card = new LevelOsdCardUiSettings
        {
            AppearanceTheme = theme,
            AutoWidth = true,
            BackgroundColor = "#00FF00",
            BackgroundOpacity = 100,
            ShadowOpacity = 0
        };
        renderer.ApplySettings(new LevelOsdUiSettings { Volume = card, Brightness = card });
        var (width, height) = renderer.GetEffectiveSize();
        var bounds = new Rectangle(20, 20, width, height);
        using var bitmap = new Bitmap(bounds.Right + 20, bounds.Bottom + 20);
        using var graphics = Graphics.FromImage(bitmap);
        renderer.RenderPreview(graphics, bounds, LevelOsdKind.Volume, 72);

        var x = bounds.Left + (bounds.Width / 2);
        foreach (var y in new[] { bounds.Top + 1, bounds.Top + 2 })
        {
            var pixel = bitmap.GetPixel(x, y);
            if (theme == "minimal")
            {
                // 极简胶囊自带上下玻璃渐变，顶部会向白色提亮但与绿色底面同色相，无描边或额外高光。
                Assert.InRange(pixel.G, 250, 255);
                Assert.InRange(pixel.R, 0, 60);
                Assert.InRange(pixel.B, 0, 60);
                Assert.InRange(Math.Abs(pixel.R - pixel.B), 0, 2);
                continue;
            }

            Assert.Equal(0, pixel.R);
            Assert.Equal(255, pixel.G);
            Assert.Equal(0, pixel.B);
        }
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    [InlineData("minimal")]
    [InlineData("segmented")]
    [InlineData("ring")]
    public void HiddenContent_StillRendersProgressForEveryCardStyle(string theme)
    {
        foreach (var (hideIcon, hideText) in new[] { (true, false), (false, true), (true, true) })
        {
            using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
            var card = new LevelOsdCardUiSettings
            {
                AppearanceTheme = theme,
                AutoWidth = true,
                BackgroundColor = "#0000FF",
                BackgroundOpacity = 100,
                TrackColor = "#00FF00",
                AccentColor = "#FF0000",
                ShadowOpacity = 0,
                HideIcon = hideIcon,
                HideText = hideText
            };
            renderer.ApplySettings(new LevelOsdUiSettings { Volume = card, Brightness = card });
            var (width, height) = renderer.GetEffectiveSize();
            var bounds = new Rectangle(20, 20, width, height);
            using var bitmap = new Bitmap(bounds.Right + 20, bounds.Bottom + 20);
            using var graphics = Graphics.FromImage(bitmap);
            renderer.RenderPreview(graphics, bounds, LevelOsdKind.Volume, 72);

            Assert.True(CountRedAccentPixels(bitmap, bounds) > 0, $"{theme} hideIcon={hideIcon} hideText={hideText} should keep progress accent");
        }
    }

    private static LevelOsdUiSettings CreateSettings(
        int shadowOffsetX = 0,
        int shadowOffsetY = 7,
        int shadowBlur = 29,
        int shadowSpread = 0,
        int shadowOpacity = 20,
        string shadowColor = "#64646F",
        bool hideIcon = false,
        bool hideText = false)
    {
        var card = new LevelOsdCardUiSettings
        {
            AppearanceTheme = "classic",
            AutoWidth = true,
            BackgroundColor = "#00FF00",
            BackgroundOpacity = 100,
            TextColor = "#FFFFFF",
            ShadowOffsetX = shadowOffsetX,
            ShadowOffsetY = shadowOffsetY,
            ShadowBlur = shadowBlur,
            ShadowSpread = shadowSpread,
            ShadowOpacity = shadowOpacity,
            ShadowColor = shadowColor,
            HideIcon = hideIcon,
            HideText = hideText
        };
        return new LevelOsdUiSettings { Volume = card, Brightness = card };
    }

    private static Bitmap RenderPreviewCard(
        out Rectangle bounds,
        int shadowOffsetX = 0,
        int shadowOffsetY = 7,
        int shadowBlur = 29,
        int shadowSpread = 0,
        int shadowOpacity = 20,
        string shadowColor = "#64646F")
    {
        const int margin = 80;
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(CreateSettings(
            shadowOffsetX: shadowOffsetX,
            shadowOffsetY: shadowOffsetY,
            shadowBlur: shadowBlur,
            shadowSpread: shadowSpread,
            shadowOpacity: shadowOpacity,
            shadowColor: shadowColor));
        bounds = new Rectangle(margin, margin, OverlayMetrics.ClassicWidth, OverlayMetrics.ClassicHeight);
        var bitmap = new Bitmap(bounds.Width + (margin * 2), bounds.Height + (margin * 2));
        using var graphics = Graphics.FromImage(bitmap);
        renderer.RenderPreview(graphics, bounds, LevelOsdKind.Volume, 72);
        return bitmap;
    }

    private static int CountNonTransparent(Bitmap bitmap, Rectangle area)
    {
        var count = 0;
        var left = Math.Max(0, area.Left);
        var top = Math.Max(0, area.Top);
        var right = Math.Min(bitmap.Width, area.Right);
        var bottom = Math.Min(bitmap.Height, area.Bottom);
        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                if (bitmap.GetPixel(x, y).A > 0)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static int CountRedAccentPixels(Bitmap bitmap, Rectangle area)
    {
        var count = 0;
        for (var y = Math.Max(0, area.Top); y < Math.Min(bitmap.Height, area.Bottom); y++)
        {
            for (var x = Math.Max(0, area.Left); x < Math.Min(bitmap.Width, area.Right); x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.R > 200 && pixel.G < 50 && pixel.B < 50)
                {
                    count++;
                }
            }
        }

        return count;
    }
}
