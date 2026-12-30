using System.Text.Json;
using System.Text.Json.Nodes;
using WuGesture.App.Configuration;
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
    private readonly Action<Action>? dispatch;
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
        this.dispatch = dispatch;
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
            var webDav = saved.Config.UiSettings.WebDav;
            var exportMessage = webDav.PasswordEncryptionEnabled && !string.IsNullOrEmpty(webDav.Password)
                ? "配置已导出（WebDAV 密码已加密包含）。"
                : "配置已导出（不含 WebDAV 口令）。";
            PostConfigApplied(exportMessage, taskFailure, "export");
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

            var (importedJson, notice) = PrepareImportedWebDavJsonAsync(
                File.ReadAllText(dialog.FileName),
                error => Task.FromResult(PromptForEncryptionPassword(error))).GetAwaiter().GetResult();
            var taskFailure = ApplyConfig(configStore.SaveJsonAndLoad(importedJson));
            postRules();
            PostConfigApplied(
                notice is null ? "配置已导入。" : $"配置已导入，但{notice}",
                taskFailure,
                "import");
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

                var (restoredJson, notice) = await PrepareImportedWebDavJsonAsync(
                    downloadedJson,
                    error => PromptForEncryptionPasswordAsync(error));
                var taskFailure = ApplyConfig(configStore.SaveJsonAndLoad(restoredJson, settings));

                postRules();
                if (taskFailure is null)
                {
                    postWebDavResult(
                        "restore",
                        true,
                        notice is null ? "已从 WebDAV 恢复本地配置。" : $"已从 WebDAV 恢复本地配置，但{notice}");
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
        else if (message?.UiSettings is not null && fallbackUiSettings?.Extensions is not null)
        {
            // 任务栏目标隐藏状态只由宿主在任务栏控制扩展动作执行后维护，编辑器不读写；
            // 普通保存前端只回传禁用列表，这里沿用宿主当前状态，避免被前端缺省值覆盖。
            uiSettings.Extensions ??= new ExtensionsUiSettings();
            uiSettings.Extensions.TaskbarHidden = fallbackUiSettings.Extensions.TaskbarHidden;
        }

        if (message?.UiSettings is not null &&
            fallbackUiSettings?.WebDav is not null &&
            uiSettings.WebDav.PasswordEncryptionEnabled &&
            string.IsNullOrEmpty(uiSettings.WebDav.EncryptionPassword) &&
            string.IsNullOrEmpty(uiSettings.WebDav.EncryptionKeyProtected))
        {
            // 编辑器不会看到 DPAPI 保护的密钥：普通保存沿用宿主已有的密钥，只有用户输入新加密密码时才替换。
            uiSettings.WebDav.EncryptionKeyProtected = fallbackUiSettings.WebDav.EncryptionKeyProtected;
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
        var settings = message?.UiSettings?.WebDav ??
            getConfig()?.Config.UiSettings.WebDav ??
            new WebDavUiSettings();
        var current = getConfig()?.Config.UiSettings.WebDav;
        if (message?.UiSettings is not null &&
            current is not null &&
            settings.PasswordEncryptionEnabled &&
            string.IsNullOrEmpty(settings.EncryptionPassword) &&
            string.IsNullOrEmpty(settings.EncryptionKeyProtected))
        {
            settings.EncryptionKeyProtected = current.EncryptionKeyProtected;
        }

        return settings;
    }

    /// <summary>
    /// 导入或从 WebDAV 恢复的配置可能带有用用户加密密码加密的 WebDAV 密码：
    /// 本机 DPAPI 密钥可解开时直接沿用；否则提示输入加密密码，成功后在内存中注入 DPAPI 保护的密钥交由配置存储解密。
    /// 用户取消输入时清空 WebDAV 密码并关闭加密，让其余配置仍可导入。
    /// </summary>
    internal static async Task<(string Json, string? Notice)> PrepareImportedWebDavJsonAsync(
        string json,
        Func<string?, Task<string?>> promptPassword)
    {
        JsonObject root;
        try
        {
            root = JsonNode.Parse(json) as JsonObject ?? throw new JsonException("配置根节点不是对象。");
        }
        catch (JsonException)
        {
            return (json, null);
        }

        if (root["uiSettings"] is not JsonObject uiSettings ||
            uiSettings["webDav"] is not JsonObject webDav)
        {
            return (json, null);
        }

        var encryptionEnabled = webDav["passwordEncryptionEnabled"] is JsonValue enabledValue &&
            enabledValue.TryGetValue<bool>(out var enabled) &&
            enabled;
        var ciphertext = ReadJsonString(webDav, "password");
        if (!encryptionEnabled || !WebDavPasswordProtector.IsEncryptedPayload(ciphertext))
        {
            return (json, null);
        }

        var protectedKey = ReadJsonString(webDav, "encryptionKeyProtected");
        if (WebDavPasswordProtector.TryUnprotectKey(protectedKey, out var localKey) &&
            WebDavPasswordProtector.TryDecrypt(ciphertext, localKey, out _))
        {
            return (json, null);
        }

        string? errorMessage = null;
        while (true)
        {
            var enteredPassword = await promptPassword(errorMessage);
            if (enteredPassword is null)
            {
                webDav["password"] = "";
                webDav["passwordEncryptionEnabled"] = false;
                webDav.Remove("encryptionKeyProtected");
                webDav.Remove("encryptionPassword");
                return (root.ToJsonString(), "WebDAV 密码未解锁，已清空，请重新填写。");
            }

            if (WebDavPasswordProtector.TryDecrypt(ciphertext, enteredPassword, out _))
            {
                webDav["encryptionKeyProtected"] = WebDavPasswordProtector.ProtectKey(enteredPassword);
                webDav.Remove("encryptionPassword");
                return (root.ToJsonString(), null);
            }

            errorMessage = "加密密码不正确，请重试。";
        }
    }

    private static string ReadJsonString(JsonObject node, string propertyName)
    {
        return node[propertyName] is JsonValue value && value.TryGetValue<string>(out var result)
            ? result
            : "";
    }

    private string? PromptForEncryptionPassword(string? errorMessage)
    {
        using var dialog = new PasswordPromptForm(
            "输入 WebDAV 加密密码",
            "该配置中的 WebDAV 密码已使用加密密码保护，请输入加密密码进行解密；忘记密码可取消后重新填写 WebDAV 密码。",
            errorMessage);
        return dialog.ShowDialog(getDialogOwner()) == DialogResult.OK ? dialog.Password : null;
    }

    private Task<string?> PromptForEncryptionPasswordAsync(string? errorMessage)
    {
        if (dispatch is null)
        {
            return Task.FromResult(PromptForEncryptionPassword(errorMessage));
        }

        var completion = new TaskCompletionSource<string?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        dispatch(() =>
        {
            try
            {
                completion.TrySetResult(PromptForEncryptionPassword(errorMessage));
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        });
        return completion.Task;
    }

    /// <summary>
    /// Flushes the background writer before the process exits, so the last edit is never dropped.
    /// </summary>
    public void Dispose()
    {
        writeScheduler.Dispose();
    }

    /// <summary>
    /// 导出文件不保留明文 WebDAV 密码：未开启加密时继续清空密码；开启加密时保留可被同一加密密码解密的密文，
    /// 但移除本机 DPAPI 保护的密钥，换机/换用户导入时输入加密密码解密。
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
                var encryptionEnabled = webDav["passwordEncryptionEnabled"] is JsonValue enabledValue &&
                    enabledValue.TryGetValue<bool>(out var enabled) &&
                    enabled;
                var ciphertext = ReadJsonString(webDav, "password");
                if (!encryptionEnabled || !WebDavPasswordProtector.IsEncryptedPayload(ciphertext))
                {
                    webDav["password"] = "";
                }

                webDav.Remove("encryptionKeyProtected");
                webDav.Remove("encryptionPassword");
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
