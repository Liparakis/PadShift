using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Actions;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Shell;
using PadShift.Lab.Studio;
using Design = PadShift.Lab.Studio.Design;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     Draws a block or an empty page: the design on the left, and everything about the chosen piece on the right.
///     Every
///     change is kept at once, and can be undone.
/// </summary>
/// <remarks>The design is read from the shelf every time, since its file can be changed while it is open.</remarks>
internal sealed class StudioDialog : RowScreen {
    private const double BoardLeft = 40, BoardTop = 100, PanelLeft = 884, PanelWidth = 356;
    private const double Step = 10;
    private static readonly Size BoardRoom = new(802, 451);
    private readonly Design _start;
    private readonly StudioRooms _rooms;
    private readonly PieceRows _rows;
    private readonly SheetRows _sheets;
    private readonly DesignHistory _history = new();
    private DrawingBoard? _board;
    private IReadOnlyList<string> _chosen = [];
    private string _focused = "";

    // While the D-pad moves pieces, as the whole design was before that.
    private Design? _held;
    private bool _mayDelete;

    // How it was reached, kept while it is tried on the front page.
    private IReadOnlyList<Trail.Step> _way = [];

    private StudioDialog(AppWindow app, Design design) : base(app) {
        (_start, _rows, _rooms) = (design, new PieceRows(this), new StudioRooms(app));
        _sheets = new SheetRows(this, _rows);
        Pictures = new StudioPictures(this);
    }

    public override string Title => Design.Name;
    public override bool IsPage => true;
    public override bool IsFixed => true;
    public override string Tab => Pages.Controller;
    public override string FirstFocus => _chosen is [.., var last] ? DrawingBoard.IdOf(last) : "add:Text";
    public override object Identity => (GetType(), _start.Id);
    protected override double ControlWidth => 216;

    public Design Design => App.Studio.Shelf.Find(_start.Id) ?? _start;

    /// <summary>The ID of the page that is open, or null while there is only one.</summary>
    public string? Sheet { get; private set; }

    /// <summary>What is seen: the pieces of the open page, and those on all pages.</summary>
    public Design Drawn => Design.At(Sheet);

    /// <summary>The chosen piece, when it is only one.</summary>
    public Element? Piece => Pieces is [var piece] ? piece : null;

    /// <summary>All chosen pieces, from the back to the front.</summary>
    public IReadOnlyList<Element> Placed => PiecesOf(Fitting.Of(App, Drawn));
    public IReadOnlyList<Element> Pieces => PiecesOf(Drawn);
    private List<Element> PiecesOf(Design from) => [.. from.Elements.Where(e => _chosen.Contains(e.Id))];

    /// <param name="design">Null for a new block, which is on the page at once.</param>
    public static void Open(AppWindow app, Design? design) {
        var shelf = app.Studio.Shelf;
        if (design is null) {
            if (!shelf.HasRoom) {
                app.Toast(Texts.Of("design.there_is_no_room", Design.Most));
                return;
            }

            var name = Texts.Of("design.my_block");
            for (var i = 2; shelf.All.Any(d => d.Name == name); i++) name = $"{Texts.Of("design.my_block")} {i}";
            design = shelf.New(name, 320, 180);
            try {
                shelf.Keep(design);
            } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                app.Toast(e.Message);
                return;
            }

            app.Change(d => d.Renew(design.Id, null));
        }

        app.Studio.Trying = null;
        app.Open(new StudioDialog(app, design));
    }

    /// <summary>Whether something was left to try it, and is what is shown now.</summary>
    public static bool CanResume(AppWindow app) {
        return app.Studio.Trying is { _start: var design } &&
               (design.IsPage ? app.Layout.IsBlank && app.Desk.PageDesign.Id == design.Id
                   : app.Studio.Shelf.Find(design.Id) is not null);
    }

    /// <summary>Goes on drawing after trying it, with everything as it was.</summary>
    public static bool Resume(AppWindow app) {
        if (!CanResume(app)) return false;
        var studio = app.Studio.Trying!;
        app.Studio.Trying = null;
        app.Open(studio, studio._way);
        return true;
    }

    private void Try() {
        _way = App.Way;
        App.CloseDialog(toFront: true);
        App.Studio.Trying = this;
        App.Studio.Motions.Forget();
        if (_start.IsPage) App.Studio.Way.Start(Design, Sheet);
        App.Draw(App.Desk.Home.FirstFocus);
    }

    /// <summary>Opens one of the pages to draw on.</summary>
    /// <param name="sheet">Null for the first one.</param>
    public void Show(string? sheet) {
        (Sheet, _chosen, _held) = (sheet, [], null);
        App.Draw(sheet is null ? FirstFocus : "sheet:" + sheet);
    }

    /// <summary>The front page shows the changes once this is left.</summary>
    public override void Closed() {
        App.Change(d => {
                if (!_start.IsPage && App.Studio.Shelf.Find(_start.Id) is not null) d.Renew(_start.Id, _start.Size);
                else d.Use(d.Layout);
            }
        );
        App.Studio.Way.Start(Design, null);
    }

    public override void Back() {
        if (_rooms.Close()) return;
        if (_held is not null) {
            var before = _held;
            _held = null;
            Keep(before);
            App.Draw();
        } else if (_chosen.Count > 0 && DrawingBoard.PieceOf(_focused) is null) App.Draw(FirstFocus);
        else if (_chosen.Count > 0) Choose([]);
        else App.Back();
    }

    public override void Focused(string id) {
        _focused = id;
        if (id != "delete-design") _mayDelete = false;
        if (id != "sheet-delete") _sheets.Forget();
    }

    public override void Live(in PadState reading) {
        _board?.Live(reading);
    }

    public override bool Handle(AppCommand command, string focus) {
        if (command == AppCommand.Undo) {
            Undo();
            return true;
        }

        if (_held is not null) return MoveHeld(command);
        if (command == AppCommand.New) {
            if (_chosen.Count > 0) DeletePieces();
            return true;
        }

        if (command == AppCommand.Reset && DrawingBoard.PieceOf(focus) is { } other) {
            var group = Arranging.GroupOf(Drawn, other);
            _chosen = _chosen.Contains(other) ? [.. _chosen.Except(group)] : [.. _chosen, .. group];
            App.Draw(focus);
            return true;
        }

        if (command is AppCommand.PreviousWidget or AppCommand.NextWidget) {
            _rows.Turn(command == AppCommand.NextWidget ? 1 : -1);
            App.Draw(_rows.First);
            return true;
        }

        if (_rows.IsRow(focus)) return base.Handle(command, focus);
        // From a piece straight to what can be set about it, wherever the piece is.
        if (command != AppCommand.Right ||
            DrawingBoard.PieceOf(focus) is not { } piece || !_chosen.Contains(piece)) return false;
        App.Draw(_rows.First);
        return true;
    }

    public override Control Build() {
        // Its file can lose a page or a piece while that is open.
        if (Design.Sheets.All(s => s.Id != Sheet)) Sheet = Design.PageOf(null);
        _chosen = [.. _chosen.Where(id => Drawn.Elements.Any(e => e.Id == id))];
        List<Hint> hints = [
            new(PadControl.A, Texts.Of(_held is null ? "design.choose_or_move" : "design.put_down"))
        ];
        if (_chosen.Count > 0 && _held is null) hints.AddRange(
            [
                new Hint(PadControl.X, Texts.Of("design.select_more")),
                new Hint(PadControl.Y, Texts.Of("page_menu.delete"), DeletePieces)
            ]
        );
        hints.Add(new Hint(PadControl.B, Texts.Of("stage.back"), Back));
        var page = Pages.BuildFixed(App, Tab, hints);
        _board = new DrawingBoard(App, Drawn, _chosen, _held is not null, BoardRoom, Choose, Press, Put);
        Pages.Place(
            page, new Panel {
                Width = BoardRoom.Width, Height = BoardRoom.Height,
                Children = {
                    _rooms.IsOpen ? _rooms.Build(Drawn, BoardRoom) : new Border {
                        Child = _board, HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            }, BoardLeft, BoardTop
        );
        if (Design.IsPage) Pages.Place(page, _sheets.BuildBar(), BoardLeft - 10, BoardTop - 40);
        Pages.Place(page, BuildTools(), BoardLeft - 10, BoardTop + BoardRoom.Height + 14);
        var side = Column(12, Heading(
                Piece is { } one ? PieceRows.NameOf(one)
                : _chosen.Count > 0 ? Texts.Of("design.several", _chosen.Count) : Title, 26
            )
        );
        if (_chosen.Count < 2) side.Children.Add(_rows.BuildTabs());
        side.Children.Add(BuildRows());
        if (_rows.Note is { } note) side.Children.Add(Text(note, 14, Theme.Quiet));
        side.Width = PanelWidth;
        Pages.Place(page, side, PanelLeft, BoardTop - 8);
        return page;
    }

    protected override List<Line> Rows() {
        return _rows.Build();
    }

    private StackPanel BuildTools() {
        var add = Row(2, Text(Texts.Of("design.add"), 16, Theme.Quiet));
        add.Children[0].Margin = new Thickness(10, 0, 8, 0);
        foreach (var kind in Enum.GetValues<ElementKind>())
            add.Children.Add(Tool("add:" + kind, PieceRows.NameOf(kind), () => Add(kind)));
        var more = Row(2, Tool("undo", Texts.Of("common.undo"), Undo, _history.CanUndo),
            Tool("redo", Texts.Of("design.redo"), Redo, _history.CanRedo)
        );
        if (_chosen.Count > 0) more.Children.Add(Tool("copy", Texts.Of("design.copy"), Copy));
        if (!App.Studio.Clipboard.IsEmpty) more.Children.Add(Tool("paste", Texts.Of("design.paste"), Paste));
        if (_chosen.Count > 0) {
            more.Children.Add(Tool("double", Texts.Of("design.double"), Double));
            more.Children.Add(Tool("back", Texts.Of("design.to_the_back"), () => Reorder(-1)));
            more.Children.Add(Tool("front", Texts.Of("design.to_the_front"), () => Reorder(1)));
        }

        if (_chosen.Count == 0) more.Children.Add(Tool("folder", Texts.Of("design.open_its_folder"), OpenFolder));
        if (Design.IsPage) more.Children.Add(Tool("rooms", _rooms.Name, _rooms.Next));
        more.Children.Add(Tool("try", Texts.Of("design.try_it"), Try, Design.Elements.Count > 0));
        return Column(8, add, more);
    }

    private ActionButton Tool(string id, string name, Action press, bool isOn = true) {
        return new ActionButton(id, ButtonLook.Quiet, Theme, Text(name, 16), press, name)
            { LightsUp = true, RestOpacity = 0.85, IsEnabled = isOn };
    }

    /// <summary>What can be set about the open page.</summary>
    public IEnumerable<Line> SheetLines() => _sheets.Build();

    public IEnumerable<Line> ColorLines() => _sheets.BuildColors();

    // ---- For the rows ----

    public Line PickRow(string id, string name, string[] choices, int used, Action<int> use) =>
        Pick(id, name, choices, used, use);

    public Line HueRow(string id, string name, int hue, Action<int> use, int usual) => Hue(id, name, hue, use, usual);

    public Line SlideRow(
        string id, string name, int least, int most, int step, int usual, int value, Action<int> use, string unit = ""
    ) =>
        Slide(Range(id, least, most, step, usual, unit), name, Math.Clamp(value, least, most), use);

    /// <summary>A row that shows what is chosen in words, and opens something to choose from.</summary>
    public Line WordRow(string id, string name, string value, Action press, Action<int>? step = null) {
        var shown = Text(value, 17, Theme.Quiet);
        (shown.MaxWidth, shown.TextWrapping, shown.TextTrimming) =
            (ControlWidth, Avalonia.Media.TextWrapping.NoWrap, Avalonia.Media.TextTrimming.CharacterEllipsis);
        return new Line(id, name, shown, step ?? (_ => { }), press, $"{name}: {value}");
    }

    public AppWindow Window => App;
    public StudioPictures Pictures { get; }
    public string Focus => _focused;

    /// <summary>Comes back here from a smaller menu.</summary>
    /// <param name="focus">What to select, or null for the piece.</param>
    public void Return(string? focus = null) {
        App.Open(this);
        if (focus is not null) App.Draw(focus);
    }

    /// <summary>Puts changed pieces in the place of those with their IDs.</summary>
    public void Put(IReadOnlyList<Element> pieces) {
        Change(Design.With(pieces));
    }

    public override bool KeyPressed(Key key, KeyModifiers modifiers) {
        if (_held is not null) return false;
        Action? use = (key, modifiers) switch {
            (Key.C, KeyModifiers.Control) => Copy, (Key.V, KeyModifiers.Control) => Paste,
            (Key.D, KeyModifiers.Control) => Double, (Key.Y, KeyModifiers.Control) => Redo,
            (Key.Z, KeyModifiers.Control | KeyModifiers.Shift) => Redo,
            (Key.G, KeyModifiers.Control) when _chosen.Count > 1 => _rows.Group,
            (Key.A, KeyModifiers.Control) => () => Choose([.. Drawn.Elements.Select(e => e.Id)]),
            (Key.Delete, KeyModifiers.None) when _chosen.Count > 0 => DeletePieces, _ => null
        };
        use?.Invoke();
        return use is not null;
    }

    /// <summary>Lets the chosen piece fill the window behind everything else, or have a place again.</summary>
    public void Fill(bool isWhole) {
        if (Piece is not { } piece || piece.Fills == isWhole) return;
        var design = Design.With(
            [isWhole
                ? piece with { Fills = true, Round = 0 }
                : piece with { Fills = false, X = 440, Y = 260, Width = 400, Height = 200 }]
        );
        var changed = design.Elements.First(e => e.Id == piece.Id);
        Change(isWhole ? design with { Elements = [changed, .. design.Elements.Where(e => e != changed)] } : design);
    }

    /// <summary>Changes the chosen piece.</summary>
    public void Set(Func<Element, Element> change) {
        if (Piece is { } piece) Put([change(piece)]);
    }

    public void Rename(string name) {
        Change(Design with { Name = name });
    }

    public void Resize(double width, double height) {
        Change(Design with { Width = width, Height = height });
    }

    public void DeleteDesign() {
        if (!_mayDelete) {
            _mayDelete = true;
            App.Toast(Texts.Of("design.press_again_to_delete"));
            return;
        }

        try {
            App.Studio.Shelf.Remove(Design);
            App.Change(d => d.Forget(_start.Id));
            App.Back();
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            App.Toast(e.Message);
        }
    }

    // ---- Changing ----

    public void Change(Design design) {
        var before = Design;
        if (!Keep(design)) return;
        _history.Remember(before);
        App.Draw();
    }

    private bool Keep(Design design) {
        if (!design.IsValid()) return false;
        try {
            App.Studio.Shelf.Keep(design);
            return true;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            App.Toast(e.Message);
            return false;
        }
    }

    private void Undo() {
        if (_held is not null) {
            Back();
            return;
        }

        if (_history.Undo(Design) is not { } before) return;
        Keep(before);
        App.Draw();
    }

    private void Redo() {
        if (_history.Redo(Design) is not { } next) return;
        Keep(next);
        App.Draw();
    }

    private void Choose(IReadOnlyList<string> ids) {
        (_chosen, _held) = (ids, null);
        App.Draw(FirstFocus);
    }

    // The first press chooses a piece with its group, and the next takes hold of all that is chosen.
    private void Press(string id) {
        if (_held is { } before) {
            _held = null;
            if (before != Design) _history.Remember(before);
        } else if (_chosen.Contains(id)) _held = Design;
        else _chosen = Arranging.GroupOf(Drawn, id);
        App.Draw(DrawingBoard.IdOf(id));
    }

    private bool MoveHeld(AppCommand command) {
        if (Placed is not { Count: > 0 } pieces || command is AppCommand.Accept or AppCommand.Back) return false;
        var middle = Arranging.BoxOf(pieces).Center;
        var moved = command switch {
            AppCommand.Up => Arranging.Move(pieces, 0, -Step), AppCommand.Down => Arranging.Move(pieces, 0, Step),
            AppCommand.Left => Arranging.Move(pieces, -Step, 0), AppCommand.Right => Arranging.Move(pieces, Step, 0),
            AppCommand.NextWidget => Grown(1.05), AppCommand.PreviousWidget => Grown(1 / 1.05), _ => pieces
        };
        if (moved != pieces && Keep(Design.With(moved))) App.Draw();
        return true;

        // The letters of a single text keep their size, so its box can be made to fit them.
        IReadOnlyList<Element> Grown(double by) {
            var grown = Arranging.Scale(pieces, middle, by);
            return pieces.Count > 1 ? grown : [grown[0] with { Size = pieces[0].Size, Round = pieces[0].Round }];
        }
    }

    private void Add(ElementKind kind) {
        if (!HasRoom(1)) return;
        var piece = NewElements.Of(kind, Drawn) with { Id = Design.FreeId(kind), Sheet = Sheet };
        _chosen = [piece.Id];
        _rows.Start();
        Change(Design with { Elements = [.. Design.Elements, piece] });
        App.Draw(DrawingBoard.IdOf(piece.Id));
        if (kind == ElementKind.Picture) Pictures.Pick();
    }

    private void Copy() {
        if (_chosen.Count == 0) return;
        App.Studio.Clipboard.Copy(Design, Pieces);
        App.Draw();
    }

    private void Paste() {
        try {
            AddAll(App.Studio.Clipboard.PasteInto(Design));
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            App.Toast(e.Message);
        }
    }

    private void Double() {
        AddAll([.. Arranging.Copies(Design, Pieces, 2 * Step).Select(p => p with { IsUsed = false })]);
    }

    private void AddAll(IReadOnlyList<Element> pieces) {
        if (pieces.Count == 0 || !HasRoom(pieces.Count)) return;
        pieces = [.. pieces.Select(p => p with { Sheet = Sheet })];
        _chosen = [.. pieces.Select(p => p.Id)];
        Change(Design with { Elements = [.. Design.Elements, .. pieces] });
        App.Draw(FirstFocus);
    }

    // A piece on all pages counts for each, so there is a little less room than it seems.
    private bool HasRoom(int more) {
        var isFull = Design.Elements.Count + more > Design.MostElements ||
                     Drawn.Elements.Count + more > Design.MostShown;
        if (isFull) App.Toast(Texts.Of("design.there_is_room_for", Design.MostShown));
        return !isFull;
    }

    private void DeletePieces() {
        var gone = _chosen;
        _chosen = [];
        Change(Design with { Elements = [.. Design.Elements.Where(e => !gone.Contains(e.Id))] });
        App.Draw(FirstFocus);
    }

    private void Reorder(int way) {
        Change(Design.InOrder(Arranging.Reorder(Drawn, _chosen, way).Elements));
    }

    private void OpenFolder() {
        try {
            // An empty page has no folder before something is on it.
            if (App.Studio.Shelf.Find(_start.Id) is null) App.Studio.Shelf.Keep(Design);
            using var folder = Process.Start(new ProcessStartInfo(Design.Folder) { UseShellExecute = true });
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception) {
            App.Toast(e.Message);
        }
    }
}
