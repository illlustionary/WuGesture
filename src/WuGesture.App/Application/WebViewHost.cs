using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace WuGesture.App;

internal sealed class WebViewHost : IDisposable
{
    private const string BrowserProcessName = "msedgewebview2";
    private const int MaxSuspendedMessages = 16;
    private static readonly TimeSpan BrowserShutdownTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan BrowserShutdownPollInterval = TimeSpan.FromMilliseconds(250);
    /// <summary>
    /// The WinForms wrapper keeps its controller private, and only updates <c>IsVisible</c> when the control
    /// itself changes visibility - hiding the parent form does not reach it. Suspending requires
    /// <c>IsVisible == false</c>, so the controller has to be reached through this field. When it is missing
    /// the host simply stays alive while hidden instead of failing the hide path. The private field name is
    /// guarded by <c>WebViewHostReflectionGuardTests</c> so a WebView2 SDK upgrade that renames it fails fast.
    /// </summary>
    internal const string ControllerFieldName = "_coreWebView2Controller";
    private static readonly FieldInfo? ControllerField = typeof(WebView2).GetField(
        ControllerFieldName,
        BindingFlags.Instance | BindingFlags.NonPublic);

    private readonly Control owner;
    private readonly Control contentHost;
    private readonly Func<bool> canUseUi;
    private readonly Action<string> onMessageReceived;
    private readonly string userDataFolder;
    private WebView2? webView;
    private CoreWebView2Environment? environment;
    private Color defaultBackgroundColor = SystemColors.Window;
    private string initialTheme = "light";
    private string initialUiStyle = GestureConfigContract.AppearanceUiStyles.Default;
    private bool isInitializing;
    private bool isSuspended;
    private TaskCompletionSource? navigationCompletion;
    /// <summary>
    /// Payloads produced while the browser was suspended. A suspended page cannot receive messages, and
    /// dropping them would leave the restored UI with stale state (for example a paused indicator or an
    /// updated rule set), so they are replayed on resume.
    /// </summary>
    private readonly Queue<string> suspendedMessages = new();

    public WebViewHost(Control owner, Control contentHost, Func<bool> canUseUi, Action<string> onMessageReceived)
    {
        this.owner = owner;
        this.contentHost = contentHost;
        this.canUseUi = canUseUi;
        this.onMessageReceived = onMessageReceived;
        userDataFolder = WebViewHostContract.ResolveUserDataFolder();
    }

    public async Task EnsureAsync()
    {
        if (webView is { IsDisposed: false, CoreWebView2: not null })
        {
            // 挂起状态下控制器仍然存活，恢复时先唤醒，避免显示冻结的画面。
            Resume();
            return;
        }

        if (isInitializing)
        {
            return;
        }

        isInitializing = true;
        try
        {
            AppLogger.Information("WebViewHost", "initializing", "Initializing the WebView2 configuration host.");
            Dispose();
            Directory.CreateDirectory(userDataFolder);
            environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
            if (!canUseUi())
            {
                Dispose();
                return;
            }

            var createdWebView = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = defaultBackgroundColor,
                // Dragging a file or link onto the window would otherwise navigate the configuration UI to an
                // arbitrary origin whose scripts can still post WebView messages to the host.
                AllowExternalDrop = false
            };
            webView = createdWebView;
            contentHost.Controls.Add(createdWebView);
            createdWebView.BringToFront();

            await createdWebView.EnsureCoreWebView2Async(environment);
            if (!canUseUi() || createdWebView.IsDisposed || !ReferenceEquals(webView, createdWebView))
            {
                return;
            }

            var coreWebView = createdWebView.CoreWebView2;
            coreWebView.WebMessageReceived += OnWebMessageReceived;
            coreWebView.ProcessFailed += OnProcessFailed;
            coreWebView.NavigationStarting += OnNavigationStarting;
            coreWebView.NewWindowRequested += OnNewWindowRequested;
            ApplyHostSettings(coreWebView.Settings);
            // 固定 100% 缩放：历史 profile 可能残留非 1.0 的缩放值，而缩放控件已关闭。
            createdWebView.ZoomFactor = 1.0;
            ConfigureHostMapping(coreWebView);
            AppLogger.Information(
                "WebViewHost",
                "ready",
                $"Serving the configuration UI with browser process {coreWebView.BrowserProcessId} from '{userDataFolder}'.");

            await coreWebView.AddScriptToExecuteOnDocumentCreatedAsync($$"""
                (() => {
                    const applyAppearance = () => {
                        if (document.documentElement) {
                            document.documentElement.dataset.theme = '{{initialTheme}}';
                            document.documentElement.dataset.uiStyle = '{{initialUiStyle}}';
                        }
                    };

                    applyAppearance();
                    document.addEventListener('DOMContentLoaded', applyAppearance, { once: true });
                })();
                """);
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            navigationCompletion = completion;
            void OnNavigationCompleted(object? _, CoreWebView2NavigationCompletedEventArgs __) => completion.TrySetResult();

            coreWebView.NavigationCompleted += OnNavigationCompleted;
            try
            {
                createdWebView.Source = WebViewHostContract.EntryUri;
                await completion.Task;
                AppLogger.Information("WebViewHost", "navigation-completed", "The WebView2 configuration host completed its initial navigation.");
            }
            finally
            {
                if (createdWebView.CoreWebView2 is not null)
                {
                    createdWebView.CoreWebView2.NavigationCompleted -= OnNavigationCompleted;
                }

                if (ReferenceEquals(navigationCompletion, completion))
                {
                    navigationCompletion = null;
                }
            }
        }
        catch (TaskCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException) when (!canUseUi() || webView is null)
        {
        }
        catch (Exception exception)
        {
            AppLogger.Error("WebViewHost", "initialization-failed", "Unable to initialize the WebView2 configuration host.", exception);
            Dispose();
        }
        finally
        {
            isInitializing = false;
        }
    }

    public bool IsReady => webView is { IsDisposed: false, CoreWebView2: not null };

    /// <summary>
    /// Suspends the live browser so a tray-hidden window stops consuming CPU and most of its memory,
    /// while keeping the DOM and every controller so the next restore does not rebuild the UI.
    /// Must run after the window is hidden: WebView2 refuses to suspend a visible view.
    /// </summary>
    public async Task SuspendAsync()
    {
        if (isSuspended || webView is not { IsDisposed: false, CoreWebView2: { } coreWebView })
        {
            return;
        }

        var controller = TryGetController();
        if (controller is null)
        {
            AppLogger.Information(
                "WebViewHost",
                "suspend-unsupported",
                "The WebView2 controller is not reachable, so the host stays active while the window is hidden.");
            return;
        }

        try
        {
            // WebView2 throws ERROR_INVALID_STATE unless the controller is invisible, and hiding the parent
            // form does not clear that flag. Hide the web content first so the suspend request is accepted.
            controller.IsVisible = false;
            if (!await coreWebView.TrySuspendAsync())
            {
                controller.IsVisible = true;
                AppLogger.Information(
                    "WebViewHost",
                    "suspend-skipped",
                    "The WebView2 configuration host declined to suspend; it stays active while hidden.");
                return;
            }

            isSuspended = true;
            AppLogger.Information(
                "WebViewHost",
                "suspended",
                "Suspended the WebView2 configuration host while the window is hidden.");
        }
        catch (Exception exception)
        {
            controller.IsVisible = true;
            AppLogger.Warning("WebViewHost", "suspend-failed", "Unable to suspend the WebView2 configuration host.", exception);
        }
    }

    /// <summary>
    /// Wakes a suspended browser. Idempotent so callers can invoke it on every restore path.
    /// </summary>
    public void Resume()
    {
        if (!isSuspended || webView is not { IsDisposed: false, CoreWebView2: { } coreWebView })
        {
            return;
        }

        try
        {
            // Showing the content resumes the browser implicitly; the explicit call covers hosts that keep
            // the page invisible for one more frame.
            if (TryGetController() is { } controller)
            {
                controller.IsVisible = true;
            }

            coreWebView.Resume();
            isSuspended = false;
            AppLogger.Information("WebViewHost", "resumed", "Resumed the WebView2 configuration host for the restored window.");
            FlushSuspendedMessages();
        }
        catch (Exception exception)
        {
            AppLogger.Warning("WebViewHost", "resume-failed", "Unable to resume the WebView2 configuration host.", exception);
        }
    }

    private CoreWebView2Controller? TryGetController()
    {
        if (webView is not { IsDisposed: false } || ControllerField is null)
        {
            return null;
        }

        return ControllerField.GetValue(webView) as CoreWebView2Controller;
    }

    public void TryPostJson(string payload)
    {
        if (webView is not { IsDisposed: false, CoreWebView2: not null })
        {
            return;
        }

        if (isSuspended)
        {
            // Keep only the newest payloads: the queue exists to prevent a stale restore, not to buffer a log.
            if (suspendedMessages.Count >= MaxSuspendedMessages)
            {
                suspendedMessages.Dequeue();
            }

            suspendedMessages.Enqueue(payload);
            return;
        }

        PostJsonNow(payload);
    }

    private void FlushSuspendedMessages()
    {
        if (suspendedMessages.Count == 0)
        {
            return;
        }

        var replayed = suspendedMessages.Count;
        while (suspendedMessages.Count > 0 && webView is { IsDisposed: false, CoreWebView2: not null })
        {
            PostJsonNow(suspendedMessages.Dequeue());
        }

        AppLogger.Information(
            "WebViewHost",
            "suspended-messages-replayed",
            $"Replayed {replayed} message(s) that arrived while the WebView2 configuration host was suspended.");
    }

    private void PostJsonNow(string payload)
    {
        if (webView is not { IsDisposed: false, CoreWebView2: not null })
        {
            return;
        }

        try
        {
            webView.CoreWebView2.PostWebMessageAsJson(payload);
        }
        catch (Exception exception)
        {
            AppLogger.Warning("WebViewHost", "post-message-failed", "Unable to post a message to the WebView2 host.", exception);
        }
    }

    public void SetInitialAppearance(Color backgroundColor, bool useDarkTheme, string? uiStyle = null)
    {
        defaultBackgroundColor = backgroundColor;
        initialTheme = useDarkTheme ? "dark" : "light";
        // 风格 id 会写入文档创建脚本，必须先按宽松规则收敛到安全字符集，避免配置内容破坏脚本。
        initialUiStyle = GestureConfigNormalizer.NormalizeAppearanceUiStyle(uiStyle);
        if (webView is { IsDisposed: false, CoreWebView2: null })
        {
            webView.DefaultBackgroundColor = backgroundColor;
        }
    }

    public void Dispose()
    {
        navigationCompletion?.TrySetCanceled();
        navigationCompletion = null;
        if (webView is null && environment is null)
        {
            return;
        }

        var browserProcessId = TryGetBrowserProcessId(webView);
        if (webView is { IsDisposed: false })
        {
            if (webView.CoreWebView2 is { } coreWebView)
            {
                coreWebView.WebMessageReceived -= OnWebMessageReceived;
                coreWebView.ProcessFailed -= OnProcessFailed;
                coreWebView.NavigationStarting -= OnNavigationStarting;
                coreWebView.NewWindowRequested -= OnNewWindowRequested;
            }

            contentHost.Controls.Remove(webView);
            webView.Dispose();
        }

        webView = null;
        environment = null;
        isSuspended = false;
        suspendedMessages.Clear();
        AppLogger.Information(
            "WebViewHost",
            "disposed",
            $"Released the WebView2 configuration host. Browser process: {browserProcessId?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}.");
        if (browserProcessId is int processId)
        {
            _ = ReapBrowserProcessAsync(processId);
        }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        // Only the mapped configuration UI may drive the host: a page that navigated elsewhere could otherwise
        // post save-rules (arbitrary program paths) or read the configuration posted back to the page.
        if (!IsTrustedSource(args.Source))
        {
            AppLogger.Warning(
                "WebViewHost",
                "web-message-rejected",
                $"Rejected a WebView message from an untrusted source: '{args.Source}'.");
            return;
        }

        onMessageReceived(args.WebMessageAsJson);
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs args)
    {
        if (IsTrustedSource(args.Uri))
        {
            return;
        }

        args.Cancel = true;
        AppLogger.Warning(
            "WebViewHost",
            "navigation-blocked",
            $"Blocked navigation away from the configuration UI: '{args.Uri}'.");
        TryOpenExternal(args.Uri);
    }

    private static void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs args)
    {
        args.Handled = true;
        TryOpenExternal(args.Uri);
    }

    internal static bool IsTrustedSource(string? source)
    {
        return Uri.TryCreate(source, UriKind.Absolute, out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps &&
            string.Equals(uri.Host, WebViewHostContract.HostName, StringComparison.OrdinalIgnoreCase);
    }

    private static void TryOpenExternal(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return;
        }

        try
        {
            using var browser = Process.Start(new ProcessStartInfo
            {
                FileName = uri.AbsoluteUri,
                UseShellExecute = true
            });
        }
        catch (Exception exception)
        {
            AppLogger.Warning(
                "WebViewHost",
                "external-navigation-failed",
                $"Unable to open '{uri.AbsoluteUri}' in the default browser.",
                exception);
        }
    }

    private void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs args)
    {
        AppLogger.Warning(
            "WebViewHost",
            "process-failed",
            $"The WebView2 host reported a failed process: {args.ProcessFailedKind}.");
    }

    private static void ApplyHostSettings(CoreWebView2Settings settings)
    {
        settings.IsStatusBarEnabled = false;
        settings.IsZoomControlEnabled = false;
        settings.IsSwipeNavigationEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
#if !DEBUG
        settings.AreDevToolsEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
#endif
    }

    private static void ConfigureHostMapping(CoreWebView2 coreWebView)
    {
        var webOutputPath = Path.Combine(
            AppContext.BaseDirectory,
            WebViewHostContract.OutputRootFolder);
        if (!Directory.Exists(webOutputPath))
        {
            throw new DirectoryNotFoundException(
                $"Web frontend output was not found at '{webOutputPath}'. Run 'dotnet build WuGesture.slnx' from the repository root first.");
        }

        coreWebView.SetVirtualHostNameToFolderMapping(
            WebViewHostContract.HostName,
            webOutputPath,
            CoreWebView2HostResourceAccessKind.Allow);
    }

    private static int? TryGetBrowserProcessId(WebView2? view)
    {
        try
        {
            if (view is not { IsDisposed: false, CoreWebView2: { } coreWebView })
            {
                return null;
            }

            return unchecked((int)coreWebView.BrowserProcessId);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// WebView2 can keep its browser process alive after the last controller is closed so that the next
    /// creation is faster (CoreWebView2Environment has no teardown API in this SDK). That keeps the whole
    /// configuration UI resident while the window sits in the tray, so the process is reclaimed once it is
    /// clearly idle and no newer WebView is using it.
    /// </summary>
    private async Task ReapBrowserProcessAsync(int browserProcessId)
    {
        try
        {
            var deadline = DateTime.UtcNow + BrowserShutdownTimeout;
            while (DateTime.UtcNow < deadline)
            {
                await Task.Delay(BrowserShutdownPollInterval);
                if (!IsProcessAlive(browserProcessId))
                {
                    AppLogger.Information(
                        "WebViewHost",
                        "browser-process-exited",
                        $"WebView2 browser process {browserProcessId} exited after the configuration UI was released.");
                    return;
                }
            }

            if (IsWebViewActive())
            {
                return;
            }

            using var process = Process.GetProcessById(browserProcessId);
            if (!string.Equals(process.ProcessName, BrowserProcessName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            process.Kill(entireProcessTree: true);
            AppLogger.Warning(
                "WebViewHost",
                "browser-process-reclaimed",
                $"WebView2 browser process {browserProcessId} was still running {BrowserShutdownTimeout.TotalSeconds:0} s after release and was terminated to reclaim its memory.");
        }
        catch (Exception exception)
        {
            AppLogger.Warning(
                "WebViewHost",
                "browser-process-reclaim-failed",
                "Unable to confirm or reclaim the WebView2 browser process.",
                exception);
        }
    }

    private static bool IsProcessAlive(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>
    /// Returns true when a WebView2 control is present again (or being created), so a pending reclaim must
    /// not touch the browser process the new control may already be reusing.
    /// </summary>
    private bool IsWebViewActive()
    {
        try
        {
            if (owner.IsDisposed || owner.Disposing || !owner.IsHandleCreated)
            {
                return true;
            }

            return owner.Invoke(new Func<bool>(() => isInitializing || webView is { IsDisposed: false }));
        }
        catch (Exception)
        {
            return true;
        }
    }
}
