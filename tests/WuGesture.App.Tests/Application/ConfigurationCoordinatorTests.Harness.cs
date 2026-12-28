using System.Text.Json;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class ConfigurationCoordinatorTests
{
    private sealed class CoordinatorHarness : IDisposable
    {
        private readonly TemporaryDirectory directory = new();
        private readonly List<(bool Success, string Message, string Operation)> configResults = [];
        private readonly List<(string Operation, bool Success, string Message)> webDavResults = [];

        public CoordinatorHarness()
        {
            ConfigPath = Path.Combine(directory.Path, "wugesture.settings.json");
            Coordinator = new ConfigurationCoordinator(
                getConfig: () => null,
                applyConfig: _ => ApplyCount++,
                postRules: () => RulesPostCount++,
                postConfigResult: (success, message, operation) =>
                {
                    lock (configResults)
                    {
                        configResults.Add((success, message, operation));
                    }
                },
                postWebDavResult: (operation, success, message) =>
                {
                    lock (webDavResults)
                    {
                        webDavResults.Add((operation, success, message));
                    }
                },
                getDialogOwner: () => null,
                dispatch: action => action(),
                configStore: new GestureConfigStore(ConfigPath));
        }

        public string ConfigPath { get; }

        public ConfigurationCoordinator Coordinator { get; }

        public int ApplyCount { get; private set; }

        public int RulesPostCount { get; private set; }

        public IReadOnlyList<(bool Success, string Message, string Operation)> ConfigResults
        {
            get
            {
                lock (configResults)
                {
                    return [.. configResults];
                }
            }
        }

        public IReadOnlyList<(string Operation, bool Success, string Message)> WebDavResults
        {
            get
            {
                lock (webDavResults)
                {
                    return [.. webDavResults];
                }
            }
        }

        public (bool Success, string Message, string Operation) WaitForConfigResult()
        {
            var deadline = Environment.TickCount64 + 5000;
            while (Environment.TickCount64 < deadline)
            {
                lock (configResults)
                {
                    if (configResults.Count > 0)
                    {
                        return configResults[0];
                    }
                }

                Thread.Sleep(10);
            }

            throw new TimeoutException("Timed out waiting for the configuration write to complete.");
        }

        public void Dispose()
        {
            Coordinator.Dispose();
            directory.Dispose();
        }
    }
}
