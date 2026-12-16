namespace WuGesture.App;

/// <summary>
/// Single source for the per-user data directories. Keeping the folder name and the base paths here stops
/// logs, configuration, WebView2 profile and updates from drifting apart.
/// </summary>
internal static class AppPaths
{
    public static string LocalAppDataRoot => GetRoot(Environment.SpecialFolder.LocalApplicationData);

    public static string RoamingAppDataRoot => GetRoot(Environment.SpecialFolder.ApplicationData);

    public static string GetLocalAppDataPath(params string[] parts)
    {
        return Combine(LocalAppDataRoot, parts);
    }

    public static string GetRoamingAppDataPath(params string[] parts)
    {
        return Combine(RoamingAppDataRoot, parts);
    }

    public static string GetLocalAppDataDirectory(params string[] parts)
    {
        var path = GetLocalAppDataPath(parts);
        Directory.CreateDirectory(path);
        return path;
    }

    private static string GetRoot(Environment.SpecialFolder folder)
    {
        return Path.Combine(Environment.GetFolderPath(folder), AppIdentity.AppDataFolderName);
    }

    private static string Combine(string root, string[] parts)
    {
        return parts.Length == 0 ? root : Path.Combine([root, .. parts]);
    }
}
