using System.Diagnostics;

namespace WuGesture.App.GestureEngine;

/// <summary>
/// 限频日志开关：距上次成功记录超过指定间隔时，只有一个调用者能拿到 true。
/// 先用 <see cref="Volatile.Read"/> 做快速判断，再用 CAS 抢占，保证多线程下只记录一条。
/// 静态字段和实例字段的语义由持有者决定，行为与原先手写的模板完全一致。
/// </summary>
internal sealed class ThrottledLogGate
{
    private long lastTimestamp;

    public bool TryAcquire(long now, TimeSpan interval)
    {
        var previous = Volatile.Read(ref lastTimestamp);
        if (previous != 0 && Stopwatch.GetElapsedTime(previous, now) < interval)
        {
            return false;
        }

        return Interlocked.CompareExchange(ref lastTimestamp, now, previous) == previous;
    }
}
