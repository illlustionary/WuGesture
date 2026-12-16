namespace WuGesture.App.GestureEngine;

/// <summary>
/// 把工作投递到抓取到的 UI 同步上下文；没有上下文（测试宿主或服务未启动）时同步执行。
/// 只负责投递，不吞异常：同步执行时异常会原样抛给调用方，异步投递时由 UI 线程处理。
/// </summary>
internal static class UiThreadDispatcher
{
    public static void Post(SynchronizationContext? context, Action action)
    {
        if (context is null)
        {
            action();
            return;
        }

        context.Post(_ => action(), null);
    }
}
