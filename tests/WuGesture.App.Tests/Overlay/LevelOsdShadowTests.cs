using System.Drawing;

namespace WuGesture.App.Tests;

[Collection("OverlayRendering")]
public sealed class LevelOsdShadowTests
{
    [Theory]
    [InlineData(0, 8, 2)]
    [InlineData(8, 8, 20)]
    [InlineData(8, 0, 12)]
    [InlineData(8, 24, 36)]
    [InlineData(32, 8, 50)]
    public void ShadowPadding_DerivesFromShadowSizeAndBlur(int shadowSize, int shadowBlur, int expectedPadding)
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(CreateSettings(shadowSize, shadowBlur));

        Assert.Equal(expectedPadding, renderer.GetShadowPadding(LevelOsdKind.Volume));
        Assert.Equal(expectedPadding, renderer.GetShadowPadding(LevelOsdKind.Brightness));
    }

    [Fact]
    public void ShadowPadding_ScalesWithDpi()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1.5f);
        renderer.ApplySettings(CreateSettings(8, 8));

        // 8 DIP × 1.5 = 12px；向下偏移 25% 后最远 15px，叠加 12px 模糊半径，再留 2px 边距。
        Assert.Equal(29, renderer.GetShadowPadding(LevelOsdKind.Volume));
    }

    [Fact]
    public void GetDirtyBounds_ExpandsCardBoundsByShadowPadding()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(CreateSettings(8, 8));
        var screenBounds = Screen.PrimaryScreen!.Bounds;
        var anchor = new Point(screenBounds.Left + 120, screenBounds.Top + 120);
        Assert.True(renderer.ShowAt(new LevelOsdRequest(LevelOsdKind.Volume, 50, false), anchor));

        var cardBounds = renderer.GetBounds(screenBounds);
        var dirtyBounds = renderer.GetDirtyBounds(screenBounds);

        Assert.NotNull(cardBounds);
        Assert.NotNull(dirtyBounds);
        Assert.Equal(Rectangle.Inflate(cardBounds!.Value, 20, 20), dirtyBounds!.Value);
    }

    [Fact]
    public void NoShadow_DrawsNothingOutsideCard()
    {
        using var bitmap = RenderPreviewCard(0, out var bounds, shadowBlur: 24);
        var outer = Rectangle.Inflate(bounds, 40, 40);
        var cardMargin = Rectangle.Inflate(bounds, 2, 2);

        Assert.True(CountNonTransparent(bitmap, bounds) > 0);
        Assert.Equal(0, CountNonTransparent(bitmap, outer) - CountNonTransparent(bitmap, cardMargin));
    }

    [Fact]
    public void Shadow_DrawsSingleSoftBlackShadowAndGrowsWithSize()
    {
        using var none = RenderPreviewCard(0, out var bounds);
        using var small = RenderPreviewCard(4, out _);
        using var large = RenderPreviewCard(24, out _);
        var outer = Rectangle.Inflate(bounds, 60, 60);
        var cardMargin = Rectangle.Inflate(bounds, 2, 2);

        var noneOutside = CountNonTransparent(none, outer) - CountNonTransparent(none, cardMargin);
        var smallOutside = CountNonTransparent(small, outer) - CountNonTransparent(small, cardMargin);
        var largeOutside = CountNonTransparent(large, outer) - CountNonTransparent(large, cardMargin);

        Assert.Equal(0, noneOutside);
        Assert.True(smallOutside > 0);
        Assert.True(largeOutside > smallOutside);

        // 默认阴影为黑色，只有透明度衰减，没有彩色发光或边框。
        var hasSoftAlpha = false;
        for (var y = outer.Top; y < outer.Bottom; y++)
        {
            for (var x = outer.Left; x < outer.Right; x++)
            {
                if (cardMargin.Contains(x, y))
                {
                    continue;
                }

                var pixel = large.GetPixel(x, y);
                if (pixel.A == 0)
                {
                    continue;
                }

                Assert.Equal(0, pixel.R);
                Assert.Equal(0, pixel.G);
                Assert.Equal(0, pixel.B);
                hasSoftAlpha |= pixel.A < 255;
            }
        }

        Assert.True(hasSoftAlpha);
    }

    [Fact]
    public void Shadow_UsesConfiguredColor()
    {
        using var bitmap = RenderPreviewCard(24, out var bounds, shadowColor: "#FF0000");
        var outer = Rectangle.Inflate(bounds, 60, 60);
        var cardMargin = Rectangle.Inflate(bounds, 2, 2);
        var hasRedShadow = false;

        for (var y = outer.Top; y < outer.Bottom; y++)
        {
            for (var x = outer.Left; x < outer.Right; x++)
            {
                if (cardMargin.Contains(x, y))
                {
                    continue;
                }

                var pixel = bitmap.GetPixel(x, y);
                if (pixel.A == 0)
                {
                    continue;
                }

                Assert.InRange(pixel.R, 240, 255);
                Assert.InRange(pixel.G, 0, 5);
                Assert.InRange(pixel.B, 0, 5);
                hasRedShadow = true;
            }
        }

        Assert.True(hasRedShadow);
    }

    [Fact]
    public void ShadowBlur_ExtendsSoftEdgeBeyondHardShadow()
    {
        using var hard = RenderPreviewCard(8, out var bounds, shadowBlur: 0);
        using var soft = RenderPreviewCard(8, out _, shadowBlur: 24);
        var outer = Rectangle.Inflate(bounds, 60, 60);
        var nearCard = Rectangle.Inflate(bounds, 12, 12);

        var hardFar = CountNonTransparent(hard, outer) - CountNonTransparent(hard, nearCard);
        var softFar = CountNonTransparent(soft, outer) - CountNonTransparent(soft, nearCard);

        Assert.Equal(0, hardFar);
        Assert.True(softFar > 0);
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
            ShadowSize = 0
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
                ShadowSize = 0,
                HideIcon = hideIcon,
                HideText = hideText
            };
            renderer.ApplySettings(new LevelOsdUiSettings { Volume = card, Brightness = card });
            var (width, height) = renderer.GetEffectiveSize();
            var bounds = new Rectangle(20, 20, width, height);
            using var bitmap = new Bitmap(bounds.Right + 20, bounds.Bottom + 20);
            using var graphics = Graphics.FromImage(bitmap);
            renderer.RenderPreview(graphics, bounds, LevelOsdKind.Volume, 72);

            var accentPixels = 0;
            for (var y = bounds.Top; y < bounds.Bottom; y++)
            {
                for (var x = bounds.Left; x < bounds.Right; x++)
                {
                    var pixel = bitmap.GetPixel(x, y);
                    if (pixel.R > 200 && pixel.G < 50 && pixel.B < 50)
                    {
                        accentPixels++;
                    }
                }
            }

            Assert.True(accentPixels > 0, $"{theme} hideIcon={hideIcon} hideText={hideText} should keep progress accent");
        }
    }

    private static LevelOsdUiSettings CreateSettings(
        int shadowSize,
        int shadowBlur = 8,
        string shadowColor = "#000000",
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
            ShadowSize = shadowSize,
            ShadowBlur = shadowBlur,
            ShadowColor = shadowColor,
            HideIcon = hideIcon,
            HideText = hideText
        };
        return new LevelOsdUiSettings { Volume = card, Brightness = card };
    }

    private static Bitmap RenderPreviewCard(
        int shadowSize,
        out Rectangle bounds,
        int shadowBlur = 8,
        string shadowColor = "#000000")
    {
        const int margin = 60;
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(CreateSettings(shadowSize, shadowBlur, shadowColor));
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
}
