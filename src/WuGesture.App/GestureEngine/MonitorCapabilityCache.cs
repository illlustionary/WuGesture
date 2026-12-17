namespace WuGesture.App.GestureEngine;

/// <summary>
/// 按目标显示器身份缓存探测出的亮度通道；显示器拓扑变化或目标屏变化时通过缓存键或
/// <see cref="Invalidate"/> 失效重探。字典只在 <see cref="BrightnessAdjustmentQueue"/> 的串行工作循环中读写，
/// <see cref="Invalidate"/> 可从其他线程调用（只递增代数，不直接操作 UI）。
/// </summary>
internal sealed class MonitorCapabilityCache
{
    private readonly Dictionary<string, BrightnessChannel> entries = new(StringComparer.OrdinalIgnoreCase);
    private long generation;
    private long appliedGeneration = -1;

    public void Invalidate()
    {
        Interlocked.Increment(ref generation);
    }

    public bool TryGet(string key, out BrightnessChannel channel)
    {
        SyncGeneration();
        return entries.TryGetValue(key, out channel);
    }

    public void Set(string key, BrightnessChannel channel)
    {
        SyncGeneration();
        entries[key] = channel;
    }

    public void Remove(string key)
    {
        SyncGeneration();
        entries.Remove(key);
    }

    private void SyncGeneration()
    {
        var current = Volatile.Read(ref generation);
        if (current == appliedGeneration)
        {
            return;
        }

        entries.Clear();
        appliedGeneration = current;
    }
}
