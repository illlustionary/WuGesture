using WuGesture.App;
using WuGesture.App.Configuration;

namespace WuGesture.App.Tests;

[CollectionDefinition("PortableMode", DisableParallelization = true)]
public sealed class PortableModeTestSuite
{
}

[Collection("PortableMode")]
public sealed class PortableModeTests : IDisposable
{
    private readonly TemporaryDirectory temp = new("WuGesture.PortableTests");

    public PortableModeTests()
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

    private string RoamingSettingsPath => Path.Combine(RoamingRoot, "wugesture.settings.json");

    [Fact]
    public void StandardMode_UsesFixedInstanceNamesAndRoamingSettingsPaths()
    {
        Assert.False(AppPaths.IsPortable);
        Assert.Equal(RoamingRoot, AppPaths.ConfigDataDirectory);
        Assert.Equal(RoamingSettingsPath, AppPaths.GetSettingsFilePath());
        Assert.Equal(
            ProgramSettingsPath,
            AppPaths.PortableSettingsFilePath);
        Assert.Equal(AppPaths.GetSettingsFilePath(), new GestureConfigStore().ConfigPath);
        Assert.Equal(AppPaths.GetSettingsFilePath(), new WindowStateStore().FilePath);
        Assert.Equal(@"Local\WuGesture.SingleInstance", AppIdentity.SingleInstanceMutexName);
        Assert.Equal(@"Local\WuGesture.ShowExistingInstance", AppIdentity.ShowExistingInstanceEventName);
        Assert.Equal(@"Local\WuGesture.ExitRequestedCompleted", AppIdentity.ExitRequestedCompletedEventName);
        Assert.Equal(AppPaths.GetLocalAppDataPath("WebView2"), WebViewHostContract.ResolveUserDataFolder());
        Assert.Equal(WebViewHostContract.ResolveUserDataFolder(), WebViewHostContract.UserDataFolderPath);
    }

    [Fact]
    public void PortableMode_UsesExecutableRootSettingsFileAndDerivesInstanceAndProfileNames()
    {
        File.WriteAllText(ProgramSettingsPath, "{\"schemaVersion\":1}");

        Assert.True(AppPaths.IsPortable);
        Assert.Equal(ProgramDirectory, AppPaths.ConfigDataDirectory);
        Assert.Equal(ProgramSettingsPath, AppPaths.GetSettingsFilePath());
        Assert.Equal(AppPaths.GetSettingsFilePath(), new GestureConfigStore().ConfigPath);
        Assert.Equal(AppPaths.GetSettingsFilePath(), new WindowStateStore().FilePath);

        var key = AppPaths.GetDataDirectoryKey();
        Assert.Matches("^[0-9a-f]{16}$", key);
        Assert.Equal(key, AppPaths.GetDataDirectoryKey());

        Assert.Equal($@"Local\WuGesture.SingleInstance.{key}", AppIdentity.SingleInstanceMutexName);
        Assert.Equal($@"Local\WuGesture.ShowExistingInstance.{key}", AppIdentity.ShowExistingInstanceEventName);
        Assert.Equal($@"Local\WuGesture.ShowExistingInstanceCompleted.{key}", AppIdentity.ShowExistingInstanceCompletedEventName);
        Assert.Equal($@"Local\WuGesture.ExitRequested.{key}", AppIdentity.ExitRequestedEventName);
        Assert.Equal($@"Local\WuGesture.ExitRequestedCompleted.{key}", AppIdentity.ExitRequestedCompletedEventName);
        Assert.All(
            new[]
            {
                AppIdentity.SingleInstanceMutexName,
                AppIdentity.ShowExistingInstanceEventName,
                AppIdentity.ShowExistingInstanceCompletedEventName,
                AppIdentity.ExitRequestedEventName,
                AppIdentity.ExitRequestedCompletedEventName
            },
            name =>
            {
                Assert.True(name.Length <= 260);
                Assert.StartsWith(@"Local\WuGesture.", name);
                Assert.DoesNotContain(" ", name);
            });

        var profile = WebViewHostContract.ResolveUserDataFolder();
        Assert.Equal(AppPaths.GetLocalAppDataPath($"WebView2-{key}"), profile);
        Assert.NotEqual(AppPaths.GetLocalAppDataPath("WebView2"), profile);
    }

    [Fact]
    public void DifferentDataDirectories_ProduceDifferentInstanceAndProfileNames()
    {
        File.WriteAllText(ProgramSettingsPath, "{}");
        var firstKey = AppPaths.GetDataDirectoryKey();

        var secondProgram = Path.Combine(temp.Path, "Program2");
        Directory.CreateDirectory(secondProgram);
        AppPaths.ConfigureForTests(LocalRoot, RoamingRoot, secondProgram);
        File.WriteAllText(Path.Combine(secondProgram, "wugesture.settings.json"), "{}");

        var secondKey = AppPaths.GetDataDirectoryKey();
        Assert.NotEqual(firstKey, secondKey);
        Assert.NotEqual(
            AppPaths.GetLocalAppDataPath($"WebView2-{firstKey}"),
            AppPaths.GetLocalAppDataPath($"WebView2-{secondKey}"));
    }

    [Fact]
    public void PendingMarker_TakesPrecedenceOverPortableSettingsFilePresence()
    {
        File.WriteAllText(ProgramSettingsPath, "{}");
        Directory.CreateDirectory(AppPaths.LocalAppDataRoot);
        File.WriteAllText(AppPaths.PortableSwitchMarkerPath, PortableMode.StandardTarget);
        Assert.False(AppPaths.IsPortable);

        File.Delete(ProgramSettingsPath);
        File.WriteAllText(AppPaths.PortableSwitchMarkerPath, PortableMode.PortableTarget);
        Assert.True(AppPaths.IsPortable);
    }

    [Fact]
    public void InitializeAtStartup_EnablesPortableModeAndMovesSettingsFileToExecutableRoot()
    {
        Directory.CreateDirectory(RoamingRoot);
        File.WriteAllText(RoamingSettingsPath, "{\"schemaVersion\":1}");
        WriteMarker(PortableMode.PortableTarget);

        var result = PortableMode.InitializeAtStartup();

        Assert.True(result.HasPendingSwitch);
        Assert.True(result.Succeeded);
        Assert.Null(result.ErrorMessage);
        Assert.True(AppPaths.IsPortable);
        Assert.Equal("{\"schemaVersion\":1}", File.ReadAllText(ProgramSettingsPath));
        Assert.False(File.Exists(RoamingSettingsPath));
        Assert.False(Directory.Exists(RoamingRoot));
        Assert.False(Directory.Exists(Path.Combine(ProgramDirectory, "data")));
        Assert.False(File.Exists(AppPaths.PortableSwitchMarkerPath));
    }

    [Fact]
    public void InitializeAtStartup_CreatesDefaultSettingsWhenEnablingWithMissingSource()
    {
        WriteMarker(PortableMode.PortableTarget);

        var result = PortableMode.InitializeAtStartup();

        Assert.True(result.Succeeded);
        Assert.True(AppPaths.IsPortable);
        Assert.True(File.Exists(ProgramSettingsPath));
        Assert.Equal(
            GestureConfigContract.Schema.CurrentVersion,
            new GestureConfigStore(ProgramSettingsPath).LoadOrCreate().Config.SchemaVersion);
        Assert.False(File.Exists(AppPaths.PortableSwitchMarkerPath));
    }

    [Fact]
    public void InitializeAtStartup_EnablesPortableModeAndMovesExtensionsDirectory()
    {
        Directory.CreateDirectory(Path.Combine(RoamingRoot, "extensions", "demo"));
        File.WriteAllText(Path.Combine(RoamingRoot, "extensions", "demo", "extension.json"), "{\"id\":\"demo\"}");
        File.WriteAllText(Path.Combine(RoamingRoot, "extensions", "demo", "Demo.dll"), "binary");
        File.WriteAllText(RoamingSettingsPath, "{\"schemaVersion\":1}");
        WriteMarker(PortableMode.PortableTarget);

        var result = PortableMode.InitializeAtStartup();

        Assert.True(result.Succeeded);
        Assert.True(AppPaths.IsPortable);
        var destination = Path.Combine(ProgramDirectory, "extensions", "demo");
        Assert.Equal("{\"id\":\"demo\"}", File.ReadAllText(Path.Combine(destination, "extension.json")));
        Assert.Equal("binary", File.ReadAllText(Path.Combine(destination, "Demo.dll")));
        Assert.False(Directory.Exists(Path.Combine(RoamingRoot, "extensions")));
        Assert.False(Directory.Exists(RoamingRoot));
    }

    [Fact]
    public void InitializeAtStartup_DisablesPortableModeAndMovesExtensionsBackToRoaming()
    {
        File.WriteAllText(ProgramSettingsPath, "portable-settings");
        var source = Path.Combine(ProgramDirectory, "extensions", "demo");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "extension.json"), "{\"id\":\"demo\"}");
        WriteMarker(PortableMode.StandardTarget);

        var result = PortableMode.InitializeAtStartup();

        Assert.True(result.Succeeded);
        Assert.False(AppPaths.IsPortable);
        Assert.False(File.Exists(ProgramSettingsPath));
        Assert.False(Directory.Exists(Path.Combine(ProgramDirectory, "extensions")));
        Assert.Equal(
            "{\"id\":\"demo\"}",
            File.ReadAllText(Path.Combine(RoamingRoot, "extensions", "demo", "extension.json")));
    }

    [Fact]
    public void InitializeAtStartup_EnableMergesExtensionsAndPreservesDestinationOnlyEntries()
    {
        Directory.CreateDirectory(RoamingRoot);
        File.WriteAllText(RoamingSettingsPath, "{\"schemaVersion\":1}");
        Directory.CreateDirectory(Path.Combine(RoamingRoot, "extensions", "shared"));
        File.WriteAllText(Path.Combine(RoamingRoot, "extensions", "shared", "version.txt"), "new");
        Directory.CreateDirectory(Path.Combine(RoamingRoot, "extensions", "source-only"));
        File.WriteAllText(Path.Combine(RoamingRoot, "extensions", "source-only", "note.txt"), "source");
        Directory.CreateDirectory(Path.Combine(ProgramDirectory, "extensions", "shared"));
        File.WriteAllText(Path.Combine(ProgramDirectory, "extensions", "shared", "version.txt"), "old");
        Directory.CreateDirectory(Path.Combine(ProgramDirectory, "extensions", "destination-only"));
        File.WriteAllText(Path.Combine(ProgramDirectory, "extensions", "destination-only", "note.txt"), "target");
        WriteMarker(PortableMode.PortableTarget);

        var result = PortableMode.InitializeAtStartup();

        Assert.True(result.Succeeded);
        Assert.Equal(
            "new",
            File.ReadAllText(Path.Combine(ProgramDirectory, "extensions", "shared", "version.txt")));
        Assert.Equal(
            "source",
            File.ReadAllText(Path.Combine(ProgramDirectory, "extensions", "source-only", "note.txt")));
        Assert.Equal(
            "target",
            File.ReadAllText(Path.Combine(ProgramDirectory, "extensions", "destination-only", "note.txt")));
        Assert.False(Directory.Exists(Path.Combine(RoamingRoot, "extensions")));
        Assert.False(Directory.Exists(RoamingRoot));
    }

    [Fact]
    public void InitializeAtStartup_EnableExtensionFailureRollsBackSettingsAndKeepsSourceExtensions()
    {
        Directory.CreateDirectory(RoamingRoot);
        File.WriteAllText(RoamingSettingsPath, "original");
        Directory.CreateDirectory(Path.Combine(RoamingRoot, "extensions", "demo"));
        File.WriteAllText(
            Path.Combine(RoamingRoot, "extensions", "demo", "extension.json"),
            "source-extension");
        File.WriteAllText(Path.Combine(ProgramDirectory, "extensions"), "blocking-file");
        WriteMarker(PortableMode.PortableTarget);

        var result = PortableMode.InitializeAtStartup();

        Assert.True(result.HasPendingSwitch);
        Assert.False(result.Succeeded);
        Assert.NotNull(result.ErrorMessage);
        Assert.Equal("original", File.ReadAllText(RoamingSettingsPath));
        Assert.False(File.Exists(ProgramSettingsPath));
        Assert.Equal(
            "source-extension",
            File.ReadAllText(Path.Combine(RoamingRoot, "extensions", "demo", "extension.json")));
        Assert.Equal("blocking-file", File.ReadAllText(Path.Combine(ProgramDirectory, "extensions")));
        Assert.False(AppPaths.IsPortable);
        Assert.False(File.Exists(AppPaths.PortableSwitchMarkerPath));
    }

    [Fact]
    public void InitializeAtStartup_DisableExtensionFailureRollsBackSettingsAndKeepsPortableExtensions()
    {
        File.WriteAllText(ProgramSettingsPath, "portable-settings");
        Directory.CreateDirectory(Path.Combine(ProgramDirectory, "extensions", "demo"));
        File.WriteAllText(
            Path.Combine(ProgramDirectory, "extensions", "demo", "extension.json"),
            "portable-extension");
        Directory.CreateDirectory(RoamingRoot);
        File.WriteAllText(Path.Combine(RoamingRoot, "extensions"), "blocking-file");
        WriteMarker(PortableMode.StandardTarget);

        var result = PortableMode.InitializeAtStartup();

        Assert.True(result.HasPendingSwitch);
        Assert.False(result.Succeeded);
        Assert.Equal("portable-settings", File.ReadAllText(ProgramSettingsPath));
        Assert.False(File.Exists(RoamingSettingsPath));
        Assert.Equal(
            "portable-extension",
            File.ReadAllText(Path.Combine(ProgramDirectory, "extensions", "demo", "extension.json")));
        Assert.Equal("blocking-file", File.ReadAllText(Path.Combine(RoamingRoot, "extensions")));
        Assert.True(AppPaths.IsPortable);
        Assert.False(File.Exists(AppPaths.PortableSwitchMarkerPath));
    }

    [Fact]
    public void InitializeAtStartup_KeepsRoamingDirectoryThatStillContainsOtherFiles()
    {
        Directory.CreateDirectory(RoamingRoot);
        File.WriteAllText(RoamingSettingsPath, "config");
        File.WriteAllText(Path.Combine(RoamingRoot, "wugesture.settings.backup-1.json"), "backup");
        WriteMarker(PortableMode.PortableTarget);

        var result = PortableMode.InitializeAtStartup();

        Assert.True(result.Succeeded);
        Assert.True(Directory.Exists(RoamingRoot));
        Assert.Equal("backup", File.ReadAllText(Path.Combine(RoamingRoot, "wugesture.settings.backup-1.json")));
        Assert.False(File.Exists(RoamingSettingsPath));
        Assert.Equal("config", File.ReadAllText(ProgramSettingsPath));
    }

    [Fact]
    public void InitializeAtStartup_EnableFailureRollsBackAndClearsMarker()
    {
        Directory.CreateDirectory(RoamingRoot);
        File.WriteAllText(RoamingSettingsPath, "original");
        Directory.CreateDirectory(ProgramSettingsPath);
        WriteMarker(PortableMode.PortableTarget);

        var result = PortableMode.InitializeAtStartup();

        Assert.True(result.HasPendingSwitch);
        Assert.False(result.Succeeded);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("已回滚", result.ErrorMessage);
        Assert.Equal("original", File.ReadAllText(RoamingSettingsPath));
        Assert.False(AppPaths.IsPortable);
        Assert.False(File.Exists(AppPaths.PortableSwitchMarkerPath));
        Assert.True(Directory.Exists(ProgramSettingsPath));
    }

    [Fact]
    public void InitializeAtStartup_DisablesPortableModeAndMovesSettingsBackToRoaming()
    {
        File.WriteAllText(ProgramSettingsPath, "portable-settings");
        WriteMarker(PortableMode.StandardTarget);

        var result = PortableMode.InitializeAtStartup();

        Assert.True(result.HasPendingSwitch);
        Assert.True(result.Succeeded);
        Assert.False(AppPaths.IsPortable);
        Assert.False(File.Exists(ProgramSettingsPath));
        Assert.True(Directory.Exists(ProgramDirectory));
        Assert.Equal("portable-settings", File.ReadAllText(RoamingSettingsPath));
        Assert.False(File.Exists(Path.Combine(RoamingRoot, "window-state.json")));
        Assert.False(File.Exists(AppPaths.PortableSwitchMarkerPath));
    }

    [Fact]
    public void InitializeAtStartup_DisableFailureRollsBackAndStaysPortable()
    {
        File.WriteAllText(ProgramSettingsPath, "portable-settings");
        Directory.CreateDirectory(RoamingRoot);
        Directory.CreateDirectory(RoamingSettingsPath);
        WriteMarker(PortableMode.StandardTarget);

        var result = PortableMode.InitializeAtStartup();

        Assert.True(result.HasPendingSwitch);
        Assert.False(result.Succeeded);
        Assert.Contains("已回滚", result.ErrorMessage);
        Assert.Equal("portable-settings", File.ReadAllText(ProgramSettingsPath));
        Assert.True(AppPaths.IsPortable);
        Assert.False(File.Exists(AppPaths.PortableSwitchMarkerPath));
    }

    [Fact]
    public void InitializeAtStartup_DisableWithMissingSourceStillClearsMarker()
    {
        WriteMarker(PortableMode.StandardTarget);

        var result = PortableMode.InitializeAtStartup();

        Assert.True(result.Succeeded);
        Assert.False(AppPaths.IsPortable);
        Assert.False(File.Exists(AppPaths.PortableSwitchMarkerPath));
    }

    [Fact]
    public void TryRequestSwitch_WritesMarkerWhenProgramDirectoryIsWritable()
    {
        var succeeded = PortableMode.TryRequestSwitch(enable: true, out var error);

        Assert.True(succeeded);
        Assert.Equal("", error);
        Assert.Equal(PortableMode.PortableTarget, File.ReadAllText(AppPaths.PortableSwitchMarkerPath));
        Assert.True(AppPaths.IsPortable);

        PortableMode.CancelPendingSwitch();
        Assert.False(File.Exists(AppPaths.PortableSwitchMarkerPath));
    }

    [Fact]
    public void TryRequestSwitch_RejectsMissingProgramDirectoryWithoutWritingMarker()
    {
        AppPaths.ConfigureForTests(
            LocalRoot,
            RoamingRoot,
            Path.Combine(temp.Path, "missing-program-directory"));

        var succeeded = PortableMode.TryRequestSwitch(enable: true, out var error);

        Assert.False(succeeded);
        Assert.Contains("程序目录不存在", error);
        Assert.False(File.Exists(AppPaths.PortableSwitchMarkerPath));
        Assert.False(PortableMode.CanWriteProgramDirectory(out _));
    }

    [Fact]
    public void ApplicationRestart_BuildsRelaunchArgumentsWithOldProcessId()
    {
        Assert.Equal("--restart-relaunch 4321", ApplicationRestart.BuildArguments(4321));
    }

    private void WriteMarker(string target)
    {
        Directory.CreateDirectory(AppPaths.LocalAppDataRoot);
        File.WriteAllText(AppPaths.PortableSwitchMarkerPath, target);
    }
}
