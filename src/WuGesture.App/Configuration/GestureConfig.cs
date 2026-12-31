using System.Text.Json.Serialization;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Configuration;

internal sealed class GestureConfig
{
    public int SchemaVersion { get; set; }

    public List<GestureRuleConfig> Rules { get; set; } = [];

    /// <summary>
    /// Shared action library. Gesture rules and edge actions reference entries by
    /// <see cref="GestureRuleConfig.ActionId"/> / <see cref="EdgeActionConfig.ActionId"/>; the inline
    /// action copies are kept as a downgrade-compatible mirror and are refreshed from the library on
    /// every normalisation.
    /// </summary>
    public List<GestureActionDefinition> Actions { get; set; } = [];

    public List<GestureApplicationConfig> Applications { get; set; } = [];

    public List<string> Categories { get; set; } = [];

    public List<EdgeActionConfig> EdgeActions { get; set; } = [];

    public GestureUiSettings UiSettings { get; set; } = new();
}

internal sealed class GestureApplicationConfig
{
    public string Name { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Path { get; set; } = "";

    public List<string> Categories { get; set; } = [];

}

internal sealed class GestureRuleConfig
{
    public string Scope { get; set; } = GestureConfigContract.Scopes.Global;

    public string MouseButton { get; set; } = GestureConfigContract.MouseButtons.Right;

    /// <summary>
    /// Mouse buttons pressed after the trigger button. They are sticky for the whole gesture and
    /// are compared as a set, independent of press order.
    /// </summary>
    public List<string> ModifierButtons { get; set; } = [];

    public List<string> Pattern { get; set; } = [];

    /// <summary>
    /// 可选的手势轨迹预览数据，坐标为归一化到 0..1000 画布（SVG viewBox 0 0 1000 1000）的
    /// 正整数格点，每项为 <c>[x, y]</c>。规范化后少于 2 个点会置为 null，序列化时省略该字段；
    /// 旧配置缺失该字段时保持 null。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int[]>? Trajectory { get; set; }

    /// <summary>
    /// Optional wheel modifier ("up" or "down") applied on top of the direction pattern.
    /// Empty means the rule is triggered by the direction pattern alone.
    /// </summary>
    public string WheelModifier { get; set; } = "";

    /// <summary>
    /// True to execute on every wheel notch while the button is held; false to execute once
    /// when the button is released.
    /// </summary>
    public bool ExecuteOnWheel { get; set; }

    /// <summary>
    /// Optional user-customized display name. Empty means the name is resolved from the referenced
    /// library entry, then from the action command's default name.
    /// </summary>
    public string ActionName { get; set; } = "";

    /// <summary>
    /// Reference into <see cref="GestureConfig.Actions"/>. Empty means the rule has no reusable
    /// action (for example a brand-new rule whose command has not been configured yet).
    /// </summary>
    public string ActionId { get; set; } = "";

    public GestureActionConfig Action { get; set; } = new();
}

internal class GestureActionConfig
{
    public string Type { get; set; } = GestureConfigContract.ActionTypes.Hotkey;

    public List<string> Keys { get; set; } = [];

    public string Operation { get; set; } = "";

    public int Amount { get; set; } = 5;

    public string Path { get; set; } = "";

    public List<string> Arguments { get; set; } = [];

    /// <summary>
    /// 扩展动作所属的扩展 id（<see cref="GestureConfigContract.ActionTypes.Extension"/> 专用）。
    /// 扩展缺失或禁用时配置原样保留，仅运行时按不可用处理。
    /// </summary>
    public string ExtensionId { get; set; } = "";

    /// <summary>
    /// 扩展内动作 id（<see cref="GestureConfigContract.ActionTypes.Extension"/> 专用），与
    /// <see cref="ExtensionId"/> 一起定位插件暴露的 <c>IExtensionAction</c>。
    /// </summary>
    public string ExtensionActionId { get; set; } = "";
}

/// <summary>
/// A reusable entry in the action library. The command fields are inherited from
/// <see cref="GestureActionConfig"/> so the existing mapper/formatter helpers keep working.
/// </summary>
internal sealed class GestureActionDefinition : GestureActionConfig
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";
}

internal sealed class EdgeActionConfig
{
    public bool Enabled { get; set; } = true;

    public string TriggerType { get; set; } = GestureConfigContract.EdgeTriggerTypes.Corner;

    public string Location { get; set; } = GestureConfigContract.EdgeLocations.TopLeft;

    /// <summary>
    /// Mouse button for the click edge trigger ("left", "middle" or "right"). Only used when
    /// <see cref="TriggerType"/> is <see cref="GestureConfigContract.EdgeTriggerTypes.Click"/>.
    /// Kept as a string so extra buttons can be added without changing the schema.
    /// </summary>
    public string MouseButton { get; set; } = GestureConfigContract.MouseButtons.Left;

    public string WheelDirection { get; set; } = "";

    public int FrictionCount { get; set; } = 4;

    /// <summary>
    /// Optional user-customized display name. Empty means the name is resolved from the referenced
    /// library entry, then from the action command's default name.
    /// </summary>
    public string ActionName { get; set; } = "";

    /// <summary>
    /// Tri-state hint switch for this binding. Only the click trigger uses it. Null follows the
    /// global switch in <see cref="AppBehaviorUiSettings.EdgeClickHintEnabled"/>, true always
    /// shows the press-time bubble, false never shows it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? HintEnabled { get; set; }

    /// <summary>
    /// Reference into <see cref="GestureConfig.Actions"/>. Empty means the binding has no reusable
    /// action yet.
    /// </summary>
    public string ActionId { get; set; } = "";

    public GestureActionConfig Action { get; set; } = new();
}

internal sealed record LoadedGestureConfig(
    string FilePath,
    GestureConfig Config,
    IReadOnlyList<GestureRule> Rules)
{
    /// <summary>
    /// A user-facing warning produced while loading (for example a failed backup that forced an in-memory
    /// fallback). Null when the configuration was loaded and persisted normally.
    /// </summary>
    public string? Warning { get; init; }
}
