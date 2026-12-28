using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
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
    private const int MostUndo = 100;
    private const double BoardLeft = 40, BoardTop = 92, PanelLeft = 884, PanelWidth = 356;
    private const double Step = 10;
    private static readonly Size BoardRoom = new(816, 462);
    private readonly Design _start;
    private readonly PieceRows _rows;
    private readonly Stack<Design> _undo = [];
    private DrawingBoard? _board;
    private string? _chosen;
    private string _focused = "";

    // A piece that the D-pad moves, as the whole design was before that.
    private Design? _held;
    private bool _isPicking;
    private bool _mayDelete;

    private StudioDialog(AppWindow app, Design design) : base(app) {
        (_start, _rows) = (design, new PieceRows(this));
    }

    public override string Title => Design.Name;
    public override bool IsPage => true;
    public override string Tab => Pages.Controller;
    public override string FirstFocus => _chosen is null ? "add:Text" : DrawingBoard.IdOf(_chosen);
    protected override double ControlWidth => 216;

    public Design Design => App.Studio.Shelf.Find(_start.Id) ?? _start;
    public Element? Piece => Design.Elements.FirstOrDefault(e => e.Id == _chosen);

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

        app.Open(new StudioDialog(app, design));
    }

    /// <summary>The front page shows the changes once this is left.</summary>
    public override void Closed() {
        App.Change(d => {
                if (!_start.IsPage && App.Studio.Shelf.Find(_start.Id) is not null) d.Renew(_start.Id, _start.Size);
                else d.Use(d.Layout);
            }
        );
    }

    public override void Back() {
        if (_held is not null) {
            var before = _held;
            _held = null;
            Keep(before);
            App.Draw();
        } else if (_chosen is not null && DrawingBoard.PieceOf(_focused) is null) App.Draw(DrawingBoard.IdOf(_chosen));
        else if (_chosen is not null) Choose(null);
        else App.CloseDialog(toFront: true);
    }

    public override void Focused(string id) {
        _focused = id;
        if (id != "delete-design") _mayDelete = false;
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
            if (_chosen is not null) DeletePiece();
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
            DrawingBoard.PieceOf(focus) is not { } piece || piece != _chosen) return false;
        App.Draw(_rows.First);
        return true;
    }

    public override Control Build() {
        // Its file can lose a piece while it is chosen.
        if (Piece is null) _chosen = null;
        List<Hint> hints = [
            new(PadControl.A, Texts.Of(_held is null ? "design.choose_or_move" : "design.put_down"))
        ];
        if (_chosen is not null && _held is null) hints.Add(
            new Hint(PadControl.Y, Texts.Of("page_menu.delete"), DeletePiece)
        );
        hints.Add(new Hint(PadControl.B, Texts.Of("stage.back"), Back));
        var page = Pages.Build(App, Tab, hints);
        _board = new DrawingBoard(App, Design, _chosen, _held is not null, BoardRoom, Choose, Press, e => Change(e));
        Pages.Place(
            page, new Panel {
                Width = BoardRoom.Width, Height = BoardRoom.Height,
                Children = {
                    new Border {
                        Child = _board, HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            }, BoardLeft, BoardTop
        );
        Pages.Place(page, BuildTools(), BoardLeft - 10, BoardTop + BoardRoom.Height + 18);
        var side = Column(12, Heading(_chosen is null ? Title : PieceRows.NameOf(Piece!), 26));
        if (_chosen is not null) side.Children.Add(_rows.BuildTabs());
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
        var more = Row(2, Tool("undo", Texts.Of("common.undo"), Undo, _undo.Count > 0));
        if (_chosen is not null) {
            more.Children.Add(Tool("double", Texts.Of("design.double"), Double));
            more.Children.Add(Tool("back", Texts.Of("design.to_the_back"), () => Reorder(-1)));
            more.Children.Add(Tool("front", Texts.Of("design.to_the_front"), () => Reorder(1)));
        }

        more.Children.Add(Tool("folder", Texts.Of("design.open_its_folder"), OpenFolder));
        return Column(8, add, more);

        ActionButton Tool(string id, string name, Action press, bool isOn = true) {
            return new ActionButton(id, ButtonLook.Quiet, Theme, Text(name, 16), press, name)
                { LightsUp = true, RestOpacity = 0.85, IsEnabled = isOn };
        }
    }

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
    public string Focus => _focused;

    /// <summary>Comes back here from a smaller menu.</summary>
    /// <param name="focus">What to select, or null for the piece.</param>
    public void Return(string? focus = null) {
        App.Open(this);
        if (focus is not null) App.Draw(focus);
    }

    /// <summary>Changes the chosen piece.</summary>
    public void Set(Func<Element, Element> change) {
        if (Piece is { } piece) Change(change(piece));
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
            App.CloseDialog(toFront: true);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            App.Toast(e.Message);
        }
    }

    public async void PickPicture() {
        if (_isPicking || Piece is not { } piece) return;
        _isPicking = true;
        var design = Design;
        try {
            if (await App.StorageProvider.OpenFilePickerAsync(
                    new FilePickerOpenOptions {
                        Title = Texts.Of("skin.choose_a_picture"),
                        FileTypeFilter = [
                            new FilePickerFileType(Texts.Of("skin.pictures"))
                                { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.gif", "*.bmp"] }
                        ]
                    }
                ) is not [var file, ..]) return;
            using (file) {
                await using var stream = await file.OpenReadAsync();
                UsePicture(piece.Id, await Task.Run(() => DesignShelf.AddPicture(design, stream)));
            }
        } catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException) {
            App.Toast(e.Message);
        } finally {
            _isPicking = false;
        }
    }

    /// <summary>Shows a picture that lies beside the design, as high as its own shape wants.</summary>
    public void UsePicture(string id, string file) {
        if (Design.Elements.FirstOrDefault(e => e.Id == id) is not { } piece) return;
        var shape = Design.PathOf(file) is { } path && App.Studio.Pictures.Of(path, 64) is { } small
            ? small.PixelSize.Height / (double) small.PixelSize.Width
            : piece.Height / piece.Width;
        Change(piece with { File = file, Height = Math.Clamp(Math.Round(piece.Width * shape), 1, 4000) });
    }

    // ---- Changing ----

    private void Change(Element element) {
        Change(Design.With(element));
    }

    private void Change(Design design) {
        var before = Design;
        if (!Keep(design)) return;
        Remember(before);
        App.Draw();
    }

    private void Remember(Design before) {
        _undo.Push(before);
        if (_undo.Count <= MostUndo) return;
        var kept = _undo.Take(MostUndo / 2).Reverse().ToList();
        _undo.Clear();
        kept.ForEach(_undo.Push);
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

        if (!_undo.TryPop(out var before)) return;
        Keep(before);
        App.Draw();
    }

    private void Choose(string? id) {
        (_chosen, _held) = (id, null);
        App.Draw(id is null ? "add:Text" : DrawingBoard.IdOf(id));
    }

    // The first press chooses a piece, and the next takes hold of it.
    private void Press(string id) {
        if (_held is { } before) {
            _held = null;
            if (before != Design) Remember(before);
        } else if (_chosen == id) _held = Design;
        else _chosen = id;
        App.Draw(DrawingBoard.IdOf(id));
    }

    private bool MoveHeld(AppCommand command) {
        if (Piece is not { } piece || command is AppCommand.Accept or AppCommand.Back) return false;
        var moved = command switch {
            AppCommand.Up => piece with { Y = piece.Y - Step }, AppCommand.Down => piece with { Y = piece.Y + Step },
            AppCommand.Left => piece with { X = piece.X - Step }, AppCommand.Right => piece with { X = piece.X + Step },
            AppCommand.NextWidget => Grown(piece, 1.05), AppCommand.PreviousWidget => Grown(piece, 1 / 1.05), _ => piece
        };
        if (moved != piece && Keep(Design.With(moved))) App.Draw();
        return true;

        static Element Grown(Element piece, double by) {
            var (width, height) = (
                Math.Max(4, Math.Round(piece.Width * by)), Math.Max(1, Math.Round(piece.Height * by))
            );
            return piece with {
                X = Math.Round(piece.X - (width - piece.Width) / 2), Y = Math.Round(
                    piece.Y - (height - piece.Height) / 2
                ),
                Width = width, Height = height
            };
        }
    }

    private void Add(ElementKind kind) {
        if (Design.Elements.Count >= Design.MostElements) {
            App.Toast(Texts.Of("design.there_is_room_for", Design.MostElements));
            return;
        }

        var piece = NewElements.Of(kind, Design);
        _chosen = piece.Id;
        _rows.Start();
        Change(Design with { Elements = [.. Design.Elements, piece] });
        App.Draw(DrawingBoard.IdOf(piece.Id));
        if (kind == ElementKind.Picture) PickPicture();
    }

    private void Double() {
        if (Piece is not { } piece || Design.Elements.Count >= Design.MostElements) return;
        var copy = piece with { Id = Design.FreeId(piece.Kind), X = piece.X + 2 * Step, Y = piece.Y + 2 * Step };
        _chosen = copy.Id;
        Change(Design with { Elements = [.. Design.Elements, copy] });
        App.Draw(DrawingBoard.IdOf(copy.Id));
    }

    private void DeletePiece() {
        var gone = _chosen;
        _chosen = null;
        Change(Design with { Elements = [.. Design.Elements.Where(e => e.Id != gone)] });
        App.Draw(FirstFocus);
    }

    private void Reorder(int way) {
        if (Piece is not { } piece) return;
        var order = Design.Elements.ToList();
        var to = order.IndexOf(piece) + way;
        if (to < 0 || to >= order.Count) return;
        order.Remove(piece);
        order.Insert(to, piece);
        Change(Design with { Elements = order });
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
