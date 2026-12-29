using System.Drawing;

namespace WuGesture.App.Tests;

[Collection("OverlayRendering")]
public sealed class LevelOsdSizingTests
{
    [Theory]
    [InlineData("classic", 260, 120)]
    [InlineData("expressive", 292, 156)]
    [InlineData("fluent", 320, 64)]
    [InlineData("minimal", 312, 54)]
    [InlineData("segmented", 184, 144)]
    [InlineData("ring", 168, 168)]
    public void EffectiveSize_AutoWidthUsesPresetWidthAndHeightPercentUsesPresetHeight(
        string theme,
        int presetWidth,
        int presetHeight)
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);

        foreach (var percent in new[] { 50, 100, 150, 200 })
        {
            renderer.ApplySettings(new LevelOsdUiSettings
            {
                Volume = new LevelOsdCardUiSettings
                {
                    AppearanceTheme = theme,
                    Width = 400,
                    AutoWidth = true,
                    HeightPercent = percent
                }
            });

            var expectedHeight = Math.Max(1, (int)Math.Round(presetHeight * percent / 100d));
            Assert.Equal((presetWidth, expectedHeight), renderer.GetEffectiveSize());
        }
    }

    [Theory]
    [InlineData("classic", 120)]
    [InlineData("expressive", 156)]
    [InlineData("fluent", 64)]
    [InlineData("minimal", 54)]
    [InlineData("segmented", 144)]
    [InlineData("ring", 168)]
    public void EffectiveSize_AutoWidthFalseUsesManualWidthAndKeepsPercentageHeight(
        string theme,
        int presetHeight)
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings
            {
                AppearanceTheme = theme,
                Width = 333,
                AutoWidth = false,
                HeightPercent = 150
            }
        });

        var (width, height) = renderer.GetEffectiveSize();
        Assert.Equal(333, width);
        Assert.Equal((int)Math.Round(presetHeight * 150 / 100d), height);
    }

    [Theory]
    [InlineData(50, 120)]
    [InlineData(120, 120)]
    [InlineData(333, 333)]
    [InlineData(480, 480)]
    [InlineData(999, 480)]
    public void EffectiveSize_AutoWidthFalseClampsManualWidthToContractRange(int configuredWidth, int expectedWidth)
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings
            {
                AppearanceTheme = "classic",
                Width = configuredWidth,
                AutoWidth = false,
                HeightPercent = 100
            }
        });

        var (width, height) = renderer.GetEffectiveSize();
        Assert.Equal(expectedWidth, width);
        Assert.Equal(120, height);
    }

    [Theory]
    [InlineData(10, 50)]
    [InlineData(50, 50)]
    [InlineData(100, 100)]
    [InlineData(150, 150)]
    [InlineData(200, 200)]
    [InlineData(999, 200)]
    public void EffectiveSize_ClampsHeightPercentToFiftyThroughTwoHundred(int configuredPercent, int effectivePercent)
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings
            {
                AppearanceTheme = "classic",
                AutoWidth = true,
                HeightPercent = configuredPercent
            }
        });

        var (width, height) = renderer.GetEffectiveSize();
        Assert.Equal(260, width);
        Assert.Equal((int)Math.Round(120 * effectivePercent / 100d), height);
    }

    [Fact]
    public void EffectiveSize_DefaultsToPresetWidthAndHeightPercentHundred()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings());

        Assert.Equal((260, 120), renderer.GetEffectiveSize());
    }

    [Fact]
    public void EffectiveSize_RendererHonorsLegacyAutoSizeWhenAutoWidthMissing()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings
            {
                AppearanceTheme = "classic",
                Width = 333,
                LegacyAutoSize = false,
                HeightPercent = 100
            }
        });

        Assert.Equal((333, 120), renderer.GetEffectiveSize());
    }

    [Fact]
    public void EffectiveSize_AppliesDpiScaleToPresetWidthAndPercentageHeight()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1.5f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings
            {
                AppearanceTheme = "classic",
                AutoWidth = true,
                HeightPercent = 150
            }
        });

        Assert.Equal((390, 270), renderer.GetEffectiveSize());
    }

    [Fact]
    public void EffectiveSize_DrivesPreviewAndFinalBounds()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings
            {
                AppearanceTheme = "classic",
                Width = 320,
                AutoWidth = false,
                HeightPercent = 150
            }
        });
        var workArea = new Rectangle(0, 0, 1920, 1080);

        Assert.Equal((320, 180), renderer.GetEffectiveSize());
        Assert.Equal(new Size(320, 180), renderer.ComputePreviewBounds(workArea, workArea, 0, 0).Size);
        Assert.True(renderer.ShowAt(new LevelOsdRequest(LevelOsdKind.Volume, 50, false), new Point(500, 500)));
        var bounds = renderer.ComputeBounds(workArea, workArea);
        Assert.NotNull(bounds);
        Assert.Equal(new Size(320, 180), bounds!.Value.Size);
    }

    [Theory]
    [InlineData(-100, 0)]
    [InlineData(0, 0)]
    [InlineData(300, 300)]
    [InlineData(5000, 5000)]
    [InlineData(5001, 5000)]
    [InlineData(9999, 5000)]
    public void NormalizeCard_ClampsDisplayDurationToZeroThroughFiveThousand(
        int configuredDuration,
        int effectiveDuration)
    {
        var card = GestureConfigNormalizer.NormalizeLevelOsdCard(
            new LevelOsdCardUiSettings { DisplayDurationMs = configuredDuration },
            brightness: false);

        Assert.Equal(effectiveDuration, card.DisplayDurationMs);
    }

    [Fact]
    public void NormalizeCard_DefaultsDisplayDurationToThreeHundred()
    {
        var missingCard = GestureConfigNormalizer.NormalizeLevelOsdCard(null, brightness: true);

        Assert.Equal(300, new LevelOsdCardUiSettings().DisplayDurationMs);
        Assert.Equal(300, missingCard.DisplayDurationMs);
    }
}
