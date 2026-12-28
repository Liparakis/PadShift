using Avalonia.Controls;
using Avalonia.Media;
using PadShift.Core.Actions;
using PadShift.Lab.Actions;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Dialogs;

/// <summary>What can be set about a piece of a design, on a few tabs, or about the design while no piece is
/// chosen.</summary>
internal sealed class PieceRows(StudioDialog studio) {
    private const string Letters = "{}:.,!?%/#+()'";
    private const int Place = 0, Look = 1, Live = 2, Selected = 3, Pressed = 4;

    // The usual one, and the colors by name. See Paint.
    private static readonly string[] Weights = [Texts.Of("design.normal"), Texts.Of("design.bold")];
    private static readonly string[] Icons = [.. BuiltInActions.All.Select(a => a.Id).DistinctBy(ActionIcons.PathOf)];
    private int _tab;

    /// <summary>The first row of the tab that is open.</summary>
    public string First => Build()[0].Id;

    public string? Note => studio.Piece is not { } piece ? Texts.Of("design.add_or_choose_a_piece")
        : _tab == Live && piece.Kind == ElementKind.Text ? Texts.Of("design.live_values_stand_in_the_text")
        : _tab == Selected && piece.Action is null ? Texts.Of("design.needs_an_action")
        : null;

    public static string NameOf(ElementKind kind) {
        return kind switch {
            ElementKind.Text => Texts.Of("design.text"), ElementKind.Picture => Texts.Of("design.picture"),
            ElementKind.Box => Texts.Of("design.box"), ElementKind.Circle => Texts.Of("design.circle"),
            ElementKind.Icon => Texts.Of("design.icon"), ElementKind.Bar => Texts.Of("design.bar"),
            _ => Texts.Of("controller.controller")
        };
    }

    public static string NameOf(Element piece) {
        return $"{NameOf(piece.Kind)} {piece.Id[(piece.Id.LastIndexOf('-') + 1)..]}";
    }

    /// <summary>Back to the tab that a new piece starts with.</summary>
    public void Start() {
        _tab = Look;
    }

    public void Turn(int way) {
        _tab = Math.Clamp(_tab + way, Place, Pressed);
    }

    public bool IsRow(string id) {
        return Build().Any(r => r.Id == id);
    }

    public StackPanel BuildTabs() {
        var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal };
        string[] names = [
            Texts.Of("design.place"), Texts.Of("design.look"), Texts.Of("design.live"), Texts.Of("design.selected"),
            Texts.Of("design.pressed")
        ];
        for (var i = 0; i < names.Length; i++) {
            var at = i;
            var isOpen = _tab == i;
            var name = new TextBlock { Text = names[i], FontSize = 15 };
            row.Children.Add(
                new ActionButton("tab:" + i, ButtonLook.Quiet, studio.Window.Skin, name, () => Open(at), names[i]) {
                    LightsUp = true,
                    RestOpacity = isOpen ? 1 : 0.55,
                    Padding = new Avalonia.Thickness(8, 6),
                    FontWeight = isOpen ? FontWeight.SemiBold : FontWeight.Normal
                }
            );
        }

        return row;

        void Open(int tab) {
            _tab = tab;
            studio.Window.Draw("tab:" + tab);
        }
    }

    public List<RowScreen.Line> Build() {
        if (studio.Piece is not { } piece) return BuildDesign();
        return _tab switch {
            Place => BuildPlace(piece), Look => [.. BuildLook(piece)], Live => [.. BuildLive(piece)],
            Selected => BuildChange(piece.Selected ?? Change.None, c => studio.Set(p => p with { Selected = c })),
            _ => BuildChange(piece.Pressed ?? Change.None, c => studio.Set(p => p with { Pressed = c }))
        };
    }

    private List<RowScreen.Line> BuildDesign() {
        var design = studio.Design;
        // A page has the size of the window, and its name is with the other pages.
        return design.IsPage
            ? [studio.WordRow("pieces", Texts.Of("design.pieces"), design.Elements.Count.ToString(), () => { })]
            : [
                studio.WordRow(
                    "design-name", Texts.Of("design.name"), design.Name, () => Ask(
                        Texts.Of("design.name"), design.Name, UserActions.NameProblem, studio.Rename, "design-name"
                    )
                ),
                studio.SlideRow(
                    "design-width", Texts.Of("design.width"), 20, 1280, 10, 320, (int) design.Width,
                    v => studio.Resize(v, studio.Design.Height)
                ),
                studio.SlideRow(
                    "design-height", Texts.Of("design.height"), 20, 720, 10, 180, (int) design.Height,
                    v => studio.Resize(studio.Design.Width, v)
                ),
                studio.WordRow("delete-design", Texts.Of("design.delete"), "", studio.DeleteDesign)
            ];
    }

    private List<RowScreen.Line> BuildPlace(Element piece) {
        var (width, height) = ((int) studio.Design.Width, (int) studio.Design.Height);
        return [
            Slide("x", Texts.Of("design.from_the_left"), -200, width, 1, 0, piece.X, (p, v) => p with { X = v }),
            Slide("y", Texts.Of("design.from_the_top"), -200, height, 1, 0, piece.Y, (p, v) => p with { Y = v }),
            Slide(
                "width", Texts.Of("design.width"), 1, width + 400, 1, 100, piece.Width, (p, v) => p with { Width = v }
            ),
            Slide(
                "height",
                Texts.Of("design.height"),
                1,
                height + 400,
                1,
                100,
                piece.Height,
                (p, v) => p with { Height = v }
            ),
            Slide("turn", Texts.Of("design.turn"), -180, 180, 5, 0, piece.Turn, (p, v) => p with { Turn = v }, "°")
        ];
    }

    private IEnumerable<RowScreen.Line> BuildLook(Element piece) {
        switch (piece.Kind) {
            case ElementKind.Text:
                yield return studio.WordRow(
                    "text", Texts.Of("design.text"), piece.Text ?? "",
                    () => Ask(
                        Texts.Of("design.text"),
                        piece.Text ?? "",
                        _ => null,
                        t => studio.Set(p => p with { Text = t }),
                        "text",
                        Element.LongestText
                    )
                );
                yield return Slide(
                    "size", Texts.Of("design.size"), 8, 200, 2, 24, piece.Size, (p, v) => p with { Size = v }
                );
                yield return studio.WordRow(
                    "font", Texts.Of("design.font"), piece.Font ?? Texts.Of("design.usual"), ChooseFont
                );
                yield return studio.PickRow(
                    "bold", Texts.Of("design.weight"), Weights, piece.IsBold ? 1 : 0,
                    i => studio.Set(p => p with { IsBold = i == 1 })
                );
                yield return studio.PickRow(
                    "align", Texts.Of("design.align"),
                    [Texts.Of("design.left"), Texts.Of("design.middle"), Texts.Of("design.right")], (int) piece.Align,
                    i => studio.Set(p => p with { Align = (Side) i })
                );
                break;
            case ElementKind.Picture:
                yield return studio.WordRow(
                    "picture", Texts.Of("design.picture"), Texts.Of("design.choose"), studio.PickPicture
                );
                break;
            case ElementKind.Icon:
                yield return studio.WordRow(
                    "icon", Texts.Of("design.icon"), studio.Window.Actions.NameOf(piece.Icon ?? ""), () =>
                        NextIcon(1), NextIcon
                );
                break;
        }

        // The controller and a picture have colors of their own.
        if (piece.Kind is not (ElementKind.Picture or ElementKind.Controller)) {
            foreach (
                var row in BuildColor(
                    "color",
                    Texts.Of("settings.color"),
                    piece.Color,
                    c => studio.Set(p => p with { Color = c ?? Paint.Ink })
                )
            )
                yield return row;
        }

        if (piece.Kind is ElementKind.Box or ElementKind.Circle)
            yield return Slide(
                "line", Texts.Of("design.outline"), 0, 40, 1, 0, piece.Line, (p, v) => p with { Line = v }
            );
        if (piece.Kind == ElementKind.Bar || piece.Line > 0) {
            var name = Texts.Of(piece.Kind == ElementKind.Bar ? "design.behind_it" : "design.outline_color");
            foreach (
                var row in BuildColor(
                    "line-color", name, piece.LineColor, c => studio.Set(p => p with { LineColor = c ?? Paint.None })
                )
            )
                yield return row;
        }

        if (piece.Kind is ElementKind.Box or ElementKind.Bar or ElementKind.Picture)
            yield return Slide(
                "round", Texts.Of("skin.round_corners"), 0, 200, 2, 0, piece.Round, (p, v) => p with { Round = v }
            );
        yield return Slide(
            "opacity", Texts.Of("design.opacity"), 0, 100, 5, 100, piece.Opacity, (p, v) => p with { Opacity = v }, "%"
        );
    }

    private IEnumerable<RowScreen.Line> BuildLive(Element piece) {
        yield return studio.WordRow(
            "action", Texts.Of("design.does"), piece.Action is { } id
                ? studio.Window.Actions.NameOf(id)
                : Texts.Of("binding_board.nothing"),
            () => studio.Window.Open(
                new PieceActionDialog(
                    studio.Window, piece, chosen =>
                        studio.Set(p => p with { Action = chosen }), () => studio.Return("action")
                )
            ), way => {
                if (way == 0) studio.Set(p => p with { Action = null });
            }
        );
        if (piece.Kind == ElementKind.Text)
            yield return studio.WordRow(
                "insert", Texts.Of("design.put_in"), Texts.Of("design.time_battery_and_more"), InsertValue
            );
        if (piece.Kind == ElementKind.Bar)
            yield return Cycle(
                "value", Texts.Of("design.shows"), [.. LiveValue.Names], piece.Value ?? LiveValue.Names[0], NameOfValue,
                v => studio.Set(p => p with { Value = v })
            );
        yield return Cycle(
            "pressed-by", Texts.Of("design.pressed_by"), [null, .. LiveValue.Buttons.Select(b =>
                b.ToString())], piece.PressedBy,
            name =>
                LiveValue.ButtonOf(name) is { } button
                    ? ButtonNames.Of(button, studio.Window.Library.Shown)
                    : Texts.Of("design.click_only"),
            v => studio.Set(p => p with { PressedBy = v })
        );
        yield return Cycle(
            "follows", Texts.Of("design.moves_with"), [null, "LeftStick", "RightStick"], piece.Follows,
            name => name is null ? Texts.Of("binding_board.nothing") : Texts.Of(
                name == "LeftStick" ? "design.left_stick" : "design.right_stick"
            ),
            v => studio.Set(p => p with { Follows = v, Reach = p.Reach == 0 ? 20 : p.Reach })
        );
        if (piece.Follows is not null)
            yield return Slide(
                "reach", Texts.Of("design.how_far"), -200, 200, 5, 20, piece.Reach, (p, v) => p with { Reach = v }
            );
    }

    private List<RowScreen.Line> BuildChange(Change change, Action<Change> use) {
        return [
            .. BuildColor(
                "change-color", Texts.Of("settings.color"), change.Color, c => use(change with { Color = c }), true
            ),
            Part(
                "change-scale",
                Texts.Of("design.size"),
                50,
                200,
                5,
                100,
                change.Scale,
                v => change with { Scale = v },
                "%"
            ),
            Part(
                "change-opacity",
                Texts.Of("design.opacity"),
                0,
                100,
                5,
                studio.Piece!.Opacity,
                change.Opacity,
                v => change with { Opacity = v },
                "%"
            ),
            Part(
                "change-turn", Texts.Of("design.turn"), -180, 180, 5, 0, change.Turn, v => change with { Turn = v }, "°"
            ),
            Part(
                "change-right",
                Texts.Of("design.to_the_right"),
                -200,
                200,
                2,
                0,
                change.Right,
                v => change with { Right = v }
            ),
            Part("change-down", Texts.Of("design.down"), -200, 200, 2, 0, change.Down, v => change with { Down = v }),
            Slide(
                "pace",
                Texts.Of("design.how_fast"),
                0,
                1000,
                20,
                120,
                studio.Piece!.Pace,
                (p, v) => p with { Pace = v },
                "ms"
            )
        ];

        // Set to the usual value, it does not change anything, and follows the piece again.
        RowScreen.Line Part(
            string id,
            string name,
            int least,
            int most,
            int step,
            int usual,
            int? value,
            Func<int?,
            Change> with,
            string unit = ""
        ) {
            return studio.SlideRow(
                id, name, least, most, step, usual, value ?? usual, v => use(with(v == usual ? null : v)), unit
            ) with { Press = null };
        }
    }

    /// <param name="value">Null for the usual one of the piece.</param>
    private IEnumerable<RowScreen.Line> BuildColor(
        string id, string name, string? value, Action<string?> use, bool canBeUsual = false
    ) {
        string?[] names = canBeUsual ? [null, .. Paint.Names] : [.. Paint.Names];
        var row = Cycle(
            id,
            name,
            names,
            value,
            c => c is null ? Texts.Of("design.usual") : c[0] == '#' ? c : Texts.Of("paint." + c.Replace('-', '_')),
            use
        );
        yield return row with {
            Press = () => Ask(
                Texts.Of("design.color_as_number"), value is ['#', ..] ? value : "#", c =>
                    Paint.IsValid(c) ? null : Texts.Of("design.like_this"),
                use, id
            )
        };
        yield return studio.HueRow(
            id + "-hue", Texts.Of("design.own_color"), Paint.HueOf(value ?? Paint.Ink), hue =>
                use(Paint.OfHue(hue)), AccentColor.Neutral
        );
    }

    // Left and right go through the choices, and pressing goes on to the next.
    private RowScreen.Line Cycle(
        string id, string name, string?[] choices, string? used, Func<string?, string> nameOf, Action<string?> use
    ) {
        return studio.WordRow(id, name, nameOf(used), () => Next(1), Next);

        void Next(int way) {
            var at = Array.IndexOf(choices, used);
            use(
                way == 0
                    ? choices[0] : choices[(Math.Max(at, at < 0 && way > 0 ? -1
                    : 0) + way + choices.Length) % choices.Length]
            );
        }
    }

    private RowScreen.Line Slide(
        string id,
        string name,
        int least,
        int most,
        int step,
        int usual,
        double value,
        Func<Element,
        int,
        Element> with,
        string unit = ""
    ) {
        return studio.SlideRow(
            id, name, least, most, step, usual, (int) Math.Round(value), v => studio.Set(p => with(p, v)), unit
        );
    }

    private void NextIcon(int way) {
        studio.Set(p => {
                var at = Array.FindIndex(Icons, i => ActionIcons.PathOf(i) == ActionIcons.PathOf(p.Icon ?? ""));
                return p with { Icon = way == 0
                    ? BuiltInActions.Click
                    : Icons[(at + way + Icons.Length) % Icons.Length] };
            }
        );
    }

    private void ChooseFont() {
        var (usual, now) = (Texts.Of("design.usual"), studio.Piece?.Font);
        List<string> fonts = [
            usual, .. DesignFonts.Beside(studio.Design), .. FontManager.Current.SystemFonts.Select(f => f.Name).Order()
        ];
        studio.Window.Open(
            new ChoiceDialog(
                studio.Window, Texts.Of("design.font"), fonts, now is null ? 0 : fonts.IndexOf(now), i => {
                    studio.Set(p => p with { Font = i == 0 ? null : fonts[i] });
                    studio.Return("font");
                }, () => studio.Return("font")
            )
        );
    }

    private void InsertValue() {
        var scripts = studio.Window.Actions.All.Where(a => a.IsScript).ToList();
        List<string> names = [
            .. LiveText.Names.Select(n => Texts.Of("live." + n)), .. scripts.Select(
                s => Texts.Of("design.output_of", s.Name)
            )
        ];
        studio.Window.Open(
            new ChoiceDialog(
                studio.Window, Texts.Of("design.put_in"), names, -1, i => {
                    var name = i < LiveText.Names.Count
                        ? LiveText.Names[i]
                        : LiveText.Script + scripts[i - LiveText.Names.Count].Id;
                    studio.Set(p => p with { Text = $"{p.Text}{{{name}}}" });
                    studio.Return("insert");
                }, () => studio.Return("insert")
            )
        );
    }

    private static string NameOfValue(string? name) {
        return name switch {
            "Battery" => Texts.Of("live.battery"), "LeftTrigger" => Texts.Of("design.left_trigger"),
            "RightTrigger" => Texts.Of("design.right_trigger"), "LeftStickX" => Texts.Of("design.left_stick_sideways"),
            "LeftStickY" => Texts.Of("design.left_stick_up"), "RightStickX" => Texts.Of("design.right_stick_sideways"),
            _ => Texts.Of("design.right_stick_up")
        };
    }

    private void Ask(
        string title, string start, Func<string, string?> problem, Action<string> use, string row, int longest = 18
    ) {
        studio.Window.Open(
            new NameDialog(
                studio.Window, title, start, problem, text => {
                    use(text);
                    studio.Return(row);
                    return null;
                }, () => studio.Return(row), longest: longest, more: Letters
            )
        );
    }
}
