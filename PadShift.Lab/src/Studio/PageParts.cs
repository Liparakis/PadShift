using Avalonia;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Studio;

/// <summary>Makes the pieces that PadShift's own pages are taken apart into.</summary>
internal static class PageParts {
    private const string Quiet = "quiet";
    private static readonly Change Lit = new(Opacity: 100);

    /// <summary>
    ///     A page as pieces that the user can change one by one. What has no pieces stays a block, at its place.
    /// </summary>
    public static (IReadOnlyList<Element> Pieces, IReadOnlyDictionary<string, Place> Places) Of(Desk desk) {
        var (pieces, places) = (new List<Element>(), new Dictionary<string, Place>());
        foreach (var piece in desk.Shown.Where(p => p.Block.Kind != BlockKind.Menu)) {
            var parts = piece.Id switch {
                Block.Movement => Movement(), Block.Pointer => Pointer(),
                _ => (piece.Screen as HomeScreen)?.TakeApart()
            };
            if (parts is null) places[piece.Id] = desk.PlaceOf(piece);
            else pieces.AddRange(parts.Select(p => At(p, desk.PlaceOf(piece))));
        }

        return (pieces, places);
    }

    private static Element Text(string id, Rect place, string text, double size, Side side = Side.Left) {
        return new Element(
            id, ElementKind.Text, Math.Round(place.X, 1), Math.Round(place.Y, 1), Math.Round(place.Width, 1),
            Math.Round(place.Height, 1), Text: text, Size: (int) Math.Round(size), Align: side
        );
    }

    /// <summary>The Movement block: what helps the pointer, each with a switch.</summary>
    private static IEnumerable<Element> Movement() {
        yield return Card("movement", new Size(322, 186));
        yield return Text("movement-title", new Rect(20, 14, 180, 30), Texts.Of("movement.movement"), 19) with {
            IsBold = true
        };
        yield return Text(
            "movement-tune", new Rect(180, 16, 122, 26), Texts.Of("movement.make_it_yours"), 14, Side.Right
        ) with { Color = Quiet, Opens = "Movement", Selected = new Change(Paint.Ink) };
        var x = 20.0;
        foreach (
            var (name, action) in new[] {
                ("Magnet", BuiltInActions.Magnet), ("Slowdown", BuiltInActions.Slowdown), (
                    "Jumps", BuiltInActions.Jumps
                )
            }
        ) {
            yield return new Element(
                $"switch-{name}", ElementKind.Box, x, 58, 88, 108, Color: "raised", Line: 2, Round: 16, Action: action,
                While: name, On: new Change(LineColor: Paint.Accent), Selected: new Change(Scale: 105),
                Pressed: new Change(Scale: 96)
            );
            yield return new Element(
                $"icon-{name}", ElementKind.Icon, x + 30, 74, 28, 28, Opacity: 50, Icon: action, While: name, On: Lit
            );
            yield return Text($"name-{name}", new Rect(x + 6, 112, 76, 40), NameOf(action), 13, Side.Middle) with {
                Opacity = 60, While = name, On = Lit
            };
            x += 97;
        }

        static string NameOf(string action) {
            return BuiltInActions.Find(action)!.Name;
        }
    }

    /// <summary>The Pointer block: the curve, and the settings that change the pointer most.</summary>
    private static IEnumerable<Element> Pointer() {
        yield return Card("pointer", new Size(518, 186));
        yield return new Element("curve", ElementKind.Curve, 20, 31, 118, 124);
        var y = 18.0;
        foreach (var (id, label, _) in FeelWidget.Values) {
            var name = id[(id.IndexOf('.') + 1)..].Replace('_', '-');
            yield return Text($"name-{name}", new Rect(152, y, 82, 30), label, 14.5) with { Color = Quiet };
            yield return new Element($"slider-{name}", ElementKind.Slider, 234, y, 264, 30, Round: 10, Setting: id);
            y += 30;
        }
    }

    /// <summary>The same at a place on a page.</summary>
    private static Element At(Element element, Place place) {
        var scale = place.Scale;
        return element with {
            X = Math.Round(place.X + element.X * scale, 1), Y = Math.Round(place.Y + element.Y * scale, 1),
            Width = Math.Max(1, Math.Round(element.Width * scale, 1)),
            Height = Math.Max(1, Math.Round(element.Height * scale, 1)),
            Size = Math.Max(4, (int) Math.Round(element.Size * scale)), Round = (int) Math.Round(element.Round * scale)
        };
    }

    private static Element Card(string id, Size size) {
        return new Element(
            id, ElementKind.Box, 0, 0, size.Width, size.Height, Color: "raised", LineColor: "#14FFFFFF", Line: 1,
            Round: 22, Opacity: 66
        );
    }
}
