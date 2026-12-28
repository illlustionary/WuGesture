using System.Runtime.CompilerServices;
using WuGesture.App;
using WuGesture.Extensibility;

namespace WuGesture.App.Extensions;

internal sealed partial class ExtensionManager : IDisposable
{
    private static ExtensionSnapshot BuildSnapshot(
        string fallbackId,
        ExtensionManifest? manifest,
        ExtensionStatus status,
        bool enabled,
        string? error,
        IReadOnlyList<ExtensionActionSnapshot> actions)
    {
        return new ExtensionSnapshot(
            Id: manifest?.Id ?? fallbackId,
            Name: manifest?.Name ?? fallbackId,
            Version: manifest?.Version ?? "",
            Author: manifest?.Author ?? "",
            Description: manifest?.Description ?? "",
            License: manifest?.License ?? "",
            Status: status,
            Enabled: enabled,
            ApiVersion: manifest?.ApiVersion ?? 0,
            MinHostVersion: manifest?.MinHostVersion ?? "",
            Error: error,
            Actions: actions)
        {
            Keywords = manifest?.Keywords ?? Array.Empty<string>()
        };
    }

    private static string ResolveFolderName(string directoryPath)
    {
        var trimmed = Path.TrimEndingDirectorySeparator(directoryPath);
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrEmpty(name) ? trimmed : name;
    }

    private static IReadOnlyList<string> EnumerateSubdirectories(string directory)
    {
        return Directory.GetDirectories(directory);
    }

    private static void WriteToAppLogger(AppLogLevel level, string eventName, string message, Exception? exception)
    {
        switch (level)
        {
            case AppLogLevel.Information:
                AppLogger.Information(LogSource, eventName, message);
                break;
            case AppLogLevel.Warning:
                AppLogger.Warning(LogSource, eventName, message, exception);
                break;
            case AppLogLevel.Error:
                if (exception is null)
                {
                    AppLogger.Warning(LogSource, eventName, message);
                }
                else
                {
                    AppLogger.Error(LogSource, eventName, message, exception);
                }

                break;
        }
    }

    private sealed class ExtensionEntry
    {
        public required string DirectoryPath { get; init; }

        public required string FolderName { get; init; }

        public ExtensionManifest? Manifest { get; init; }

        public string? EntryAssemblyPath { get; init; }

        public ExtensionSnapshot? Snapshot { get; set; }

        public ExtensionLoader? Loader { get; set; }
    }
}
