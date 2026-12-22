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

    public ExtensionCoordinator(
        Func<LoadedGestureConfig?> getConfig,
        Action<string> postJson,
        Action<bool, string, string> postConfigResult,
        Action saveCurrent,
        Action<string, string> openDirectory,
        Action<Action> dispatch,
        Func<Point>? getCursorPosition = null)
    {
        this.getConfig = getConfig;
        this.postJson = postJson;
        this.postConfigResult = postConfigResult;
        this.saveCurrent = saveCurrent;
        this.openDirectory = openDirectory;
        this.dispatch = dispatch;
        this.getCursorPosition = getCursorPosition ?? (() => Cursor.Position);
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

    public void ReloadExtensions()
    {
        var manager = ExtensionRuntime.Manager;
        if (manager is not null)
        {
            try
            {
                manager.Reload();
            }
            catch (Exception exception)
            {
                AppLogger.Error(
                    "ExtensionCoordinator",
                    "extension-reload-failed",
                    "Reloading the extensions directory failed.",
                    exception);
                postConfigResult(false, $"重载扩展失败：{exception.Message}", "extension-reload");
            }
        }

        PostExtensions();
    }

    public void OpenExtensionsFolder()
    {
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
