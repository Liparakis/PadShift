using PadShift.Core.Input;

namespace PadShift.Core.Session;

/// <summary>Buttons of the base layer that press one key or do one simple thing in the app in front.</summary>
/// <param name="run">Runs a custom action by its ID.</param>
public sealed class ButtonActions(IDesktop desktop, Action<string> run)
{
    private readonly TapHold _back = new();

    public void Update(LayerArbiter input, ControlMap map, double now, double escapeHoldSeconds)
    {
        const InputLayer layer = InputLayer.Base;
        var back = _back.Update(input.Pressed(layer, PadButtons.B), input.Held(layer, PadButtons.B), now, escapeHoldSeconds);
        if (back == TapHoldResult.Hold) desktop.PressKey(DesktopKey.Escape);
        if (back == TapHoldResult.Tap)
        {
            desktop.SetButton(PointerButton.Back, true);
            desktop.SetButton(PointerButton.Back, false);
        }

        if (input.Pressed(layer, PadButtons.RightBumper)) desktop.PressKey(DesktopKey.NextTab);
        if (input.LeftBumperTapped) Tap(PadControl.LeftBumper, DesktopKey.PreviousTab);
        if (input.ViewTapped) Tap(PadControl.View, DesktopKey.SwitchWindows);
        if (input.Released(layer, PadButtons.Menu)) desktop.PressKey(DesktopKey.StartMenu);

        void Tap(PadControl role, DesktopKey key)
        {
            if (map.ActionOf(map.ControlFor(role)) is { } action) run(action);
            else desktop.PressKey(key);
        }
    }

    public void PressArrow(Direction direction) => desktop.PressKey(direction switch
    {
        Direction.Up => DesktopKey.Up,
        Direction.Down => DesktopKey.Down,
        Direction.Left => DesktopKey.Left,
        _ => DesktopKey.Right,
    });

    public void Cancel() => _back.Cancel();
}
