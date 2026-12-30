using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Studio;

/// <summary>Shows a design. Its pieces that do something are buttons.</summary>
internal sealed class DesignView : Canvas {
    // The clock and the battery do not need more, and this keeps an idle page from working.
    private const long TextPause = 500;

    // A pointer on its way to the words about a button passes other buttons. They only get the words when it rests on them.
    // One that has left the button already may still be on its way.
    private static readonly TimeSpan Rest = TimeSpan.FromMilliseconds(180), Way = TimeSpan.FromMilliseconds(500);

    private static readonly TimeSpan Flash = TimeSpan.FromMilliseconds(130);

    private readonly AppWindow _app;
    private readonly ValueGrip? _grip;
    private readonly bool _hasUsedPad;
    private readonly List<Control> _filling = [];
    private readonly List<Piece> _pieces = [];
    private readonly List<(Control Part, Element Element)> _staying = [];
    private readonly Theme _theme;
    private readonly DispatcherTimer _rest = new() { Interval = Rest };
    private PadControl? _chosen;
    private PadControl? _described;
    private readonly bool _showsAll;
    private readonly Design _design;
    private readonly MotionPlayer _player;
    private long _nextTexts;
    private PadSpots? _spots;

    /// <param name="grip">What changes its sliders with the controller. Without one it is only a picture.</param>
    /// <param name="skin">The one it is shown in, when that is not the one in use.</param>
    /// <param name="allowed">The buttons of its controller that can be selected now, or null for all.</param>
    /// <param name="showsAll">Also the pieces that are only there while something is so, as the editor needs.</param>
    /// <param name="panel">What lies over it. Only that can be used then.</param>
    /// <param name="room">What it is laid out in, if it adapts. Without that it has its own size.</param>
    /// <param name="view">How large its text is, when that is not what the user has now.</param>
    public DesignView(
        AppWindow app, Design design, ValueGrip? grip, Theme? skin = null, IReadOnlySet<PadControl>? allowed = null,
        bool showsAll = false, Design? panel = null, Size? room = null, ViewSize? view = null
    ) {
        (_app, _grip, _theme) = (app, grip, skin ?? app.Skin);
        design = Laid(design);
        panel = panel is null ? null : Laid(panel);
        (_showsAll, _design) = (showsAll, design);
        (Width, Height, ClipToBounds) = (design.Width, design.Height, false);
        _hasUsedPad = (panel ?? design).UsedPad is not null;
        Add(design, panel is null ? grip : null, allowed);
        if (panel is not null) {
            var cover = new Border { Background = new ImmutableSolidColorBrush(Colors.Black, 0.55) };
            cover.PointerPressed += (_, e) => {
                e.Handled = true;
                WindowPages.Open(app, WindowPages.Back, null);
            };
            _filling.Add(cover);
            Children.Add(cover);
            Add(panel, grip, allowed);
        }

        Fill();
        _chosen = _described = app.Desk?.Home.Selected;
        _rest.Tick += (_, _) => {
            if (_rest.Interval == Rest && _chosen is { } passed && !IsUnderPointer(passed)) _rest.Interval = Way;
            else Describe();
        };
        ShowLight(true);
        ShowTexts(true);
        ShowSelected();
        _player = new MotionPlayer(app, this);
        if (grip is not null) Move(design.Id);
        return;

        Design Laid(Design page) => room is { } given && page.Adapts
            ? Fitting.Of(app, Adapting.Of(page, given, view ?? app.Room.View), true)
            : Fitting.Of(app, page);
    }

    // Also what happened while the page was built again, such as the magnet being turned on.
    private void Move(string design) {
        var (memory, now) = (_app.Studio.Motions, MotionPlayer.Now);
        var there = _pieces.Where(p => IsThere(p.Element)).ToList();
        var (added, turned) = memory.Look(
            design, there.Select(p => p.Element.Id), LiveValue.Events.Where(e => LiveValue.IsSo(e, _app)), now
        );
        foreach (var piece in there) {
            var (view, element) = (piece.View, piece.Element);
            if (element.ReactsTo is { } awaited) {
                view.Happened = happened => {
                    if (happened == awaited) React(design, piece);
                };
                if (awaited == LiveValue.Appeared ? added.Contains(element.Id) : turned.Contains(awaited))
                    React(design, piece);
            }

            var (since, reacted) = memory.Of(design, element.Id);
            _player.Add(view, element, since, reacted);
        }
    }

    private void React(string design, Piece piece) {
        _app.Studio.Motions.React(design, piece.Element.Id, MotionPlayer.Now);
        _player.React(piece.View);
        if (piece.Element.Sound is { } sound && _app.IsActive) _app.Studio.Sounds.Play(sound, _design);
    }

    /// <summary>Shows and plays once what was just chosen in the editor.</summary>
    public void Try(string id) {
        if (_pieces.Find(p => p.Element.Id == id) is not { } piece) return;
        _player.Try(piece.View, piece.Element);
        if (piece.Element.Sound is { } sound) _app.Studio.Sounds.Play(sound, _design);
    }

    private void Add(Design design, ValueGrip? grip, IReadOnlySet<PadControl>? allowed) {
        var pad = design.UsedPad;
        // The window scales its sheet, so a picture needs more pixels than the sheet has.
        var scale = Math.Clamp(_app.Room.Scale * _app.RenderScaling, 1, 2.5);
        foreach (var element in design.Elements) {
            var view = new ElementView(_app, element, design, _theme, scale, allowed);
            var text = element is { Kind: ElementKind.Text, Text: { } written } ? new LiveText(written) : null;
            Control part = grip is not null && element.CanBePressed ? BuildButton(design, element, view) : view;
            if (grip is not null && element == pad) part = BuildPad(view, element, allowed);
            if (part == view && element.Turn != 0) part = new Panel { Children = { view } };
            if (element.Turn != 0)
                (part.RenderTransform, part.RenderTransformOrigin) = (
                    new RotateTransform(element.Turn), RelativePoint.Center
                );
            _pieces.Add(new Piece(view, element, text?.IsLive == true ? text : null, part));
            if (element.Kind == ElementKind.Hints) view.Fill(_app.Desk.Home.BuildHints(element.Width));
            // What is carried cannot go there.
            if (allowed is not null && element.Action is null && WindowPages.IsAboutButton(element.Opens) &&
                LiveValue.ButtonOf(element.Button) is { } button && !allowed.Contains(button) &&
                !(allowed.Contains(PadControl.DPad) && ControlMap.SameKind(PadControl.DPadUp).Contains(button)))
                (part.Opacity, part.IsHitTestVisible) = (0.25, false);
            part.IsVisible = IsThere(element);
            SetLeft(part, element.X);
            SetTop(part, element.Y);
            if (element.Fills) _filling.Add(part);
            else if (element.Edge != Edge.None) _staying.Add((part, element));
            Children.Add(part);
        }
    }

    // The sheet keeps its shape in the middle below the title bar, so the window reaches further on all sides.
    private void Fill() {
        if (_filling.Count + _staying.Count == 0) return;
        var size = new Size(Width, Height);
        // The title bar stays free.
        var (whole, bar) = _grip is null ? (new Rect(size), 0) : (
            _app.Room.WindowAround(size), _app.Room.BarOver(size)
        );

        foreach (var part in _filling) {
            (part.Width, part.Height) = (whole.Width, whole.Height);
            SetLeft(part, whole.X);
            SetTop(part, whole.Y);
        }

        foreach (var (part, element) in _staying) {
            var edge = element.Edge;
            SetLeft(
                part, element.X + (edge is Edge.Left or Edge.TopLeft or Edge.BottomLeft ? whole.X
                    : edge is Edge.Right or Edge.TopRight or Edge.BottomRight ? whole.Right - Width : 0)
            );
            SetTop(
                part, element.Y + (edge is Edge.Top or Edge.TopLeft or Edge.TopRight ? whole.Y + bar
                    : edge is Edge.Bottom or Edge.BottomLeft or Edge.BottomRight ? whole.Bottom - Height : 0)
            );
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
        base.OnAttachedToVisualTree(e);
        _app.SizeChanged += OnResized;
        Fill();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
        base.OnDetachedFromVisualTree(e);
        _app.SizeChanged -= OnResized;
        _rest.Stop();
    }

    private void OnResized(object? sender, SizeChangedEventArgs e) {
        Fill();
    }

    /// <summary>What is focused to press a piece.</summary>
    public static string IdOf(Design design, Element element) {
        return $"{design.Id}#{element.Id}";
    }

    public void Live(in PadState reading) {
        foreach (var piece in _pieces) piece.View.Live(reading, _app.Monitor.Battery, _app.PrefersStillness);
        _spots?.Follow(reading);
        ShowChosen();
        if (Environment.TickCount64 >= _nextTexts) ShowTexts(false);
    }

    /// <summary>What the controller does with a slider. Returns true when the command was used.</summary>
    public bool Handle(AppCommand command, string focus) {
        return _pieces.Find(p =>
            (p.Part as ActionButton)?.Id == focus) is { Element: { Kind: ElementKind.Slider } slider } &&
               ParameterCatalog.Find(slider.Setting ?? "") is { } parameter &&
               _grip?.Handle(command, focus, parameter) == true;
    }

    /// <summary>Shows which button of the controller is selected on the page.</summary>
    public void ShowChosen() {
        if (_app.Desk.Home.Selected is var chosen && chosen == _chosen) return;
        _chosen = chosen;
        ShowLight(_app.PrefersStillness);
        ShowSelected();
        (_rest.IsEnabled, _rest.Interval) = (false, Rest);
        if (chosen is { } control && IsUnderPointer(control)) _rest.Start();
        else Describe();
    }

    // The words stay about the last one, so the pointer can go to them.
    private PadControl? Lit => GetValue(PointerFocus.IsAwayProperty) ? null : _chosen;

    private void ShowLight(bool isStill) {
        _spots?.Show(Lit, isStill);
        _spots?.LookAt(Lit);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property != PointerFocus.IsAwayProperty) return;
        ShowLight(_app.PrefersStillness);
        ShowSelected();
    }

    private bool IsUnderPointer(PadControl control) {
        var id = HomeScreen.IdOf(control);
        return this.GetVisualDescendants().OfType<ActionButton>().Any(b => b.IsPointerOver && (b.StandsFor ?? b.Id) == id);
    }

    // The large words are about the selected button now.
    private void Describe() {
        _rest.Stop();
        if (_described == _chosen) return;
        _described = _chosen;
        ShowTexts(true);
    }

    public void Look(Vector direction) {
        _spots?.Look(direction);
    }

    private bool IsThere(Element element) {
        return _showsAll || element.Shown is null || LiveValue.IsSo(element.Shown, _app);
    }

    private void ShowSelected() {
        foreach (var (view, element, _, part) in _pieces)
            view.Select(
                (part.IsFocused && !GetValue(PointerFocus.IsAwayProperty)) ||
                part is ActionButton { Focusable: false, IsPointerOver: true } ||
                (Lit is { } lit && LiveValue.ButtonOf(element.Button) == lit), _app.PrefersStillness
            );
    }

    /// <param name="all">Also what only changes together with something else.</param>
    private void ShowTexts(bool all) {
        _nextTexts = Environment.TickCount64 + TextPause;
        if (all) ShowWays();
        foreach (var (view, element, text, part) in _pieces) {
            if (text is null || !IsThere(element) || !(all || text.HasClock)) continue;
            var isChosen = element.Button == LiveValue.Chosen;
            var button = isChosen ? _described : LiveValue.ButtonOf(element.Button);
            view.SymbolOf = button;
            var filled = Fill(_app, text, button, isChosen, out var isEmpty);
            // The same symbol can stand for another button now.
            if (isChosen && filled.Contains(ButtonTexts.Symbol)) view.Text = "";
            view.Text = filled;
            if (_grip is null) continue;
            part.IsVisible = !isEmpty;
            if (part is ActionButton) AutomationProperties.SetName(
                part, filled.Replace(ButtonTexts.Symbol, ' ').Trim()
            );
        }
    }

    private void ShowWays() {
        foreach (var (view, element, _, _) in _pieces)
            if (element.Kind == ElementKind.Ways) view.Fill(_app.Desk.Home.BuildWays(_described, _theme));
    }

    /// <summary>A text with what its live values are now.</summary>
    /// <param name="isEmpty">Whether none of them has anything to say.</param>
    public static string Fill(AppWindow app, LiveText text, PadControl? button, bool isChosen, out bool isEmpty) {
        var hasNothing = true;
        var filled = text.Fill(name => {
                var value = ValueOf(app, name, button, isChosen);
                // A symbol alone says nothing about a button that does nothing.
                hasNothing &= value.Length == 0 || (name == "symbol" && text.HasMore);
                return value;
            }
        );
        isEmpty = hasNothing;
        return filled;
    }

    private static string ValueOf(AppWindow app, string name, PadControl? button, bool isChosen) {
        var type = app.Library.Shown;
        return name switch {
            "time" => DateTime.Now.ToString("t", CultureInfo.CurrentCulture),
            "date" => DateTime.Now.ToString("D", CultureInfo.CurrentCulture),
            "battery" => app.Monitor.Battery is { } battery ? $"{battery.Percent} %" : "–",
            "controller" => type.Name,
            "profile" => app.Library.Current.Name,
            "status" => HomeScreen.StateOf(app, type),
            "extras" => type.Extras.Count switch {
                0 => "", 1 => Texts.Of("controller.one_extra_button"),
                var count => Texts.Of("controller.extra_buttons", count)
            },
            _ when LiveText.OfButton.Contains(name) => ButtonTexts.Of(app, name, button, isChosen),
            _ => app.Studio.Scripts.Of(name[LiveText.Script.Length..])
        };
    }

    private Panel BuildPad(ElementView view, Element element, IReadOnlySet<PadControl>? allowed) {
        var scale = element.Width / ControllerArt.SheetWidth;
        _spots = new PadSpots(_app, _app.Desk.Home, _theme, scale, allowed, true) {
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
            Margin = new Thickness(0, PadView.Headroom * scale, 0, 0)
        };
        return new Panel { Width = element.Width, Height = element.Height, Children = { view, _spots } };
    }

    private ActionButton BuildButton(Design design, Element element, ElementView view) {
        var (id, isByPointer) = (IdOf(design, element), false);
        var control = LiveValue.ButtonOf(element.Button);
        // One about a button of the controller on the page is reached through that button.
        var isBeside = _hasUsedPad && element.Action is null &&
                       (control is not null || element.Button == LiveValue.Chosen) &&
                       WindowPages.IsAboutButton(element.Opens);
        var setting = view.Slider is null ? null : ParameterCatalog.Find(element.Setting!);
        var label = setting is not null ? $"{ValueGrip.NameOf(setting)}, {view.Slider!.Reading}"
            : element.Action is { } action ? _app.Actions.NameOf(action) : element.Id;
        var button = new ActionButton(id, ButtonLook.Spot, _theme, view, Press, label) {
            // Without a look of its own for that, the usual outline shows what is selected.
            LightsUp = isBeside || (element.Selected is not null && element.Selected != Change.None),
            Focusable = !isBeside, StandsFor = isBeside && control is { } own ? HomeScreen.IdOf(own) : null,
            Width = element.Width, Height = element.Height, CornerRadius = new CornerRadius(element.Round)
        };
        if (view.Slider is { } slider) {
            view.IsHitTestVisible = true;
            slider.Set(setting!.Get(_app.Library.Current.Settings), _grip!.IsHeld(id), true);
            slider.Moved += value => _grip.Set(setting, value);
        }

        button.GotFocus += (_, _) => ShowSelected();
        button.LostFocus += (_, _) => ShowSelected();
        button.PropertyChanged += (_, e) => {
            if (e.Property == Button.IsPressedProperty) {
                // The click comes while the pointer lets go, and is no second press.
                if (button.IsPressed) isByPointer = true;
                else Dispatcher.UIThread.Post(() => isByPointer = false);
                view.Press(button.IsPressed, _app.PrefersStillness);
            } else if (e.Property == IsPointerOverProperty) ShowSelected();
        };
        return button;

        void Press() {
            if (setting is not null) {
                _grip!.Toggle(id);
                return;
            }

            if (!isByPointer) {
                view.Press(true, _app.PrefersStillness);
                DispatcherTimer.RunOnce(() => view.Press(false, _app.PrefersStillness), Flash);
            }

            if (element.Action is { } wanted) WindowActions.Run(_app, wanted);
            else if (element.Opens is { } page)
                WindowPages.Open(_app, page, element.Button == LiveValue.Chosen ? _chosen : control);
        }
    }

    /// <param name="Text">Null when nothing in it changes.</param>
    /// <param name="Part">What lies on the canvas: the view, or the button around it.</param>
    private sealed record Piece(ElementView View, Element Element, LiveText? Text, Control Part);
}
