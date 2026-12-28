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
    public void RecoverAtStartup_RestoresSettingsAndExtensionsAndRemovesStashRoot()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StashPath)!);
        File.WriteAllText(StashPath, "{\"schemaVersion\":1}");
        var stashExtensions = AppPaths.PortableUpdateStashExtensionsDirectory;
        Directory.CreateDirectory(Path.Combine(stashExtensions, "demo"));
        File.WriteAllText(Path.Combine(stashExtensions, "demo", "extension.json"), "{}");

        var result = PortableUpdateStash.RecoverAtStartup();

        Assert.Equal(PortableUpdateStashRecoveryOutcome.Restored, result.Outcome);
        Assert.NotNull(result.Extensions);
        Assert.Equal(PortableUpdateStashRecoveryOutcome.Restored, result.Extensions!.Outcome);
        Assert.Equal(Path.Combine(ProgramDirectory, "extensions"), result.Extensions.DestinationPath);
        Assert.True(File.Exists(ProgramSettingsPath));
        Assert.True(File.Exists(Path.Combine(ProgramDirectory, "extensions", "demo", "extension.json")));
        Assert.False(Directory.Exists(AppPaths.PortableUpdateStashDirectory));
    }

    [Fact]
    public void RecoverAtStartup_RestoresExtensionsOnlyWhenNoSettingsStashExists()
    {
        var stashExtensions = AppPaths.PortableUpdateStashExtensionsDirectory;
        Directory.CreateDirectory(Path.Combine(stashExtensions, "demo"));
        File.WriteAllText(Path.Combine(stashExtensions, "demo", "note.txt"), "stash");

        var result = PortableUpdateStash.RecoverAtStartup();

        Assert.Equal(PortableUpdateStashRecoveryOutcome.None, result.Outcome);
        Assert.Equal(PortableUpdateStashRecoveryOutcome.Restored, result.Extensions?.Outcome);
        Assert.False(File.Exists(ProgramSettingsPath));
        Assert.Equal(
            "stash",
            File.ReadAllText(Path.Combine(ProgramDirectory, "extensions", "demo", "note.txt")));
        Assert.False(Directory.Exists(AppPaths.PortableUpdateStashDirectory));
    }

    [Fact]
    public void RecoverAtStartup_KeepsExistingExtensionsAndClearsStash()
    {
        Directory.CreateDirectory(Path.Combine(ProgramDirectory, "extensions", "existing"));
        File.WriteAllText(Path.Combine(ProgramDirectory, "extensions", "existing", "note.txt"), "existing");
        var stashExtensions = AppPaths.PortableUpdateStashExtensionsDirectory;
        Directory.CreateDirectory(Path.Combine(stashExtensions, "stashed"));
        File.WriteAllText(Path.Combine(stashExtensions, "stashed", "note.txt"), "stash");

        var result = PortableUpdateStash.RecoverAtStartup();

        Assert.Equal(PortableUpdateStashRecoveryOutcome.KeptExisting, result.Extensions?.Outcome);
        Assert.False(Directory.Exists(Path.Combine(ProgramDirectory, "extensions", "stashed")));
        Assert.Equal(
            "existing",
            File.ReadAllText(Path.Combine(ProgramDirectory, "extensions", "existing", "note.txt")));
        Assert.False(Directory.Exists(AppPaths.PortableUpdateStashDirectory));
    }

    [Fact]
    public void RecoverAtStartup_ExtensionsFailureKeepsExtensionsStashAndStillRecoversSettings()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StashPath)!);
        File.WriteAllText(StashPath, "stash-settings");
        var stashExtensions = AppPaths.PortableUpdateStashExtensionsDirectory;
        Directory.CreateDirectory(Path.Combine(stashExtensions, "demo"));
        File.WriteAllText(Path.Combine(stashExtensions, "demo", "note.txt"), "stash-extension");
        File.WriteAllText(Path.Combine(ProgramDirectory, "extensions"), "blocking-file");

        var result = PortableUpdateStash.RecoverAtStartup();

        Assert.Equal(PortableUpdateStashRecoveryOutcome.Restored, result.Outcome);
        Assert.NotNull(result.Extensions);
        Assert.Equal(PortableUpdateStashRecoveryOutcome.Failed, result.Extensions!.Outcome);
        Assert.NotNull(result.Extensions.ErrorMessage);
        Assert.Equal("stash-settings", File.ReadAllText(ProgramSettingsPath));
        Assert.False(File.Exists(StashPath));
        Assert.Equal(
            "stash-extension",
            File.ReadAllText(Path.Combine(stashExtensions, "demo", "note.txt")));
        Assert.Equal("blocking-file", File.ReadAllText(Path.Combine(ProgramDirectory, "extensions")));
        Assert.Empty(Directory.GetDirectories(ProgramDirectory, ".wugesture-extensions-stash-*"));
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
