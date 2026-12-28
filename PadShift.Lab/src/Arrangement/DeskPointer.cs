using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Arrangement;

/// <summary>
///     Dragging on the desk with a mouse, or with the left stick and RT. While arranging: a widget, or its corner to
///     resize it. Otherwise: an action from one button to another.
/// </summary>
/// <remarks>
///     The sheet holds the pointer during a drag, not the control that was pressed, since that one may be built again
///     at any moment. Nothing happens until the pointer has moved a little, so a click stays a click.
/// </remarks>
internal sealed class DeskPointer {
    private const double Slack = 5;
    private readonly AppWindow _app;
    private readonly Desk _desk;
    private Gesture? _gesture;
    private bool _hasMoved;
    private Point _start;

    public DeskPointer(AppWindow app, Desk desk) {
        (_app, _desk) = (app, desk);
        desk.Sheet.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        desk.Sheet.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        desk.Sheet.AddHandler(InputElement.PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
        desk.Sheet.AddHandler(InputElement.PointerCaptureLostEvent, OnLost, RoutingStrategies.Direct);
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e) {
        if (_gesture is not null || !e.GetCurrentPoint(_desk.Sheet).Properties.IsLeftButtonPressed) return;
        _gesture = Find(e.Source as Visual);
        (_start, _hasMoved) = (e.GetPosition(_desk.Sheet), false);

        // A button that might only be clicked keeps the pointer until it moves.
        if (_gesture is null or Carrying) return;
        e.Pointer.Capture(_desk.Sheet);
        e.Handled = true;
    }

    private Gesture? Find(Visual? source) {
        if (_desk.GripOf(source) is { } grip) return new Resizing(grip, _desk.PlaceOf(grip));
        var button = source?.FindAncestorOfType<ActionButton>(true);
        if (button is not null && _desk.CoveredBy(button.Id) is { } covered)
            return new Moving(covered, _desk.PlaceOf(covered));
        return button is not null && !_desk.Home.IsCarrying && HomeScreen.PartOf(button.Id) is { } control
            ? new Carrying(control)
            : null;
    }

    private void OnMoved(object? sender, PointerEventArgs e) {
        if (_gesture is null) return;
        var at = e.GetPosition(_desk.Sheet);
        var way = at - _start;
        if (!_hasMoved) {
            if (Math.Max(Math.Abs(way.X), Math.Abs(way.Y)) < Slack) return;
            _hasMoved = true;
            if (_gesture is Carrying picked) {
                e.Pointer.Capture(_desk.Sheet);
                _desk.Home.PickUp(picked.Control);
            }
        }

        e.Handled = true;
        switch (_gesture) {
            case Moving(var piece, var origin):
                var next = origin with { X = origin.X + way.X, Y = origin.Y + way.Y };
                var (corner, vertical, horizontal) = _desk.Snap(piece, next);
                _desk.Move(piece, next with { X = corner.X, Y = corner.Y });
                _desk.Drag.ShowGuides(_app.Skin, vertical, horizontal);
                break;
            case Resizing(var piece, var origin):
                // As far as the pointer went along the diagonal.
                var (width, height) = (piece.Size.Width, piece.Size.Height);
                _desk.Move(
                    piece,
                    origin with {
                        Scale = origin.Scale + (way.X * width + way.Y * height) / (width * width + height * height)
                    }
                );
                break;
            case Carrying:
                _desk.Drag.ShowGhost(_app.Skin, _desk.Home.CarriedText, at);
                if (Below(at) is { } part) _app.Focus(HomeScreen.IdOf(part));
                break;
        }
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e) {
        if (_gesture is not { } gesture) return;
        var at = e.GetPosition(_desk.Sheet);
        End();
        if (gesture is Carrying && !_hasMoved) return;
        e.Handled = true;
        e.Pointer.Capture(null);
        if (!_hasMoved) return;
        if (gesture is not Carrying) {
            Drop(gesture);
            return;
        }

        // Back may have put it away already.
        if (!_desk.Home.IsCarrying) return;
        if (Below(at) is { } part) _desk.Home.Press(part);
        else _desk.Home.Cancel();
    }

    // For example because another window came to the front.
    private void OnLost(object? sender, PointerCaptureLostEventArgs e) {
        if (_gesture is null || e.Source != _desk.Sheet) return;
        var gesture = _gesture;
        End();
        if (gesture is Carrying) _desk.Home.Cancel();
        else Drop(gesture);
    }

    private void Drop(Gesture gesture) {
        if (gesture is Moving moving) _desk.Drop(moving.Piece, moving.From);
        else if (gesture is Resizing resizing) _desk.Drop(resizing.Piece, resizing.From);
    }

    private void End() {
        _gesture = null;
        _desk.Drag.Clear();
    }

    private PadControl? Below(Point at) {
        return (_desk.Sheet.InputHitTest(at) as Visual)?.FindAncestorOfType<ActionButton>(true) is { } button
            ? HomeScreen.PartOf(button.Id)
            : null;
    }

    private abstract record Gesture;

    private sealed record Moving(Piece Piece, Place From) : Gesture;

    private sealed record Resizing(Piece Piece, Place From) : Gesture;

    private sealed record Carrying(PadControl Control) : Gesture;
}
