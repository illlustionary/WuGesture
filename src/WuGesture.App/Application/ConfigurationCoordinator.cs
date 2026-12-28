using System.Text.Json;
using System.Text.Json.Nodes;
using WuGesture.App.GestureEngine;

namespace WuGesture.App;

/// <summary>
/// Owns every path that replaces the local configuration: save, reload, reset, local import/export and
/// WebDAV backup/restore. The form supplies the current config, the "apply" step and the WebView replies,
/// so this type stays free of window lifecycle concerns.
/// </summary>
internal sealed class ConfigurationCoordinator : IDisposable
{
    private static readonly TimeSpan PendingWriteTimeout = TimeSpan.FromSeconds(5);

    private readonly GestureConfigStore configStore;
    private readonly ConfigWriteScheduler writeScheduler;
    private readonly WebDavConfigSyncService webDavConfigSyncService = new();
    private readonly Func<LoadedGestureConfig?> getConfig;
    private readonly Action<LoadedGestureConfig> applyConfig;
    private readonly Action postRules;
    private readonly Action<bool, string, string> postConfigResult;
    private readonly Action<string, bool, string> postWebDavResult;
    private readonly Func<IWin32Window?> getDialogOwner;
    private string? appliedStartMode;
    private string? pendingTaskFailure;

    public ConfigurationCoordinator(
        Func<LoadedGestureConfig?> getConfig,
        Action<LoadedGestureConfig> applyConfig,
        Action postRules,
        Action<bool, string, string> postConfigResult,
        Action<string, bool, string> postWebDavResult,
        Func<IWin32Window?> getDialogOwner,
        Action<Action>? dispatch = null,
        GestureConfigStore? configStore = null)
    {
        this.configStore = configStore ?? new GestureConfigStore();
        this.getConfig = getConfig;
        this.applyConfig = applyConfig;
        this.postRules = postRules;
        this.postConfigResult = postConfigResult;
        this.postWebDavResult = postWebDavResult;
        this.getDialogOwner = getDialogOwner;
        writeScheduler = new ConfigWriteScheduler(
            this.configStore,
            dispatch ?? (action => action()),
            OnConfigWriteCompleted);
    }

    /// <summary>Loads (or creates) the local configuration during startup.</summary>
    public LoadedGestureConfig Load()
    {
        var loaded = configStore.LoadOrCreate();
        appliedStartMode = loaded.Config.UiSettings.AppBehavior.StartMode;
        return loaded;
    }

    /// <summary>
    /// Applies a configuration that is already persisted. Switching to or away from the "skip UAC"
    /// start mode also registers or removes the scheduled task, which is the only step that may prompt
    /// for administrator rights. A failure there is reported but never blocks the rest of the config.
    /// </summary>
    private string? ApplyConfig(LoadedGestureConfig loaded)
    {
        var nextStartMode = loaded.Config.UiSettings.AppBehavior.StartMode;
        string? taskFailure = null;
        try
        {
            SyncScheduledTask(appliedStartMode, nextStartMode);
        }
        catch (InvalidOperationException exception)
        {
            taskFailure = exception.Message;
            AppLogger.Warning(
                "ConfigurationCoordinator",
                "start-mode-sync-failed",
                exception.Message,
                exception);
        }

        appliedStartMode = nextStartMode;
        applyConfig(loaded);
        return taskFailure;
    }

    private void PostConfigApplied(string successMessage, string? taskFailure, string operation)
    {
        postConfigResult(
            taskFailure is null,
            taskFailure is null
                ? successMessage
                : $"{successMessage.TrimEnd('。')}，但启动模式未能生效：{taskFailure}",
            operation);
    }

    private static void SyncScheduledTask(string? previous, string next)
    {
        if (previous == next)
        {
            return;
        }

        if (next == GestureConfigContract.AppStartModes.SkipUac)
        {
            if (!ScheduledTaskLauncher.TryRegister(out var failure))
            {
                throw new InvalidOperationException($"无法创建以最高权限启动的计划任务：{failure}");
            }

            return;
        }

        if (previous == GestureConfigContract.AppStartModes.SkipUac &&
            !ScheduledTaskLauncher.TryUnregister(out var removeFailure))
        {
            throw new InvalidOperationException($"无法删除以最高权限启动的计划任务：{removeFailure}");
        }
    }

    public void Save(string json)
    {
        RunConfigOperation("save", "保存配置失败", () =>
        {
            var loaded = configStore.Prepare(ReadConfig(json));
            Interlocked.Exchange(ref pendingTaskFailure, ApplyConfig(loaded));
            writeScheduler.Enqueue(loaded.Config);
        });
    }

    /// <summary>
    /// Persists the current in-memory configuration without round-tripping through the editor. Used by
    /// host-side interactions (overlay drag positioning) that update a single <c>uiSettings</c> field.
    /// </summary>
    public void SaveCurrent()
    {
        RunConfigOperation("save", "保存配置失败", () =>
        {
            var current = getConfig() ?? throw new InvalidOperationException("配置尚未加载。");
            var loaded = configStore.Prepare(current.Config);
            Interlocked.Exchange(ref pendingTaskFailure, ApplyConfig(loaded));
            writeScheduler.Enqueue(loaded.Config);
        });
    }

    /// <summary>
    /// Runs one configuration operation with the shared failure handling: log the exception once and report
    /// the same user-facing prefix for every entry point.
    /// </summary>
    private void RunConfigOperation(string operation, string failurePrefix, Action body)
    {
        try
        {
            body();
        }
        catch (Exception exception)
        {
            AppLogger.Warning(
                "ConfigurationCoordinator",
                $"{operation}-failed",
                $"Configuration operation '{operation}' failed.",
                exception);
            postConfigResult(false, $"{failurePrefix}：{exception.Message}", operation);
        }
    }

    /// <summary>
    /// WebDAV calls are fire-and-forget from the WebView message loop, so their continuation must contain
    /// every exception. An <c>async void</c> method would let a post-await failure escape to the
    /// synchronization context and terminate the process.
    /// </summary>
    private void RunWebDavOperation(string operation, Func<Task> body)
    {
        _ = RunAsync();

        async Task RunAsync()
        {
            try
            {
                await body();
            }
            catch (Exception exception)
            {
                AppLogger.Error(
                    "ConfigurationCoordinator",
                    $"{operation}-failed",
                    $"WebDAV operation '{operation}' failed unexpectedly.",
                    exception);
            }
        }
    }

    /// <summary>
    /// Runs on the UI thread after the background writer finished. A save no longer echoes the whole
    /// configuration back to the editor: the editor is the source of the data, so re-sending every rule and
    /// application icon only forced a full state replacement (and a full list re-render) after each edit.
    /// </summary>
    private void OnConfigWriteCompleted(bool success, string error)
    {
        var taskFailure = Interlocked.Exchange(ref pendingTaskFailure, null);

        if (!success)
        {
            postConfigResult(false, $"保存配置失败：{error}", "save");
            return;
        }

        postConfigResult(
            taskFailure is null,
            taskFailure is null
                ? "配置已保存。"
                : $"配置已保存，但启动模式未能生效：{taskFailure}",
            "save");
    }

    /// <summary>
    /// Waits for the queued save to reach the disk before an operation reads or replaces the file.
    /// </summary>
    private bool TryFlushPendingWrites(string operation)
    {
        if (writeScheduler.Flush(PendingWriteTimeout))
        {
            return true;
        }

        postConfigResult(false, "上一个保存仍在写入磁盘，请稍后重试。", operation);
        return false;
    }

    public void Reload()
    {
        RunConfigOperation("reload", "重新加载本地配置失败", () =>
        {
            if (!TryFlushPendingWrites("reload"))
            {
                return;
            }

            var taskFailure = ApplyConfig(configStore.LoadOrCreate());
            postRules();
            PostConfigApplied("本地配置已重新加载。", taskFailure, "reload");
        });
    }

    public void Reset()
    {
        RunConfigOperation("reset", "恢复默认配置失败", () =>
        {
            if (!TryFlushPendingWrites("reset"))
            {
                return;
            }

            var taskFailure = ApplyConfig(configStore.ResetToDefaults());
            postRules();
            PostConfigApplied("默认配置已恢复。", taskFailure, "reset");
        });
    }

    public void Export(string json)
    {
        RunConfigOperation("export", "导出配置失败", () =>
        {
            if (!TryFlushPendingWrites("export"))
            {
                return;
            }

            // Validate the editor payload before opening the dialog so invalid JSON fails fast.
            var config = ReadConfig(json);

            using var dialog = new SaveFileDialog
            {
                Title = "导出配置",
                Filter = "JSON 配置 (*.json)|*.json|所有文件 (*.*)|*.*",
                FileName = ConfigStorageContract.ConfigFileName,
                DefaultExt = "json",
                AddExtension = true,
                OverwritePrompt = true
            };

            if (dialog.ShowDialog(getDialogOwner()) != DialogResult.OK)
            {
                return;
            }

            // 先确认导出路径再保存/应用：取消导出不得改写并应用当前配置。
            var saved = configStore.SaveAndLoad(config);
            var taskFailure = ApplyConfig(saved);

            File.WriteAllText(dialog.FileName, BuildExportDocument(File.ReadAllText(saved.FilePath)));
            postRules();
            PostConfigApplied("配置已导出（不含 WebDAV 口令）。", taskFailure, "export");
        });
    }

    public void Import()
    {
        RunConfigOperation("import", "导入配置失败", () =>
        {
            using var dialog = new OpenFileDialog
            {
                Title = "导入配置",
                Filter = "JSON 配置 (*.json)|*.json|所有文件 (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dialog.ShowDialog(getDialogOwner()) != DialogResult.OK)
            {
                return;
            }

            var confirm = MessageBox.Show(
                getDialogOwner(),
                $"将使用“{Path.GetFileName(dialog.FileName)}”覆盖当前配置，导入后无法撤销。是否继续？",
                "导入配置",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (confirm != DialogResult.Yes)
            {
                return;
            }

            if (!TryFlushPendingWrites("import"))
            {
                return;
            }

            var taskFailure = ApplyConfig(configStore.SaveJsonAndLoad(File.ReadAllText(dialog.FileName)));
            postRules();
            PostConfigApplied("配置已导入。", taskFailure, "import");
        });
    }

    public void TestWebDavConnection(string json)
    {
        RunWebDavOperation("test", async () =>
        {
            try
            {
                var settings = ReadWebDavSettings(json);
                await webDavConfigSyncService.TestConnectionAsync(settings);
                postWebDavResult("test", true, "WebDAV 连接测试成功。可以备份或恢复配置。");
            }
            catch (Exception exception)
            {
                postWebDavResult("test", false, $"WebDAV 连接测试失败：{exception.Message}");
            }
        });
    }

    public void SaveToWebDav(string json)
    {
        RunWebDavOperation("save", async () =>
        {
            var localConfigSaved = false;

            try
            {
                if (!writeScheduler.Flush(PendingWriteTimeout))
                {
                    postWebDavResult("save", false, "上一个保存仍在写入磁盘，请稍后重试。");
                    return;
                }

                var saved = configStore.SaveAndLoad(ReadConfig(json));
                var taskFailure = ApplyConfig(saved);
                localConfigSaved = true;
                await webDavConfigSyncService.UploadAsync(saved.FilePath, saved.Config.UiSettings.WebDav);

                postRules();
                if (taskFailure is null)
                {
                    postWebDavResult("save", true, "当前配置已备份到 WebDAV。");
                }
                else
                {
                    postWebDavResult("save", false, $"当前配置已备份到 WebDAV，但启动模式未能生效：{taskFailure}");
                }
            }
            catch (Exception exception)
            {
                postWebDavResult(
                    "save",
                    false,
                    localConfigSaved
                        ? $"本地配置已保存，但备份到 WebDAV 失败：{exception.Message}"
                        : $"备份到 WebDAV 失败：{exception.Message}");
            }
        });
    }

    public void RestoreFromWebDav(string json)
    {
        RunWebDavOperation("restore", async () =>
        {
            try
            {
                var settings = ReadWebDavSettings(json);
                var downloadedJson = await webDavConfigSyncService.DownloadAsync(settings);
                if (!writeScheduler.Flush(PendingWriteTimeout))
                {
                    postWebDavResult("restore", false, "上一个保存仍在写入磁盘，请稍后重试。");
                    return;
                }

                var taskFailure = ApplyConfig(configStore.SaveJsonAndLoad(downloadedJson, settings));

                postRules();
                if (taskFailure is null)
                {
                    postWebDavResult("restore", true, "已从 WebDAV 恢复本地配置。");
                }
                else
                {
                    postWebDavResult("restore", false, $"已从 WebDAV 恢复本地配置，但启动模式未能生效：{taskFailure}");
                }
            }
            catch (Exception exception)
            {
                postWebDavResult("restore", false, $"从 WebDAV 恢复配置失败：{exception.Message}");
            }
        });
    }

    /// <summary>
    /// 定时自动备份：仅在启用且地址有效时上传当前本地配置文件，不弹出 UI 结果消息。
    /// </summary>
    public void TryAutoBackupToWebDav()
    {
        _ = RunAsync();

        async Task RunAsync()
        {
            try
            {
                var config = getConfig()?.Config;
                var settings = config?.UiSettings.WebDav;
                if (settings is null || !settings.AutoBackupEnabled || string.IsNullOrWhiteSpace(settings.Address))
                {
                    return;
                }

                if (!writeScheduler.Flush(PendingWriteTimeout))
                {
                    AppLogger.Warning("ConfigurationCoordinator", "webdav-auto-backup-skipped", "Skipped auto WebDAV backup because a config write is still pending.");
                    return;
                }

                await webDavConfigSyncService.UploadAsync(configStore.ConfigPath, settings);
                AppLogger.Information("ConfigurationCoordinator", "webdav-auto-backup-succeeded", "Automatically backed up config to WebDAV.");
            }
            catch (Exception exception)
            {
                AppLogger.Warning("ConfigurationCoordinator", "webdav-auto-backup-failed", $"Automatic WebDAV backup failed: {exception.Message}", exception);
            }
        }
    }

    /// <summary>
    /// Rebuilds the whole configuration from a rules message. The editor always sends every section, so a
    /// missing section means "empty" instead of "keep the previous value".
    /// </summary>
    private GestureConfig ReadConfig(string json)
    {
        return CreateConfig(json, getConfig()?.Config.UiSettings);
    }

    internal static GestureConfig CreateConfig(string json, GestureUiSettings? fallbackUiSettings)
    {
        var message = JsonSerializer.Deserialize<RulesWebMessage>(json, WebMessageJson.Options);
        var uiSettings = message?.UiSettings ?? fallbackUiSettings ?? new GestureUiSettings();
        if (message?.UiSettings is not null &&
            fallbackUiSettings?.Extensions is not null &&
            !HasUiSettingsExtensionsSection(json))
        {
            // 旧版前端不认识扩展启用状态字段：保存时保留宿主已有的禁用列表，避免普通保存把已禁用扩展重新启用。
            uiSettings.Extensions = fallbackUiSettings.Extensions;
        }

        return new GestureConfig
        {
            SchemaVersion = GestureConfigContract.Schema.CurrentVersion,
            Rules = message?.Rules ?? [],
            Actions = message?.Actions ?? [],
            Applications = message?.Applications ?? [],
            Categories = message?.Categories ?? [],
            EdgeActions = message?.EdgeActions ?? [],
            UiSettings = uiSettings
        };
    }

    private static bool HasUiSettingsExtensionsSection(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("uiSettings", out var uiSettings) &&
                uiSettings.ValueKind == JsonValueKind.Object &&
                uiSettings.TryGetProperty("extensions", out _);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private WebDavUiSettings ReadWebDavSettings(string json)
    {
        var message = JsonSerializer.Deserialize<RulesWebMessage>(json, WebMessageJson.Options);
        return message?.UiSettings?.WebDav ??
            getConfig()?.Config.UiSettings.WebDav ??
            new WebDavUiSettings();
    }

    /// <summary>
    /// Flushes the background writer before the process exits, so the last edit is never dropped.
    /// </summary>
    public void Dispose()
    {
        writeScheduler.Dispose();
    }

    /// <summary>
    /// Exported files must not contain the WebDAV password: exports are often copied to shared folders or
    /// attached to bug reports. The local configuration keeps the credential.
    /// </summary>
    internal static string BuildExportDocument(string json)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject root)
            {
                return json;
            }

            if (root["uiSettings"] is JsonObject uiSettings &&
                uiSettings["webDav"] is JsonObject webDav)
            {
                webDav["password"] = "";
            }

            // The settings file also stores the window state; exports only carry configuration.
            SettingsFileStore.RemoveWindowState(root);

            return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        }
        catch (JsonException)
        {
            return json;
        }
    }
}
