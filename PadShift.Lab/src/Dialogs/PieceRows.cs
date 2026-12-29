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
internal sealed class PieceRows {
    private const string Letters = "{}:.,!?%/#+()'";
    private const int Place = 0, Look = 1, Effects = 2, Live = 3, On = 4, Selected = 5, Pressed = 6;

    // The usual one, and the colors by name. See Paint.
    private static readonly string[] Weights = [Texts.Of("design.normal"), Texts.Of("design.bold")];
    private static readonly string[] Icons = [.. BuiltInActions.All.Select(a => a.Id).DistinctBy(ActionIcons.PathOf)];
    private readonly LiveRows _live;
    private readonly SeveralRows _several;
    private readonly StudioDialog _studio;
    private int _tab;

    // While no piece is chosen: the page, or the shared colors.
    private int _designTab;

    public PieceRows(StudioDialog studio) {
        (_studio, _live, _several) = (studio, new LiveRows(studio, this), new SeveralRows(studio));
    }

    /// <summary>The first row of the tab that is open.</summary>
    public string First => Build()[0].Id;

    public string? Note => _studio.Piece is not { } piece
            ? _studio.Pieces.Count > 0 ? null : Texts.Of("design.add_or_choose_a_piece")
        : _tab == Live && piece.Kind == ElementKind.Text ? Texts.Of("design.live_values_stand_in_the_text")
        : _tab == Selected && piece is { CanBePressed: false, Button: null } ? Texts.Of("design.needs_an_action")
        : null;

    public static string NameOf(ElementKind kind) {
        return kind switch {
            ElementKind.Text => Texts.Of("design.text"), ElementKind.Picture => Texts.Of("design.picture"),
            ElementKind.Box => Texts.Of("design.box"), ElementKind.Circle => Texts.Of("design.circle"),
            ElementKind.Icon => Texts.Of("design.icon"), ElementKind.Bar => Texts.Of("design.bar"),
            ElementKind.Slider => Texts.Of("design.slider"), ElementKind.Curve => Texts.Of("design.curve"),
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
        if (_studio.Piece is null) _designTab = Math.Clamp(_designTab + way, 0, 1);
        else _tab = Math.Clamp(_tab + way, Place, Pressed);
    }

    /// <summary>See <see cref="SeveralRows.Group" />.</summary>
    public void Group() {
        _several.Group();
    }

    public bool IsRow(string id) {
        return Build().Any(r => r.Id == id);
    }

    public StackPanel BuildTabs() {
        var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal };
        var hasPiece = _studio.Piece is not null;
        string[] names = !hasPiece ? [Texts.Of("design.page"), Texts.Of("design.colors")] : [
            Texts.Of("design.place"), Texts.Of("design.look"), Texts.Of("design.effects"), Texts.Of("design.live"),
            Texts.Of("design.on"), Texts.Of("design.selected"), Texts.Of("design.pressed")
        ];
        for (var i = 0; i < names.Length; i++) {
            var at = i;
            var isOpen = (hasPiece ? _tab : _designTab) == i;
            var name = new TextBlock { Text = names[i], FontSize = 15 };
            row.Children.Add(
                new ActionButton("tab:" + i, ButtonLook.Quiet, _studio.Window.Skin, name, () => Open(at), names[i]) {
                    LightsUp = true,
                    RestOpacity = isOpen ? 1 : 0.55,
                    Padding = new Avalonia.Thickness(7, 6),
                    FontWeight = isOpen ? FontWeight.SemiBold : FontWeight.Normal
                }
            );
        }

        return row;

        void Open(int tab) {
            if (hasPiece) _tab = tab;
            else _designTab = tab;
            _studio.Window.Draw("tab:" + tab);
        }
    }

    public List<RowScreen.Line> Build() {
        if (_studio.Pieces.Count > 1) return _several.Build(_studio.Pieces);
        if (_studio.Piece is not { } piece) return BuildDesign();
        return _tab switch {
            Place =>
                BuildPlace(piece), Look =>
                    [.. BuildLook(piece)], Effects => [.. BuildEffects(piece)], Live => [.. _live.Build(piece)],
            On => _live.BuildOn(piece),
            Selected => BuildChange(piece.Selected ?? Change.None, c => _studio.Set(p => p with { Selected = c })),
            _ => BuildChange(piece.Pressed ?? Change.None, c => _studio.Set(p => p with { Pressed = c }))
        };
    }

    private List<RowScreen.Line> BuildDesign() {
        if (_designTab == 1) return [.. _studio.ColorLines()];
        var design = _studio.Design;
        // A page has the size of the window, and its name is with the other pages.
        return design.IsPage
            ? [
                _studio.WordRow(
                    "pieces", Texts.Of("design.pieces"), _studio.Drawn.Elements.Count.ToString(), () => { }
                ),
                .. _studio.SheetLines()
            ]
            : [
                _studio.WordRow(
                    "design-name", Texts.Of("design.name"), design.Name, () => Ask(
                        Texts.Of("design.name"), design.Name, UserActions.NameProblem, _studio.Rename, "design-name"
                    )
                ),
                _studio.SlideRow(
                    "design-width", Texts.Of("design.width"), 20, 1280, 10, 320, (int) design.Width,
                    v => _studio.Resize(v, _studio.Design.Height)
                ),
                _studio.SlideRow(
                    "design-height", Texts.Of("design.height"), 20, 720, 10, 180, (int) design.Height,
                    v => _studio.Resize(_studio.Design.Width, v)
                ),
                _studio.WordRow("delete-design", Texts.Of("design.delete"), "", _studio.DeleteDesign)
            ];
    }

    private List<RowScreen.Line> BuildPlace(Element piece) {
        var (width, height) = ((int) _studio.Design.Width, (int) _studio.Design.Height);
        List<RowScreen.Line> rows = [];
        if (_studio.Design.IsPage && piece.Kind is (ElementKind.Box or ElementKind.Picture))
            rows.Add(
                _studio.PickRow(
                    "fills", Texts.Of("design.fills"), [Texts.Of("design.its_place"), Texts.Of("design.the_window")],
                    piece.Fills ? 1 : 0, i => _studio.Fill(i == 1)
                )
            );
        if (_studio.Design.Sheets.Any(s => s.Id == _studio.Sheet && !s.IsPanel))
            rows.Add(
                _studio.PickRow(
                    "sheet", Texts.Of("design.seen_on"), [Texts.Of("design.this_page"), Texts.Of("design.all_pages")],
                    piece.Sheet is null ? 1 : 0, i => _studio.Set(p => p with { Sheet = i == 1 ? null : _studio.Sheet })
                )
            );
        if (piece.Fills) return rows;
        rows.AddRange(
            [
                Slide("x", Texts.Of("design.from_the_left"), -200, width, 1, 0, piece.X, (p, v) => p with { X = v }),
                Slide("y", Texts.Of("design.from_the_top"), -200, height, 1, 0, piece.Y, (p, v) => p with { Y = v }),
                Slide(
                    "width", Texts.Of("design.width"), 1, width + 400, 1, 100, piece.Width,
                    (p, v) => p with { Width = v }
                ),
                Slide(
                    "height", Texts.Of("design.height"), 1, height + 400, 1, 100, piece.Height,
                    (p, v) => p with { Height = v }
                ),
                Slide("turn", Texts.Of("design.turn"), -180, 180, 5, 0, piece.Turn, (p, v) => p with { Turn = v }, "°")
            ]
        );
        return rows;
    }

    private IEnumerable<RowScreen.Line> BuildLook(Element piece) {
        switch (piece.Kind) {
            case ElementKind.Text:
                yield return _studio.WordRow(
                    "text", Texts.Of("design.text"), piece.Text ?? "",
                    () => Ask(
                        Texts.Of("design.text"),
                        piece.Text ?? "",
                        _ => null,
                        t => _studio.Set(p => p with { Text = t }),
                        "text",
                        Element.LongestText
                    )
                );
                yield return Slide(
                    "size", Texts.Of("design.size"), 8, 200, 2, 24, piece.Size, (p, v) => p with { Size = v }
                );
                yield return _studio.WordRow(
                    "font", Texts.Of("design.font"), piece.Font ?? Texts.Of("design.usual"), ChooseFont
                );
                yield return _studio.PickRow(
                    "bold", Texts.Of("design.weight"), Weights, piece.IsBold ? 1 : 0,
                    i => _studio.Set(p => p with { IsBold = i == 1 })
                );
                yield return _studio.PickRow(
                    "align", Texts.Of("design.align"),
                    [Texts.Of("design.left"), Texts.Of("design.middle"), Texts.Of("design.right")], (int) piece.Align,
                    i => _studio.Set(p => p with { Align = (Side) i })
                );
                break;
            case ElementKind.Picture:
                yield return _studio.WordRow(
                    "picture", Texts.Of("design.picture"), Texts.Of("design.choose"), _studio.Pictures.Pick
                );
                break;
            case ElementKind.Icon:
                yield return _studio.WordRow(
                    "icon", Texts.Of("design.icon"), _studio.Window.Actions.NameOf(piece.Icon ?? ""), () =>
                        NextIcon(1), NextIcon
                );
                break;
        }

        // The controller and a picture have colors of their own.
        if (piece.Kind is not (ElementKind.Picture or ElementKind.Controller or ElementKind.Curve)) {
            foreach (
                var row in BuildColor(
                    "color",
                    Texts.Of("settings.color"),
                    piece.Color,
                    c => _studio.Set(p => p with { Color = c ?? Paint.Ink })
                )
            )
                yield return row;
        }

        if (piece.Kind is ElementKind.Box or ElementKind.Circle)
            yield return Slide(
                "line", Texts.Of("design.outline"), 0, 40, 1, 0, piece.Line, (p, v) => p with { Line = v }
            );
        var hasSymbol = piece.Text?.Contains("{symbol}") == true;
        if (piece.Kind == ElementKind.Bar || piece.Line > 0 || hasSymbol) {
            var name = Texts.Of(
                hasSymbol ? "design.symbol_color"
                : piece.Kind == ElementKind.Bar ? "design.behind_it" : "design.outline_color"
            );
            foreach (
                var row in BuildColor(
                    "line-color", name, piece.LineColor, c => _studio.Set(p => p with { LineColor = c ?? Paint.None })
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

    private IEnumerable<RowScreen.Line> BuildEffects(Element piece) {
        var off = Texts.Of("design.off");
        var hasColor = piece.Kind is not (ElementKind.Picture or ElementKind.Controller or ElementKind.Curve
            or ElementKind.Slider);
        if (hasColor) {
            foreach (
                var row in BuildColor(
                    "blend", Texts.Of("design.second_color"), piece.Blend, c =>
                        _studio.Set(p => p with { Blend = c }), off
                )
            )
                yield return row;
            if (piece.Blend is not null)
                yield return Slide(
                    "blend-turn", Texts.Of("design.direction"), 0, 345, 15, 90, piece.BlendTurn,
                    (p, v) => p with { BlendTurn = v }, "°"
                );
        }

        if (piece.Kind is ElementKind.Box or ElementKind.Circle or ElementKind.Bar or ElementKind.Picture) {
            foreach (
                var row in BuildColor(
                    "shadow", Texts.Of("design.shadow"), piece.Shadow, c => _studio.Set(p => p with { Shadow = c }), off
                )
            )
                yield return row;
            if (piece.Shadow is not null) {
                yield return Slide(
                    "shadow-size", Texts.Of("design.softness"), 0, 100, 2, 24, piece.ShadowSize,
                    (p, v) => p with { ShadowSize = v }
                );
                yield return Slide(
                    "shadow-down", Texts.Of("design.down"), -50, 50, 1, 0, piece.ShadowDown,
                    (p, v) => p with { ShadowDown = v }
                );
            }
        }

        yield return _live.StateRow(
            "shown", Texts.Of("design.shown"), Texts.Of("design.always"), piece.Shown, v =>
                _studio.Set(p => p with { Shown = v })
        );
    }

    public List<RowScreen.Line> BuildChange(Change change, Action<Change> use) {
        return [
            .. BuildColor(
                "change-color", Texts.Of("settings.color"), change.Color, c => use(change with { Color = c }),
                Texts.Of("design.usual")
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
                _studio.Piece!.Opacity,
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
                _studio.Piece!.Pace,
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
            return _studio.SlideRow(
                id, name, least, most, step, usual, value ?? usual, v => use(with(v == usual ? null : v)), unit
            ) with { Press = null };
        }
    }

    /// <param name="without">What null is called, when the color can be left out.</param>
    /// <param name="canShare">Whether it can be one of the colors that the whole design shares.</param>
    public IEnumerable<RowScreen.Line> BuildColor(
        string id, string name, string? value, Action<string?> use, string? without = null, bool canShare = true
    ) {
        string?[] names = without is not null ? [null, .. Paint.Names] : [.. Paint.Names];
        if (canShare) names = [.. names, .. Paint.Own];
        var row = Cycle(
            id,
            name,
            names,
            value,
            c => c is null ? without!
                : c[0] == '#' ? c
                : Paint.Own.Contains(c) ? Texts.Of("design.color_number", c[^1])
                : Texts.Of("paint." + c.Replace('-', '_')),
            use
        );
        yield return row with {
            Press = () => Ask(
                Texts.Of("design.color_as_number"), value is ['#', ..] ? value : "#", c =>
                    Paint.IsValid(c) ? null : Texts.Of("design.like_this"),
                use, id
            )
        };
        // Off, so there is nothing to color.
        if (value is null && id is ("blend" or "shadow")) yield break;
        yield return _studio.HueRow(
            id + "-hue", Texts.Of("design.own_color"), Paint.HueOf(value ?? Paint.Ink), hue =>
                use(Paint.OfHue(hue)), AccentColor.Neutral
        );
    }

    // Left and right go through the choices, and pressing goes on to the next.
    public RowScreen.Line Cycle(
        string id, string name, string?[] choices, string? used, Func<string?, string> nameOf, Action<string?> use
    ) {
        return _studio.WordRow(id, name, nameOf(used), () => Next(1), Next);

        void Next(int way) {
            var at = Array.IndexOf(choices, used);
            use(
                way == 0
                    ? choices[0] : choices[(Math.Max(at, at < 0 && way > 0 ? -1
                    : 0) + way + choices.Length) % choices.Length]
            );
        }
    }

    public RowScreen.Line Slide(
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
        return _studio.SlideRow(
            id, name, least, most, step, usual, (int) Math.Round(value), v => _studio.Set(p => with(p, v)), unit
        );
    }

    private void NextIcon(int way) {
        _studio.Set(p => {
                var at = Array.FindIndex(Icons, i => ActionIcons.PathOf(i) == ActionIcons.PathOf(p.Icon ?? ""));
                return p with { Icon = way == 0
                    ? BuiltInActions.Click
                    : Icons[(at + way + Icons.Length) % Icons.Length] };
            }
        );
    }

    private void ChooseFont() {
        var (usual, now) = (Texts.Of("design.usual"), _studio.Piece?.Font);
        List<string> fonts = [
            usual, .. DesignFonts.Beside(_studio.Design), .. FontManager.Current.SystemFonts.Select(f => f.Name).Order()
        ];
        _studio.Window.Open(
            new ChoiceDialog(
                _studio.Window, Texts.Of("design.font"), fonts, now is null ? 0 : fonts.IndexOf(now), i => {
                    _studio.Set(p => p with { Font = i == 0 ? null : fonts[i] });
                    _studio.Return("font");
                }, () => _studio.Return("font")
            )
        );
    }

    public void Ask(
        string title, string start, Func<string, string?> problem, Action<string> use, string row, int longest = 18
    ) {
        _studio.Window.Open(
            new NameDialog(
                _studio.Window, title, start, problem, text => {
                    use(text);
                    _studio.Return(row);
                    return null;
                }, () => _studio.Return(row), longest: longest, more: Letters
            )
        );
    }
}
