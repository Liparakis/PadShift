using System.Numerics;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;

namespace PadShift.Core.Windowing;

/// <summary>The LB layer: move, resize, snap, maximize, minimize, and close the focused window.</summary>
/// <remarks>
///     The first right stick push chooses an edge or corner. After the stick returns to rest, further
///     pushes move it until LB is released. A window is moved by its title bar, as with a mouse, and the
///     pointer stays on it. A window pushed past a screen edge snaps there once the stick is let go.
/// </remarks>
public sealed class WindowManipulation {
    // A new size makes the app lay itself out again, so sizes are sent less often than positions.
    private const double ResizeInterval = 1 / 120.0;
    private const double PlaceTimeout = 0.5;
    private const float ChooseTilt = 0.6f;

    private readonly TapHold _close = new();
    private bool _carriesPointer;
    private bool _choosing;

    private WindowEdges _dragZone;

    // Where the window is held, from its top left corner. Null while it is not being moved.
    private Vector2? _grip;
    private double _nextResize;
    private Vector2 _pending;
    private (long Window, PixelRect Bounds, double Deadline)? _placing;
    private bool _restoring;
    private ActiveWindow? _window;

    public WindowEdges Edges { get; private set; }

    /// <summary>The window being resized, or the place it will snap to.</summary>
    public PixelRect? Outline { get; private set; }

    public double CloseProgress { get; private set; }
    public bool IsActive => _window is not null || _placing is not null;

    /// <summary>Why the last action was refused, or null.</summary>
    public string? Problem { get; private set; }

    public void Update(
        LayerArbiter input,
        Vector2 leftStick,
        Vector2 rightStick,
        double seconds,
        double now,
        IDesktop desktop,
        LabSettings settings
    ) {
        Problem = null;
        ContinuePlacing(now, desktop, settings);
        const InputLayer layer = InputLayer.Window;
        var moving = input.OwnsLeftStick(layer);
        var letGo = !moving || input.Modifier != layer;
        if (_dragZone != WindowEdges.None && letGo) SnapDragged(now, desktop, settings);
        KeepPointerOnWindow(desktop);
        if (_grip is not null && letGo && !desktop.IsWindowBusy(_window!.Value.Id)) Forget();
        if (input.Modifier != layer) {
            if (_window is not null) Reset();
            return;
        }

        var pressed = input.Pressed(layer, PadButtons.DPad | PadButtons.X | PadButtons.Y | PadButtons.B);
        var sizing = input.OwnsRightStick(layer);
        if (_window is null) {
            if (!pressed && !moving && !sizing) return;
            _window = desktop.GetActiveWindow();
            if (_window is null) {
                Problem = Texts.Of("window_manipulation.this_window_cannot_be_controlled");
                return;
            }
        }

        var window = _window.Value;
        if (SnapPress(input) is var press and not WindowEdges.None) {
            Snap(window, press, now, desktop, settings);
            Forget();
            return;
        }

        if (input.Pressed(layer, PadButtons.Y)) desktop.ToggleMaximized(window.Id);
        if (input.Pressed(layer, PadButtons.X)) desktop.Minimize(window.Id);
        if (input.Pressed(layer, PadButtons.Y | PadButtons.X)) {
            Forget();
            return;
        }

        var close = _close.Update(
            input.Pressed(layer, PadButtons.B), input.Held(layer, PadButtons.B), now, settings.CloseHoldMs / 1000
        );
        CloseProgress = _close.Progress(now, settings.CloseHoldMs / 1000);
        if (close == TapHoldResult.Hold) {
            desktop.Close(window.Id);
            Reset();
            return;
        }

        if (CloseProgress > 0) Outline = window.Bounds;
        if (!sizing) _choosing = false;
        if (moving) Move(leftStick, seconds, desktop, settings);
        else if (sizing) Resize(rightStick, seconds, now, desktop, settings);
    }

    public void Reset() {
        Forget();
        _pending = Vector2.Zero;
        _choosing = false;
        _close.Cancel();
        CloseProgress = 0;
        Edges = WindowEdges.None;
    }

    /// <summary>The next action looks up the window again, since this one changed in its own time.</summary>
    private void Forget() {
        _window = null;
        _grip = null;
        _restoring = false;
        _dragZone = WindowEdges.None;
        Outline = null;
    }

    private void Move(Vector2 stick, double seconds, IDesktop desktop, LabSettings settings) {
        var window = _window!.Value;
        if (_grip is null && !TakeHold(window, desktop.PointerPosition, settings.WindowHandleHeight)) {
            Problem = Texts.Of("window_manipulation.point_at_the_title_bar");
            return;
        }

        if (window.IsMaximized) {
            // Restoring happens in the app's own time. Moving starts once it is done.
            if (!_restoring) desktop.ToggleMaximized(window.Id);
            _restoring = true;
            if (desktop.GetActiveWindow() is not { IsMaximized: false } restored || restored.Id != window.Id) return;

            // The smaller window comes to the pointer, held at the same relative place of its title bar.
            var pointer = _grip!.Value + new Vector2(window.Bounds.Left, window.Bounds.Top);
            _grip = _grip.Value with { X = _grip.Value.X * restored.Bounds.Width / window.Bounds.Width };
            window = restored with { Bounds = At(restored.Bounds, pointer - _grip.Value) };
            desktop.SetWindowBounds(window.Id, window.Bounds);
            _window = window;
            _restoring = false;
        }

        _pending += stick * stick.Length() * (float) (settings.WindowMoveSpeed * seconds);
        if (((int) _pending.X, (int) _pending.Y) == (0, 0) || desktop.IsWindowBusy(window.Id)) return;

        // Whole pixels are applied and the remainder is kept, so slow movement stays smooth.
        var step = new Vector2((int) _pending.X, (int) _pending.Y);
        _pending -= step;

        // The held point stays on a display, so the title bar can never be lost beyond an edge.
        var grip = _grip!.Value;
        var held = new Vector2(window.Bounds.Left, window.Bounds.Top) + grip + step;
        var work = desktop.WorkAreaAt(held);
        held = work.Clamp(held);
        var bounds = At(window.Bounds, held - grip);
        desktop.SetWindowBounds(window.Id, bounds);
        _window = window with { Bounds = bounds };
        _dragZone = settings.WindowEdgeDistance > 0
            ? WindowSnap.ForDrag(work, bounds, held, settings.WindowEdgeDistance)
            : WindowEdges.None;

        // The moving window shows its own position. An outline would only trail behind it.
        Outline = _dragZone == WindowEdges.None ? null : WindowSnap.Area(work, _dragZone);
    }

    private void Resize(Vector2 stick, double seconds, double now, IDesktop desktop, LabSettings settings) {
        if (Edges == WindowEdges.None && stick.Length() >= ChooseTilt) {
            Edges = WindowEdgeGeometry.FromDirection(stick);
            Outline = _window!.Value.Bounds;
            _choosing = true;
        }

        if (_choosing || Edges == WindowEdges.None) return;
        var window = _window!.Value;
        if (window.IsMaximized) {
            if (!_restoring) desktop.ToggleMaximized(window.Id);
            _restoring = true;
            if (desktop.GetActiveWindow() is not { IsMaximized: false } restored || restored.Id != window.Id) return;
            window = restored;
            _restoring = false;
        }

        _pending += stick * stick.Length() * (float) (settings.WindowResizeSpeed * seconds);
        var (dx, dy) = ((int) _pending.X, (int) _pending.Y);

        // An app that is still busy with the last change gets the whole distance in one step later.
        if ((dx, dy) == (0, 0) || now < _nextResize || desktop.IsWindowBusy(window.Id)) return;
        _pending -= new Vector2(dx, dy);
        _nextResize = now + ResizeInterval;
        var bounds = WindowEdgeGeometry.Resize(window.Bounds, Edges, dx, dy);
        SetBounds(desktop, window.Id, window.Bounds, bounds, settings);
        _window = window with { Bounds = bounds };
        _grip = null;
        Outline = bounds;
    }

    /// <summary>Holds the window at the pointer. Refused when the pointer is not on the title bar.</summary>
    private bool TakeHold(ActiveWindow window, Vector2 pointer, double handleHeight) {
        var bounds = window.Bounds;
        var inside = bounds.Contains(pointer);
        if (handleHeight > 0 && !(inside && pointer.Y < bounds.Top + handleHeight)) return false;
        _carriesPointer = inside;
        _grip = (inside ? pointer : bounds.Center) - new Vector2(bounds.Left, bounds.Top);
        return true;
    }

    // The pointer follows where the window really is. Apps move in their own time, and a pointer that
    // runs ahead leaves the title bar and makes whatever lies beside it react.
    private void KeepPointerOnWindow(IDesktop desktop) {
        if (_grip is not { } grip || !_carriesPointer || _restoring || desktop.IsWindowBusy(_window!.Value.Id)) return;
        if (desktop.GetActiveWindow() is not { } actual || actual.Id != _window?.Id) return;
        var held = new Vector2(actual.Bounds.Left, actual.Bounds.Top) + grip;
        if (Vector2.Distance(held, desktop.PointerPosition) >= 1) desktop.MovePointer(held);
    }

    private static PixelRect At(PixelRect bounds, Vector2 corner) {
        return bounds.Offset((int) MathF.Round(corner.X) - bounds.Left, (int) MathF.Round(corner.Y) - bounds.Top);
    }

    private void SnapDragged(double now, IDesktop desktop, LabSettings settings) {
        if (_window is { } window) {
            Place(
                window, _dragZone, desktop.WorkAreaAt(_carriesPointer ? desktop.PointerPosition : window.Bounds.Center),
                now, desktop, settings
            );
        }

        Forget();
    }

    private void Snap(ActiveWindow window, WindowEdges press, double now, IDesktop desktop, LabSettings settings) {
        if (window.IsMaximized && press is WindowEdges.Top or WindowEdges.Bottom) {
            if (press == WindowEdges.Bottom) desktop.ToggleMaximized(window.Id);
            return;
        }

        var work = desktop.WorkAreaAt(window.Bounds.Center);
        var current = window.IsMaximized ? WindowEdges.None : WindowSnap.ZoneOf(work, window.Bounds);
        var next = WindowSnap.Next(current, press);
        if (next == WindowEdges.None) return;
        if (next == current && press is WindowEdges.Left or WindowEdges.Right) {
            // Already on that side, so continue onto the display beyond it, if there is one.
            var beyond = desktop.WorkAreaAt(
                new Vector2(press == WindowEdges.Left ? work.Left - 1 : work.Right + 1, work.Center.Y)
            );
            if (beyond != work) {
                work = beyond;
                next ^= WindowEdges.Left | WindowEdges.Right;
            }
        }

        Place(window, next, work, now, desktop, settings);
    }

    private void Place(
        ActiveWindow window,
        WindowEdges zone,
        PixelRect work,
        double now,
        IDesktop desktop,
        LabSettings settings
    ) {
        if (zone == WindowEdges.Top) {
            if (!window.IsMaximized) desktop.ToggleMaximized(window.Id);
            return;
        }

        if (window.IsMaximized) desktop.ToggleMaximized(window.Id);
        _placing = (window.Id, WindowSnap.Area(work, zone), now + PlaceTimeout);
        ContinuePlacing(now, desktop, settings);
    }

    // The app may first have to restore itself or finish an earlier change.
    private void ContinuePlacing(double now, IDesktop desktop, LabSettings settings) {
        if (_placing is not { } place) return;
        var window = desktop.GetActiveWindow();
        if (now > place.Deadline || window?.Id != place.Window) _placing = null;
        else if (!window.Value.IsMaximized && !desktop.IsWindowBusy(place.Window)) {
            SetBounds(desktop, place.Window, window.Value.Bounds, place.Bounds, settings);
            _placing = null;
        }
    }

    // A pointer inside the window keeps its relative place. On the title bar it stays on the title bar.
    private static void SetBounds(IDesktop desktop, long id, PixelRect from, PixelRect to, LabSettings settings) {
        var pointer = desktop.PointerPosition;
        desktop.SetWindowBounds(id, to);
        if (!from.Contains(pointer)) return;
        var offset = pointer - new Vector2(from.Left, from.Top);
        var y = offset.Y < settings.WindowHandleHeight ? offset.Y : offset.Y * to.Height / from.Height;
        desktop.MovePointer(new Vector2(to.Left + offset.X * to.Width / from.Width, to.Top + y));
    }

    private static WindowEdges SnapPress(LayerArbiter input) {
        if (input.Pressed(InputLayer.Window, PadButtons.Left)) return WindowEdges.Left;
        if (input.Pressed(InputLayer.Window, PadButtons.Right)) return WindowEdges.Right;
        if (input.Pressed(InputLayer.Window, PadButtons.Up)) return WindowEdges.Top;
        return input.Pressed(InputLayer.Window, PadButtons.Down) ? WindowEdges.Bottom : WindowEdges.None;
    }
}
