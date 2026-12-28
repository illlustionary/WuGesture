using System.Windows.Forms;

namespace WuGesture.App.GestureEngine;

internal sealed record GestureRule(
    IReadOnlyList<GestureDirection> Pattern,
    string Scope,
    string ActionName,
    GestureAction Action)
{
    public GestureRule(
        IReadOnlyList<GestureDirection> pattern,
        string scope,
        string actionName,
        GestureAction action,
        GestureMouseButton mouseButton)
        : this(pattern, scope, actionName, action)
    {
        MouseButton = mouseButton;
    }

    public GestureMouseButton MouseButton { get; init; } = GestureMouseButton.Right;

    /// <summary>
    /// Sticky mouse modifiers pressed after the trigger button. Rules only match when the
    /// current modifier set equals this value exactly.
    /// </summary>
    public GestureModifierButtons ModifierButtons { get; init; } = GestureModifierButtons.None;

    /// <summary>
    /// Wheel modifier that must be applied to the held gesture for this rule to match.
    /// A null value means the rule is triggered by the direction pattern alone.
    /// </summary>
    public GestureWheelDirection? WheelModifier { get; init; }

    /// <summary>
    /// When true, every wheel notch executes the action immediately and keeps executing while
    /// the button is held. When false, the wheel only selects the rule and the action runs once
    /// when the gesture button is released.
    /// </summary>
    public bool ExecuteOnWheel { get; init; }
}

internal abstract record GestureAction;

internal sealed record HotkeyAction(IReadOnlyList<Keys> Keys) : GestureAction;

internal sealed record WindowControlAction(WindowControlOperation Operation) : GestureAction;

internal sealed record VolumeControlAction(VolumeControlOperation Operation, int Amount) : GestureAction;

internal sealed record BrightnessControlAction(BrightnessControlOperation Operation, int Amount) : GestureAction;

internal sealed record ProgramAction(string Path, IReadOnlyList<string> Arguments) : GestureAction;

internal sealed record ExtensionAction(string ExtensionId, string ActionId) : GestureAction;

internal enum WindowControlOperation
{
    ToggleTopMost,
    ToggleMaximize,
    Minimize,
    Close
}

internal enum VolumeControlOperation
{
    Increase,
    Decrease,
    Mute
}

internal enum BrightnessControlOperation
{
    Increase,
    Decrease
}
