using System.Text.Json;
using System.Text.Json.Nodes;
using WuGesture.App;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

[CollectionDefinition("Extensions", DisableParallelization = true)]
public sealed class ExtensionsTestSuite
{
}

/// <summary>
/// 扩展测试的共享夹具：临时扩展目录、独立 marker 文件路径与假插件复制。
/// 环境变量是进程级状态，因此扩展相关测试统一放入禁止并行的 Extensions 集合。
/// </summary>
internal sealed class ExtensionTestEnvironment : IDisposable
{
    public const string MarkerEnvironmentVariableName = "WUGESTURE_TEST_EXTENSION_MARKER";
    public const string DefaultExtensionId = "test.extension";
    public const string DefaultEntryType = "WuGesture.ExtensionTestFixtures.TestExtension";
    public const string PluginAssemblyFileName = "WuGesture.ExtensionTestFixtures.dll";

    private static readonly JsonSerializerOptions ManifestJsonOptions = new() { WriteIndented = true };
    private readonly TemporaryDirectory temp = new("WuGesture.ExtensionsTests");
    private readonly string? previousMarkerValue;

    public ExtensionTestEnvironment()
    {
        ExtensionsDirectory = Path.Combine(temp.Path, "extensions");
        Directory.CreateDirectory(ExtensionsDirectory);
        MarkerPath = Path.Combine(temp.Path, "marker.txt");
        previousMarkerValue = Environment.GetEnvironmentVariable(MarkerEnvironmentVariableName);
        Environment.SetEnvironmentVariable(MarkerEnvironmentVariableName, MarkerPath);
    }

    public string ExtensionsDirectory { get; }

    public string MarkerPath { get; }

    public string[] MarkerLines => File.Exists(MarkerPath) ? File.ReadAllLines(MarkerPath) : [];

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(MarkerEnvironmentVariableName, previousMarkerValue);
        CleanupTemporaryDirectory();
    }

    private void CleanupTemporaryDirectory()
    {
        const int maxAttempts = 10;
        const int retryDelayMilliseconds = 200;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                temp.Dispose();
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // 可回收 ALC 卸载后不强制 GC，插件程序集文件映射可能延迟释放；覆盖率采集（coverlet）等场景下
                // 插件 dll 可能一直被占用到进程结束。测试结束时的临时目录清理失败不应影响测试结论：
                // 先多次触发回收并短暂等待重试（约 2 秒），仍失败就吞掉这个清理期的 IO/访问异常。
                // 其他异常不属于清理竞争，保持照常抛出。
                if (attempt >= maxAttempts)
                {
                    return;
                }

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                Thread.Sleep(retryDelayMilliseconds);
            }
        }
    }

    public ExtensionManager CreateManager(
        Version? hostVersion = null,
        IEnumerable<string>? initiallyDisabledIds = null,
        ExtensionLogHandler? log = null)
    {
        return new ExtensionManager(
            ExtensionsDirectory,
            hostVersion ?? new Version(2, 0, 0),
            initiallyDisabledIds,
            log);
    }

    public string CreatePluginDirectory(string folderName, bool copyAssembly = true)
    {
        var directory = Path.Combine(ExtensionsDirectory, folderName);
        Directory.CreateDirectory(directory);
        if (copyAssembly)
        {
            var sourcePath = Path.Combine(AppContext.BaseDirectory, PluginAssemblyFileName);
            File.Copy(sourcePath, Path.Combine(directory, PluginAssemblyFileName), overwrite: true);
        }

        return directory;
    }

    public string WritePlugin(string folderName, string manifestJson, bool copyAssembly = true)
    {
        var directory = CreatePluginDirectory(folderName, copyAssembly);
        File.WriteAllText(Path.Combine(directory, "extension.json"), manifestJson);
        return directory;
    }

    public string WriteDefaultPlugin(
        string folderName = DefaultExtensionId,
        string? id = null,
        string? entryType = null,
        string? entryAssembly = null,
        int apiVersion = 1,
        string minHostVersion = "1.0.0",
        bool copyAssembly = true)
    {
        var manifestJson = BuildManifest(
            id: id ?? folderName,
            entryType: entryType ?? DefaultEntryType,
            entryAssembly: entryAssembly ?? PluginAssemblyFileName,
            apiVersion: apiVersion,
            minHostVersion: minHostVersion);
        return WritePlugin(folderName, manifestJson, copyAssembly);
    }

    public static string BuildManifest(
        string id = DefaultExtensionId,
        string name = "测试扩展",
        string version = "1.0.0",
        string author = "tester",
        string description = "测试用扩展",
        string entryAssembly = PluginAssemblyFileName,
        string entryType = DefaultEntryType,
        int apiVersion = 1,
        string minHostVersion = "1.0.0",
        string license = "MIT",
        string homepage = "",
        int schemaVersion = 1,
        bool includeOptionalFields = true)
    {
        var manifest = new Dictionary<string, object?>
        {
            ["schemaVersion"] = schemaVersion,
            ["id"] = id,
            ["name"] = name,
            ["version"] = version,
            ["entryAssembly"] = entryAssembly,
            ["entryType"] = entryType,
            ["apiVersion"] = apiVersion,
            ["minHostVersion"] = minHostVersion
        };

        if (includeOptionalFields)
        {
            manifest["author"] = author;
            manifest["description"] = description;
            manifest["license"] = license;
            manifest["homepage"] = homepage;
        }

        return JsonSerializer.Serialize(manifest, ManifestJsonOptions);
    }

    public static string BuildMinimalManifest(
        string id = DefaultExtensionId,
        string name = "测试扩展",
        string version = "1.0.0",
        string entryAssembly = PluginAssemblyFileName,
        string entryType = DefaultEntryType,
        int apiVersion = 1,
        string minHostVersion = "1.0.0")
    {
        return BuildManifest(
            id: id,
            name: name,
            version: version,
            entryAssembly: entryAssembly,
            entryType: entryType,
            apiVersion: apiVersion,
            minHostVersion: minHostVersion,
            includeOptionalFields: false);
    }

    public static string MutateManifest(Action<JsonObject> mutate)
    {
        var node = JsonNode.Parse(BuildManifest())!.AsObject();
        mutate(node);
        return node.ToJsonString();
    }

    public static string[] ReadMarkerLines(string markerPath)
    {
        return File.Exists(markerPath) ? File.ReadAllLines(markerPath) : [];
    }
}
