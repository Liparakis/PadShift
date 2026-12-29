using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Studio;

/// <summary>
///     A design while it is drawn. Its pieces can be chosen, dragged, and resized at the corner, also several at once.
/// </summary>
/// <remarks>Built again after every change. The pointer only moves what is seen, and the change is made when it lets
/// go.</remarks>
internal sealed class DrawingBoard : Panel {
    private const string PiecePrefix = "piece:";
    private const double Slack = 4, SnapReach = 6, Smallest = 4, Hidden = 0.35;
    private readonly Action<IReadOnlyList<string>> _choose;
    private readonly IReadOnlyList<Element> _chosen;
    private readonly Design _design;
    private readonly Border _band;
    private readonly List<Border> _frames = [];
    private readonly Border? _grip;
    private readonly Border _guideAcross, _guideDown;
    private readonly Canvas _layer;
    private readonly Action<IReadOnlyList<Element>> _put;
    private readonly DesignView _view;
    private Drag? _drag;
    private IReadOnlyList<Element>? _dragged;

    /// <param name="chosen">The IDs of the pieces that are being changed.</param>
    /// <param name="room">How large it can be shown.</param>
    /// <param name="choose">Called with the IDs of what is chosen with the pointer, or none.</param>
    /// <param name="press">Called when a piece is pressed with the controller.</param>
    /// <param name="put">Called with the pieces that were moved or resized.</param>
    public DrawingBoard(
        AppWindow app, Design design, IReadOnlyCollection<string> chosen, bool isHeld, Size room,
        Action<IReadOnlyList<string>> choose, Action<string> press, Action<IReadOnlyList<Element>> put
    ) {
        // Where they are seen. What is dragged from there stays where it is put.
        design = Fitting.Of(app, design);
        (_design, _choose, _put) = (design, choose, put);
        _chosen = [.. design.Elements.Where(e => chosen.Contains(e.Id))];
        var scale = Math.Min(2.5, Math.Min(room.Width / design.Width, room.Height / design.Height));
        (Width, Height) = (design.Width * scale, design.Height * scale);
        var theme = app.Skin;
        _view = new DesignView(app, design, null, showsAll: true) { IsHitTestVisible = false };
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
        for (var i = 0; i < design.Elements.Count; i++) {
            var element = design.Elements[i];
            // On the page it is not there now. Here it has to be reached.
            if (element.Shown is { } state && !LiveValue.IsSo(state, app)) _view.Children[i].Opacity = Hidden;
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

        foreach (var element in _chosen) {
            var frame = new Border {
                BorderBrush = theme.Accent, BorderThickness = new Thickness((isHeld ? 3 : 1.5) / scale),
                IsHitTestVisible = false, RenderTransformOrigin = RelativePoint.Center,
                RenderTransform = new RotateTransform(element.Turn)
            };
            _frames.Add(frame);
            _layer.Children.Add(frame);
        }

        if (_chosen.Any(p => !p.Fills)) {
            _grip = new Border {
                Width = 14 / scale, Height = 14 / scale, Background = theme.Accent,
                CornerRadius = new CornerRadius(3 / scale), Cursor = new Cursor(StandardCursorType.BottomRightCorner)
            };
            _layer.Children.Add(_grip);
        }

        Frame(_chosen);
        _guideAcross = Guide(design.Width, 1 / scale);
        _guideDown = Guide(1 / scale, design.Height);
        _band = Guide(0, 0);
        _band.Background = null;
        (_band.BorderBrush, _band.BorderThickness) = (theme.Accent, new Thickness(1 / scale));
        _layer.Children.AddRange([_guideAcross, _guideDown, _band]);

        if (app.Studio.Tried is { } tried) _view.Try(tried);
        app.Studio.Tried = null;
        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
        AddHandler(PointerCaptureLostEvent, (_, _) => Finish(), RoutingStrategies.Direct);

        Border Guide(double width, double height) {
            return new Border {
                Width = width, Height = height, Background = theme.Accent, IsVisible = false, IsHitTestVisible = false
            };
        }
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
        var isMore = (e.KeyModifiers & (KeyModifiers.Shift | KeyModifiers.Control)) != 0;
        var hit = source?.FindAncestorOfType<ActionButton>(true) is { } button ? PieceOf(button.Id) : null;
        var fills = hit is not null && _design.Elements.First(p => p.Id == hit).Fills;
        _drag = source is not null && source == _grip ? new Drag(DragKind.Resize, _chosen, start)
            // From an empty place, and with Shift also from a piece that covers everything.
            : hit is null || fills || isMore ? new Drag(DragKind.Band, [], start) { IsMore = isMore }
            // What is chosen already can be dragged below others.
            : new Drag(DragKind.Move, _chosen.Any(p => Contains(p, start)) ? _chosen : Pieces(hit), start);
        e.Pointer.Capture(this);
    }

    private void OnMoved(object? sender, PointerEventArgs e) {
        if (_drag is not { } drag) return;
        e.Handled = true;
        var at = e.GetPosition(_layer);
        var way = at - drag.Start;
        if (!drag.HasMoved && Math.Max(Math.Abs(way.X), Math.Abs(way.Y)) < Slack) return;
        _drag = drag with { HasMoved = true };
        if (drag.Kind == DragKind.Band) {
            Put(_band, new Rect(drag.Start, at).Normalize());
            return;
        }

        _dragged = drag.Kind == DragKind.Resize ? Resized(drag.Pieces, way) : Moved(drag.Pieces, way);
        // Its content only gets its new size when the pointer lets go.
        if (drag.Kind == DragKind.Move) {
            for (var i = 0; i < _design.Elements.Count; i++)
                if (_dragged.FirstOrDefault(p => p.Id == _design.Elements[i].Id) is { } moved)
                    Place(_view.Children[i], moved);
        }

        Frame(_dragged);
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e) {
        if (_drag is not { } drag) return;
        e.Handled = true;
        var at = e.GetPosition(_layer);
        Finish();
        e.Pointer.Capture(null);
        if (drag.Kind == DragKind.Resize || (drag.HasMoved && drag.Kind == DragKind.Move)) return;
        List<string> before = drag.IsMore ? [.. _chosen.Select(p => p.Id)] : [];
        if (drag.HasMoved) {
            var band = new Rect(drag.Start, at).Normalize();
            _choose(
                [.. before.Union(
                    _design.Elements.Where(p => band.Contains(new Rect(p.X, p.Y, p.Width, p.Height))).SelectMany(p =>
                        Arranging.GroupOf(_design, p.Id)
                    )
                )]
            );
            return;
        }

        // A click without a move goes to what is seen on top, also when a chosen one is below it.
        if (_design.Elements.LastOrDefault(p => Contains(p, at))?.Id is not { } id) {
            _choose(before);
            return;
        }

        var group = Arranging.GroupOf(_design, id);
        var isChosen = _chosen.Any(p => p.Id == id);
        _choose(
            drag.IsMore ? isChosen ? [.. before.Except(group)] : [.. before, .. group]
            // Another click on a group goes to the one piece in it.
            : isChosen && group.Count > 1 && _chosen.Count > 1 ? [id] : group
        );
    }

    // Also when another window came to the front, so nothing springs back.
    private void Finish() {
        var (drag, dragged) = (_drag, _dragged);
        (_drag, _dragged) = (null, null);
        (_guideAcross.IsVisible, _guideDown.IsVisible, _band.IsVisible) = (false, false, false);
        if (drag is { HasMoved: true } && dragged is not null) _put(dragged);
    }

    private IReadOnlyList<Element> Pieces(string id) {
        var ids = Arranging.GroupOf(_design, id);
        return [.. _design.Elements.Where(p => ids.Contains(p.Id))];
    }

    // The box around them snaps, and the lines it snaps to are shown.
    private IReadOnlyList<Element> Moved(IReadOnlyList<Element> pieces, Vector way) {
        var box = Arranging.BoxOf(pieces).Translate(way);
        var x = Snap(pieces, [box.X, box.Center.X, box.Right], true);
        var y = Snap(pieces, [box.Y, box.Center.Y, box.Bottom], false);
        var start = Arranging.BoxOf(pieces);
        return Arranging.Move(pieces, Math.Round(box.X + x - start.X), Math.Round(box.Y + y - start.Y));
    }

    private IReadOnlyList<Element> Resized(IReadOnlyList<Element> pieces, Vector way) {
        var box = Arranging.BoxOf(pieces);
        var (width, height) = (Math.Max(Smallest, box.Width + way.X), Math.Max(Smallest, box.Height + way.Y));
        width = Math.Max(Smallest, width + Snap(pieces, [box.X + width], true));
        if (pieces.Count > 1) return Arranging.Scale(pieces, box.TopLeft, width / box.Width);
        // A picture, a circle, and the controller keep their shape.
        if (pieces[0].Kind is ElementKind.Picture or ElementKind.Circle or ElementKind.Controller or ElementKind.Icon)
            height = width * box.Height / box.Width;
        else height += Snap(pieces, [box.Y + height], false);
        return [pieces[0] with { Width = Math.Round(width), Height = Math.Max(1, Math.Round(height)) }];
    }

    /// <summary>How far to the nearest edge or middle of the design or another piece, or 0 when none is near.</summary>
    private double Snap(IReadOnlyList<Element> pieces, double[] edges, bool isAcross) {
        var end = isAcross ? _design.Width : _design.Height;
        var (best, line) = (SnapReach, (double?) null);
        Try(0, end / 2, end);
        foreach (var other in _design.Elements) {
            if (pieces.Any(p => p.Id == other.Id)) continue;
            var (at, size) = isAcross ? (other.X, other.Width) : (other.Y, other.Height);
            Try(at, at + size / 2, at + size);
        }

        var guide = isAcross ? _guideDown : _guideAcross;
        guide.IsVisible = line is not null;
        if (line is not { } found) return 0;
        Canvas.SetLeft(guide, isAcross ? found : 0);
        Canvas.SetTop(guide, isAcross ? 0 : found);
        return best;

        void Try(double start, double middle, double end) {
            foreach (var edge in edges)
                foreach (var to in (ReadOnlySpan<double>) [start, middle, end])
                    if (Math.Abs(to - edge) < Math.Abs(best)) (best, line) = (to - edge, to);
        }
    }

    private static bool Contains(Element element, Point at) {
        // Turned back, so that a turned piece is hit where it is seen.
        var middle = new Point(element.X + element.Width / 2, element.Y + element.Height / 2);
        var turned = (at - middle) * Matrix.CreateRotation(-element.Turn * Math.PI / 180);
        return Math.Abs(turned.X) <= element.Width / 2 && Math.Abs(turned.Y) <= element.Height / 2;
    }

    private void Frame(IReadOnlyList<Element> pieces) {
        // What is dragged without being chosen first has no frame.
        if (_chosen.Count == 0 || pieces.Count != _chosen.Count || pieces[0].Id != _chosen[0].Id) return;
        for (var i = 0; i < pieces.Count; i++) {
            (_frames[i].Width, _frames[i].Height) = (pieces[i].Width, pieces[i].Height);
            Place(_frames[i], pieces[i]);
        }

        if (_grip is null) return;
        var corner = Arranging.BoxOf(pieces).BottomRight;
        Canvas.SetLeft(_grip, corner.X - _grip.Width / 2);
        Canvas.SetTop(_grip, corner.Y - _grip.Height / 2);
    }

    private static void Put(Border band, Rect box) {
        (band.IsVisible, band.Width, band.Height) = (true, box.Width, box.Height);
        Canvas.SetLeft(band, box.X);
        Canvas.SetTop(band, box.Y);
    }

    private static void Place(Control control, Element element) {
        Canvas.SetLeft(control, element.X);
        Canvas.SetTop(control, element.Y);
    }

    private enum DragKind {
        Move,
        Resize,
        Band
    }

    private sealed record Drag(DragKind Kind, IReadOnlyList<Element> Pieces, Point Start) {
        public bool HasMoved { get; init; }

        /// <summary>Whether what was chosen before stays chosen.</summary>
        public bool IsMore { get; init; }
    }
}
