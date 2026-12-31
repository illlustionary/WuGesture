using System.Drawing;
using WuGesture.App;
using WuGesture.App.Extensions;
using WuGesture.App.Tests.Extensions;

namespace WuGesture.App.Tests;

/// <summary>
/// 扩展页 WebView 消息协调器测试。ExtensionRuntime.Manager 与假插件标记路径是进程级状态，
/// 因此加入禁止并行的 Extensions 集合，并在每个用例结束恢复静态入口。
/// </summary>
[Collection("Extensions")]
public sealed partial class ExtensionCoordinatorTests : IDisposable
{
    private readonly ExtensionTestEnvironment env = new();
    private readonly ExtensionManager? previousManager = ExtensionRuntime.Manager;

    public void Dispose()
    {
        // 清理临时目录前先置空静态入口，避免残留的 Manager 引用阻碍插件程序集与目录释放。
        var managerToRestore = previousManager;
        ExtensionRuntime.Manager = null;
        try
        {
            env.Dispose();
        }
        finally
        {
            AppPaths.ResetForTests();
            ExtensionRuntime.Manager = managerToRestore;
        }
    }

    private static ExtensionCoordinator CreateCoordinator(
        Recorder recorder,
        Action? saveCurrent = null,
        Action<string, string>? openDirectory = null,
        Point cursor = default,
        ExtensionStore? extensionStore = null,
        Action? refreshNames = null)
    {
        return new ExtensionCoordinator(
            () => null,
            recorder.PostJson,
            recorder.PostConfigResult,
            saveCurrent ?? (() => { }),
            openDirectory ?? ((_, _) => { }),
            action => action(),
            () => cursor,
            extensionStore,
            refreshNames);
    }

    private static void ConfigureAppPaths(TemporaryDirectory temp)
    {
        var localRoot = Path.Combine(temp.Path, "Local", "WuGesture");
        var roamingRoot = Path.Combine(temp.Path, "Roaming", "WuGesture");
        var programDirectory = Path.Combine(temp.Path, "Program");
        Directory.CreateDirectory(programDirectory);
        AppPaths.ConfigureForTests(localRoot, roamingRoot, programDirectory);
    }

    private ExtensionStore CreateStore(HttpMessageHandler handler, Version? hostVersion = null)
    {
        return new ExtensionStore(
            env.ExtensionsDirectory,
            hostVersion ?? new Version(1, 18, 0),
            handler);
    }

    private sealed class Recorder
    {
        private readonly object gate = new();
        private readonly List<string> posted = [];
        private readonly List<(bool Success, string Message, string Operation)> configResults = [];

        public IReadOnlyList<string> Posted
        {
            get
            {
                lock (gate)
                {
                    return [.. posted];
                }
            }
        }

        public IReadOnlyList<(bool Success, string Message, string Operation)> ConfigResults
        {
            get
            {
                lock (gate)
                {
                    return [.. configResults];
                }
            }
        }

        public void PostJson(string payload)
        {
            lock (gate)
            {
                posted.Add(payload);
            }
        }

        public void PostConfigResult(bool success, string message, string operation)
        {
            lock (gate)
            {
                configResults.Add((success, message, operation));
            }
        }

        public (bool Success, string Message, string Operation) WaitForConfigResult(int expectedCount)
        {
            WaitUntil(() => ConfigResults.Count >= expectedCount, $"{expectedCount} config result(s)");
            return ConfigResults[expectedCount - 1];
        }

        public void WaitForPostedCount(int expectedCount)
        {
            WaitUntil(() => Posted.Count >= expectedCount, $"{expectedCount} posted message(s)");
        }

        private static void WaitUntil(Func<bool> condition, string description)
        {
            var deadline = Environment.TickCount64 + 5000;
            while (Environment.TickCount64 < deadline)
            {
                if (condition())
                {
                    return;
                }

                Thread.Sleep(10);
            }

            throw new TimeoutException($"Timed out waiting for {description}.");
        }
    }
}
