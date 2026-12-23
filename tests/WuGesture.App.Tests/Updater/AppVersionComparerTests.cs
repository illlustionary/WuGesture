using WuGesture.App.Updater;

namespace WuGesture.App.Tests;

public sealed class AppVersionComparerTests
{
    [Theory]
    [InlineData("1.0.0", "1.0.0")]
    [InlineData(" v2.0 ", "2.0")]
    [InlineData("V1.2.3.4", "1.2.3.4")]
    [InlineData("v1.4.0+build.5", "1.4.0")]
    [InlineData("1.4.0+build-5", "1.4.0")]
    public void TryParseVersion_AcceptsReleaseTagForms(string tag, string expected)
    {
        var parsed = AppVersionComparer.TryParseVersion(tag, out var version);

        Assert.True(parsed);
        Assert.Equal(Version.Parse(expected), version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("latest")]
    [InlineData("v1.4.0-beta.1")]
    [InlineData("1.4.0-rc1")]
    [InlineData("1")]
    [InlineData("1.2.3.4.5")]
    [InlineData(null)]
    public void TryParseVersion_RejectsPrereleaseAndInvalidTags(string? tag)
    {
        Assert.False(AppVersionComparer.TryParseVersion(tag, out _));
    }

    [Fact]
    public void IsNewerVersion_ComparesAllComponentsAndTreatsMissingPartsAsZero()
    {
        Assert.True(AppVersionComparer.IsNewerVersion(new Version(1, 3, 10), new Version(1, 3, 11)));
        Assert.True(AppVersionComparer.IsNewerVersion(new Version(1, 3, 10, 0), new Version(1, 3, 10, 1)));
        Assert.True(AppVersionComparer.IsNewerVersion(new Version(1, 3, 10), new Version(1, 3, 11, 0)));
        Assert.False(AppVersionComparer.IsNewerVersion(new Version(1, 3, 10, 0), new Version(1, 3, 10)));
        Assert.False(AppVersionComparer.IsNewerVersion(new Version(1, 3, 10), new Version(1, 3, 10, 0)));
        Assert.False(AppVersionComparer.IsNewerVersion(new Version(1, 3, 10), new Version(1, 3, 9)));
        Assert.False(AppVersionComparer.IsNewerVersion(new Version(2, 0), new Version(1, 9, 9, 9)));
    }
}
