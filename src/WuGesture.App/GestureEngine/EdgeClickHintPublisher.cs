using System.Drawing;

namespace WuGesture.App.GestureEngine;

/// <summary>
/// 边缘点击提示的“显示 / 完成 / 清除”状态机：锁内推进版本号，再把事件投递到 UI 线程。
/// 只有状态真的发生变化时才推进版本号并发事件；投递回调同时校验服务是否已释放和版本号
/// 是否被后续请求覆盖，因此迟到的旧提示不会盖住新状态。
/// </summary>
internal sealed class EdgeClickHintPublisher
{
    private readonly object sync = new();
    private readonly Action<Action> post;
    private readonly Func<bool> isDisposed;
    private bool shown;
    private long version;

    public EdgeClickHintPublisher(Action<Action> post, Func<bool> isDisposed)
    {
        this.post = post;
        this.isDisposed = isDisposed;
    }

    public event EventHandler<EdgeClickHintEventArgs>? Shown;

    public event EventHandler<EdgeClickHintEventArgs>? Completed;

    public event EventHandler? Cleared;

    public void Show(string actionName, Point location)
    {
        long currentVersion;
        lock (sync)
        {
            shown = true;
            currentVersion = ++version;
        }

        post(() =>
        {
            if (!isDisposed() && currentVersion == Volatile.Read(ref version))
            {
                Shown?.Invoke(this, new EdgeClickHintEventArgs(actionName, location));
            }
        });
    }

    public void Complete(string actionName, Point location)
    {
        long currentVersion;
        lock (sync)
        {
            if (!shown)
            {
                return;
            }

            shown = false;
            currentVersion = ++version;
        }

        post(() =>
        {
            if (!isDisposed() && currentVersion == Volatile.Read(ref version))
            {
                Completed?.Invoke(this, new EdgeClickHintEventArgs(actionName, location));
            }
        });
    }

    public void Clear()
    {
        long currentVersion;
        lock (sync)
        {
            if (!shown)
            {
                return;
            }

            shown = false;
            currentVersion = ++version;
        }

        post(() =>
        {
            if (!isDisposed() && currentVersion == Volatile.Read(ref version))
            {
                Cleared?.Invoke(this, EventArgs.Empty);
            }
        });
    }
}
