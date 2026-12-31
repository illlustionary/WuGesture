using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WuGesture.App.GestureEngine;

internal sealed partial class EdgeActionService : IDisposable
{
    private void ExecuteFirst(string triggerType, EdgeLocation location)
    {
        var action = GetActions(triggerType, location).FirstOrDefault();
        if (action is not null)
        {
            Execute(action);
        }
    }

    private IEnumerable<EdgeActionConfig> GetActions(string triggerType, EdgeLocation location)
    {
        var locationName = EdgeActionLocationMapper.ToConfigLocation(location);
        var currentActions = Volatile.Read(ref actions);
        return currentActions.Where(action =>
            action.Enabled &&
            string.Equals(action.TriggerType, triggerType, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(action.Location, locationName, StringComparison.OrdinalIgnoreCase) &&
            GestureConfigMapper.ToAction(action.Action) is not null);
    }

    private void Execute(EdgeActionConfig config)
    {
        Post(() => ExecuteCore(config));
    }

    private void ExecuteCore(EdgeActionConfig config)
    {
        if (disposed)
        {
            return;
        }

        var result = ExecuteAction(config);
        if (result.Success || result.Error is null)
        {
            return;
        }

        AppLogger.Error("EdgeActionService", "action-failed", $"Edge action failed: {result.ActionName}.", result.Error);
        Post(() => EdgeActionFailed?.Invoke(this, new EdgeActionFailedEventArgs(result.ActionName, result.Error)));
    }

    private EdgeActionExecutionResult ExecuteAction(EdgeActionConfig config)
    {
        if (dependencies.Execute is { } execute)
        {
            return execute(config);
        }

        var success = edgeActionExecutor.TryExecute(
            config,
            out var actionName,
            out var error,
            Volatile.Read(ref nameContext));
        return new EdgeActionExecutionResult(success, actionName, error);
    }
}
