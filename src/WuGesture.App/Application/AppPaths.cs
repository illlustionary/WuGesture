using System.Security.Cryptography;
using System.Text;

namespace WuGesture.App;

/// <summary>
/// Single source for the per-user data directories and the portable settings location. Keeping the folder names
/// and the base paths here stops logs, configuration, WebView2 profile and updates from drifting apart.
/// </summary>
internal static class AppPaths
{
    public const string PortableSwitchMarkerFileName = "portable-mode.pending";
    public const string PortableUpdateStashFolderName = "portable-update-stash";
    public const string ExtensionsFolderName = "extensions";
    private const int DataDirectoryKeyByteCount = 8;

    private static string? localAppDataRootOverride;
    private static string? roamingAppDataRootOverride;
    private static string? programDirectoryOverride;

    public static string LocalAppDataRoot =>
        localAppDataRootOverride ?? GetRoot(Environment.SpecialFolder.LocalApplicationData);

    public static string RoamingAppDataRoot =>
        roamingAppDataRootOverride ?? GetRoot(Environment.SpecialFolder.ApplicationData);

    /// <summary>
    /// The directory that contains the running executable. Portable mode is resolved from the executable's
    /// directory instead of the process working directory, which can be changed by shortcuts or Explorer.
    /// </summary>
    public static string ProgramDirectory =>
        programDirectoryOverride ?? ResolveProgramDirectory();

    /// <summary>
    /// The single portable settings file lives directly in the executable directory. Its existence is what
    /// marks the installation as portable when no switch marker is pending.
    /// </summary>
    public static string PortableSettingsFilePath =>
        Path.Combine(ProgramDirectory, ConfigStorageContract.ConfigFileName);

    /// <summary>
    /// Temporary stash used by the updater while the installation directory is being replaced. It lives
    /// under the fixed local application data folder so it is readable across drives and before the
    /// portable mode decision is made at startup.
    /// </summary>
    public static string PortableUpdateStashDirectory =>
        GetLocalAppDataPath(PortableUpdateStashFolderName);

    public static string PortableUpdateStashFilePath =>
        Path.Combine(PortableUpdateStashDirectory, ConfigStorageContract.ConfigFileName);

    /// <summary>
    /// Stashed copy of the portable <c>extensions</c> directory while the updater replaces the installation
    /// directory, mirroring <see cref="PortableUpdateStashFilePath"/> so startup recovery can restore both.
    /// </summary>
    public static string PortableUpdateStashExtensionsDirectory =>
        Path.Combine(PortableUpdateStashDirectory, ExtensionsFolderName);

    /// <summary>
    /// The pending switch marker always lives under the fixed local application data folder so both modes
    /// can read and clear it, even while the executable-root settings file is half-migrated.
    /// </summary>
    public static string PortableSwitchMarkerPath =>
        Path.Combine(LocalAppDataRoot, PortableSwitchMarkerFileName);

    /// <summary>
    /// True when the pending switch marker targets portable mode, or (without a marker) when
    /// <c>&lt;exeDir&gt;\wugesture.settings.json</c> exists. The marker takes precedence so a failed or rolled
    /// back switch never misreports the mode from a partially moved settings file.
    /// </summary>
    public static bool IsPortable => PortableMode.ResolveIsPortable();

    /// <summary>
    /// Directory that holds <c>wugesture.settings.json</c> (configuration and window state): the executable
    /// directory in portable mode, otherwise <c>%AppData%\WuGesture</c>.
    /// </summary>
    public static string ConfigDataDirectory => IsPortable ? ProgramDirectory : RoamingAppDataRoot;

    /// <summary>
    /// Directory scanned for extension plugins: one subfolder per extension id, each holding
    /// <c>extension.json</c> and its entry assembly. It follows the configuration location so portable
    /// installs keep their extensions beside the executable.
    /// </summary>
    public static string ExtensionsDirectory => Path.Combine(ConfigDataDirectory, ExtensionsFolderName);

    public static string GetSettingsFilePath()
    {
        return Path.Combine(ConfigDataDirectory, ConfigStorageContract.ConfigFileName);
    }

    /// <summary>
    /// Stable, file-system-safe identifier for the current data directory, used to derive portable-specific
    /// single-instance object names and the WebView2 profile folder.
    /// </summary>
    public static string GetDataDirectoryKey()
    {
        var normalized = Path.GetFullPath(ConfigDataDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .ToUpperInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hash.AsSpan(0, DataDirectoryKeyByteCount)).ToLowerInvariant();
    }

    public static string GetLocalAppDataPath(params string[] parts)
    {
        return Combine(LocalAppDataRoot, parts);
    }

    public static string GetLocalAppDataDirectory(params string[] parts)
    {
        var path = GetLocalAppDataPath(parts);
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    /// Test hook: replaces the per-user roots and program directory used by every path helper. Mode and
    /// paths are resolved from the overridden roots on each access, so no cache needs clearing.
    /// </summary>
    internal static void ConfigureForTests(string localAppDataRoot, string roamingAppDataRoot, string programDirectory)
    {
        localAppDataRootOverride = localAppDataRoot;
        roamingAppDataRootOverride = roamingAppDataRoot;
        programDirectoryOverride = programDirectory;
    }

    internal static void ResetForTests()
    {
        localAppDataRootOverride = null;
        roamingAppDataRootOverride = null;
        programDirectoryOverride = null;
    }

    private static string GetRoot(Environment.SpecialFolder folder)
    {
        return Path.Combine(Environment.GetFolderPath(folder), AppIdentity.AppDataFolderName);
    }

    private static string ResolveProgramDirectory()
    {
        var processPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(processPath))
        {
            var directory = Path.GetDirectoryName(processPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                return Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
            }
        }

        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory));
    }

    private static string Combine(string root, string[] parts)
    {
        return parts.Length == 0 ? root : Path.Combine([root, .. parts]);
    }
}
