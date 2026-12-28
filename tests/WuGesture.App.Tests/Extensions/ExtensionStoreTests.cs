using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WuGesture.App;
using WuGesture.App.Extensions;
using static WuGesture.App.Tests.Extensions.ExtensionStoreTestData;

namespace WuGesture.App.Tests.Extensions;

/// <summary>
/// 插件商店的索引拉取、安装与更新测试（按场景拆分为 partial 文件）。全部通过注入的
/// <see cref="HttpMessageHandler"/> 返回内存响应，不访问真实网络；扩展目录与临时目录都创建在临时路径下。
/// </summary>
[Collection("Extensions")]
public sealed partial class ExtensionStoreTests : IDisposable
{
    private const string ExtensionId = "test.extension";

    private readonly TemporaryDirectory temp = new("WuGesture.ExtensionStoreTests");

    public void Dispose()
    {
        temp.Dispose();
    }

    private string WriteInstalledExtension(string version, string? extraFile = null, string? extraContent = null)
    {
        var directory = Path.Combine(temp.Path, "extensions", ExtensionId);
        Directory.CreateDirectory(directory);
        File.WriteAllText(
            Path.Combine(directory, "extension.json"),
            ExtensionTestEnvironment.BuildManifest(
                id: ExtensionId,
                name: "测试扩展",
                version: version,
                minHostVersion: "1.18.0"));
        if (extraFile is not null)
        {
            File.WriteAllText(Path.Combine(directory, extraFile), extraContent ?? "");
        }

        return directory;
    }

    private static string ReadInstalledVersionText(string extensionDirectory)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(extensionDirectory, "extension.json")));
        return document.RootElement.GetProperty("version").GetString() ?? "";
    }

    private static (byte[] Zip, string Sha256) BuildPackageFor(string id, string version)
    {
        var manifest = ExtensionTestEnvironment.BuildManifest(
            id: id,
            name: "测试扩展",
            version: version,
            minHostVersion: "1.18.0");
        return BuildPackage(
            ($"{id}/extension.json", manifest),
            ($"{id}/{ExtensionTestEnvironment.PluginAssemblyFileName}", "placeholder-dll"));
    }

    private static string DefaultManifest(string version = "1.0.0")
    {
        return ExtensionTestEnvironment.BuildManifest(
            id: ExtensionId,
            name: "测试扩展",
            version: version,
            minHostVersion: "1.18.0");
    }

    private ExtensionStore CreateStore(
        StubHttpMessageHandler handler,
        Version? hostVersion = null,
        ExtensionLogHandler? log = null)
    {
        return new ExtensionStore(
            Path.Combine(temp.Path, "extensions"),
            hostVersion ?? new Version(0, 0, 0),
            handler,
            log);
    }

    private static string[] SnapshotInstallRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "WuGesture", "extension-install");
        return Directory.Exists(root) ? Directory.GetDirectories(root) : [];
    }

    private static void AssertNoNewInstallDirectories(string[] before)
    {
        Assert.Empty(SnapshotInstallRoot().Except(before, StringComparer.OrdinalIgnoreCase));
    }

    private sealed class LogRecorder
    {
        private readonly object gate = new();
        private readonly List<(AppLogLevel Level, string EventName, string Message)> entries = [];

        public IReadOnlyList<(AppLogLevel Level, string EventName, string Message)> Entries
        {
            get
            {
                lock (gate)
                {
                    return [.. entries];
                }
            }
        }

        public void Record(AppLogLevel level, string eventName, string message, Exception? exception)
        {
            lock (gate)
            {
                entries.Add((level, eventName, message));
            }
        }
    }

    /// <summary>
    /// 不携带 Content-Length 的虚拟下载内容：按需产出超过 50 MB 上限的零字节流，用于覆盖流式大小限制。
    /// </summary>
    private sealed class OversizedContent : HttpContent
    {
        private const long TotalBytes = (50L * 1024 * 1024) + 1;

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            throw new NotSupportedException();
        }

        protected override Task<Stream> CreateContentReadStreamAsync()
        {
            return Task.FromResult<Stream>(new RepeatedZeroStream(TotalBytes));
        }

        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<Stream>(new RepeatedZeroStream(TotalBytes));
        }

        protected override bool TryComputeLength(out long length)
        {
            // 返回 false 让响应不带 Content-Length，从而进入下载循环的流式大小检查。
            length = 0;
            return false;
        }
    }

    private sealed class RepeatedZeroStream : Stream
    {
        private readonly long totalBytes;
        private long remaining;

        public RepeatedZeroStream(long totalBytes)
        {
            this.totalBytes = totalBytes;
            remaining = totalBytes;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => totalBytes;

        public override long Position
        {
            get => totalBytes - remaining;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count <= 0 || remaining <= 0)
            {
                return 0;
            }

            var read = (int)Math.Min(count, remaining);
            Array.Clear(buffer, offset, read);
            remaining -= read;
            return read;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (buffer.Length == 0 || remaining <= 0)
            {
                return ValueTask.FromResult(0);
            }

            var read = (int)Math.Min(buffer.Length, remaining);
            buffer.Span[..read].Clear();
            remaining -= read;
            return ValueTask.FromResult(read);
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }
}
