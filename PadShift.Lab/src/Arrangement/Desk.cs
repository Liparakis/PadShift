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
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Arrangement;

/// <summary>
///     The sheet with the controller and the widgets. They only move, resize, and hide while arranging. Each is then a
///     plain card below an invisible cover, for the pointer and the D-pad alike.
/// </summary>
/// <remarks>UI thread only. The window decides what is focused; this decides where everything is.</remarks>
internal sealed class Desk {
    public const string CoverPrefix = "move:";
    private const string HidePrefix = "hide:";
    private const string ShowPrefix = "show:";
    private const string DoneId = "done";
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
        Use(shelf.Current);
    }

    public Layout Layout => _shelf.Current;

    /// <summary>From the back to the front.</summary>
    public IReadOnlyList<Piece> Pieces { get; private set; }

    /// <summary>The block that shows the controller.</summary>
    public HomeScreen Home { get; private set; }

    public Canvas Sheet { get; } = new()
        { Width = DeskLayout.Sheet.Width, Height = DeskLayout.Sheet.Height, Background = Brushes.Transparent };

    public DragLayer Drag { get; } = new();
    public bool IsArranging { get; private set; }

    /// <summary>The widgets to go through with LB and RB, from left to right.</summary>
    public IReadOnlyList<Screen> Order => [.. Shown.OrderBy(p => _layout.BoundsOf(p).Center.X).Select(p => p.Screen)];

    public IEnumerable<Piece> Shown => Pieces.Where(p => !_layout.Of(p).IsHidden);

    /// <summary>Puts another page here. What the user changed about each one is kept.</summary>
    [MemberNotNull(nameof(Pieces), nameof(Home))]
    public void Use(Layout layout) {
        if (layout != _shelf.Current) {
            _shelf.Use(layout);
            Save(() => _shelf.Save(_shelf.Current, _shelf.ChangesOf(layout)));
        }

        Pieces = layout.Build(Block.All, b => b.Create(_app));
        Home = Pieces.Select(p => p.Screen).OfType<HomeScreen>().First();
        _layout = new DeskLayout(_shelf.ChangesOf(layout));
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
        _roots.Clear();
        _grips.Clear();
        _hides.Clear();
        // The bar takes the place of the tools while arranging.
        foreach (var piece in Shown.Where(p => p.Block.CanHide || !IsArranging)) Add(piece);
        if (IsArranging) Sheet.Children.Add(BuildBar());
    }

    /// <summary>The widget in use stands out, and lies above the others.</summary>
    public void ShowCurrent(Screen current) {
        foreach (var (piece, root) in _roots) {
            var isCurrent = piece.Screen == current;
            if (IsArranging) {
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

    public void StartArranging(Screen current) {
        IsArranging = true;
        var first = Shown.FirstOrDefault(p => p.Screen == current && p.Block.CanHide) ?? Shown.FirstOrDefault(p => p.Block.CanHide);
        _app.Draw(first is null ? DoneId : CoverPrefix + first.Id);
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
            case AppCommand.PreviousWidget or AppCommand.NextWidget when piece is not null:
                Grow(piece, command == AppCommand.NextWidget ? DeskLayout.ScaleStep : -DeskLayout.ScaleStep);
                return true;
            case AppCommand.Reset when piece is not null:
                _held = null;
                _layout.Reset(piece);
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
            Children = { new Border { Padding = piece.Block.HasFrame ? new Thickness(20, 16) : default, Child = content } }
        };
        if (IsArranging) layers.Children.AddRange([BuildCover(piece), BuildGrip(piece)]);
        var root = _roots[piece] = new Border {
            Width = piece.Size.Width, Height = piece.Size.Height, CornerRadius = new CornerRadius(_app.Skin.Style.Card),
            BorderThickness = new Thickness(piece.Block.HasFrame ? 1 : 0),
            Background = Brushes.Transparent, Child = layers, RenderTransformOrigin = RelativePoint.TopLeft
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

    private Control BuildGrip(Piece piece) {
        return _grips[piece] = new Border {
            Width = 26, Height = 26, Margin = piece.Block.Inset, Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.BottomRightCorner),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Child = new IconView(Icons.Corner, 14, 3), Opacity = 0
        };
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
        var hide = _hides[piece] = new ActionButton(
            HidePrefix + piece.Id, ButtonLook.Label, _app.Skin, new IconView(Icons.Close, 15, 2.4),
            () => Hide(piece), Texts.Of("desk.hide", piece.Screen.Title)
        ) {
            Focusable = false, IsVisible = false, Width = 32, Height = 32, Margin = new Thickness(12),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top
        };
        ToolTip.SetTip(hide, Texts.Of("desk.hide_2"));
        return new Panel { Margin = piece.Block.Inset, Children = { cover, hide } };
    }

    /// <summary>Hidden widgets to bring back, and the way out. Takes the place of the tools.</summary>
    private Panel BuildBar() {
        var row = new StackPanel
            { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var piece in Pieces.Where(p => _layout.Of(p).IsHidden)) {
            var content = new StackPanel {
                Orientation = Orientation.Horizontal, Spacing = 7,
                Children = { new IconView(Icons.Add, 13, 2.6), new TextBlock { Text = piece.Screen.Title } }
            };
            row.Children.Add(
                Press(ShowPrefix + piece.Id, content, () => Show(piece), Texts.Of("desk.show", piece.Screen.Title))
            );
        }

        if (_layout.Changed.Count > 0)
            row.Children.Add(Press("reset-layout", Texts.Of("common.reset"), Reset, Texts.Of("desk.reset_the_layout")));
        row.Children.Add(Press(DoneId, Texts.Of("common.done"), Finish, Texts.Of("common.done")));
        return new Panel {
            Width = DeskLayout.Sheet.Width - DeskLayout.Margin, Margin = new Thickness(0, 14, 0, 0), Children = { row }
        };

        ActionButton Press(string id, object content, Action press, string label) {
            return new ActionButton(id, ButtonLook.Action, _app.Skin, content, press, label) { FontSize = 16 };
        }
    }

    private void ToggleHeld(Piece piece) {
        if (_held is null) _held = (piece, _layout.Of(piece));
        else {
            _held = null;
            Save();
        }

        _app.Draw();
    }

    private void Hide(Piece piece) {
        _held = null;
        _layout.Put(piece, _layout.Of(piece) with { IsHidden = true });
        Save();
        _app.Draw(ShowPrefix + piece.Id);
    }

    private void Show(Piece piece) {
        _layout.Put(piece, _layout.Of(piece) with { IsHidden = false });
        Save();
        _app.Draw(CoverPrefix + piece.Id);
    }

    private void Reset() {
        _held = null;
        _layout.ResetAll();
        Save();
        _app.Draw(DoneId);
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
        Save();
    }

    private void Finish() {
        if (_held is not null) Save();
        _held = null;
        IsArranging = false;
        _app.Draw("settings");
    }
}
