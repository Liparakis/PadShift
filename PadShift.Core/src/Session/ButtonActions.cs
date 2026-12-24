using PadShift.Core.Input;
using PadShift.Core.Settings;

namespace PadShift.Core.Session;

/// <summary>Buttons of the base layer that press one key or do one simple thing in the app in front.</summary>
/// <param name="run">Runs a custom action by its ID.</param>
public sealed class ButtonActions(IDesktop desktop, Action<string> run)
{
    private readonly TapHold _back = new();

    // When LB was tapped, while a second tap may still follow.
    private double? _bumperTap;

    public void Update(LayerArbiter input, double now, LabSettings settings)
    {
        const InputLayer layer = InputLayer.Base;
        var map = settings.Controls;
        var back = _back.Update(input.Pressed(layer, PadButtons.B), input.Held(layer, PadButtons.B), now, settings.EscapeHoldMs / 1000);
        if (back == TapHoldResult.Hold) desktop.PressKey(DesktopKey.Escape);
        if (back == TapHoldResult.Tap) Tap(PadControl.B, map);
        if (input.Pressed(layer, PadButtons.RightBumper)) desktop.PressKey(DesktopKey.NextTab);
        UpdateBumper(input, map, now, settings.DoubleTapMs / 1000);
    }

    // LB acts at once when it is held, so its double tap is found here and not by GestureReader, which would delay the windows.
    private void UpdateBumper(LayerArbiter input, ControlMap map, double now, double doubleTapSeconds)
    {
        if (input.ModifierUsed) _bumperTap = null;
        if (input.LeftBumperTapped)
        {
            var twice = map.ActionOf(new PadGesture(GestureKind.DoubleTap, map.ControlFor(PadControl.LeftBumper)));
            if (twice is null) Tap(PadControl.LeftBumper, map);
            else if (_bumperTap is null) _bumperTap = now;
            else
            {
                _bumperTap = null;
                run(twice);
            }
        }
        else if (_bumperTap is { } first && input.Modifier == InputLayer.Base && now - first > doubleTapSeconds)
        {
            _bumperTap = null;
            Tap(PadControl.LeftBumper, map);
        }
    }

    /// <summary>What a tap does for a role that does something else while it is held: its custom action, or its usual job.</summary>
    public void Tap(PadControl role, ControlMap map)
    {
        if (map.ActionOf(map.ControlFor(role)) is { } action)
        {
            run(action);
            return;
        }

        switch (role)
        {
            case PadControl.B:
                desktop.SetButton(PointerButton.Back, true);
                desktop.SetButton(PointerButton.Back, false);
                break;
            case PadControl.LeftBumper:
                desktop.PressKey(DesktopKey.PreviousTab);
                break;
            case PadControl.View:
                desktop.PressKey(DesktopKey.SwitchWindows);
                break;
            case PadControl.Menu:
                desktop.PressKey(DesktopKey.StartMenu);
                break;
        }
    }

    public void PressArrow(Direction direction) => desktop.PressKey(direction switch
    {
        Direction.Up => DesktopKey.Up,
        Direction.Down => DesktopKey.Down,
        Direction.Left => DesktopKey.Left,
        _ => DesktopKey.Right,
    });

    public void Cancel()
    {
        _back.Cancel();
        _bumperTap = null;
    }
}
