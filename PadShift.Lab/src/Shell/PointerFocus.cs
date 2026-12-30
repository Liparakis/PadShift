using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PadShift.Core.Session;

namespace PadShift.Lab.Shell;

/// <summary>Focuses what is under the pointer of PadShift's own window, so it looks the same as with the controller.</summary>
/// <remarks>
///     Where there is nothing to press, the last one stays focused, so the D-pad goes on from there. It only is not lit
///     any more, see <see cref="IsAwayProperty" />.
///     Only movement counts. Avalonia also says that the pointer left the window when the page below it is built again.
/// </remarks>
internal sealed class PointerFocus {
    // A stick that is not quite still, while the D-pad is used.
    private const double Tremble = 8;

    /// <summary>Whether the pointer went away from what is focused, on a window and everything in it.</summary>
    public static readonly AttachedProperty<bool> IsAwayProperty =
        AvaloniaProperty.RegisterAttached<PointerFocus, Visual, bool>("IsAway", inherits: true);

    private readonly AppWindow _window;
    private string? _focused;
    private Point? _pointer, _left;

    public PointerFocus(AppWindow window) {
        _window = window;
        window.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        window.AddHandler(InputElement.PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);
        window.AddHandler(InputElement.GotFocusEvent, (_, e) => OnFocused(e));
        window.PropertyChanged += (_, e) => {
            if (e.Property == IsAwayProperty) _left = null;
        };
    }

    /// <summary>Lights up what is focused again, before the controller or a key does something.</summary>
    /// <returns>True when that was all. Nobody expects something to be pressed that was not lit.</returns>
    public static bool Returns(AppWindow window, AppCommand command) {
        if (!window.GetValue(IsAwayProperty)) return false;
        window.SetValue(IsAwayProperty, false);
        return command == AppCommand.Accept;
    }

    // Something else is focused, such as on a page that was just opened. The same one again was only drawn again.
    private void OnFocused(RoutedEventArgs e) {
        _left = null;
        if (e.Source is not ActionButton { Id: var id } || id == _focused) return;
        _focused = id;
        _window.SetValue(IsAwayProperty, false);
    }

    // What is moved around stands out until something else is picked up.
    private void Leave() {
        if (!_window.Desk.IsArranging) _window.SetValue(IsAwayProperty, true);
    }

    // Only a pointer that really moved takes the focus. A page that is built again below a resting one does not.
    private void OnMoved(object? sender, PointerEventArgs e) {
        var position = e.GetPosition(_window);
        if (_pointer == position) return;
        var before = _pointer;
        _pointer = position;
        if (before is null) return;
        if ((e.Source as Visual)?.FindAncestorOfType<ActionButton>(true) is { IsEffectivelyEnabled: true } button &&
            (button.Focusable || button.StandsFor is not null)) {
            _left = null;
            _window.SetValue(IsAwayProperty, false);
            if (!button.IsFocused) _window.Focus(button.StandsFor ?? button.Id);
            return;
        }

        _left ??= before;
        if (Point.Distance(position, _left.Value) > Tremble) Leave();
    }

    // A list that scrolled has another row below the pointer.
    private void OnWheel(object? sender, PointerWheelEventArgs e) {
        if ((e.Source as Visual)?.FindAncestorOfType<ScrollViewer>(true) is not { } list) return;
        var at = e.GetPosition(_window);
        Dispatcher.UIThread.Post(() => {
                _window.UpdateLayout();
                if (FocusNavigator.At(at, _window, list) is { IsFocused: false, Focusable: true } row)
                    _window.Focus(row.Id);
            }
        );
    }
}
