using System.Globalization;
using WuGesture.Extensibility;

namespace WuGesture.ExtensionTestFixtures;

/// <summary>
/// 测试用正常扩展：提供 echo 与 fail 两个动作，并在 Dispose 时向标记文件写入 disposed。
/// </summary>
public sealed class TestExtension : IWuGestureExtension, IDisposable
{
    private readonly EchoAction echo = new();
    private readonly FailAction fail = new();

    public IEnumerable<IExtensionAction> GetActions()
    {
        return [echo, fail];
    }

    public void Dispose()
    {
        TestMarker.Append("disposed");
    }

    private sealed class EchoAction : IExtensionAction
    {
        private int callCount;

        public string Id => "echo";

        public string DisplayName => "回显";

        public string? Description => "记录调用次数与执行上下文";

        public void Execute(ExtensionActionContext context)
        {
            var count = Interlocked.Increment(ref callCount);
            var line = FormattableString.Invariant(
                $"echo:{count}:{context.TargetWindow.ToInt64()}:{context.CursorX}:{context.CursorY}");
            TestMarker.Append(line);
#pragma warning disable CS0618 // ShowToast 已标记 Obsolete；假插件仍调用以验证宿主原样透传上下文。
            context.ShowToast?.Invoke(FormattableString.Invariant($"echo:{count}"), 1000);
#pragma warning restore CS0618
        }
    }

    private sealed class FailAction : IExtensionAction
    {
        public string Id => "fail";

        public string DisplayName => "失败动作";

        public string? Description => "总是抛出异常，用于验证宿主隔离";

        public void Execute(ExtensionActionContext context)
        {
            throw new InvalidOperationException("fail action threw");
        }
    }
}
