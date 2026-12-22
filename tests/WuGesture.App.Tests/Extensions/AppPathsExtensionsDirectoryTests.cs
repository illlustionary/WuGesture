using WuGesture.App;

namespace WuGesture.App.Tests.Extensions;

[Collection("Extensions")]
public sealed class AppPathsExtensionsDirectoryTests : IDisposable
{
    private readonly TemporaryDirectory temp = new("WuGesture.ExtensionsPaths");

    public void Dispose()
    {
        AppPaths.ResetForTests();
        temp.Dispose();
    }

    [Fact]
    public void ExtensionsDirectory_FollowsConfigDataDirectoryInStandardAndPortableModes()
    {
        var localRoot = Path.Combine(temp.Path, "Local", "WuGesture");
        var roamingRoot = Path.Combine(temp.Path, "Roaming", "WuGesture");
        var programDirectory = Path.Combine(temp.Path, "Program");
        Directory.CreateDirectory(programDirectory);
        AppPaths.ConfigureForTests(localRoot, roamingRoot, programDirectory);

        Assert.False(AppPaths.IsPortable);
        Assert.Equal(Path.Combine(roamingRoot, "extensions"), AppPaths.ExtensionsDirectory);

        File.WriteAllText(Path.Combine(programDirectory, "wugesture.settings.json"), "{}");

        Assert.True(AppPaths.IsPortable);
        Assert.Equal(Path.Combine(programDirectory, "extensions"), AppPaths.ExtensionsDirectory);
    }
}
