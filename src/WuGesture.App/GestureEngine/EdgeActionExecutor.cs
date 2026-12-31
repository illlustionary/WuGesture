namespace WuGesture.App.GestureEngine;

/// <summary>
/// 边缘点击动作的共享执行核心：把边缘动作配置转换成规则后交给 <see cref="ActionExecutor"/>。
/// 手势服务和边缘操作服务各自保留自己的日志键与失败事件，这里只返回执行结果。
/// </summary>
internal sealed class EdgeActionExecutor
{
    private readonly ActionExecutor actionExecutor;

    public EdgeActionExecutor(ActionExecutor actionExecutor)
    {
        this.actionExecutor = actionExecutor;
    }

    /// <summary>
    /// 执行一次边缘动作。配置没有可用动作时返回 false 且 <paramref name="error"/> 为 null；
    /// 执行抛出的异常原样带回，由调用方记录日志并上报失败事件。
    /// </summary>
    public bool TryExecute(
        EdgeActionConfig config,
        out string actionName,
        out Exception? error,
        GestureActionNameContext? nameContext = null)
    {
        error = null;
        actionName = string.Empty;

        var action = GestureConfigMapper.ToAction(config.Action);
        if (action is null)
        {
            return false;
        }

        actionName = EdgeActionNameFormatter.GetDisplayName(config, nameContext);
        try
        {
            actionExecutor.Execute(
                new GestureRule([], GestureConfigContract.Scopes.Global, actionName, action),
                IntPtr.Zero,
                useCurrentWindowWhenTargetMissing: true);
            return true;
        }
        catch (Exception exception)
        {
            error = exception;
            return false;
        }
    }
}
