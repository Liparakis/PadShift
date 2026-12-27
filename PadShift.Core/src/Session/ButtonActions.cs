using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Settings;

namespace PadShift.Core.Session;

/// <summary>Buttons of the base layer that press one key or do one simple thing in the app in front.</summary>
/// <param name="run">Runs any action by its ID.</param>
/// <param name="tell">Tells the user what changed, or why something did not happen.</param>
/// <param name="mayPickWord">Whether a double-click at the pointer can only pick a word there.</param>
public sealed class ButtonActions(
    IDesktop desktop,
    Action<string> run,
    Action<string, NoticeKind> tell,
    Func<bool> mayPickWord
) {
    private readonly TapHold _back = new();

    // When LB was tapped, while a second tap may still follow.
    private double? _bumperTap;

    /// <summary>The D-pad extends what is selected in the app in front, until B, or an action that edits, ends it.</summary>
    public bool IsSelecting { get; private set; }

    public void Update(LayerArbiter input, double now, LabSettings settings) {
        const InputLayer layer = InputLayer.Base;
        var map = settings.Controls;
        var back = _back.Update(
            input.Pressed(layer, PadButtons.B), input.Held(layer, PadButtons.B), now, settings.EscapeHoldMs / 1000
        );
        if (back == TapHoldResult.Hold) desktop.PressKey(DesktopKey.Escape);
        if (back == TapHoldResult.Tap) {
            if (IsSelecting) Select(false);
            else Tap(PadControl.B, map);
        }

        if (input.Pressed(layer, PadButtons.RightBumper)) desktop.PressKey(DesktopKey.NextTab);
        UpdateBumper(input, map, now, settings.DoubleTapMs / 1000);
    }

    // LB acts at once when it is held, so its double tap is found here and not by GestureReader, which would delay the
    // windows.
    private void UpdateBumper(LayerArbiter input, ControlMap map, double now, double doubleTapSeconds) {
        if (input.ModifierUsed) _bumperTap = null;
        if (input.LeftBumperTapped) {
            var twice = map.ActionOf(new PadGesture(GestureKind.DoubleTap, map.ControlFor(PadControl.LeftBumper)));
            if (twice is null) Tap(PadControl.LeftBumper, map);
            else if (_bumperTap is null) _bumperTap = now;
            else {
                _bumperTap = null;
                run(twice);
            }
        } else if (_bumperTap is { } first && input.Modifier == InputLayer.Base && now - first > doubleTapSeconds) {
            _bumperTap = null;
            Tap(PadControl.LeftBumper, map);
        }
    }

    /// <summary>What a tap does for a role that does something else while it is held: its custom action, or its usual job.</summary>
    public void Tap(PadControl role, ControlMap map) {
        if (map.ActionOf(map.ControlFor(role)) is { } action) {
            run(action);
            return;
        }

        switch (role) {
            case PadControl.B:
                GoBack();
                break;
            case PadControl.LeftBumper:
                desktop.PressKey(DesktopKey.PreviousTab);
                break;
            case PadControl.View:
                run(BuiltInActions.OpenWindows);
                break;
            case PadControl.Menu:
                desktop.PressKey(DesktopKey.StartMenu);
                break;
        }
    }

    /// <summary>Carries out an action that is one key, one step back, or one change of the window in front.</summary>
    /// <returns>False when it is another kind of action.</returns>
    public bool Do(string action) {
        if (action == BuiltInActions.Nothing) return true;
        var known = BuiltInActions.Find(action);
        // Copying or typing is what the selection was for.
        if (action != BuiltInActions.SelectText && known?.Group == ActionGroup.Editing) IsSelecting = false;
        if (known?.Key is { } key) desktop.PressKey(key);
        else if (action == BuiltInActions.SelectText) Select(!IsSelecting);
        else if (action == BuiltInActions.Back) GoBack();
        else if (action is not (BuiltInActions.Minimize or BuiltInActions.Maximize or BuiltInActions.CloseWindow))
            return false;
        else if (desktop.GetActiveWindow() is not { } window)
            tell(Texts.Of("button_actions.this_window_cannot_be_controlled"), NoticeKind.Warning);
        else if (action == BuiltInActions.Minimize) desktop.Minimize(window.Id);
        else if (action == BuiltInActions.Maximize) desktop.ToggleMaximized(window.Id);
        else desktop.Close(window.Id);
        return true;
    }

    private void GoBack() {
        desktop.SetButton(PointerButton.Back, true);
        desktop.SetButton(PointerButton.Back, false);
    }

    private void Select(bool isOn) {
        IsSelecting = isOn;
        // Text that cannot be typed in has no text cursor, and browsers only extend what is selected already.
        if (isOn && mayPickWord()) {
            for (var i = 0; i < 4; i++) desktop.SetButton(PointerButton.Primary, i % 2 == 0);
        }

        tell(
            isOn
                ? Texts.Of("button_actions.selecting_text_with_the_d")
                : Texts.Of("button_actions.no_longer_selecting_text"), NoticeKind.Info
        );
    }

    /// <param name="isPrecise">Selects single letters instead of words.</param>
    public void PressArrow(Direction direction, bool isPrecise) {
        desktop.PressKey(
            direction switch {
                Direction.Up => IsSelecting ? DesktopKey.SelectUp : DesktopKey.Up,
                Direction.Down => IsSelecting ? DesktopKey.SelectDown : DesktopKey.Down,
                Direction.Left => !IsSelecting ? DesktopKey.Left :
                    isPrecise ? DesktopKey.SelectLeft : DesktopKey.SelectWordLeft,
                _ => !IsSelecting ? DesktopKey.Right : isPrecise ? DesktopKey.SelectRight : DesktopKey.SelectWordRight
            }
        );
        // Keeps the mode visible while it is used.
        if (IsSelecting) tell(Texts.Of("button_actions.selecting_text"), NoticeKind.Info);
    }

    /// <summary>
    ///     Forgets buttons that are held, for example because a wheel opened. Selecting text goes on, so an action from
    ///     the wheel can use it.
    /// </summary>
    public void Cancel() {
        _back.Cancel();
        _bumperTap = null;
    }

    /// <summary>Also ends selecting text, for when something else gets the buttons.</summary>
    public void Reset() {
        Cancel();
        IsSelecting = false;
    }
}
