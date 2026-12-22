using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

/// <summary>
/// 配置测试夹具：把“全局作用域、右键触发、内联动作”这类重复字面量集中到一处，让用例只写
/// 自己关心的字段。需要构造非法原始值（null 列表、空白路径、未知类型）的用例仍直接使用
/// 对象初始化器，避免被夹具的默认值掩盖。
/// </summary>
internal static class TestData
{
    /// <summary>只包含给定手势规则的配置，其余段保持默认。</summary>
    public static GestureConfig Config(params GestureRuleConfig[] rules)
    {
        return new GestureConfig { Rules = [.. rules] };
    }

    /// <summary>只包含给定边缘动作的配置，其余段保持默认。</summary>
    public static GestureConfig ConfigWithEdgeActions(params EdgeActionConfig[] edgeActions)
    {
        return new GestureConfig { EdgeActions = [.. edgeActions] };
    }

    /// <summary>在默认配置上按需改写 UI 设置，省掉三层嵌套的对象初始化器。</summary>
    public static GestureConfig ConfigWithUi(Action<GestureUiSettings> configure)
    {
        var config = new GestureConfig();
        configure(config.UiSettings);
        return config;
    }

    /// <summary>把配置包装成加载结果，供 WebView 载荷等下游测试使用。</summary>
    public static LoadedGestureConfig Loaded(GestureConfig config)
    {
        return new LoadedGestureConfig("test.json", config, GestureConfigMapper.ToRules(config));
    }

    /// <summary>热键动作；不传按键即得到一个未完成的空热键。</summary>
    public static GestureActionConfig Hotkey(params string[] keys)
    {
        return new GestureActionConfig
        {
            Type = GestureConfigContract.ActionTypes.Hotkey,
            Keys = [.. keys]
        };
    }

    /// <summary>音量动作，数量沿用契约默认值 5。</summary>
    public static GestureActionConfig Volume(string operation, int amount = 5)
    {
        return new GestureActionConfig
        {
            Type = GestureConfigContract.ActionTypes.Volume,
            Operation = operation,
            Amount = amount
        };
    }

    /// <summary>窗口控制动作，操作名原样写入，便于测试未知操作。</summary>
    public static GestureActionConfig Window(string operation)
    {
        return new GestureActionConfig
        {
            Type = GestureConfigContract.ActionTypes.Window,
            Operation = operation
        };
    }

    /// <summary>启动程序动作；路径和参数原样写入，便于测试空白清理。</summary>
    public static GestureActionConfig Program(string path, params string[] arguments)
    {
        return new GestureActionConfig
        {
            Type = GestureConfigContract.ActionTypes.Program,
            Path = path,
            Arguments = [.. arguments]
        };
    }

    /// <summary>扩展动作；两个 id 原样写入，便于测试空白清理、字段缺失与内容去重。</summary>
    public static GestureActionConfig Extension(string extensionId, string actionId)
    {
        return new GestureActionConfig
        {
            Type = GestureConfigContract.ActionTypes.Extension,
            ExtensionId = extensionId,
            ExtensionActionId = actionId
        };
    }

    /// <summary>
    /// 手势规则：默认全局作用域、右键触发。动作留空时保留默认的空动作，用于测试“尚无动作”的绑定。
    /// </summary>
    public static GestureRuleConfig Rule(
        string[] pattern,
        GestureActionConfig? action = null,
        string actionName = "",
        string scope = GestureConfigContract.Scopes.Global,
        string mouseButton = GestureConfigContract.MouseButtons.Right,
        string[]? modifierButtons = null,
        string wheelModifier = "",
        bool executeOnWheel = false,
        string actionId = "")
    {
        var rule = new GestureRuleConfig
        {
            Scope = scope,
            MouseButton = mouseButton,
            Pattern = [.. pattern],
            ActionName = actionName,
            WheelModifier = wheelModifier,
            ExecuteOnWheel = executeOnWheel,
            ActionId = actionId
        };

        if (modifierButtons is not null)
        {
            rule.ModifierButtons = [.. modifierButtons];
        }

        if (action is not null)
        {
            rule.Action = action;
        }

        return rule;
    }

    /// <summary>
    /// 边缘动作：默认启用，其余字段按契约默认值填充。动作留空时保留默认的空动作。
    /// </summary>
    public static EdgeActionConfig Edge(
        string triggerType,
        string location,
        GestureActionConfig? action = null,
        string wheelDirection = "",
        string mouseButton = GestureConfigContract.MouseButtons.Left,
        string actionName = "",
        bool? hintEnabled = null)
    {
        return new EdgeActionConfig
        {
            TriggerType = triggerType,
            Location = location,
            WheelDirection = wheelDirection,
            MouseButton = mouseButton,
            ActionName = actionName,
            HintEnabled = hintEnabled,
            Action = action ?? new GestureActionConfig()
        };
    }
}
