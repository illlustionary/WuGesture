using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WuGesture.App;

namespace WuGesture.App.Configuration;

/// <summary>
/// Shared read-modify-write layer for the single settings file (<c>wugesture.settings.json</c>), which holds
/// both the gesture configuration and the window state. All access is serialised through one process-wide
/// lock so the background config writer and the UI-thread window-state save cannot overwrite each other,
/// and every write goes through a temporary file followed by an atomic replace.
/// </summary>
internal static class SettingsFileStore
{
    private static readonly object SyncRoot = new();
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true
    };

    /// <summary>
    /// Resolves a legacy <c>gestures.json</c> next to the settings file by a simple rename when the new
    /// settings file does not exist yet. Old <c>window-state.json</c> files are intentionally ignored.
    /// </summary>
    public static string? ReadSettingsText(string settingsPath)
    {
        lock (SyncRoot)
        {
            EnsureLegacyConfigMigrated(settingsPath);
            return File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : null;
        }
    }

    public static JsonObject? TryReadSettingsObject(string settingsPath)
    {
        lock (SyncRoot)
        {
            EnsureLegacyConfigMigrated(settingsPath);
            if (!File.Exists(settingsPath))
            {
                return null;
            }

            try
            {
                return JsonNode.Parse(File.ReadAllText(settingsPath)) as JsonObject;
            }
            catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Replaces the configuration part of the settings file while preserving the current <c>windowState</c>
    /// object. Unknown top-level config fields are dropped as before; a corrupt file is simply replaced.
    /// </summary>
    public static void WriteConfig(string settingsPath, JsonObject configObject)
    {
        lock (SyncRoot)
        {
            EnsureLegacyConfigMigrated(settingsPath);
            JsonNode? windowState = null;
            if (File.Exists(settingsPath))
            {
                try
                {
                    if (JsonNode.Parse(File.ReadAllText(settingsPath)) is JsonObject existing &&
                        TryGetProperty(existing, ConfigStorageContract.WindowStatePropertyName, out var existingWindowState))
                    {
                        windowState = existingWindowState?.DeepClone();
                    }
                }
                catch (JsonException)
                {
                    // The configuration is being rewritten from a valid in-memory model; a corrupt file's
                    // window state falls back to defaults.
                }
            }

            var root = new JsonObject();
            foreach (var property in configObject)
            {
                root[property.Key] = property.Value?.DeepClone();
            }

            if (windowState is not null)
            {
                root[ConfigStorageContract.WindowStatePropertyName] = windowState;
            }

            WriteAtomically(settingsPath, root.ToJsonString(WriteOptions));
        }
    }

    /// <summary>
    /// Updates only the <c>windowState</c> property, preserving every other top-level property (including
    /// configuration fields and unknown properties). Throws on a corrupt existing file so the caller's
    /// existing best-effort behaviour can leave the file untouched for the configuration loader to back up.
    /// </summary>
    public static void WriteWindowState(string settingsPath, JsonNode? windowState)
    {
        lock (SyncRoot)
        {
            EnsureLegacyConfigMigrated(settingsPath);
            JsonObject root;
            if (File.Exists(settingsPath))
            {
                root = JsonNode.Parse(File.ReadAllText(settingsPath)) as JsonObject
                    ?? throw new JsonException("设置文件根节点不是对象。");
            }
            else
            {
                root = new JsonObject();
            }

            RemoveWindowState(root);

            if (windowState is not null)
            {
                root[ConfigStorageContract.WindowStatePropertyName] = windowState.DeepClone();
            }

            WriteAtomically(settingsPath, root.ToJsonString(WriteOptions));
        }
    }

    /// <summary>
    /// Removes every top-level <c>windowState</c> property regardless of casing.
    /// </summary>
    public static void RemoveWindowState(JsonObject root)
    {
        foreach (var key in root
            .Select(pair => pair.Key)
            .Where(key => string.Equals(key, ConfigStorageContract.WindowStatePropertyName, StringComparison.OrdinalIgnoreCase))
            .ToArray())
        {
            root.Remove(key);
        }
    }

    /// <summary>
    /// Returns true when the parsed settings object contains a top-level property with the given name,
    /// ignoring case.
    /// </summary>
    public static bool TryGetProperty(JsonObject root, string name, out JsonNode? value)
    {
        foreach (var property in root)
        {
            if (string.Equals(property.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = null;
        return false;
    }

    private static void EnsureLegacyConfigMigrated(string settingsPath)
    {
        try
        {
            if (File.Exists(settingsPath))
            {
                return;
            }

            var directory = Path.GetDirectoryName(settingsPath);
            if (string.IsNullOrEmpty(directory))
            {
                return;
            }

            var legacyPath = Path.Combine(directory, ConfigStorageContract.LegacyConfigFileName);
            if (string.Equals(legacyPath, settingsPath, StringComparison.OrdinalIgnoreCase) || !File.Exists(legacyPath))
            {
                return;
            }

            Directory.CreateDirectory(directory);
            File.Move(legacyPath, settingsPath);
            AppLogger.Information(
                "SettingsFileStore",
                "legacy-config-migrated",
                $"Renamed the legacy {ConfigStorageContract.LegacyConfigFileName} to {ConfigStorageContract.ConfigFileName}.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            AppLogger.Warning(
                "SettingsFileStore",
                "legacy-config-migrate-failed",
                "无法将旧配置文件重命名为新的设置文件。",
                exception);
        }
    }

    private static void WriteAtomically(string path, string contents)
    {
        var directory = Path.GetDirectoryName(path) ?? Directory.GetCurrentDirectory();
        Directory.CreateDirectory(directory);
        var tempPath = Path.Combine(directory, $"{Path.GetFileName(path)}.tmp");

        try
        {
            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                writer.Write(contents);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            if (!File.Exists(path))
            {
                File.Move(tempPath, path);
                return;
            }

            try
            {
                File.Replace(tempPath, path, destinationBackupFileName: null, ignoreMetadataErrors: true);
            }
            catch (Exception exception) when (exception is IOException or PlatformNotSupportedException)
            {
                // Some file systems (FAT/exFAT, network shares) do not support ReplaceFile.
                File.Move(tempPath, path, overwrite: true);
            }
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }
}
