using System.Drawing;
using System.Text.Json;
using WuGesture.App.Extensions;
using WuGesture.Extensibility;

namespace WuGesture.App;

/// <summary>
/// 扩展页 WebView 消息的宿主侧处理：读取扩展列表、切换启用状态并持久化到配置、重载目录、
/// 打开扩展目录以及在后台线程手动执行扩展动作。只依赖回调与 <see cref="ExtensionRuntime"/>，
/// 不持有窗体引用，便于单测且与 <see cref="ConfigurationCoordinator"/> 分工一致。
/// </summary>
internal sealed class ExtensionCoordinator
{
    private readonly Func<LoadedGestureConfig?> getConfig;
    private readonly Action<string> postJson;
    private readonly Action<bool, string, string> postConfigResult;
    private readonly Action saveCurrent;
    private readonly Action<string, string> openDirectory;
    private readonly Action<Action> dispatch;
    private readonly Func<Point> getCursorPosition;
    private readonly ExtensionStore? extensionStore;

    public ExtensionCoordinator(
        Func<LoadedGestureConfig?> getConfig,
        Action<string> postJson,
        Action<bool, string, string> postConfigResult,
        Action saveCurrent,
        Action<string, string> openDirectory,
        Action<Action> dispatch,
        Func<Point>? getCursorPosition = null,
        ExtensionStore? extensionStore = null)
    {
        this.getConfig = getConfig;
        this.postJson = postJson;
        this.postConfigResult = postConfigResult;
        this.saveCurrent = saveCurrent;
        this.openDirectory = openDirectory;
        this.dispatch = dispatch;
        this.getCursorPosition = getCursorPosition ?? (() => Cursor.Position);
        this.extensionStore = extensionStore;
    }

    public void GetExtensions()
    {
        PostExtensions();
    }

    /// <summary>
    /// 把当前扩展目录快照推送给 WebView；管理器尚未初始化时回发空列表与扩展目录路径，
    /// 保证扩展页首次加载也能得到确定状态。
    /// </summary>
    public void PostExtensions()
    {
        var snapshot = ExtensionRuntime.Manager?.GetDirectorySnapshot();
        postJson(WebViewExtensionsPayloadFactory.Extensions(
            snapshot?.Extensions ?? Array.Empty<ExtensionSnapshot>(),
            snapshot?.ExtensionsDirectory ?? AppPaths.ExtensionsDirectory));
    }

    public void SetExtensionEnabled(string json)
    {
        SetExtensionEnabledWebMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<SetExtensionEnabledWebMessage>(json, WebMessageJson.Options);
        }
        catch (JsonException exception)
        {
            PostExtensionToggleFailure($"无法解析扩展启用请求：{exception.Message}");
            return;
        }

        var extensionId = (message?.ExtensionId ?? "").Trim();
        if (extensionId.Length == 0)
        {
            PostExtensionToggleFailure("缺少扩展标识（extensionId）。");
            return;
        }

        if (message?.Enabled is not { } enabled)
        {
            PostExtensionToggleFailure("缺少启用状态（enabled）。");
            return;
        }

        var manager = ExtensionRuntime.Manager;
        if (manager is null)
        {
            PostExtensionToggleFailure("扩展系统未初始化。");
            return;
        }

        if (!manager.SetEnabled(extensionId, enabled))
        {
            PostExtensionToggleFailure($"未找到扩展：{extensionId}");
            PostExtensions();
            return;
        }

        var canonicalId = manager.GetSnapshots()
            .FirstOrDefault(snapshot => string.Equals(snapshot.Id, extensionId, StringComparison.OrdinalIgnoreCase))
            ?.Id ?? extensionId;
        var config = getConfig()?.Config;
        if (config is not null)
        {
            config.UiSettings.Extensions ??= new ExtensionsUiSettings();
            config.UiSettings.Extensions.Disabled = ApplyDisabledChange(
                config.UiSettings.Extensions.Disabled,
                canonicalId,
                enabled);
            saveCurrent();
        }
        else
        {
            AppLogger.Warning(
                "ExtensionCoordinator",
                "extension-toggle-not-persisted",
                $"Extension '{canonicalId}' was toggled before the configuration finished loading; the disabled list was not persisted.");
        }

        AppLogger.Information(
            "ExtensionCoordinator",
            "extension-toggled",
            $"Extension '{canonicalId}' was {(enabled ? "enabled" : "disabled")} from the settings page.");
        PostExtensions();
    }

    /// <summary>
    /// 重载扩展目录：无论成功失败都推送 <c>extension-operation-result</c>（<c>operation="reload"</c>、
    /// <c>extensionId=""</c>、带 <c>changed</c>），随后推送最新的 <c>extensions</c> 列表。
    /// 管理器未初始化时视为无变化成功（<c>changed=false</c>）。
    /// </summary>
    public void ReloadExtensions()
    {
        const string operation = "reload";
        var manager = ExtensionRuntime.Manager;
        if (manager is null)
        {
            postJson(WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                "",
                true,
                null,
                changed: false));
            PostExtensions();
            return;
        }

        bool changed;
        try
        {
            changed = manager.Reload();
        }
        catch (Exception exception)
        {
            AppLogger.Error(
                "ExtensionCoordinator",
                "extension-reload-failed",
                "Reloading the extensions directory failed.",
                exception);
            postJson(WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                "",
                false,
                $"重载扩展失败：{exception.Message}",
                changed: false));
            PostExtensions();
            return;
        }

        postJson(WebViewExtensionsPayloadFactory.ExtensionOperationResult(
            operation,
            "",
            true,
            null,
            changed));
        PostExtensions();
    }

    /// <summary>
    /// 打开扩展目录。消息可携带可选的 <c>extensionId</c>：只有当管理器快照中存在对应扩展
    /// （忽略大小写）且 <c>extensions\&lt;规范 id&gt;</c> 目录已存在时才打开该扩展目录；
    /// 未携带、空白、解析失败、未知 id 或目录不存在时回退打开扩展根目录，不创建扩展子目录。
    /// </summary>
    public void OpenExtensionsFolder(string json)
    {
        var extensionId = "";
        try
        {
            var message = JsonSerializer.Deserialize<OpenExtensionsFolderWebMessage>(json, WebMessageJson.Options);
            extensionId = (message?.ExtensionId ?? "").Trim();
        }
        catch (JsonException)
        {
            extensionId = "";
        }

        if (extensionId.Length > 0)
        {
            var canonicalId = ExtensionRuntime.Manager?.GetSnapshots()
                .FirstOrDefault(snapshot => string.Equals(snapshot.Id, extensionId, StringComparison.OrdinalIgnoreCase))
                ?.Id;
            if (canonicalId is not null)
            {
                var extensionDirectory = Path.Combine(AppPaths.ExtensionsDirectory, canonicalId);
                if (Directory.Exists(extensionDirectory))
                {
                    openDirectory(extensionDirectory, "extension-directory");
                    return;
                }
            }
        }

        // OpenDirectoryInExplorer 会先创建目录再打开资源管理器。
        openDirectory(AppPaths.ExtensionsDirectory, "extensions-directory");
    }

    public void InvokeExtensionAction(string json)
    {
        InvokeExtensionActionWebMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<InvokeExtensionActionWebMessage>(json, WebMessageJson.Options);
        }
        catch (JsonException exception)
        {
            postJson(WebViewExtensionsPayloadFactory.ExtensionActionResult(
                "",
                "",
                false,
                $"无法解析扩展动作请求：{exception.Message}"));
            return;
        }

        var extensionId = (message?.ExtensionId ?? "").Trim();
        var actionId = (message?.ActionId ?? "").Trim();
        if (extensionId.Length == 0 || actionId.Length == 0)
        {
            var missingField = extensionId.Length == 0 ? "extensionId" : "actionId";
            postJson(WebViewExtensionsPayloadFactory.ExtensionActionResult(
                extensionId,
                actionId,
                false,
                $"缺少扩展动作参数：{missingField}。"));
            return;
        }

        // 手动执行没有手势目标窗口；光标位置在消息进入 UI 线程时取，避免后台线程等待期间漂移。
        var cursor = getCursorPosition();
        var context = new ExtensionActionContext
        {
            TargetWindow = IntPtr.Zero,
            CursorX = cursor.X,
            CursorY = cursor.Y,
            ShowToast = null
        };

        // 插件动作可能较慢或阻塞，投递到线程池执行，避免冻结 WebView/UI 线程；完成后统一切回 UI 线程回发结果。
        Task.Run(() =>
        {
            bool success;
            string error;
            try
            {
                success = ExtensionRuntime.TryExecute(extensionId, actionId, context, out error);
            }
            catch (Exception exception)
            {
                success = false;
                error = $"扩展动作执行失败：{exception.Message}";
                AppLogger.Error(
                    "ExtensionCoordinator",
                    "extension-action-failed",
                    $"Extension action '{extensionId}/{actionId}' failed unexpectedly.",
                    exception);
            }

            if (string.IsNullOrWhiteSpace(error))
            {
                error = success ? "" : "扩展动作执行失败。";
            }

            if (success)
            {
                AppLogger.Information(
                    "ExtensionCoordinator",
                    "extension-action-invoked",
                    $"Extension action '{extensionId}/{actionId}' finished successfully.");
            }
            else
            {
                AppLogger.Warning(
                    "ExtensionCoordinator",
                    "extension-action-failed",
                    $"Extension action '{extensionId}/{actionId}' failed: {error}");
            }

            var payload = WebViewExtensionsPayloadFactory.ExtensionActionResult(extensionId, actionId, success, error);
            dispatch(() => postJson(payload));
        });
    }

    /// <summary>
    /// 拉取插件商店索引并推送给 WebView。网络请求在后台线程执行，完成后统一切回 UI 线程回发。
    /// </summary>
    public void GetExtensionCatalog()
    {
        var store = extensionStore;
        if (store is null)
        {
            postJson(WebViewExtensionsPayloadFactory.ExtensionCatalog(
                Array.Empty<ExtensionCatalogEntry>(),
                "扩展索引服务未初始化。"));
            return;
        }

        Task.Run(async () =>
        {
            string payload;
            try
            {
                var result = await store.FetchCatalogAsync().ConfigureAwait(false);
                if (result.Error is null)
                {
                    AppLogger.Information(
                        "ExtensionCoordinator",
                        "extension-catalog-fetched",
                        $"Fetched the extension catalog with {result.Entries.Count} entry/entries from the settings page.");
                }

                payload = WebViewExtensionsPayloadFactory.ExtensionCatalog(result.Entries, result.Error);
            }
            catch (Exception exception)
            {
                AppLogger.Error(
                    "ExtensionCoordinator",
                    "extension-catalog-fetch-failed",
                    "Fetching the extension catalog failed unexpectedly.",
                    exception);
                payload = WebViewExtensionsPayloadFactory.ExtensionCatalog(
                    Array.Empty<ExtensionCatalogEntry>(),
                    $"获取插件索引失败：{exception.Message}");
            }

            dispatch(() => postJson(payload));
        });
    }

    /// <summary>
    /// 安装商店扩展：后台拉取索引、下载校验并解压到扩展目录，成功后重载扩展并推送
    /// <c>extension-operation-result</c> 与最新的 <c>extensions</c> 列表；失败只推送操作结果。
    /// </summary>
    public void InstallExtension(string json)
    {
        const string operation = "install";
        InstallExtensionWebMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<InstallExtensionWebMessage>(json, WebMessageJson.Options);
        }
        catch (JsonException exception)
        {
            postJson(WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                "",
                false,
                $"无法解析扩展安装请求：{exception.Message}"));
            return;
        }

        var extensionId = (message?.ExtensionId ?? "").Trim();
        if (extensionId.Length == 0)
        {
            postJson(WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                "",
                false,
                "缺少扩展标识（extensionId）。"));
            return;
        }

        var store = extensionStore;
        if (store is null)
        {
            postJson(WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                extensionId,
                false,
                "扩展索引服务未初始化。"));
            return;
        }

        // 下载与解压可能耗时，投递到线程池执行，避免冻结 WebView/UI 线程；完成后统一切回 UI 线程回发。
        Task.Run(async () =>
        {
            bool success;
            string? error;
            try
            {
                var result = await store.InstallAsync(extensionId).ConfigureAwait(false);
                success = result.Success;
                error = result.Error;
            }
            catch (Exception exception)
            {
                success = false;
                error = $"安装扩展失败：{exception.Message}";
                AppLogger.Error(
                    "ExtensionCoordinator",
                    "extension-install-failed",
                    $"Installing extension '{extensionId}' failed unexpectedly.",
                    exception);
            }

            if (success)
            {
                // 新扩展落盘后重载目录，使其立即出现在扩展列表并完成加载。
                var manager = ExtensionRuntime.Manager;
                if (manager is not null)
                {
                    try
                    {
                        manager.Reload();
                    }
                    catch (Exception exception)
                    {
                        success = false;
                        error = $"安装扩展后重载扩展列表失败：{exception.Message}";
                        AppLogger.Error(
                            "ExtensionCoordinator",
                            "extension-install-reload-failed",
                            $"Reloading extensions after installing '{extensionId}' failed.",
                            exception);
                    }
                }
            }

            if (!success && string.IsNullOrWhiteSpace(error))
            {
                error = "安装扩展失败。";
            }

            if (success)
            {
                AppLogger.Information(
                    "ExtensionCoordinator",
                    "extension-install-succeeded",
                    $"Extension '{extensionId}' was installed from the settings page.");
            }
            else
            {
                AppLogger.Warning(
                    "ExtensionCoordinator",
                    "extension-install-failed",
                    $"Installing extension '{extensionId}' failed: {error}");
            }

            var payload = WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                extensionId,
                success,
                success ? null : error);
            if (success)
            {
                dispatch(() =>
                {
                    postJson(payload);
                    PostExtensions();
                });
            }
            else
            {
                dispatch(() => postJson(payload));
            }
        });
    }

    /// <summary>
    /// 更新商店扩展：后台拉取索引、比较版本并替换扩展目录，成功后重载扩展并推送
    /// <c>extension-operation-result</c> 与最新的 <c>extensions</c> 列表；失败只推送操作结果。
    /// </summary>
    public void UpdateExtension(string json)
    {
        const string operation = "update";
        UpdateExtensionWebMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<UpdateExtensionWebMessage>(json, WebMessageJson.Options);
        }
        catch (JsonException exception)
        {
            postJson(WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                "",
                false,
                $"无法解析扩展更新请求：{exception.Message}"));
            return;
        }

        var extensionId = (message?.ExtensionId ?? "").Trim();
        if (extensionId.Length == 0)
        {
            postJson(WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                "",
                false,
                "缺少扩展标识（extensionId）。"));
            return;
        }

        var store = extensionStore;
        if (store is null)
        {
            postJson(WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                extensionId,
                false,
                "扩展索引服务未初始化。"));
            return;
        }

        // 下载、解压与替换可能耗时，投递到线程池执行，避免冻结 WebView/UI 线程；完成后统一切回 UI 线程回发。
        Task.Run(async () =>
        {
            bool success;
            string? error;
            try
            {
                var result = await store.UpdateAsync(extensionId).ConfigureAwait(false);
                success = result.Success;
                error = result.Error;
            }
            catch (Exception exception)
            {
                success = false;
                error = $"更新扩展失败：{exception.Message}";
                AppLogger.Error(
                    "ExtensionCoordinator",
                    "extension-update-failed",
                    $"Updating extension '{extensionId}' failed unexpectedly.",
                    exception);
            }

            if (success)
            {
                // 新版本落盘后重载目录，使其立即完成加载并出现在扩展列表。
                var manager = ExtensionRuntime.Manager;
                if (manager is not null)
                {
                    try
                    {
                        manager.Reload();
                    }
                    catch (Exception exception)
                    {
                        success = false;
                        error = $"更新扩展后重载扩展列表失败：{exception.Message}";
                        AppLogger.Error(
                            "ExtensionCoordinator",
                            "extension-update-reload-failed",
                            $"Reloading extensions after updating '{extensionId}' failed.",
                            exception);
                    }
                }
            }

            if (!success && string.IsNullOrWhiteSpace(error))
            {
                error = "更新扩展失败。";
            }

            if (success)
            {
                AppLogger.Information(
                    "ExtensionCoordinator",
                    "extension-update-succeeded",
                    $"Extension '{extensionId}' was updated from the settings page.");
            }
            else
            {
                AppLogger.Warning(
                    "ExtensionCoordinator",
                    "extension-update-failed",
                    $"Updating extension '{extensionId}' failed: {error}");
            }

            var payload = WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                extensionId,
                success,
                success ? null : error);
            if (success)
            {
                dispatch(() =>
                {
                    postJson(payload);
                    PostExtensions();
                });
            }
            else
            {
                dispatch(() => postJson(payload));
            }
        });
    }

    /// <summary>
    /// 卸载扩展：必须由前端显式携带 <c>confirmed: true</c> 二次确认；无论成功失败都推送
    /// <c>extension-operation-result</c> 与最新的 <c>extensions</c> 列表。
    /// </summary>
    public void UninstallExtension(string json)
    {
        const string operation = "uninstall";
        UninstallExtensionWebMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<UninstallExtensionWebMessage>(json, WebMessageJson.Options);
        }
        catch (JsonException exception)
        {
            postJson(WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                "",
                false,
                $"无法解析扩展卸载请求：{exception.Message}"));
            return;
        }

        var extensionId = (message?.ExtensionId ?? "").Trim();
        if (extensionId.Length == 0)
        {
            postJson(WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                "",
                false,
                "缺少扩展标识（extensionId）。"));
            return;
        }

        if (message?.Confirmed != true)
        {
            postJson(WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                extensionId,
                false,
                "卸载扩展需要二次确认。"));
            return;
        }

        var manager = ExtensionRuntime.Manager;
        if (manager is null)
        {
            postJson(WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                extensionId,
                false,
                "扩展系统未初始化。"));
            return;
        }

        // 卸载会释放加载上下文并删除目录，投递到线程池执行，避免阻塞 UI 线程；完成后统一切回 UI 线程回发。
        Task.Run(() =>
        {
            bool success;
            string? error;
            try
            {
                success = manager.Uninstall(extensionId, out var uninstallError);
                error = uninstallError;
            }
            catch (Exception exception)
            {
                success = false;
                error = $"卸载扩展失败：{exception.Message}";
                AppLogger.Error(
                    "ExtensionCoordinator",
                    "extension-uninstall-failed",
                    $"Uninstalling extension '{extensionId}' failed unexpectedly.",
                    exception);
            }

            if (!success && string.IsNullOrWhiteSpace(error))
            {
                error = "卸载扩展失败。";
            }

            if (success)
            {
                AppLogger.Information(
                    "ExtensionCoordinator",
                    "extension-uninstall-succeeded",
                    $"Extension '{extensionId}' was uninstalled from the settings page.");
            }
            else
            {
                AppLogger.Warning(
                    "ExtensionCoordinator",
                    "extension-uninstall-failed",
                    $"Uninstalling extension '{extensionId}' failed: {error}");
            }

            var payload = WebViewExtensionsPayloadFactory.ExtensionOperationResult(
                operation,
                extensionId,
                success,
                success ? null : error);
            dispatch(() =>
            {
                postJson(payload);
                PostExtensions();
            });
        });
    }

    /// <summary>
    /// 更新持久化的禁用列表：去空白、忽略大小写去重，禁用时加入（已存在则保留原位置），启用时移除。
    /// 与 <c>GestureConfigNormalizer.NormalizeExtensionIds</c> 的清洗规则保持一致。
    /// </summary>
    internal static List<string> ApplyDisabledChange(IEnumerable<string>? disabledIds, string extensionId, bool enabled)
    {
        var targetId = (extensionId ?? "").Trim();
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in disabledIds ?? [])
        {
            var id = (value ?? "").Trim();
            if (id.Length == 0 || !seen.Add(id))
            {
                continue;
            }

            if (enabled && string.Equals(id, targetId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            result.Add(id);
        }

        if (!enabled && targetId.Length > 0 && seen.Add(targetId))
        {
            result.Add(targetId);
        }

        return result;
    }

    private void PostExtensionToggleFailure(string message)
    {
        postConfigResult(false, message, "extension-toggle");
    }
}
