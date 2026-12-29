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

    /// <summary>The same number of pieces in the same order.</summary>
    public static Design Of(AppWindow app, Design design) {
        if (!design.Elements.Any(e => e.Fits)) return design;
        var type = app.Library.Shown;
        design = design with {
            Elements = [
                .. design.Elements.Select(e => e is { Fits: true, Kind: ElementKind.Controller } ? Raised(e, type) : e)
            ]
        };
        var places = design.UsedPad is { } pad ? new Words(app, design, pad).Places() : [];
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

    /// <summary>Finds the places of the words around one controller.</summary>
    private sealed class Words(AppWindow app, Design design, Element pad) {
        private readonly ControllerArt _art = ControllerArt.Of(app.Library.Shown);
        private readonly ButtonOutline _body = ButtonOutline.OfBody(app.Library.Shown);
        private readonly Dictionary<string, Rect> _places = [];
        private readonly double _scale = pad.Width / ControllerArt.SheetWidth;

        // What is about the selected button stands below the controller.
        private readonly double _bottom = design.Elements.Where(e => e.Button == LiveValue.Chosen).Select(e => e.Y)
                                                .Append(design.Height).Min();

        private bool IsLarge => pad.Width >= Large;

        public Dictionary<string, Rect> Places() {
            List<Word> sides = [];
            foreach (var element in design.Elements) {
                if (element is not { Fits: true, Kind: ElementKind.Text, Text: { } text } ||
                    LiveValue.ButtonOf(element.Button) is not { } button || PadControls.IsTouchpadHalf(button) ||
                    DesignView.Fill(app, new LiveText(text), button, false, out var isEmpty) is var filled &&
                    isEmpty) continue;
                var view = new ElementView(
                    app, element with { Width = design.Width }, design, app.Skin, 1, null
                ) { SymbolOf = button, Text = filled };
                var word = new Word(
                    element, button, _art.BoxOf(button), Math.Ceiling(view.WidthOfText()) + Padding
                );
                if (button is PadControl.LeftStick or PadControl.RightStick) {
                    var x = word.Box.Center.X;
                    var at = OnPage(x, _body.BottomAt(x));
                    if (word.Box.Center.Y >= LowStick && at.Y + element.Height <= _bottom)
                        Put(word, at.X - word.Width / 2, at.Y + 6);
                    else sides.Add(word);
                } else if (IsLarge && button is (PadControl.View or PadControl.Menu)) PutAbove(word);
                else sides.Add(word);
            }

            PutBeside(sides, true);
            PutBeside(sides, false);
            return _places;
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
                var y = (top + word.Element.Height / 2 - pad.Y) / _scale - PadView.Headroom;
                var x = OnPage(EdgeAt(y, isLeft), 0).X;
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
