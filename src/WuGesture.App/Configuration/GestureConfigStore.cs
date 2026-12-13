using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WuGesture.App;

namespace WuGesture.App.GestureEngine;

public sealed class GestureConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public string ConfigPath { get; }

    public GestureConfigStore(string? configPath = null)
    {
        ConfigPath = configPath ?? GetDefaultConfigPath();
    }

    private static string GetDefaultConfigPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, AppIdentity.AppDataFolderName, ConfigStorageContract.ConfigFileName);
    }

    public LoadedGestureConfig LoadOrCreate()
    {
        if (!File.Exists(ConfigPath))
        {
            var defaultConfig = DefaultGestureConfig.Create();
            try
            {
                Save(defaultConfig);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new GestureConfigLoadException(
                    $"无法在 {Path.GetDirectoryName(ConfigPath)} 创建配置文件。请检查目录写入权限或磁盘空间后重试。",
                    exception);
            }

            return new LoadedGestureConfig(ConfigPath, defaultConfig, GestureConfigMapper.ToRules(defaultConfig));
        }

        string json;
        try
        {
            json = File.ReadAllText(ConfigPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new GestureConfigLoadException(
                $"无法读取配置文件 {ConfigPath}。请确认文件未被占用且当前用户有读取权限。",
                exception);
        }

        if (!TryReadSchemaVersion(json, out var schemaVersion, out var invalidReason))
        {
            return BackupAndReset(invalidReason);
        }

        if (schemaVersion is > GestureConfigContract.Schema.CurrentVersion)
        {
            throw new GestureConfigLoadException(
                $"配置版本 {schemaVersion} 高于当前支持版本 {GestureConfigContract.Schema.CurrentVersion}，请使用较新版本打开后再导出。");
        }

        GestureConfig config;
        try
        {
            config = DeserializeWithDefaults(json);
        }
        catch (JsonException)
        {
            return BackupAndReset("配置 JSON 损坏");
        }

        if (schemaVersion is null || schemaVersion < GestureConfigContract.Schema.CurrentVersion)
        {
            return BackupAndMigrate(config, invalidReason);
        }

        string? warning = null;
        if (config.Rules.Count == 0)
        {
            var defaultConfig = DefaultGestureConfig.Create();
            config.Rules = defaultConfig.Rules;
            try
            {
                Save(config);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                warning = $"无法写入默认规则：{exception.Message}。本次运行使用内存中的默认规则。";
                AppLogger.Warning("GestureConfigStore", "save-failed", warning, exception);
            }
        }

        return new LoadedGestureConfig(ConfigPath, config, GestureConfigMapper.ToRules(config))
        {
            Warning = warning
        };
    }

    /// <summary>
    /// Validates and normalises a configuration in memory without touching the file system. The caller can
    /// apply it to the running app immediately and hand it to <see cref="ConfigWriteScheduler"/>, so the
    /// flush-to-disk part of a save never runs on the UI thread.
    /// </summary>
    public LoadedGestureConfig Prepare(GestureConfig config)
    {
        EnsureCurrentSchema(config);
        config = GestureConfigNormalizer.Normalize(config);
        var rules = GestureConfigMapper.ToRules(config);
        if (config.Rules.Count == 0)
        {
            throw new InvalidOperationException("规则配置无效，未保存。");
        }

        return new LoadedGestureConfig(ConfigPath, config, rules);
    }

    public LoadedGestureConfig SaveAndLoad(GestureConfig config)
    {
        var loaded = Prepare(config);
        Save(loaded.Config);
        return loaded;
    }

    public LoadedGestureConfig SaveJsonAndLoad(string json, WebDavUiSettings? fallbackWebDavSettings = null)
    {
        if (!TryReadSchemaVersion(json, out var schemaVersion, out var invalidReason))
        {
            throw new InvalidOperationException(invalidReason);
        }

        if (schemaVersion is > GestureConfigContract.Schema.CurrentVersion)
        {
            throw new InvalidOperationException(
                $"配置版本 {schemaVersion} 高于当前支持版本 {GestureConfigContract.Schema.CurrentVersion}，请使用较新版本打开后再导出。");
        }

        var config = DeserializeWithDefaults(json);
        config.SchemaVersion = GestureConfigContract.Schema.CurrentVersion;
        if (fallbackWebDavSettings is not null && IsEmptyWebDavSettings(config.UiSettings.WebDav))
        {
            config.UiSettings.WebDav = fallbackWebDavSettings;
        }

        return SaveAndLoad(config);
    }

    public LoadedGestureConfig ResetToDefaults()
    {
        return SaveAndLoad(DefaultGestureConfig.Create());
    }

    public void Save(GestureConfig config)
    {
        EnsureCurrentSchema(config);
        config = GestureConfigNormalizer.Normalize(config);
        var directory = Path.GetDirectoryName(ConfigPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        WriteAtomically(ConfigPath, JsonSerializer.Serialize(config, JsonOptions));
    }

    /// <summary>
    /// Writes through a temporary file next to the target and replaces it in one step, so an interrupted
    /// write (crash, power loss) cannot leave a truncated <c>gestures.json</c> behind. The replacement keeps
    /// the original file's ACLs, and the temporary file is removed on every failure path.
    /// </summary>
    private static void WriteAtomically(string path, string contents)
    {
        var directory = Path.GetDirectoryName(path) ?? Directory.GetCurrentDirectory();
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

    private LoadedGestureConfig BackupAndReset(string reason)
    {
        var defaultConfig = DefaultGestureConfig.Create();
        if (!TryCreateBackup(out var backupPath, out var warning))
        {
            return new LoadedGestureConfig(ConfigPath, defaultConfig, GestureConfigMapper.ToRules(defaultConfig))
            {
                Warning = warning
            };
        }

        try
        {
            Save(defaultConfig);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            warning = $"默认配置无法写入：{exception.Message}。原配置已备份为 {Path.GetFileName(backupPath)}。";
            AppLogger.Warning("GestureConfigStore", "save-failed", warning, exception);
        }

        AppLogger.Warning(
            "GestureConfigStore",
            "UnsupportedConfigReset",
            $"{reason}，已备份为 {Path.GetFileName(backupPath)} 并重置为默认配置。");
        return new LoadedGestureConfig(ConfigPath, defaultConfig, GestureConfigMapper.ToRules(defaultConfig))
        {
            Warning = warning
        };
    }

    private LoadedGestureConfig BackupAndMigrate(GestureConfig config, string reason)
    {
        config.SchemaVersion = GestureConfigContract.Schema.CurrentVersion;
        if (!TryCreateBackup(out var backupPath, out var warning))
        {
            return new LoadedGestureConfig(ConfigPath, config, GestureConfigMapper.ToRules(config))
            {
                Warning = warning
            };
        }

        try
        {
            Save(config);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            warning = $"迁移后的配置无法写入：{exception.Message}。原配置已备份为 {Path.GetFileName(backupPath)}。";
            AppLogger.Warning("GestureConfigStore", "save-failed", warning, exception);
        }

        AppLogger.Information(
            "GestureConfigStore",
            "LegacyConfigMigrated",
            $"{reason}，已备份为 {Path.GetFileName(backupPath)} 并自动迁移到当前配置版本。");
        return new LoadedGestureConfig(ConfigPath, config, GestureConfigMapper.ToRules(config))
        {
            Warning = warning
        };
    }

    private bool TryCreateBackup(out string backupPath, out string? warning)
    {
        backupPath = "";
        warning = null;
        try
        {
            backupPath = CreateBackupPath();
            File.Copy(ConfigPath, backupPath);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            warning = $"无法备份原配置：{exception.Message}。原文件保持不变，本次运行使用内存中的配置。";
            AppLogger.Warning("GestureConfigStore", "backup-failed", warning, exception);
            return false;
        }
    }

    private static bool TryReadSchemaVersion(string json, out int? schemaVersion, out string reason)
    {
        schemaVersion = null;
        reason = "配置缺少版本标记";

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                reason = "配置根节点不是对象";
                return false;
            }

            if (!document.RootElement.TryGetProperty("schemaVersion", out var versionElement))
            {
                return true;
            }

            if (versionElement.ValueKind != JsonValueKind.Number || !versionElement.TryGetInt32(out var version))
            {
                reason = "配置版本标记无效";
                return true;
            }

            schemaVersion = version;
            return true;
        }
        catch (JsonException)
        {
            reason = "配置 JSON 损坏";
            return false;
        }
    }

    private static GestureConfig DeserializeWithDefaults(string json)
    {
        var source = JsonNode.Parse(json) as JsonObject
            ?? throw new JsonException("配置根节点不是对象。");
        MigrateLegacyAppBehavior(source);
        // Old configurations have no action library. Seed an empty array so the merge does not
        // inject the first-run default actions; inline actions are promoted afterwards by
        // GestureActionLibrary.Normalize.
        source["actions"] ??= new JsonArray();
        var defaults = JsonSerializer.SerializeToNode(DefaultGestureConfig.Create(), JsonOptions)
            ?? throw new InvalidOperationException("无法创建默认配置。");
        var merged = MergeWithDefaults(defaults, source);
        var config = merged.Deserialize<GestureConfig>(JsonOptions)
            ?? throw new JsonException("配置内容为空。");
        return GestureConfigNormalizer.Normalize(config);
    }

    /// <summary>
    /// The app behavior used to store a single <c>runAsAdministrator</c> flag. It is now a three-state
    /// <c>startMode</c>; translate the old flag before the default merge drops the unknown property.
    /// </summary>
    private static void MigrateLegacyAppBehavior(JsonObject root)
    {
        if (root["uiSettings"] is not JsonObject uiSettings ||
            uiSettings["appBehavior"] is not JsonObject appBehavior ||
            appBehavior.ContainsKey("startMode"))
        {
            return;
        }

        var runAsAdministrator = appBehavior["runAsAdministrator"] is JsonValue value &&
            value.TryGetValue<bool>(out var enabled) &&
            enabled;

        appBehavior["startMode"] = runAsAdministrator
            ? GestureConfigContract.AppStartModes.Admin
            : GestureConfigContract.AppStartModes.Normal;
    }

    private static JsonNode MergeWithDefaults(JsonNode defaults, JsonNode? source)
    {
        if (source is null)
        {
            return defaults.DeepClone();
        }

        if (defaults is JsonObject defaultObject && source is JsonObject sourceObject)
        {
            var result = new JsonObject();
            foreach (var property in defaultObject)
            {
                sourceObject.TryGetPropertyValue(property.Key, out var sourceValue);
                result[property.Key] = MergeWithDefaults(property.Value!, sourceValue);
            }

            return result;
        }

        if (defaults is JsonArray && source is JsonArray)
        {
            return source.DeepClone();
        }

        return IsCompatibleValue(defaults, source) ? source.DeepClone() : defaults.DeepClone();
    }

    private static bool IsCompatibleValue(JsonNode defaults, JsonNode source)
    {
        using var defaultDocument = JsonDocument.Parse(defaults.ToJsonString());
        using var sourceDocument = JsonDocument.Parse(source.ToJsonString());
        var defaultKind = defaultDocument.RootElement.ValueKind;
        var sourceKind = sourceDocument.RootElement.ValueKind;

        return defaultKind == sourceKind ||
            ((defaultKind is JsonValueKind.True or JsonValueKind.False) &&
             (sourceKind is JsonValueKind.True or JsonValueKind.False));
    }

    private static void EnsureCurrentSchema(GestureConfig config)
    {
        if (config.SchemaVersion != GestureConfigContract.Schema.CurrentVersion)
        {
            throw new InvalidOperationException(
                $"仅支持配置版本 {GestureConfigContract.Schema.CurrentVersion}，当前配置版本为 {config.SchemaVersion}。");
        }
    }

    private string CreateBackupPath()
    {
        var directory = Path.GetDirectoryName(ConfigPath) ?? Directory.GetCurrentDirectory();
        var fileName = Path.GetFileNameWithoutExtension(ConfigPath);
        var extension = Path.GetExtension(ConfigPath);
        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture);

        for (var suffix = 0; suffix < 100; suffix++)
        {
            var suffixText = suffix == 0 ? "" : $"-{suffix}";
            var candidate = Path.Combine(directory, $"{fileName}.backup-{timestamp}{suffixText}{extension}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new IOException("无法为旧配置创建唯一备份文件名。");
    }

    private static bool IsEmptyWebDavSettings(WebDavUiSettings settings)
    {
        return string.IsNullOrWhiteSpace(settings.Address) &&
            string.IsNullOrWhiteSpace(settings.UserName) &&
            string.IsNullOrWhiteSpace(settings.Password) &&
            string.IsNullOrWhiteSpace(settings.RemotePath);
    }

}
