using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;
using PadShift.Core.Session;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;
using PadShift.Lab.Studio;
using PadShift.Lab.Widgets;
using Design = PadShift.Lab.Studio.Design;

namespace PadShift.Lab.Arrangement;

/// <summary>
///     The sheet with the controller and the widgets. They only move, resize, and hide while arranging. Each is then a
///     plain card below an invisible cover, for the pointer and the D-pad alike.
/// </summary>
/// <remarks>UI thread only. The window decides what is focused; this decides where everything is.</remarks>
internal sealed class Desk {
    public const string CoverPrefix = "move:";
    private const string HidePrefix = "hide:";
    private readonly AppWindow _app;
    private readonly LayoutShelf _shelf;
    private readonly Dictionary<Piece, Control> _grips = [];

    private readonly Dictionary<Piece, Control> _hides = [];
    private DeskLayout _layout = new(new Dictionary<string, Place>());
    private readonly Dictionary<Piece, Border> _roots = [];

    // The widget that the D-pad moves, and where it was.
    private (Piece Piece, Place From)? _held;

    public Desk(AppWindow app, LayoutShelf shelf) {
        (_app, _shelf) = (app, shelf);
        app.Opened += (_, _) => app.Studio.Motions.Forget();
        Use(shelf.Current);
        app.Studio.Shelf.Changed += () => {
            app.Change(d => d.Use(d.Layout));
            app.Draw();
        };
    }

    public Layout Layout => _shelf.Current;

    /// <summary>From the back to the front.</summary>
    public IReadOnlyList<Piece> Pieces { get; private set; }

    /// <summary>The block that shows the controller.</summary>
    public HomeScreen Home { get; private set; }

    public Canvas Sheet { get; } = new() { Background = Brushes.Transparent };

    /// <summary>Whether the page lays itself out in the window. One with something the user put at a place does
    /// not.</summary>
    public bool Adapts => !IsArranging && Home.Adapts &&
                          Shown.All(p => p.Block.IsFixed || p.Block.Kind == BlockKind.Menu);

    public DragLayer Drag { get; } = new();
    public bool IsArranging { get; private set; }

    /// <summary>The widgets to go through with LB and RB, from left to right.</summary>
    public IReadOnlyList<Screen> Order => [.. Shown.OrderBy(p => _layout.BoundsOf(p).Center.X).Select(p => p.Screen)];

    public IEnumerable<Piece> Shown => Pieces.Where(p => !_layout.Of(p).IsHidden);

    /// <summary>Puts another page here. What the user changed about each one is kept.</summary>
    [MemberNotNull(nameof(Pieces), nameof(Home))]
    public void Use(Layout layout) {
        if (layout.Id != _shelf.Current.Id) {
            Sheet.Children.Clear();
            Leftovers.Clear();
            _app.Studio.Motions.Forget();
            _shelf.Use(layout);
            Save(() => _shelf.Save(_shelf.Current, _shelf.ChangesOf(layout)));
        }

        Pieces = layout.Build(
            [.. Block.All, .. Buttons.Select(OwnButtonWidget.BlockOf), .. Designs.Select(DesignWidget.BlockOf)],
            b => b.Create(_app)
        );
        Home = Pieces.Select(p => p.Screen).OfType<HomeScreen>().First();
        _layout = new DeskLayout(_shelf.ChangesOf(layout));
        Settle();
    }

    /// <summary>Whether widgets stand in a row below the controller, which is smaller then.</summary>
    public bool HasRow => Shown.Any(IsInRow);

    private bool IsInRow(Piece piece) {
        return piece.Block is { HasFrame: true, Kind: BlockKind.Widget } && Pieces.Any(
            p => p.Block is { IsFixed: true, IsPaper: false }
        );
    }

    /// <summary>Makes sure that nothing covers anything else.</summary>
    /// <param name="moved">What the user just put somewhere.</param>
    /// <param name="from">Where it goes back to when there is no room.</param>
    private void Settle(Piece? moved = null, Place from = default) {
        if (Pieces.FirstOrDefault(p => p.Block.IsFixed) is not { } home) {
            if (moved is not null) MakeRoom(moved, from, [.. Shown.Where(p => p != moved).Select(SolidOf)]);
            return;
        }

        _layout.Reset(home);
        if (home.Block.IsPaper) return;
        var row = Shown.Where(IsInRow).OrderBy(p => _layout.BoundsOf(p).Center.X).ToList();
        foreach (var (piece, place) in row.Zip(DeskLayout.Row([.. row.Select(p => p.Size)]))) _layout.Put(piece, place);

        // What was just moved goes last, so the others stay where they are.
        var others = Shown.Where(p =>
            p.Block.Kind == BlockKind.Widget && !IsInRow(p)).OrderBy(p => p == moved).ToList();
        List<Rect> taken = [
            .. StageWidget.SolidParts(row.Count > 0), .. Shown.Except(others).Where(p => p != home).Select(SolidOf)
        ];
        foreach (var piece in others) {
            MakeRoom(piece, piece == moved ? from : _layout.Of(piece), taken);
            taken.Add(SolidOf(piece));
        }
    }

    private void MakeRoom(Piece piece, Place from, IReadOnlyList<Rect> taken) {
        var place = _layout.Of(piece);
        _layout.Put(
            piece, DeskLayout.NearestFree(SolidOf(piece), taken) is { } free
                ? place with { X = place.X + free.X - SolidOf(piece).X, Y = place.Y + free.Y - SolidOf(piece).Y }
                : from
        );
    }

    // The controller has nothing between its shoulder buttons, where the way to the settings is.
    private Rect SolidOf(Piece piece) {
        return _layout.BoundsOf(piece).Deflate(
            piece.Block.Kind == BlockKind.Home ? new Thickness(0, 40 * _layout.Of(piece).Scale, 0, 0) : default
        );
    }

    /// <summary>Ends a move or a resize, and saves it.</summary>
    public void Drop(Piece piece, Place from) {
        Settle(piece, from);
        foreach (var shown in Shown) Put(shown);
        Save();
    }

    /// <summary>The pages with their names, and what makes, renames, and removes the user's own.</summary>
    public LayoutShelf Shelf => _shelf;

    /// <summary>The buttons the user made, also those that are not on this page.</summary>
    public IReadOnlyList<OwnButton> Buttons => _shelf.Buttons;

    /// <summary>The blocks the user drew, also those that are not on this page.</summary>
    public IEnumerable<Design> Designs => _app.Studio.Shelf.All.Where(d => !d.IsPage);

    /// <summary>What the user drew on this page, when it is an empty one.</summary>
    public Design PageDesign => _app.Studio.Shelf.OfPage(Layout);

    /// <summary>Adds a button where there is room, or changes the one with its ID.</summary>
    public void Keep(OwnButton button) {
        var old = Pieces.FirstOrDefault(p => p.Id == button.Id)?.Size;
        _shelf.Keep(button);
        Renew(button.Id, old);
    }

    /// <summary>Shows a block of the user again after it was changed, or puts a new one where there is room.</summary>
    /// <param name="old">How large it was, or null when it is new.</param>
    public void Renew(string id, Size? old) {
        Use(Layout);
        var piece = Pieces.First(p => p.Id == id);
        if (old is not { } size) {
            var at = DeskLayout.FreePlace(
                piece.Size, [.. Shown.Where(p => p.Block.Kind != BlockKind.Home).Select(_layout.BoundsOf)]
            );
            _layout.Put(piece, new Place(at.X, at.Y));
        } else if (size != piece.Size) {
            // Another shape grows upwards, since most buttons stand at the bottom.
            var place = _layout.Of(piece);
            _layout.Put(piece, place with { Y = place.Y + (size.Height - piece.Size.Height) * place.Scale });
        }

        if (!_layout.Of(piece).IsHidden) Settle(piece, _layout.Of(piece));
        Save();
    }

    public void Remove(OwnButton button) {
        _shelf.Remove(button);
        Use(Layout);
        Save();
    }

    /// <summary>Takes a block that is gone off every page.</summary>
    public void Forget(string block) {
        _shelf.Forget(block);
        Use(Layout);
        Save();
    }

    public Rect BoundsOf(Screen screen) {
        return _layout.BoundsOf(Pieces.First(p => p.Screen == screen));
    }

    public Piece? PieceOf(Visual? visual) {
        var root = visual?.GetSelfAndVisualAncestors().OfType<Border>().FirstOrDefault(_roots.ContainsValue);
        return root is null ? null : _roots.First(r => r.Value == root).Key;
    }

    /// <summary>The widget whose resize corner this is.</summary>
    public Piece? GripOf(Visual? visual) {
        return Pieces.FirstOrDefault(p =>
            _grips.TryGetValue(p, out var grip) && visual?.GetSelfAndVisualAncestors().Contains(grip) == true
        );
    }

    public Piece? CoveredBy(string id) {
        return IsArranging && id.StartsWith(CoverPrefix, StringComparison.Ordinal)
            ? Pieces.First(p => p.Id == id[CoverPrefix.Length..])
            : null;
    }

    public void Build() {
        Sheet.Children.Clear();
        (Sheet.Width, Sheet.Height) = Adapts ? _app.Room.Room : DeskLayout.Sheet;
        _roots.Clear();
        _grips.Clear();
        _hides.Clear();
        // The bar takes the place of the tools while arranging.
        foreach (var piece in Shown.Where(p => p.Block.Kind != BlockKind.Menu || !IsArranging)) Add(piece);
        if (IsArranging) Sheet.Children.Add(ArrangingBar.Build(_app, this));
    }

    /// <summary>The widget in use stands out, and lies above the others.</summary>
    public void ShowCurrent(Screen current) {
        foreach (var (piece, root) in _roots) {
            var isCurrent = piece.Screen == current;
            if (IsArranging && !piece.Block.IsFixed) {
                // Only the widget in use shows what can be done with it.
                _grips[piece].Opacity = isCurrent ? 0.8 : 0;
                _hides[piece].IsVisible = isCurrent;
                isCurrent = false;
            }

            if (!piece.Block.HasFrame) continue;
            root.ZIndex = isCurrent ? 1 : 0;
            root.Background = new ImmutableSolidColorBrush(
                _app.Skin.Mix(isCurrent ? 0.1 : 0.07), _app.Skin.IsGlass ? 0.66 : 0.92
            );
            root.BorderBrush = _app.Skin.Line;
        }
    }

    /// <param name="block">The ID of the one to pick up right away.</param>
    public void StartArranging(Screen current, string? block = null) {
        IsArranging = true;
        var held = Shown.FirstOrDefault(p => p.Id == block);
        if (held is not null) _held = (held, _layout.Of(held));
        var first = held ?? Shown.FirstOrDefault(p => p.Screen == current && p.Block.CanHide) ??
            Shown.FirstOrDefault(p => p.Block.CanHide);
        _app.Draw(first is null ? ArrangingBar.DoneId : CoverPrefix + first.Id);
    }

    /// <summary>Shows a widget at another place without saving it yet.</summary>
    public void Move(Piece piece, Place place) {
        _layout.Put(piece, place);
        Put(piece);
    }

    public Place PlaceOf(Piece piece) {
        return _layout.Of(piece);
    }

    public (Point Corner, double? Vertical, double? Horizontal) Snap(Piece piece, Place place) {
        return DeskLayout.Snap(
            DeskLayout.BoundsAt(piece, place), [.. Shown.Where(p => p != piece).Select(_layout.BoundsOf)]
        );
    }

    public void Save() {
        Save(() => _shelf.Save(_shelf.Current, _layout.Changed));
    }

    private void Save(Action write) {
        try {
            write();
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            _app.Problems.Add(Texts.Of("desk.the_layout_was_not_saved", e.Message));
        }
    }

    /// <summary>What the controller does while arranging. Returns true when the command was used.</summary>
    public bool Handle(AppCommand command, string focus) {
        if (!IsArranging) return false;
        var piece = CoveredBy(focus);
        switch (command) {
            case AppCommand.Up or AppCommand.Down or AppCommand.Left or AppCommand.Right:
                if (_held is not { } held) return false;
                if (IsInRow(held.Piece)) {
                    if (command >= AppCommand.Left) Swap(held.Piece, command == AppCommand.Right ? 1 : -1);
                    return true;
                }

                var place = _layout.Of(held.Piece);
                Move(
                    held.Piece, command switch {
                        AppCommand.Up => place with { Y = place.Y - DeskLayout.Step },
                        AppCommand.Down => place with { Y = place.Y + DeskLayout.Step },
                        AppCommand.Left => place with { X = place.X - DeskLayout.Step },
                        _ => place with { X = place.X + DeskLayout.Step }
                    }
                );
                return true;
            case AppCommand.Accept:
                return false;
            case AppCommand.Back when _held is { } moved:
                _held = null;
                Move(moved.Piece, moved.From);
                Save();
                _app.Draw();
                return true;
            case AppCommand.Back:
                Finish();
                return true;
            case AppCommand.PreviousWidget or AppCommand.NextWidget when piece is not null && !IsInRow(piece):
                Grow(piece, command == AppCommand.NextWidget ? DeskLayout.ScaleStep : -DeskLayout.ScaleStep);
                return true;
            case AppCommand.Reset when piece is not null:
                _held = null;
                _layout.Reset(piece);
                Settle();
                Save();
                _app.Draw();
                return true;
            case AppCommand.New when piece is { Block.CanHide: true }:
                Hide(piece);
                return true;
            default:
                return true;
        }
    }

    private void Add(Piece piece) {
        var content = IsArranging ? piece.Screen.BuildCard() : piece.Screen.Build();
        var layers = new Panel {
            Children = { new Border { Padding = piece.Block.HasFrame
                ? new Thickness(20, 16)
                : default, Child = content } }
        };
        if (IsArranging && !piece.Block.IsFixed) layers.Children.AddRange(
            [BuildCover(piece), _grips[piece] = ArrangingBar.BuildGrip(piece, !IsInRow(piece))]
        );
        // The tabs keep their distance to both sides.
        var wider = Adapts ? Sheet.Width - DeskLayout.Sheet.Width : 0;
        var root = _roots[piece] = new Border {
            Width = piece.Size.Width + wider, Height = Adapts && piece.Block.IsFixed
                ? Sheet.Height
                : piece.Size.Height, CornerRadius = new CornerRadius(_app.Skin.Style.Card),
            BorderThickness = new Thickness(piece.Block.HasFrame ? 1 : 0),
            // The tabs leave most of their row free, so what the user put there has to get its clicks.
            Background = piece.Block.Kind == BlockKind.Menu ? null : Brushes.Transparent,
            Child = layers, RenderTransformOrigin = RelativePoint.TopLeft
        };
        AutomationProperties.SetName(root, piece.Screen.Title);
        Put(piece);
        Sheet.Children.Add(root);
    }

    private void Put(Piece piece) {
        if (!_roots.TryGetValue(piece, out var root)) return;
        var place = _layout.Of(piece);
        root.RenderTransform = new ScaleTransform(place.Scale, place.Scale);
        Canvas.SetLeft(root, place.X);
        Canvas.SetTop(root, place.Y);
    }

    // Shows nothing itself, except a ring while focused.
    private Panel BuildCover(Piece piece) {
        var cover = new ActionButton(
            CoverPrefix + piece.Id, ButtonLook.Spot, _app.Skin,
            new Border {
                Background = _held?.Piece == piece ? _app.Skin.Line : Brushes.Transparent,
                CornerRadius = new CornerRadius(_app.Skin.Style.Card - 4)
            }, () => ToggleHeld(piece), Texts.Of("desk.move", piece.Screen.Title)
        ) {
            CornerRadius = new CornerRadius(_app.Skin.Style.Card), Cursor = new Cursor(StandardCursorType.SizeAll),
            Margin = new Thickness(4),
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        var isLow = piece.Size.Height < 60;
        var tools = new StackPanel {
            Orientation = Orientation.Horizontal, Spacing = 6, IsVisible = false, Margin = new Thickness(isLow
                ? 8
                : 12),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = isLow ? VerticalAlignment.Center : VerticalAlignment.Top
        };
        _hides[piece] = tools;
        // The controller finds the same under Settings.
        if (Buttons.FirstOrDefault(b => b.Id == piece.Id) is { } button)
            tools.Children.Add(Tool("change:", Icons.Tune, () => Edit(button), Texts.Of("own_button.change")));
        if (Designs.FirstOrDefault(d => d.Id == piece.Id) is { } design)
            tools.Children.Add(Tool("change:", Icons.Tune, () => Draw(design), Texts.Of("design.change")));
        tools.Children.Add(Tool(HidePrefix, Icons.Close, () => Hide(piece), Texts.Of("desk.hide_2")));
        return new Panel { Margin = piece.Block.Inset, Children = { cover, tools } };

        ActionButton Tool(string prefix, string icon, Action press, string tip) {
            var size = isLow ? 26 : 32;
            var tool = new ActionButton(
                prefix + piece.Id, ButtonLook.Label, _app.Skin, new IconView(icon, size - 16, 2.4), press,
                $"{tip}: {piece.Screen.Title}"
            ) { Focusable = false, Width = size, Height = size };
            ToolTip.SetTip(tool, tip);
            return tool;
        }
    }

    /// <summary>Leaves arranging to draw a block, or a new one for null.</summary>
    public void Draw(Design? design) {
        Finish();
        StudioDialog.Open(_app, design);
    }

    public void Edit(OwnButton? button) {
        Finish();
        _app.Open(new OwnButtonDialog(_app, button));
    }

    private void ToggleHeld(Piece piece) {
        if (_held is null) _held = (piece, _layout.Of(piece));
        else {
            Settle(_held.Value.Piece, _held.Value.From);
            _held = null;
            Save();
        }

        _app.Draw();
    }

    private void Hide(Piece piece) {
        _held = null;
        _layout.Put(piece, _layout.Of(piece) with { IsHidden = true });
        Settle();
        Save();
        _app.Draw(ArrangingBar.ShowPrefix + piece.Id);
    }

    public IEnumerable<Piece> Hidden => Pieces.Where(p => _layout.Of(p).IsHidden);
    public bool IsChanged => _layout.Changed.Count > 0;

    public void Show(Piece piece) {
        _layout.Put(piece, _layout.Of(piece) with { IsHidden = false });
        Settle(piece, _layout.Of(piece));
        Save();
        _app.Draw(CoverPrefix + piece.Id);
    }

    public void Reset() {
        _held = null;
        _layout.ResetAll();
        Save();
        _app.Draw(ArrangingBar.DoneId);
    }

    // Trades places with the one beside it.
    private void Swap(Piece piece, int way) {
        var row = Shown.Where(IsInRow).OrderBy(p => _layout.BoundsOf(p).Center.X).ToList();
        var next = row.IndexOf(piece) + way;
        if (next < 0 || next >= row.Count) return;
        var (middle, place) = (_layout.BoundsOf(row[next]).Center.X + way, _layout.Of(piece));
        _layout.Put(piece, place with { X = middle - piece.Size.Width * place.Scale / 2 });
        Settle();
        foreach (var shown in Shown) Put(shown);
    }

    // Around its middle, so it stays where it is.
    private void Grow(Piece piece, double amount) {
        var before = _layout.Of(piece);
        _layout.Put(piece, before with { Scale = before.Scale + amount });
        var change = (_layout.Of(piece).Scale - before.Scale) / 2;
        Move(
            piece,
            _layout.Of(piece) with {
                X = before.X - piece.Size.Width * change, Y = before.Y - piece.Size.Height * change
            }
        );
        Drop(piece, before);
    }

    public void Finish() {
        if (_held is { } held) Drop(held.Piece, held.From);
        _held = null;
        IsArranging = false;
        _app.Draw("settings");
    }
}
