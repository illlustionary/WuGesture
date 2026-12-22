using System.Reflection;
using System.Runtime.Loader;
using WuGesture.App;
using WuGesture.Extensibility;

namespace WuGesture.App.Extensions;

/// <summary>
/// 一次扩展加载的结果。失败时 <see cref="Loader"/> 为 <see langword="null"/>，调用方只保留状态快照。
/// </summary>
internal sealed record ExtensionLoadResult(
    ExtensionStatus Status,
    ExtensionLoader? Loader,
    string? Error);

/// <summary>
/// 单个扩展的加载句柄：持有可回收的 <see cref="AssemblyLoadContext"/>、插件实例与动作列表。
/// 释放时先调用插件的释放接口，再卸载上下文；不强制 GC，允许运行时延迟回收程序集。
/// </summary>
internal sealed class ExtensionLoader : IDisposable
{
    private static readonly TimeSpan AsyncDisposeTimeout = TimeSpan.FromSeconds(2);

    private readonly string extensionId;
    private readonly ExtensionLogHandler log;
    private PluginLoadContext? loadContext;
    private IWuGestureExtension? instance;
    private IReadOnlyList<IExtensionAction> actionInstances;
    private IReadOnlyList<ExtensionActionSnapshot> actions;
    private int disposed;

    private ExtensionLoader(
        PluginLoadContext loadContext,
        string extensionId,
        IWuGestureExtension instance,
        IReadOnlyList<IExtensionAction> actionInstances,
        IReadOnlyList<ExtensionActionSnapshot> actions,
        ExtensionLogHandler log)
    {
        this.extensionId = extensionId;
        this.loadContext = loadContext;
        this.instance = instance;
        this.actionInstances = actionInstances;
        this.actions = actions;
        this.log = log;
    }

    internal IWuGestureExtension? Instance => instance;

    internal IReadOnlyList<ExtensionActionSnapshot> Actions => actions;

    internal bool TryGetAction(string actionId, out IExtensionAction? action)
    {
        var snapshots = actions;
        var instances = actionInstances;
        for (var index = 0; index < snapshots.Count; index++)
        {
            if (string.Equals(snapshots[index].Id, actionId, StringComparison.Ordinal))
            {
                action = instances[index];
                return true;
            }
        }

        action = null;
        return false;
    }

    /// <summary>
    /// 为单个清单创建加载上下文并加载入口类型。所有加载期、构造期与 <c>GetActions</c> 异常都转换为失败状态，
    /// 失败路径会卸载上下文并清空引用。
    /// </summary>
    internal static ExtensionLoadResult Load(ExtensionManifest manifest, string entryAssemblyPath, ExtensionLogHandler log)
    {
        if (!File.Exists(entryAssemblyPath))
        {
            log(
                AppLogLevel.Warning,
                "extension-assembly-missing",
                $"Extension '{manifest.Id}' entry assembly '{manifest.EntryAssembly}' was not found.",
                null);
            return new ExtensionLoadResult(
                ExtensionStatus.LoadFailed,
                null,
                $"入口程序集不存在：{manifest.EntryAssembly}");
        }

        PluginLoadContext? loadContext = null;
        try
        {
            loadContext = new PluginLoadContext(manifest.Id, entryAssemblyPath);
            var assembly = loadContext.LoadFromAssemblyPath(entryAssemblyPath);
            var entryType = assembly.GetType(manifest.EntryType, throwOnError: false);
            if (entryType is null || !typeof(IWuGestureExtension).IsAssignableFrom(entryType))
            {
                UnloadContextQuietly(loadContext, manifest.Id, log);
                return new ExtensionLoadResult(
                    ExtensionStatus.EntryNotFound,
                    null,
                    $"未找到实现 {nameof(IWuGestureExtension)} 的入口类型：{manifest.EntryType}");
            }

            IWuGestureExtension extension;
            try
            {
                extension = Activator.CreateInstance(entryType) as IWuGestureExtension
                    ?? throw new InvalidOperationException("入口类型没有可用的公共无参构造函数。");
            }
            catch (Exception exception)
            {
                UnloadContextQuietly(loadContext, manifest.Id, log);
                return new ExtensionLoadResult(
                    ExtensionStatus.InitFailed,
                    null,
                    $"创建扩展实例失败：{DescribeException(exception)}");
            }

            var collectedActions = new List<IExtensionAction>();
            var collectedSnapshots = new List<ExtensionActionSnapshot>();
            try
            {
                var producedActions = extension.GetActions();
                if (producedActions is not null)
                {
                    var seenActionIds = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var action in producedActions)
                    {
                        // 单个动作元数据不完整不应拖垮整个扩展：跳过空 Id/DisplayName 与重复 Id 的动作。
                        if (action is null ||
                            string.IsNullOrWhiteSpace(action.Id) ||
                            string.IsNullOrWhiteSpace(action.DisplayName))
                        {
                            continue;
                        }

                        if (!seenActionIds.Add(action.Id))
                        {
                            continue;
                        }

                        collectedActions.Add(action);
                        collectedSnapshots.Add(new ExtensionActionSnapshot(
                            action.Id,
                            action.DisplayName,
                            string.IsNullOrWhiteSpace(action.Description) ? null : action.Description));
                    }
                }
            }
            catch (Exception exception)
            {
                // 实例已构造成功，先按释放契约清理它，再卸载上下文，避免插件改动的系统状态残留。
                DisposeInstance(extension, manifest.Id, log);
                UnloadContextQuietly(loadContext, manifest.Id, log);
                return new ExtensionLoadResult(
                    ExtensionStatus.InitFailed,
                    null,
                    $"读取扩展动作失败：{DescribeException(exception)}");
            }

            var loader = new ExtensionLoader(
                loadContext,
                manifest.Id,
                extension,
                collectedActions.ToArray(),
                Array.AsReadOnly(collectedSnapshots.ToArray()),
                log);
            loadContext = null;
            return new ExtensionLoadResult(ExtensionStatus.Loaded, loader, null);
        }
        catch (Exception exception)
        {
            // ReflectionTypeLoadException、BadImageFormatException、FileLoadException 等加载期异常统一归为 LoadFailed。
            UnloadContextQuietly(loadContext, manifest.Id, log);
            log(
                AppLogLevel.Error,
                "extension-load-failed",
                $"Failed to load extension '{manifest.Id}' from '{entryAssemblyPath}'.",
                exception);
            return new ExtensionLoadResult(
                ExtensionStatus.LoadFailed,
                null,
                $"加载扩展程序集失败：{DescribeException(exception)}");
        }
    }

    /// <summary>
    /// 调用插件的 <see cref="IDisposable"/> / <see cref="IAsyncDisposable"/>（同步等待上限 2 秒）并卸载上下文。
    /// 任何释放异常只记录日志不向外抛出；可重复调用。
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        var currentInstance = instance;
        instance = null;
        if (currentInstance is not null)
        {
            DisposeInstance(currentInstance, extensionId, log);
        }

        actionInstances = Array.Empty<IExtensionAction>();
        actions = Array.Empty<ExtensionActionSnapshot>();

        var context = loadContext;
        loadContext = null;
        if (context is not null)
        {
            UnloadContextQuietly(context, extensionId, log);
        }
    }

    private static void DisposeInstance(object instance, string extensionId, ExtensionLogHandler log)
    {
        if (instance is IDisposable disposable)
        {
            try
            {
                disposable.Dispose();
            }
            catch (Exception exception)
            {
                log(
                    AppLogLevel.Warning,
                    "extension-dispose-failed",
                    $"Extension '{extensionId}' Dispose threw an exception.",
                    exception);
            }
        }

        if (instance is IAsyncDisposable asyncDisposable)
        {
            try
            {
                var disposeTask = asyncDisposable.DisposeAsync().AsTask();
                if (!disposeTask.Wait(AsyncDisposeTimeout))
                {
                    log(
                        AppLogLevel.Warning,
                        "extension-async-dispose-timeout",
                        $"Extension '{extensionId}' async dispose timed out after {AsyncDisposeTimeout.TotalSeconds:0} seconds.",
                        null);
                }
            }
            catch (Exception exception)
            {
                log(
                    AppLogLevel.Warning,
                    "extension-async-dispose-failed",
                    $"Extension '{extensionId}' async dispose threw an exception.",
                    exception);
            }
        }
    }

    private static void UnloadContextQuietly(AssemblyLoadContext? loadContext, string extensionId, ExtensionLogHandler log)
    {
        if (loadContext is null)
        {
            return;
        }

        try
        {
            loadContext.Unload();
        }
        catch (Exception exception)
        {
            log(
                AppLogLevel.Warning,
                "extension-unload-failed",
                $"Unloading extension '{extensionId}' failed.",
                exception);
        }
    }

    private static string DescribeException(Exception exception)
    {
        if (exception is TargetInvocationException { InnerException: { } innerException })
        {
            return innerException.GetBaseException().Message;
        }

        if (exception is ReflectionTypeLoadException typeLoadException)
        {
            var loaderExceptions = typeLoadException.LoaderExceptions;
            if (loaderExceptions is { Length: > 0 } && loaderExceptions[0] is { } loaderException)
            {
                return loaderException.Message;
            }
        }

        return exception.GetBaseException().Message;
    }

    /// <summary>
    /// 每个插件独立的可回收加载上下文。契约程序集固定回落到默认上下文，保证宿主与插件看到同一个接口 Type；
    /// 其余程序集通过 <see cref="AssemblyDependencyResolver"/> 从插件目录解析。
    /// </summary>
    private sealed class PluginLoadContext : AssemblyLoadContext
    {
        private readonly AssemblyDependencyResolver resolver;

        public PluginLoadContext(string pluginId, string entryAssemblyPath)
            : base(pluginId, isCollectible: true)
        {
            resolver = new AssemblyDependencyResolver(entryAssemblyPath);
        }

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            if (string.Equals(assemblyName.Name, ExtensionApi.ContractAssemblyName, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var assemblyPath = resolver.ResolveAssemblyToPath(assemblyName);
            return assemblyPath is null ? null : LoadFromAssemblyPath(assemblyPath);
        }

        protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
        {
            var libraryPath = resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
            return libraryPath is null ? IntPtr.Zero : LoadUnmanagedDllFromPath(libraryPath);
        }
    }
}
