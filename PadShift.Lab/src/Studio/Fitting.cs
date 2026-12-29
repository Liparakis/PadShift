using Avalonia;
using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Studio;

/// <summary>
///     Puts the pieces with <see cref="Element.Fits" /> where they belong for the controller that is shown, since the
///     buttons of each one are somewhere else.
/// </summary>
/// <remarks>What comes out does not fit by itself any more, so doing it twice changes nothing.</remarks>
internal static class Fitting {
    // Between a word and the controller, and between two words.
    private const double Gap = 14, Apart = 6;

    // Around the letters of a word, so that it is easier to click.
    private const double Padding = 12;

    // A long list would reach the tabs.
    private const double Highest = 62;

    // Lower than this on its sheet, the word of a stick is below the controller instead of beside it.
    private const double LowStick = 240;

    // On a smaller controller there is no room for words between the shoulder buttons.
    private const double Large = 800;

    // What a word keeps from the edge of the window.
    private const double Margin = 16;

    // The controller matters more than its words once it would be smaller than this part of its place.
    private const double LeastPart = 0.55;

    // The width of a controller for its height, with the room above it for the triggers.
    private static readonly double PadShape =
        ControllerArt.SheetWidth / (ControllerArt.SheetHeight + PadView.Headroom);

    /// <summary>The same number of pieces in the same order.</summary>
    /// <param name="shrinks">
    ///     Whether the controller gets smaller until its words fit beside it. Where it would get too small, the words
    ///     go
    ///     instead, since the selected one is said below it anyway.
    /// </param>
    public static Design Of(AppWindow app, Design design, bool shrinks = false) {
        if (!design.Elements.Any(e => e.Fits)) return design;
        var type = app.Library.Shown;
        Dictionary<string, Rect> places = [];
        if (shrinks && design.UsedPad is { Fits: true } place) {
            var largest = Within(place, place.Width);
            Dictionary<string, double> widths = [];
            var lowest = BottomFor(design);
            for (var width = largest.Width;; width *= 0.95) {
                if (width < largest.Width * LeastPart) return WithoutWords(WithPad(design, Middle(design, place, largest, type)));
                var pad = Middle(design, place, Within(place, width), type);
                places = new Words(app, design, pad, widths).Places();
                if (!places.Values.All(p => p.X >= Margin && p.Right <= design.Width - Margin && p.Bottom <= lowest))
                    continue;
                design = WithPad(design, pad);
                break;
            }
        } else {
            foreach (var drawn in design.Elements.Where(e => e is { Fits: true, Kind: ElementKind.Controller }))
                design = WithPad(design, Raised(drawn, type));
            if (design.UsedPad is { } pad) places = new Words(app, design, pad, []).Places();
        }

        return design with {
            Elements = [
                .. design.Elements.Select(e => !e.Fits ? e
                    : places.TryGetValue(e.Id, out var at) ? e with {
                        Fits = false, X = at.X, Y = at.Y, Width = at.Width, Align = Side.Middle
                    } : e with { Fits = false }
                )
            ]
        };
    }

    // What is about the selected button stands below the controller.
    private static double BottomFor(Design design) {
        return design.Elements.Where(e => e.Button == LiveValue.Chosen).Select(e => e.Y).Append(design.Height).Min();
    }

    private static Design WithPad(Design design, Element pad) {
        return design with { Elements = [.. design.Elements.Select(e => e.Id == pad.Id ? pad : e)] };
    }

    private static Design WithoutWords(Design design) {
        return design with {
            Elements = [
                .. design.Elements.Where(e =>
                        !(e is { Fits: true, Kind: ElementKind.Text } && LiveValue.ButtonOf(e.Button) is not null))
                    .Select(e => e with { Fits = false })
            ]
        };
    }

    // As large as it can be in its place, in the middle of that.
    private static Element Within(Element place, double width) {
        width = Math.Min(width, Math.Min(place.Width, place.Height * PadShape));
        var height = width / PadShape;
        return place with {
            X = place.X + (place.Width - width) / 2, Y = place.Y + (place.Height - height) / 2, Width = width,
            Height = height
        };
    }

    // Its place says where the highest button is, and the drawing has a different gap above that on every type.
    private static Element Raised(Element pad, ControllerType type) {
        var top = Math.Min(
            ButtonOutline.Of(PadControl.LeftTrigger, type).Box.Top,
            ControllerArt.Of(type).BoxOf(PadControl.LeftBumper).Top
        );
        return pad with {
            Fits = false, Y = pad.Y - (top + PadView.Headroom) * pad.Width / ControllerArt.SheetWidth
        };
    }

    // As much room above what can be seen of the controller as below it, down to what is about the selected button.
    private static Element Middle(Design design, Element place, Element drawn, ControllerType type) {
        var pad = Raised(drawn with { Y = place.Y }, type);
        var bottom = pad.Y + (ButtonOutline.OfBody(type).Box.Bottom + PadView.Headroom) * pad.Width /
            ControllerArt.SheetWidth;
        var room = Math.Min(place.Y + place.Height, BottomFor(design)) - bottom;
        return pad with { Y = pad.Y + Math.Max(0, room / 2) };
    }

    /// <summary>Finds the places of the words around one controller.</summary>
    /// <param name="widths">Those of its words that were measured already, since that takes the most time.</param>
    private sealed class Words(AppWindow app, Design design, Element pad, Dictionary<string, double> widths) {
        private readonly ControllerArt _art = ControllerArt.Of(app.Library.Shown);
        private readonly ButtonOutline _body = ButtonOutline.OfBody(app.Library.Shown);
        private readonly Dictionary<string, Rect> _places = [];
        private readonly double _scale = pad.Width / ControllerArt.SheetWidth;

        private readonly double _bottom = BottomFor(design);

        public Dictionary<string, Rect> Places() {
            PlaceAll(pad.Width >= Large);
            // Two long words above the controller can meet in the middle. Then they go beside it like the others.
            if (_places.Values.Any(a => _places.Values.Any(b => a != b && a.Intersects(b)))) PlaceAll(false);
            return _places;
        }

        private void PlaceAll(bool canBeAbove) {
            _places.Clear();
            List<Word> sides = [];
            foreach (var element in design.Elements) {
                if (element is not { Fits: true, Kind: ElementKind.Text, Text: { } text } ||
                    LiveValue.ButtonOf(element.Button) is not { } button || PadControls.IsTouchpadHalf(button) ||
                    DesignView.Fill(app, new LiveText(text), button, false, out var isEmpty) is var filled &&
                    isEmpty) continue;
                if (!widths.TryGetValue(element.Id, out var width))
                    widths[element.Id] = width = Math.Ceiling(
                        new ElementView(app, element with { Width = design.Width }, design, app.Skin, 1, null)
                            { SymbolOf = button, Text = filled }.WidthOfText()
                    ) + Padding;
                var word = new Word(element, button, _art.BoxOf(button), width);
                if (button is PadControl.LeftStick or PadControl.RightStick) {
                    var x = word.Box.Center.X;
                    var at = OnPage(x, _body.BottomAt(x));
                    if (word.Box.Center.Y >= LowStick && at.Y + element.Height <= _bottom)
                        Put(word, at.X - word.Width / 2, at.Y + 6);
                    else sides.Add(word);
                } else if (canBeAbove && button is (PadControl.View or PadControl.Menu)) PutAbove(word);
                else sides.Add(word);
            }

            PutBeside(sides, true);
            PutBeside(sides, false);
        }

        // In the order of the buttons, along the edge of the controller.
        private void PutBeside(List<Word> words, bool isLeft) {
            var column = words.Where(w => w.IsLeft == isLeft).OrderBy(w => Math.Round(w.Box.Center.Y / 12))
                              .ThenBy(w => isLeft ? w.Box.X : -w.Box.X).ToList();
            var tops = Spread(
                [.. column.Select(w => OnPage(0, w.Box.Center.Y).Y - w.Element.Height / 2)],
                [.. column.Select(w => w.Element.Height)]
            );
            foreach (var (word, top) in column.Zip(tops)) {
                // A large word can be beside the round top of a trigger and what is below that.
                var edges = new[] { 0.2, 0.5, 0.8 }.Select(part =>
                    EdgeAt((top + word.Element.Height * part - pad.Y) / _scale - PadView.Headroom, isLeft)
                );
                var x = OnPage(isLeft ? edges.Min() : edges.Max(), 0).X;
                Put(word, isLeft ? x - Gap - word.Width : x + Gap, top);
            }
        }

        // The outermost of the body and the shoulder buttons.
        private double EdgeAt(double y, bool isLeft) {
            var edges = new[] {
                _body, OutlineOf(isLeft ? PadControl.LeftBumper : PadControl.RightBumper),
                OutlineOf(isLeft ? PadControl.LeftTrigger : PadControl.RightTrigger)
            }.Where(o => o.Box.Top <= y && y <= o.Box.Bottom).Select(o => o.EdgeAt(y, isLeft).X).DefaultIfEmpty(
                isLeft ? _body.Box.Left : _body.Box.Right
            );
            return isLeft ? edges.Min() : edges.Max();
        }

        // Above the controller, in the room between the shoulder buttons.
        private void PutAbove(Word word) {
            var (width, height, isLeft) = (word.Width, word.Element.Height, word.IsLeft);
            // Where the shoulder buttons end at the height of the word.
            var low = _body.TopAt(word.Box.Center.X) - 4 / _scale;
            var shoulders = isLeft
                ? new[] { PadControl.LeftBumper, PadControl.LeftTrigger }
                : [PadControl.RightBumper, PadControl.RightTrigger];
            var ends = new[] { low, low - height / 2 / _scale, low - height / _scale }.SelectMany(y =>
                shoulders.Select(OutlineOf).Where(o => o.Box.Top < y && y < o.Box.Bottom)
                         .Select(o => o.EdgeAt(y, !isLeft).X)
            ).DefaultIfEmpty(isLeft ? _body.Box.Left : _body.Box.Right).ToList();
            var center = pad.X + pad.Width / 2;
            var middle = OnPage(word.Box.Center.X, 0).X - width / 2;
            // The shoulder buttons matter more than the gap in the middle, when there is little room.
            var x = isLeft
                ? Math.Max(OnPage(ends.Max(), 0).X + Gap, Math.Min(middle, center - 2 * Gap - width))
                : Math.Min(OnPage(ends.Min(), 0).X - Gap - width, Math.Max(middle, center + 2 * Gap));
            var edge = Math.Min(_body.TopAt((x - pad.X) / _scale), _body.TopAt((x + width - pad.X) / _scale));
            Put(word, x, OnPage(0, edge).Y - height - 4);
        }

        private void Put(Word word, double x, double y) {
            _places[word.Element.Id] = new Rect(x, y, word.Width, word.Element.Height);
        }

        private ButtonOutline OutlineOf(PadControl button) {
            return ButtonOutline.Of(button, app.Library.Shown);
        }

        private Point OnPage(double x, double y) {
            return new Point(pad.X + x * _scale, pad.Y + (y + PadView.Headroom) * _scale);
        }
    }

    /// <summary>Moves words that would touch apart, evenly around where they belong.</summary>
    internal static double[] Spread(double[] tops, double[] heights) {
        for (var pass = 0; pass < tops.Length * 4; pass++) {
            for (var i = 1; i < tops.Length; i++) {
                var missing = heights[i - 1] + Apart - (tops[i] - tops[i - 1]);
                if (missing <= 0) continue;
                (tops[i - 1], tops[i]) = (tops[i - 1] - missing / 2, tops[i] + missing / 2);
            }
        }

        var up = tops.Length > 0 ? Math.Max(0, Highest - tops[0]) : 0;
        return [.. tops.Select(t => t + up)];
    }

    /// <param name="Box">Around its button, on the sheet of the controller.</param>
    private sealed record Word(Element Element, PadControl Button, Rect Box, double Width) {
        public bool IsLeft => Box.Center.X < ControllerArt.SheetWidth / 2;
    }
}
