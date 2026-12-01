using System.Diagnostics;
using System.Drawing;

namespace WuGesture.App.GestureEngine;

internal enum GestureInputButton
{
    None,
    Left,
    Right,
    Middle
}

internal sealed class GestureInputCapture
{
    private readonly object stateLock = new();
    private readonly Func<Point, bool> canCaptureNormalGesture;
    private GestureInputButton activeTrigger;
    private GestureModifierButtons modifierButtons;
    private GestureModifierButtons pressedButtons;
    private GestureModifierButtons swallowedDowns;
    private GestureInputButton suppressedReleaseButton;
    private bool wheelCaptureAllowed;
    private long suppressWheelUntilTick;
    private bool isPaused;
    private string? recordingRequestId;
    private bool disposed;

    public GestureInputCapture(Func<Point, bool> canCaptureNormalGesture)
    {
        this.canCaptureNormalGesture = canCaptureNormalGesture;
    }

    public event Action<Point, GestureInputButton, GestureModifierButtons, long, string?>? GestureStarted;

    public event Action<Point, GestureModifierButtons, long>? GestureMoved;

    public event Action<Point, GestureInputButton, GestureModifierButtons>? GestureEnded;

    /// <summary>
    /// Raised when a new modifier is pressed during the current gesture. Modifiers are sticky for
    /// the rest of the gesture, so releasing one does not raise this event again.
    /// </summary>
    public event Action<GestureModifierButtons>? GestureModifiersChanged;

    public void SetPaused(bool paused)
    {
        lock (stateLock)
        {
            if (disposed || isPaused == paused)
            {
                return;
            }

            isPaused = paused;
            if (paused && activeTrigger != GestureInputButton.None)
            {
                suppressedReleaseButton = activeTrigger;
                activeTrigger = GestureInputButton.None;
                modifierButtons = GestureModifierButtons.None;
                wheelCaptureAllowed = false;
            }
        }
    }

    public void SetRecordingRequest(string? requestId)
    {
        lock (stateLock)
        {
            recordingRequestId = requestId;
            if (requestId is not null)
            {
                wheelCaptureAllowed = false;
            }
        }
    }

    /// <summary>
    /// True while a held gesture button may consume wheel notches. Like WGestures, any wheel
    /// input during a held gesture belongs to the gesture and must not scroll the target
    /// application, even when no wheel-modifier rule is configured. The parser turns this off
    /// when the session ends or never starts (excluded app, fullscreen, recording, pause).
    /// </summary>
    public void SetWheelCaptureAllowed(bool allowed)
    {
        lock (stateLock)
        {
            wheelCaptureAllowed = allowed && !disposed;
        }
    }

    public bool ShouldCaptureWheel()
    {
        lock (stateLock)
        {
            return !disposed &&
                   !isPaused &&
                   recordingRequestId is null &&
                   activeTrigger != GestureInputButton.None &&
                   wheelCaptureAllowed;
        }
    }

    /// <summary>
    /// Wheel events that arrive shortly after a gesture ends are swallowed without being
    /// dispatched. This prevents leftover scroll from a middle-button gesture or its injected
    /// shortcut from leaking into the target application (for example Ctrl+wheel zoom).
    /// </summary>
    public void SuppressWheelFor(TimeSpan duration)
    {
        lock (stateLock)
        {
            suppressWheelUntilTick = Environment.TickCount64 + (long)duration.TotalMilliseconds;
        }
    }

    public bool ShouldSuppressWheel()
    {
        lock (stateLock)
        {
            return !disposed &&
                   !isPaused &&
                   activeTrigger == GestureInputButton.None &&
                   Environment.TickCount64 < suppressWheelUntilTick;
        }
    }

    public void Dispose()
    {
        lock (stateLock)
        {
            disposed = true;
            activeTrigger = GestureInputButton.None;
            modifierButtons = GestureModifierButtons.None;
            pressedButtons = GestureModifierButtons.None;
            swallowedDowns = GestureModifierButtons.None;
            suppressedReleaseButton = GestureInputButton.None;
            wheelCaptureAllowed = false;
            suppressWheelUntilTick = 0;
            recordingRequestId = null;
        }
    }

    public void HandleButtonDown(MouseHookEventArgs e, GestureInputButton button)
    {
        if (button == GestureInputButton.None)
        {
            return;
        }

        var modifier = ToModifierButtons(button);
        string? recordingId;
        var handledAsModifier = false;
        var changedModifiers = GestureModifierButtons.None;

        lock (stateLock)
        {
            if (disposed)
            {
                return;
            }

            pressedButtons |= modifier;
            if (isPaused && recordingRequestId is null)
            {
                return;
            }

            if (activeTrigger != GestureInputButton.None)
            {
                // Another mouse button pressed after the trigger is a sticky modifier. Its down
                // and matching up are swallowed even if the gesture ends before the up arrives.
                swallowedDowns |= modifier;
                if ((modifierButtons & modifier) == 0)
                {
                    modifierButtons |= modifier;
                    changedModifiers = modifierButtons;
                }

                e.Handled = true;
                handledAsModifier = true;
            }
            else if (button == GestureInputButton.Left)
            {
                // Left cannot start a gesture. Without a trigger it is a normal click and must
                // reach the target application.
                return;
            }

            recordingId = recordingRequestId;
        }

        if (handledAsModifier)
        {
            if (changedModifiers != GestureModifierButtons.None)
            {
                GestureModifiersChanged?.Invoke(changedModifiers);
            }

            return;
        }

        if (recordingId is null && !canCaptureNormalGesture(e.Location))
        {
            return;
        }

        lock (stateLock)
        {
            if (disposed || (isPaused && recordingRequestId is null))
            {
                return;
            }

            if (activeTrigger != GestureInputButton.None)
            {
                // The trigger appeared while the capture gate was being evaluated. Treat this
                // press as a modifier so both the down and the later up stay swallowed.
                swallowedDowns |= modifier;
                if ((modifierButtons & modifier) == 0)
                {
                    modifierButtons |= modifier;
                    changedModifiers = modifierButtons;
                }

                e.Handled = true;
                handledAsModifier = true;
            }
            else
            {
                activeTrigger = button;
                modifierButtons = GestureModifierButtons.None;
                wheelCaptureAllowed = true;
                if (suppressedReleaseButton == button)
                {
                    suppressedReleaseButton = GestureInputButton.None;
                }

                recordingId = recordingRequestId;
            }
        }

        if (handledAsModifier)
        {
            if (changedModifiers != GestureModifierButtons.None)
            {
                GestureModifiersChanged?.Invoke(changedModifiers);
            }

            return;
        }

        e.Handled = true;
        GestureStarted?.Invoke(e.Location, button, GestureModifierButtons.None, Stopwatch.GetTimestamp(), recordingId);
    }

    public void HandleMove(MouseHookEventArgs e)
    {
        GestureModifierButtons modifiers;
        lock (stateLock)
        {
            if (disposed || activeTrigger == GestureInputButton.None)
            {
                return;
            }

            modifiers = modifierButtons;
        }

        GestureMoved?.Invoke(e.Location, modifiers, Stopwatch.GetTimestamp());
    }

    public void HandleButtonUp(MouseHookEventArgs e, GestureInputButton button)
    {
        if (button == GestureInputButton.None)
        {
            return;
        }

        var modifier = ToModifierButtons(button);
        var ended = false;
        var endedModifiers = GestureModifierButtons.None;

        lock (stateLock)
        {
            if (disposed)
            {
                return;
            }

            pressedButtons &= ~modifier;

            if (suppressedReleaseButton == button)
            {
                suppressedReleaseButton = GestureInputButton.None;
                wheelCaptureAllowed = false;
                e.Handled = true;
                return;
            }

            if (activeTrigger == button)
            {
                activeTrigger = GestureInputButton.None;
                wheelCaptureAllowed = false;
                endedModifiers = modifierButtons;
                modifierButtons = GestureModifierButtons.None;
                e.Handled = true;
                ended = true;
            }
            else if ((swallowedDowns & modifier) != 0)
            {
                // A modifier released after the gesture ended still has to be swallowed: the
                // target application never saw its down event.
                swallowedDowns &= ~modifier;
                e.Handled = true;
            }
        }

        if (ended)
        {
            GestureEnded?.Invoke(e.Location, button, endedModifiers);
        }
    }

    private static GestureModifierButtons ToModifierButtons(GestureInputButton button)
    {
        return button switch
        {
            GestureInputButton.Left => GestureModifierButtons.Left,
            GestureInputButton.Right => GestureModifierButtons.Right,
            GestureInputButton.Middle => GestureModifierButtons.Middle,
            _ => GestureModifierButtons.None
        };
    }
}
