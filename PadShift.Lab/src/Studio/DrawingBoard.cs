using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Studio;

/// <summary>A design while it is drawn. Its pieces can be chosen, dragged, and resized at the corner.</summary>
/// <remarks>Built again after every change. The pointer only moves what is seen, and the change is made when it lets
/// go.</remarks>
internal sealed class DrawingBoard : Panel {
    private const string PiecePrefix = "piece:";
    private const double Slack = 4, SnapReach = 6, Smallest = 4;
    private readonly AppWindow _app;
    private readonly Action<string?> _choose;
    private readonly Element? _chosen;
    private readonly Design _design;
    private readonly Border? _frame;
    private readonly Border? _grip;
    private readonly Canvas _layer;
    private readonly Action<Element> _put;
    private readonly DesignView _view;
    private (Element Element, Point Start, bool IsResizing, bool HasMoved)? _drag;
    private Element? _dragged;

    /// <param name="chosen">The ID of the piece that is being changed, if any.</param>
    /// <param name="room">How large it can be shown.</param>
    /// <param name="choose">Called with the ID of a piece that is clicked, or null beside all of them.</param>
    /// <param name="press">Called when a piece is pressed with the controller.</param>
    /// <param name="put">Called with a piece that was moved or resized.</param>
    public DrawingBoard(
        AppWindow app, Design design, string? chosen, bool isHeld, Size room, Action<string?> choose, Action<string> press,
        Action<Element> put
    ) {
        (_app, _design, _choose, _put) = (app, design, choose, put);
        _chosen = design.Elements.FirstOrDefault(e => e.Id == chosen);
        var scale = Math.Min(2.5, Math.Min(room.Width / design.Width, room.Height / design.Height));
        (Width, Height) = (design.Width * scale, design.Height * scale);
        var theme = app.Skin;
        _view = new DesignView(app, design, false) { IsHitTestVisible = false };
        _layer = new Canvas {
            Width = design.Width, Height = design.Height, Background = Brushes.Transparent,
            RenderTransform = new ScaleTransform(scale, scale), RenderTransformOrigin = RelativePoint.TopLeft,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top, Children = { _view }
        };
        // Where the design ends. What lies outside is still shown here and on the page.
        Children.Add(
            new Border {
                BorderBrush = theme.Line, BorderThickness = new Thickness(1), Background = theme.Clear,
                CornerRadius = theme.Round(6)
            }
        );
        Children.Add(_layer);
        foreach (var element in design.Elements) {
            var cover = new ActionButton(
                IdOf(element.Id), ButtonLook.Spot, theme,
                new Border { Background = Brushes.Transparent, Width = element.Width, Height = element.Height },
                () => press(element.Id), $"{element.Kind}: {element.Id}"
            ) {
                Width = element.Width, Height = element.Height, CornerRadius = new CornerRadius(4),
                Cursor = new Cursor(StandardCursorType.SizeAll), RenderTransformOrigin = RelativePoint.Center,
                RenderTransform = new RotateTransform(element.Turn)
            };
            Place(cover, element);
            _layer.Children.Add(cover);
        }

        if (_chosen is not null) {
            _frame = new Border {
                BorderBrush = theme.Accent, BorderThickness = new Thickness((isHeld ? 3 : 1.5) / scale),
                IsHitTestVisible = false, RenderTransformOrigin = RelativePoint.Center,
                RenderTransform = new RotateTransform(_chosen.Turn)
            };
            _grip = new Border {
                Width = 14 / scale, Height = 14 / scale, Background = theme.Accent, CornerRadius = new CornerRadius(3 / scale),
                Cursor = new Cursor(StandardCursorType.BottomRightCorner)
            };
            _layer.Children.AddRange([_frame, _grip]);
            Frame(_chosen);
        }

        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
        AddHandler(PointerCaptureLostEvent, (_, _) => Finish(), RoutingStrategies.Direct);
    }

    public static string IdOf(string element) {
        return PiecePrefix + element;
    }

    /// <summary>The ID of the piece that a control stands for, or null.</summary>
    public static string? PieceOf(string id) {
        return id.StartsWith(PiecePrefix, StringComparison.Ordinal) ? id[PiecePrefix.Length..] : null;
    }

    public void Live(in PadState reading) {
        _view.Live(reading);
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e) {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        e.Handled = true;
        var (source, start) = (e.Source as Visual, e.GetPosition(_layer));
        if (_chosen is not null && source == _grip) _drag = (_chosen, start, true, false);
        else if (source?.FindAncestorOfType<ActionButton>(true) is { } button && PieceOf(button.Id) is { } id)
            // What is chosen already can be dragged below others.
            _drag = (_chosen is not null && Contains(_chosen, start) ? _chosen : _design.Elements.First(p =>
                p.Id == id), start,
                false, false);
        else {
            _choose(null);
            return;
        }

        e.Pointer.Capture(this);
    }

    private void OnMoved(object? sender, PointerEventArgs e) {
        if (_drag is not { } drag) return;
        e.Handled = true;
        var way = e.GetPosition(_layer) - drag.Start;
        if (!drag.HasMoved && Math.Max(Math.Abs(way.X), Math.Abs(way.Y)) < Slack) return;
        _drag = drag with { HasMoved = true };
        _dragged = drag.IsResizing ? Resized(drag.Element, way) : Moved(drag.Element, way);
        var at = _design.Elements.ToList().FindIndex(p => p.Id == drag.Element.Id);
        // Its content only gets its new size when the pointer lets go.
        if (!drag.IsResizing) Place(_view.Children[at], _dragged);
        Frame(_dragged);
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e) {
        if (_drag is null) return;
        e.Handled = true;
        var (drag, at) = (_drag.Value, e.GetPosition(_layer));
        Finish();
        e.Pointer.Capture(null);
        if (drag.HasMoved || drag.IsResizing) return;
        // A click without a move goes to what is seen on top, also when the chosen one is below it.
        _choose(_design.Elements.LastOrDefault(p => Contains(p, at))?.Id);
    }

    // Also when another window came to the front, so nothing springs back.
    private void Finish() {
        var (drag, dragged) = (_drag, _dragged);
        (_drag, _dragged) = (null, null);
        if (drag is { HasMoved: true } && dragged is not null) _put(dragged);
    }

    private Element Moved(Element element, Vector way) {
        var (x, y) = (element.X + way.X, element.Y + way.Y);
        var others = _design.Elements.Where(e => e.Id != element.Id).ToList();
        x += Nearest(
            [x, x + element.Width / 2, x + element.Width],
            [0, _design.Width / 2, _design.Width, .. others.SelectMany(
                o => new[] { o.X, o.X + o.Width / 2, o.X + o.Width }
            )]
        );
        y += Nearest(
            [y, y + element.Height / 2, y + element.Height],
            [0, _design.Height / 2, _design.Height, .. others.SelectMany(
                o => new[] { o.Y, o.Y + o.Height / 2, o.Y + o.Height }
            )]
        );
        return element with { X = Math.Round(x), Y = Math.Round(y) };
    }

    // A picture, a circle, and the controller keep their shape.
    private static Element Resized(Element element, Vector way) {
        var (width, height) = (Math.Max(Smallest, element.Width + way.X), Math.Max(Smallest, element.Height + way.Y));
        if (element.Kind is ElementKind.Picture or ElementKind.Circle or ElementKind.Controller or ElementKind.Icon)
            height = width * element.Height / element.Width;
        return element with { Width = Math.Round(width), Height = Math.Max(1, Math.Round(height)) };
    }

    private static double Nearest(double[] edges, double[] lines) {
        var best = SnapReach;
        foreach (var edge in edges)
            foreach (var line in lines)
                if (Math.Abs(line - edge) < Math.Abs(best)) best = line - edge;
        return Math.Abs(best) < SnapReach ? best : 0;
    }

    private static bool Contains(Element element, Point at) {
        // Turned back, so that a turned piece is hit where it is seen.
        var middle = new Point(element.X + element.Width / 2, element.Y + element.Height / 2);
        var turned = (at - middle) * Matrix.CreateRotation(-element.Turn * Math.PI / 180);
        return Math.Abs(turned.X) <= element.Width / 2 && Math.Abs(turned.Y) <= element.Height / 2;
    }

    private void Frame(Element element) {
        // One that is dragged without being chosen first has no frame.
        if (_frame is null || _grip is null || element.Id != _chosen?.Id) return;
        (_frame.Width, _frame.Height) = (element.Width, element.Height);
        Place(_frame, element);
        Canvas.SetLeft(_grip, element.X + element.Width - _grip.Width / 2);
        Canvas.SetTop(_grip, element.Y + element.Height - _grip.Height / 2);
    }

    private static void Place(Control control, Element element) {
        Canvas.SetLeft(control, element.X);
        Canvas.SetTop(control, element.Y);
    }
}
