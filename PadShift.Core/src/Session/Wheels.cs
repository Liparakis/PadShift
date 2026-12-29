using System.Globalization;
using System.Numerics;
using PadShift.Core.Actions;
using PadShift.Core.Settings;

namespace PadShift.Core.Session;

/// <summary>
///     Opens the wheels that an action asks for, and carries out what lies on the wheel of open windows. Input thread
///     only.
/// </summary>
/// <param name="say">Tells the user why nothing opened.</param>
public sealed class Wheels(IDesktop desktop, QuickMenu menu, Action<string> say) {
    /// <summary>Starts the ID of an open window on the wheel. No profile can hold such an ID.</summary>
    public const string WindowPrefix = "window:";

    // An app that takes longer to come to the front gets no pointer, since the user has moved on.
    private const double SecondsToArrive = 1;

    // A bump of the desk is no wish to point elsewhere.
    private const float Bump = 8;

    private (long Window, Vector2 Pointer, double Until)? _going;
    private double _now;

    /// <summary>Opens a wheel the user made, for an action that <see cref="Do" /> was just asked for.</summary>
    public void Open(QuickMenuLayout wheel) {
        menu.Open(wheel, _now);
    }

    /// <returns>False when the action has nothing to do with a wheel.</returns>
    public bool Do(string action, LabSettings settings, double now) {
        _now = now;
        if (action == BuiltInActions.QuickMenu) menu.Open(settings.Menu, now);
        else if (action == BuiltInActions.SecondMenu) menu.Open(settings.SecondMenu, now);
        else if (action == BuiltInActions.MovementMenu) menu.Open(LabCommands.Movement, now);
        else if (action == BuiltInActions.OpenWindows) OpenWindows(now);
        else if (action.StartsWith(WindowPrefix, StringComparison.Ordinal)) {
            var window = long.Parse(action.AsSpan(WindowPrefix.Length), CultureInfo.InvariantCulture);
            _going = (window, desktop.PointerPosition, now + SecondsToArrive);
            desktop.ShowWindow(window);
        } else return false;

        return true;
    }

    /// <summary>Where the pointer is. Takes it along to the window that was chosen, once that is in front.</summary>
    /// <remarks>Otherwise the next click would hit the window before, and bring that one back.</remarks>
    public Vector2 Follow(double now) {
        var pointer = desktop.PointerPosition;
        if (_going is not { } going) return pointer;
        if (now > going.Until || Vector2.Distance(pointer, going.Pointer) > Bump) _going = null;
        else if (desktop.GetActiveWindow() is { } window && window.Id == going.Window &&
                 desktop.WorkAreaAt(window.Bounds.Center).Contains(window.Bounds.Center)) {
            // Until then it was still on its way back from the taskbar.
            _going = null;
            if (!window.Bounds.Contains(pointer)) desktop.MovePointer(window.Bounds.Center);
        }

        return desktop.PointerPosition;
    }

    // The one used last lies at the top, and the others follow clockwise.
    private void OpenWindows(double now) {
        var windows = desktop.OtherWindows(QuickMenuLayout.Places);
        if (windows.Count == 0) {
            say(Texts.Of("wheels.no_other_window_is_open"));
            return;
        }

        var ids = windows.Select(w => FormattableString.Invariant($"{WindowPrefix}{w.Id}")).ToList();
        var places = Enumerable.Range(0, QuickMenuLayout.Places).Select(i => i < ids.Count ? ids[i] : null).ToList();
        menu.Open(
            QuickMenuLayout.From(places)!, now,
            ids.Zip(windows).ToDictionary(p => p.First, p => p.Second)
        );
    }
}
