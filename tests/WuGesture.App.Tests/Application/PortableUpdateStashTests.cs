using WuGesture.App;

namespace WuGesture.App.Tests;

[Collection("PortableMode")]
public sealed class PortableUpdateStashTests : IDisposable
{
    private readonly TemporaryDirectory temp = new("WuGesture.StashTests");

    public PortableUpdateStashTests()
    {
        Directory.CreateDirectory(ProgramDirectory);
        AppPaths.ConfigureForTests(LocalRoot, RoamingRoot, ProgramDirectory);
    }

    public void Dispose()
    {
        AppPaths.ResetForTests();
        temp.Dispose();
    }

    private string LocalRoot => Path.Combine(temp.Path, "Local", "WuGesture");

    private string RoamingRoot => Path.Combine(temp.Path, "Roaming", "WuGesture");

    private string ProgramDirectory => Path.Combine(temp.Path, "Program");

    private string ProgramSettingsPath => Path.Combine(ProgramDirectory, "wugesture.settings.json");

    private string StashPath => AppPaths.PortableUpdateStashFilePath;

    [Fact]
    public void RecoverAtStartup_RestoresStashIntoExecutableRootAndRemovesStash()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StashPath)!);
        File.WriteAllText(StashPath, "{\"schemaVersion\":1}");

        var result = PortableUpdateStash.RecoverAtStartup();

        Assert.Equal(PortableUpdateStashRecoveryOutcome.Restored, result.Outcome);
        Assert.Equal(ProgramSettingsPath, result.DestinationPath);
        Assert.Equal("{\"schemaVersion\":1}", File.ReadAllText(ProgramSettingsPath));
        Assert.False(File.Exists(StashPath));
        Assert.False(Directory.Exists(Path.GetDirectoryName(StashPath)!));
        Assert.True(AppPaths.IsPortable);
    }

    [Fact]
    public void RecoverAtStartup_KeepsExistingSettingsAndClearsStash()
    {
        File.WriteAllText(ProgramSettingsPath, "existing-settings");
        Directory.CreateDirectory(Path.GetDirectoryName(StashPath)!);
        File.WriteAllText(StashPath, "stale-stash");

        var result = PortableUpdateStash.RecoverAtStartup();

        Assert.Equal(PortableUpdateStashRecoveryOutcome.KeptExisting, result.Outcome);
        Assert.Equal("existing-settings", File.ReadAllText(ProgramSettingsPath));
        Assert.False(File.Exists(StashPath));
    }

    [Fact]
    public void RecoverAtStartup_ReturnsNoneWhenNoStashExists()
    {
        var result = PortableUpdateStash.RecoverAtStartup();

        Assert.Equal(PortableUpdateStashRecoveryOutcome.None, result.Outcome);
        Assert.False(File.Exists(ProgramSettingsPath));
    }

    [Fact]
    public void RecoverAtStartup_FailureKeepsStashAndDoesNotThrow()
    {
        Directory.CreateDirectory(ProgramSettingsPath);
        Directory.CreateDirectory(Path.GetDirectoryName(StashPath)!);
        File.WriteAllText(StashPath, "stash-content");

        var result = PortableUpdateStash.RecoverAtStartup();

        Assert.Equal(PortableUpdateStashRecoveryOutcome.Failed, result.Outcome);
        Assert.NotNull(result.ErrorMessage);
        Assert.True(File.Exists(StashPath));
        Assert.Equal("stash-content", File.ReadAllText(StashPath));
        Assert.Empty(Directory.GetFiles(ProgramDirectory, ".wugesture-stash-*.tmp"));
    }
}
