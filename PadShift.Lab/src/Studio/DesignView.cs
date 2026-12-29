using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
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

    private static readonly TimeSpan Flash = TimeSpan.FromMilliseconds(130);

    private readonly AppWindow _app;
    private readonly ValueGrip? _grip;
    private readonly bool _hasUsedPad;
    private readonly List<Control> _filling = [];
    private readonly List<Piece> _pieces = [];
    private readonly Theme _theme;
    private PadControl? _chosen;
    private readonly bool _showsAll;
    private long _nextTexts;
    private PadSpots? _spots;

    /// <param name="grip">What changes its sliders with the controller. Without one it is only a picture.</param>
    /// <param name="skin">The one it is shown in, when that is not the one in use.</param>
    /// <param name="allowed">The buttons of its controller that can be selected now, or null for all.</param>
    /// <param name="showsAll">Also the pieces that are only there while something is so, as the editor needs.</param>
    /// <param name="panel">What lies over it. Only that can be used then.</param>
    public DesignView(
        AppWindow app, Design design, ValueGrip? grip, Theme? skin = null, IReadOnlySet<PadControl>? allowed = null,
        bool showsAll = false, Design? panel = null
    ) {
        (_app, _grip, _theme) = (app, grip, skin ?? app.Skin);
        _showsAll = showsAll;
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
        _chosen = app.Desk?.Home.Selected;
        _spots?.Show(_chosen, true);
        _spots?.LookAt(_chosen);
        ShowTexts(true);
        ShowSelected();
    }

    private void Add(Design design, ValueGrip? grip, IReadOnlySet<PadControl>? allowed) {
        var pad = design.UsedPad;
        // The window scales its sheet, so a picture needs more pixels than the sheet has.
        var scale = Math.Clamp(_app.Bounds.Width / 1280 * _app.RenderScaling, 1, 2.5);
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
            part.IsVisible = IsThere(element);
            SetLeft(part, element.X);
            SetTop(part, element.Y);
            if (element.Fills) _filling.Add(part);
            Children.Add(part);
        }
    }

    // The sheet keeps its shape in the middle below the title bar, so the window reaches further on all sides.
    private void Fill() {
        if (_filling.Count == 0) return;
        var whole = new Rect(0, 0, Width, Height);
        if (_grip is not null && _app.ClientSize is { Width: > 0, Height: > AppWindow.TitleBarHeight } window) {
            var height = window.Height - AppWindow.TitleBarHeight;
            var scale = Math.Min(window.Width / Width, height / Height);
            whole = new Rect(
                (Width - window.Width / scale) / 2,
                (Height - height / scale) / 2 - AppWindow.TitleBarHeight / scale, window.Width / scale,
                window.Height / scale
            );
        }

        foreach (var part in _filling) {
            (part.Width, part.Height) = (whole.Width, whole.Height);
            SetLeft(part, whole.X);
            SetTop(part, whole.Y);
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
        _spots?.Show(chosen, _app.PrefersStillness);
        _spots?.LookAt(chosen);
        ShowTexts(true);
        ShowSelected();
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
                part.IsFocused || part is ActionButton { Focusable: false, IsPointerOver: true } ||
                (_chosen is not null && LiveValue.ButtonOf(element.Button) == _chosen), _app.PrefersStillness
            );
    }

    /// <param name="all">Also what only changes together with something else.</param>
    private void ShowTexts(bool all) {
        _nextTexts = Environment.TickCount64 + TextPause;
        foreach (var (view, element, text, part) in _pieces) {
            if (text is null || !IsThere(element) || !(all || text.HasClock)) continue;
            var isChosen = element.Button == LiveValue.Chosen;
            var button = isChosen ? _chosen : LiveValue.ButtonOf(element.Button);
            var isEmpty = true;
            view.SymbolOf = button;
            var filled = text.Fill(name => {
                    var value = ValueOf(name, button, isChosen);
                    // A symbol alone says nothing about a button that does nothing.
                    isEmpty &= value.Length == 0 || (name == "symbol" && text.HasMore);
                    return value;
                }
            );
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

    private string ValueOf(string name, PadControl? button, bool isChosen) {
        var type = _app.Library.Shown;
        return name switch {
            "time" => DateTime.Now.ToString("t", CultureInfo.CurrentCulture),
            "date" => DateTime.Now.ToString("D", CultureInfo.CurrentCulture),
            "battery" => _app.Monitor.Battery is { } battery ? $"{battery.Percent} %" : "–",
            "controller" => type.Name,
            "profile" => _app.Library.Current.Name,
            "status" => HomeScreen.StateOf(_app, type),
            "extras" => type.Extras.Count switch {
                0 => "", 1 => Texts.Of("controller.one_extra_button"),
                var count => Texts.Of("controller.extra_buttons", count)
            },
            _ when LiveText.OfButton.Contains(name) => ButtonTexts.Of(_app, name, button, isChosen),
            _ => _app.Studio.Scripts.Of(name[LiveText.Script.Length..])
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
        var id = IdOf(design, element);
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
            if (e.Property == Button.IsPressedProperty) view.Press(button.IsPressed, _app.PrefersStillness);
            else if (e.Property == IsPointerOverProperty) ShowSelected();
        };
        return button;

        void Press() {
            if (setting is not null) {
                _grip!.Toggle(id);
                return;
            }

            view.Press(true, _app.PrefersStillness);
            DispatcherTimer.RunOnce(() => view.Press(false, _app.PrefersStillness), Flash);
            if (element.Action is { } wanted) WindowActions.Run(_app, wanted);
            else if (element.Opens is { } page)
                WindowPages.Open(_app, page, element.Button == LiveValue.Chosen ? _chosen : control);
        }
    }

    /// <param name="Text">Null when nothing in it changes.</param>
    /// <param name="Part">What lies on the canvas: the view, or the button around it.</param>
    private sealed record Piece(ElementView View, Element Element, LiveText? Text, Control Part);
}
