using System.Text.Json.Serialization;

namespace WuGesture.App.GestureEngine;

public sealed class GestureConfig
{
    public int SchemaVersion { get; set; }

    public List<GestureRuleConfig> Rules { get; set; } = [];

    public List<GestureApplicationConfig> Applications { get; set; } = [];

    public List<string> Categories { get; set; } = [];

    public List<EdgeActionConfig> EdgeActions { get; set; } = [];

    public GestureUiSettings UiSettings { get; set; } = new();
}

public sealed class GestureApplicationConfig
{
    public string Name { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Path { get; set; } = "";

    public List<string> Categories { get; set; } = [];

}

public sealed class GestureRuleConfig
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
    /// Optional wheel modifier ("up" or "down") applied on top of the direction pattern.
    /// Empty means the rule is triggered by the direction pattern alone.
    /// </summary>
    public string WheelModifier { get; set; } = "";

    /// <summary>
    /// True to execute on every wheel notch while the button is held; false to execute once
    /// when the button is released.
    /// </summary>
    public bool ExecuteOnWheel { get; set; }

    public string ActionName { get; set; } = "";

    public GestureActionConfig Action { get; set; } = new();
}

public sealed class GestureActionConfig
{
    public string Type { get; set; } = GestureConfigContract.ActionTypes.Hotkey;

    public List<string> Keys { get; set; } = [];

    public string Operation { get; set; } = "";

    public int Amount { get; set; } = 5;

    public string Path { get; set; } = "";

    public List<string> Arguments { get; set; } = [];
}

public sealed class EdgeActionConfig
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
    /// Optional user-facing name for the action. Empty means "use the command summary"; the
    /// value is not filled in automatically so a renamed command never keeps a stale name.
    /// </summary>
    public string ActionName { get; set; } = "";

    /// <summary>
    /// Tri-state hint switch for this binding. Only the click trigger uses it. Null follows the
    /// global switch in <see cref="AppBehaviorUiSettings.EdgeClickHintEnabled"/>, true always
    /// shows the press-time bubble, false never shows it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? HintEnabled { get; set; }

    public GestureActionConfig Action { get; set; } = new();
}

public sealed record LoadedGestureConfig(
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
