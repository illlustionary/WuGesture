using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using WuGesture.App;

namespace WuGesture.App.Configuration;

internal sealed class GestureConfigStore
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
        return AppPaths.GetSettingsFilePath();
    }

    public LoadedGestureConfig LoadOrCreate()
    {
        string? json;
        try
        {
            json = SettingsFileStore.ReadSettingsText(ConfigPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new GestureConfigLoadException(
                $"无法读取配置文件 {ConfigPath}。请确认文件未被占用且当前用户有读取权限。",
                exception);
        }

        if (json is null)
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
        WebDavPasswordProtector.PrepareSettings(config.UiSettings.WebDav);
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
        WebDavPasswordProtector.PrepareSettings(config.UiSettings.WebDav);
        var configObject = JsonSerializer.SerializeToNode(config, JsonOptions) as JsonObject
            ?? throw new InvalidOperationException("无法序列化配置。");
        if (configObject["uiSettings"] is JsonObject uiSettings &&
            uiSettings["webDav"] is JsonObject webDav)
        {
            WebDavPasswordProtector.WritePersistence(config.UiSettings.WebDav, webDav);
        }

        SettingsFileStore.WriteConfig(ConfigPath, configObject);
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
        MigrateLegacyLevelOsdAutoSize(source);
        MigrateLegacyLevelOsdShadow(source);
        var webDavEncryptionKeyProtected = ReadWebDavEncryptionKeyProtected(source);
        // Old configurations have no action library. Seed an empty array so the merge does not
        // inject the first-run default actions; inline actions are promoted afterwards by
        // GestureActionLibrary.Normalize.
        source["actions"] ??= new JsonArray();
        var defaults = JsonSerializer.SerializeToNode(DefaultGestureConfig.Create(), JsonOptions)
            ?? throw new InvalidOperationException("无法创建默认配置。");
        var merged = MergeWithDefaults(defaults, source);
        var config = merged.Deserialize<GestureConfig>(JsonOptions)
            ?? throw new JsonException("配置内容为空。");
        config.UiSettings.WebDav.EncryptionKeyProtected = webDavEncryptionKeyProtected;
        config = GestureConfigNormalizer.Normalize(config);
        WebDavPasswordProtector.TryUnlockSettings(config.UiSettings.WebDav);
        return config;
    }

    private static string ReadWebDavEncryptionKeyProtected(JsonObject root)
    {
        if (root["uiSettings"] is JsonObject uiSettings &&
            uiSettings["webDav"] is JsonObject webDav &&
            webDav["encryptionKeyProtected"] is JsonValue value &&
            value.TryGetValue<string>(out var protectedKey))
        {
            return protectedKey.Trim();
        }

        return "";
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

    /// <summary>
    /// 旧版 OSD 卡片用单个 autoSize 同时控制宽高。现宽度拆出独立 autoWidth、高度改为 heightPercent，
    /// 在默认值合并前先把只有 autoSize、没有 autoWidth 的旧字段映射到 autoWidth，避免被默认合并丢弃。
    /// </summary>
    private static void MigrateLegacyLevelOsdAutoSize(JsonObject root)
    {
        if (root["uiSettings"] is not JsonObject uiSettings ||
            uiSettings["levelOsd"] is not JsonObject levelOsd)
        {
            return;
        }

        foreach (var cardName in new[] { "volume", "brightness" })
        {
            if (levelOsd[cardName] is not JsonObject card ||
                card.ContainsKey("autoWidth") ||
                card["autoSize"] is not JsonValue legacyValue ||
                !legacyValue.TryGetValue<bool>(out var legacyAutoSize))
            {
                continue;
            }

            card["autoWidth"] = legacyAutoSize;
        }
    }

    /// <summary>
    /// 旧版 OSD 阴影使用 shadowSize/shadowBlur/shadowColor 与 12 层硬叠加；新模型改为 CSS box-shadow
    /// 语义（shadowSpread/shadowBlur/shadowOpacity/shadowOffsetX/shadowOffsetY/shadowColor）。
    /// 在默认值合并前先迁移：旧默认阴影（shadowSize 8、shadowBlur 8、shadowColor #000000）改用新默认；
    /// 显式自定义保留旧值（shadowSize 映射为扩散范围），并补齐新增字段的默认值。
    /// </summary>
    private static void MigrateLegacyLevelOsdShadow(JsonObject root)
    {
        if (root["uiSettings"] is not JsonObject uiSettings ||
            uiSettings["levelOsd"] is not JsonObject levelOsd)
        {
            return;
        }

        foreach (var cardName in new[] { "volume", "brightness" })
        {
            if (levelOsd[cardName] is not JsonObject card ||
                card.ContainsKey("shadowSpread") ||
                card.ContainsKey("shadowOpacity") ||
                card.ContainsKey("shadowOffsetX") ||
                card.ContainsKey("shadowOffsetY") ||
                card["shadowSize"] is not JsonValue legacySizeValue ||
                !legacySizeValue.TryGetValue<int>(out var legacySize))
            {
                continue;
            }

            var legacyBlur = ReadInt(card, "shadowBlur", 8);
            var legacyColor = NormalizeLegacyShadowColor(ReadString(card, "shadowColor"));
            var customized = legacySize != 8 || legacyBlur != 8 || legacyColor != "#000000";
            if (!customized)
            {
                card["shadowSpread"] = LevelOsdCardUiSettings.DefaultShadowSpread;
                card["shadowBlur"] = LevelOsdCardUiSettings.DefaultShadowBlur;
                card["shadowOpacity"] = LevelOsdCardUiSettings.DefaultShadowOpacity;
                card["shadowOffsetX"] = LevelOsdCardUiSettings.DefaultShadowOffsetX;
                card["shadowOffsetY"] = LevelOsdCardUiSettings.DefaultShadowOffsetY;
                card["shadowColor"] = LevelOsdCardUiSettings.DefaultShadowColor;
                continue;
            }

            card["shadowSpread"] = Math.Clamp(
                legacySize,
                OverlayMetrics.LevelOsdShadowSpreadMin,
                OverlayMetrics.LevelOsdShadowSpreadMax);
            card["shadowBlur"] = Math.Clamp(
                legacyBlur,
                OverlayMetrics.LevelOsdShadowBlurMin,
                OverlayMetrics.LevelOsdShadowBlurMax);
            card["shadowOpacity"] = legacySize <= 0
                ? 0
                : LevelOsdCardUiSettings.DefaultShadowOpacity;
            card["shadowOffsetX"] = LevelOsdCardUiSettings.DefaultShadowOffsetX;
            card["shadowOffsetY"] = LevelOsdCardUiSettings.DefaultShadowOffsetY;
            card["shadowColor"] = legacyColor;
        }
    }

    private static int ReadInt(JsonObject card, string propertyName, int fallback)
    {
        return card[propertyName] is JsonValue value && value.TryGetValue<int>(out var result)
            ? result
            : fallback;
    }

    private static string ReadString(JsonObject card, string propertyName)
    {
        return card[propertyName] is JsonValue value && value.TryGetValue<string>(out var result)
            ? result
            : "";
    }

    private static string NormalizeLegacyShadowColor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "#000000";
        }

        var normalized = value.Trim().TrimStart('#');
        if (normalized.Length == 3 && normalized.All(char.IsAsciiHexDigit))
        {
            normalized = string.Concat(normalized.Select(character => new string(character, 2)));
        }

        return normalized.Length == 6 && normalized.All(char.IsAsciiHexDigit)
            ? $"#{normalized.ToUpperInvariant()}"
            : "#000000";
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
        var defaultKind = defaults.GetValueKind();
        var sourceKind = source.GetValueKind();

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
