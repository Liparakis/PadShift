using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Overlay;

namespace PadShift.Lab.Shell;

/// <summary>A widget or a menu. Built again after every change, so it keeps no control for long.</summary>
internal abstract class Screen(AppWindow app) {
    // Kept between builds, so a knob slides instead of jumping.
    private readonly Dictionary<string, SwitchView> _switches = [];

    // Kept too, so a list stays where it is when something in it changes.
    private readonly ScrollViewer _scroll = new();

    protected AppWindow App { get; } = app;
    protected Theme Theme => App.Skin;

    public abstract string Title { get; }

    /// <summary>What is focused when the screen is entered, or when the focused control is gone.</summary>
    public abstract string FirstFocus { get; }

    public const double MenuWidth = 560;

    /// <summary>How wide it is as a menu. A wider one has the page to itself, without the controller beside
    /// it.</summary>
    public virtual double Width => MenuWidth;

    /// <summary>Whether its parts have fixed places. It is enlarged as a whole then, instead of adapting.</summary>
    public virtual bool IsFixed => Width > MenuWidth;

    /// <summary>Whether it is one of the main pages, which build all of the window themselves.</summary>
    public virtual bool IsPage => false;

    /// <summary>Whether it is a short list below the button that opened it.</summary>
    public virtual bool IsDropDown => false;

    /// <summary>What makes it the same place as another one of its kind, for finding the way back.</summary>
    public virtual object Identity => GetType();

    /// <summary>The tab it belongs to.</summary>
    public virtual string Tab => App.Tab;

    /// <summary>Whether it only listens to the controller, so that the buttons do nothing else.</summary>
    public virtual bool IsRecording => false;

    public abstract Control Build();

    /// <summary>Called when a dialog is closed or replaced by another.</summary>
    public virtual void Closed() {
    }

    /// <summary>What stands in for the widget while the desk is arranged. Only its name, so nothing competes with the
    /// layout.</summary>
    public virtual Control BuildCard() {
        var name = Text(Title, 20, 0.6);
        name.HorizontalAlignment = HorizontalAlignment.Center;
        return name;
    }

    /// <summary>Leaves the dialog. One step of several goes to the step before it.</summary>
    public virtual void Back() {
        App.Back();
    }

    /// <summary>Returns true when the screen used the command itself.</summary>
    public virtual bool Handle(AppCommand command, string focus) {
        return false;
    }

    /// <summary>Called when one of this screen's controls is focused, to show its details.</summary>
    public virtual void Focused(string id) {
    }

    /// <summary>Called with the controller's state while the window is visible.</summary>
    public virtual void Live(in PadState reading) {
    }

    /// <summary>A key of a keyboard, before it is taken as a command. Returns true when it was used.</summary>
    public virtual bool KeyPressed(Key key, KeyModifiers modifiers) {
        return false;
    }

    /// <summary>Text typed on a keyboard. Returns true when it was used.</summary>
    public virtual bool Typed(string text) {
        return false;
    }

    protected ActionButton Button(string id, ButtonLook look, object content, Action press, string? label = null) {
        if (content is string name) (content, label) = (new SizedText(name, 17), label ?? name);
        return new ActionButton(id, look, Theme, content, press, label)
            { LightsUp = Theme.Style.IsLit && look == ButtonLook.Action };
    }

    /// <summary>A line of a drop-down that does something, below what can be chosen.</summary>
    protected ActionButton MenuStep(string id, string icon, string name, Action press) {
        return Choice(id, Row(12, new IconView(icon, 18), Text(name, 17)), false, press, name);
    }

    protected Border Divider() {
        return new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(14, 0) };
    }

    /// <summary>A round button with only a drawing. Its name is its tooltip.</summary>
    protected ActionButton Tool(string id, string icon, Action press, string label) {
        var button = new ActionButton(id, ButtonLook.Part, Theme, new IconView(icon, 21), press, label)
            { Width = 44, Height = 44 };
        ToolTip.SetTip(button, label);
        return button;
    }

    /// <summary>A list row with a check mark when it is the choice in use.</summary>
    protected ActionButton Choice(
        string id,
        object content,
        bool isChosen,
        Action press,
        string label,
        bool isFilled = true
    ) {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = 24 };
        row.Children.Add(content as Control ?? Text((string) content, 18));
        if (isChosen) {
            var tick = new IconView(Icons.Tick, 20, 2.4);
            Grid.SetColumn(tick, 1);
            row.Children.Add(tick);
        }

        return new ActionButton(id, ButtonLook.Item, Theme, row, press, label)
            { IsChosen = isChosen, IsFilled = isFilled, LightsUp = Theme.Style.IsLit };
    }

    /// <summary>A line of a list to read. It can be selected, so that the controller reaches all of a long
    /// list.</summary>
    public ActionButton ReadOnlyLine(string id, string text) {
        return Choice(id, Text(text, 16), false, () => { }, text);
    }

    /// <summary>What is too long for the window. One for each screen.</summary>
    protected ScrollViewer Scroll(Control content, double height) {
        (_scroll.Parent as Panel)?.Children.Remove(_scroll);
        // The bar lies beside the content, not over it. In a menu that is the edge of the panel.
        var (bar, room) = IsDropDown ? (8, 12) : (20, 20);
        var place = _scroll.Offset;
        content.Margin = new Thickness(0, 0, room, 0);
        // A menu has more above and below its list, and that has to fit too.
        if (!IsFixed && !IsPage) height = Math.Min(height, Math.Max(120, App.Room.Room.Height - 260));
        (_scroll.Content, _scroll.MaxHeight, _scroll.Margin) = (content, height, new Thickness(0, 0, -bar, 0));
        _scroll.AllowAutoHide = true; // The room is there already, so nothing moves when the bar comes.
        // New content starts at the top, and how long it is shows only after the layout.
        _scroll.LayoutUpdated += Return;
        return _scroll;

        void Return(object? sender, EventArgs e) {
            _scroll.LayoutUpdated -= Return;
            _scroll.Offset = place;
        }
    }

    /// <summary>A list row that turns something on or off.</summary>
    protected ActionButton Switch(string id, string name, bool isOn, Action press) {
        var view = Knob(id, isOn);
        Grid.SetColumn(view, 1);
        var row = new Grid {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = 28, Children = { Text(name, 18), view }
        };

        return new ActionButton(
            id, ButtonLook.Quiet, Theme, row, press, Texts.Of(isOn ? "common.is_on" : "common.is_off", name)
        ) {
            IsFilled = true, LightsUp = Theme.Style.IsLit, Padding = new Thickness(Theme.Style.IsLit
                ? 0
                : 14, 9), CornerRadius = new CornerRadius(Theme.Style.Row),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
    }

    /// <summary>
    ///     A row of settings: its name, and on the right what it is set to. The space around it keeps the outline off
    ///     the
    ///     next one.
    /// </summary>
    protected Border SettingRow(string id, string name, Control value, Action press, string label) {
        value.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(value, 1);
        var row = new Grid
            { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { Text(name, 18), value } };
        var button = new ActionButton(id, ButtonLook.Quiet, Theme, row, press, label) {
            IsFilled = true, LightsUp = Theme.Style.IsLit, MinHeight = 39, Padding = Theme.Style.IsLit
                ? default
                : new Thickness(16, 0, 8, 0), CornerRadius = new CornerRadius(Theme.Style.Setting),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        return new Border { Padding = new Thickness(0, 3), Child = button };
    }

    /// <summary>The switch of a row, free to be placed in what is being built.</summary>
    protected SwitchView Knob(string id, bool isOn) {
        if (!_switches.TryGetValue(id, out var view))
            _switches[id] = view = new SwitchView(isOn) { VerticalAlignment = VerticalAlignment.Center };
        (view.Parent as Panel)?.Children.Remove(view);
        view.Set(isOn, App.PrefersStillness);
        return view;
    }

    /// <summary>What the control that plays a role is called on the user's controller.</summary>
    protected static string Name(PadControl role, AppWindow app) {
        return ButtonNames.Of(app.Library.Current.Settings.Controls.ControlFor(role), app.Library.Shown);
    }

    protected GlyphView Glyph(PadControl role, double height = 22) {
        return App.Glyph(role, height);
    }

    protected static TextBlock Text(string text, double size, double opacity = 1) {
        return new SizedText(text, size) {
            Opacity = opacity,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    protected static TextBlock Heading(string text, double size) {
        return new SizedText(text, size) {
            FontWeight = FontWeight.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
    }

    protected static StackPanel Row(double spacing, params Control[] children) {
        return Stack(Orientation.Horizontal, spacing, children);
    }

    protected static StackPanel Column(double spacing, params Control[] children) {
        return Stack(Orientation.Vertical, spacing, children);
    }

    private static StackPanel Stack(Orientation orientation, double spacing, Control[] children) {
        var stack = new StackPanel { Orientation = orientation, Spacing = spacing };
        if (orientation == Orientation.Horizontal) {
            foreach (var child in children) child.VerticalAlignment = VerticalAlignment.Center;
        }

        stack.Children.AddRange(children);
        return stack;
    }
}
