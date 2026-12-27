using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace PadShift.Lab.Shell;

/// <summary>Focuses what is under the pointer of PadShift's own window, so it looks the same as with the controller.</summary>
internal sealed class PointerFocus {
    private readonly AppWindow _window;
    private Point? _pointer;

    public PointerFocus(AppWindow window) {
        _window = window;
        window.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        window.AddHandler(InputElement.PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);
    }

    // Only a pointer that really moved takes the focus. A page that is built again below a resting one does not.
    private void OnMoved(object? sender, PointerEventArgs e) {
        var position = e.GetPosition(_window);
        var isFirst = _pointer is null;
        if (_pointer == position) return;
        _pointer = position;
        if (!isFirst &&
            (e.Source as Visual)?.FindAncestorOfType<ActionButton>(true) is
            { IsFocused: false, IsEffectivelyEnabled: true } button &&
            (button.Focusable || button.StandsFor is not null)) _window.Focus(button.StandsFor ?? button.Id);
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
