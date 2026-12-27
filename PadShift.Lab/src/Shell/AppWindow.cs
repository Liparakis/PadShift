using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Actions;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Widgets;
using PadShift.Lab.Profiles;
using PadShift.Lab.Storage;
using PadShift.Lab.Updates;

namespace PadShift.Lab.Shell;

/// <summary>
/// PadShift's own window: the connected controller and widgets on one desk, which the user arranges. Everything is on
/// this one screen, and works with the controller, the keyboard, or the mouse alone.
/// </summary>
/// <remarks>
/// UI thread only, except <see cref="RequestCommand"/>. The screen is laid out on a 1280 by 720 sheet that
/// is scaled to the window, so it is as readable from a couch as it is on a desk.
/// </remarks>
internal sealed class AppWindow : Window {
    private const double MistStrength = 0.55;

    public const double TitleBarHeight = 32;

    // Often enough that a crash loses at most this much of a change.
    private static readonly TimeSpan SaveInterval = TimeSpan.FromMilliseconds(500);

    // As smooth as most displays. It only runs while the window can be seen, and only draws what changed.
    private static readonly TimeSpan LiveInterval = TimeSpan.FromMilliseconds(16);

    private readonly LabFolder _folder;
    private readonly Action _openTools;
    private readonly ControllerWidget _controller;
    private readonly Desk _desk;
    private readonly WindowButtons _windowButtons;

    private readonly Panel _windowButtonLayer = new() {
        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
        Background = Brushes.Transparent
    };

    private bool _isClearing;
    private readonly Panel _body = new();
    private readonly DialogStage _stage = new();
    private readonly FocusLight _light = new();
    private readonly Mist _mist;
    private readonly ToastView _toast = new();
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _liveTimer;
    private readonly HashSet<Key> _heldKeys = [];
    private Screen? _dialog;
    private Screen _current;
    private string _focus;
    private string _focusBeforeDialog = "";
    private string _focusBeforeWindowButtons = "";
    private Point? _pointer;
    private int _shownProblems;
    private readonly HabitKeeper _habits;
    public CalibrationHistory Calibrations { get; }
    private volatile Tuple<SessionState, Abilities>? _shownState;

    public AppWindow(
        LabSession session,
        ProfileLibrary library,
        LabFolder folder,
        List<string> problems,
        PadMonitor monitor,
        UserActions actions,
        Action<CustomAction> tryAction,
        Action openTools
    ) {
        (Session, Library, _folder, Problems, Monitor, Actions, TryAction, _openTools) = (session, library, folder,
            problems, monitor, actions, tryAction, openTools);
        _habits = new HabitKeeper(session.Habits, folder, problems);
        Calibrations = new CalibrationHistory(folder.Root);
        var (name, accent, isGlass) = folder.LoadTheme(problems);
        Skin = Shell.Theme.Of(name, accent, isGlass);
        // The title still names the window in the taskbar, for switching windows, and for screen readers.
        Title = "PadShift";
        ExtendClientAreaToDecorationsHint = true;
        // Any height makes Windows paint a solid strip there. The handles below move and resize the window instead.
        ExtendClientAreaTitleBarHeightHint = 0;
        WindowDrawnDecorations.SetTitleBarDecorations(this, TitleBarDecorations.None);
        (Width, Height, MinWidth, MinHeight) = (1280, 760, 800, 480);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Bahnschrift, Segoe UI");
        _current = _controller = new ControllerWidget(this);
        _focus = _controller.FirstFocus;
        // From the back to the front.
        _desk = new Desk(
            this, folder,
            [
                new Piece(
                    "controller", _controller, ControllerWidget.Size, new Place(140, 22), HasFrame: false,
                    Inset: ControllerWidget.Surroundings
                ),
                new Piece("movement", new MovementWidget(this), new Size(322, 186), new Place(40, 506)),
                new Piece("pointer", new FeelWidget(this), new Size(518, 186), new Place(381, 506)),
                new Piece("profiles", new ProfilesWidget(this), new Size(322, 186), new Place(918, 506)),
                // Arranging starts here, so it always stays.
                new Piece(
                    "tools", new ToolsWidget(this), new Size(330, 44), new Place(930, 14), HasFrame: false,
                    CanHide: false
                ),
            ]
        );
        _windowButtons = new WindowButtons(this);
        _windowButtonLayer.PointerExited += (_, _) => LeaveWindowButtons();
        _ = new DeskPointer(this, _desk, _controller);
        var sheet = new Panel {
            Width = DeskLayout.Sheet.Width, Height = DeskLayout.Sheet.Height,
            Children = { _desk.Sheet, _desk.Drag, _stage, _toast }
        };
        var handle = new Border
            { Height = TitleBarHeight, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent };
        WindowDecorationProperties.SetElementRole(handle, WindowDecorationsElementRole.TitleBar);
        var edge = new Border
            { Height = 5, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent };
        WindowDecorationProperties.SetElementRole(edge, WindowDecorationsElementRole.ResizeN);
        _mist = new Mist(problems);
        _body.Children.AddRange(
            [
                new WallpaperView(this), _mist, handle, edge,
                new Viewbox { Child = sheet, Margin = new Thickness(0, TitleBarHeight, 0, 0) }, _windowButtonLayer,
                _light
            ]
        );
        Content = _body;
        _saveTimer = new DispatcherTimer { Interval = SaveInterval };
        _saveTimer.Tick += (_, _) => Save();
        _saveTimer.Start();
        _liveTimer = new DispatcherTimer { Interval = LiveInterval };
        _liveTimer.Tick += (_, _) => ShowLive();

        AddHandler(KeyDownEvent, OnKeyPressed, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, e) => _heldKeys.Remove(e.Key), RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnTyped, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel);
        AddHandler(GotFocusEvent, OnFocused);
        Activated += (_, _) => session.IsAppInFront = true;
        Deactivated += (_, _) => {
            session.IsAppInFront = false;
            _heldKeys.Clear();
        };
        Opened += (_, _) => {
            Draw();
            _liveTimer.Start();
        };
        Closing += (_, e) => {
            Save();
            SaveHabits();
            if (!StaysInTray() || e.CloseReason != WindowCloseReason.WindowClosing) return;
            e.Cancel = true;
            PutAway();
        };
        session.ViewChanged += OnSessionChanged;
        library.Changed += Draw;
        Draw();
    }

    public LabSession Session { get; }
    public ProfileLibrary Library { get; }
    public List<string> Problems { get; }
    public Theme Skin { get; private set; }
    public UpdateChoice? Updates { get; init; }
    public Speech.VoiceFeature? Voice { get; set; }
    public LanguageShelf? Languages { get; init; }
    public PadMonitor Monitor { get; }
    public UserActions Actions { get; }

    /// <summary>Runs a script in a window that shows its output.</summary>
    public Action<CustomAction> TryAction { get; }

    /// <summary>True when the user turned movement in the overlay off. The window then keeps still too.</summary>
    public bool PrefersStillness => Session.Settings.HighlightAnimationMs <= 0;

    /// <summary>Safe from any thread.</summary>
    public void RequestCommand(AppCommand command) => Dispatcher.UIThread.Post(() => Execute(command));

    public void ToggleShown() {
        if (IsActive) PutAway();
        else Reveal();
    }

    /// <summary>Asked before the window is minimized or closed. True only while an icon can bring it back.</summary>
    public Func<bool> StaysInTray { get; set; } = () => false;

    /// <summary>The window was hidden, and only the icon is left.</summary>
    public event Action? PutAwayInTray;

    /// <summary>Hides the window in the tray, or minimizes it when there is no icon.</summary>
    public void PutAway() {
        if (!StaysInTray()) {
            WindowState = WindowState.Minimized;
            return;
        }

        Hide();
        // Nothing is seen now, so everything drawn can go. Reveal builds it again.
        Content = null;
        ControllerImages.Release();
        PutAwayInTray?.Invoke();
    }

    public void Reveal() {
        Content ??= _body;
        if (!IsVisible) Draw();
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;

        // Windows may refuse to give focus to a program in the background. The window is then at least visible.
        Topmost = true;
        Activate();
        Topmost = false;
    }

    /// <summary>The button that plays a role on the connected controller.</summary>
    public GlyphView Glyph(PadControl role, double height) =>
        new(Library.Active.Settings.Controls.ControlFor(role), Library.Connected.Symbols, height);

    public void OpenTools() => _openTools();

    /// <summary>Lets the widgets be moved, resized, and hidden without a pointer.</summary>
    public void Arrange() => _desk.StartArranging(_current);

    public void Undo() {
        if (Library.Undo() is { } what) Toast(Texts.Of("app_window.undone", what));
    }

    public void UseTheme(Theme theme) {
        Skin = theme;
        _folder.KeepTheme(theme, Problems);
        Draw();
    }

    public void Open(Screen dialog) {
        if (_dialog is null) _focusBeforeDialog = _focus;
        _dialog?.Closed();
        _dialog = dialog;
        _toast.Hide();
        Draw(dialog.FirstFocus);
    }

    public void CloseDialog(string? focus = null) {
        var closed = _dialog;
        _dialog = null;
        closed?.Closed();
        Draw(focus ?? _focusBeforeDialog);
    }

    /// <summary>Picks up what a control does, to put it on another one.</summary>
    public void PickUp(PadControl control) {
        CloseDialog();
        _controller.PickUp(control);
    }

    public void Toast(string text) => _toast.Show(text);

    public void Draw() => Draw(_focus);

    /// <summary>Builds everything again and focuses the control with this ID, or the screen's first one.</summary>
    public void Draw(string focus) {
        if (Content is null) return;
        _shownState = Tuple.Create(Session.View.State, Session.Abilities);
        TextElement.SetForeground(_body, Skin.Ink);
        Tint.Use(_body, Skin);
        WindowLook.Use(this, _body, Skin);
        RequestedThemeVariant = Skin.Variant;
        _mist.Opacity = Skin.IsGlass ? 0 : MistStrength;
        if (!Skin.IsGlass) _mist.Use(Skin.Foreground);
        _toast.Use(Skin, PrefersStillness);

        // Removing the focused control makes Avalonia focus another one that is about to go too.
        _isClearing = true;
        _desk.Build();
        _stage.Show(_dialog, Skin, () => CloseDialog(), _light.CenterIn(_stage), PrefersStillness);
        _windowButtonLayer.Children.Clear();
        _isClearing = false;
        _windowButtonLayer.Children.Add(_windowButtons.Build());
        _desk.Sheet.IsEnabled = _dialog is null;
        WindowLook.Frost(_desk.Sheet, _dialog is not null && Skin.IsGlass);

        // Lists only contain their rows after a layout pass, and focus needs the rows.
        UpdateLayout();
        if (!Focus(focus) && !Focus((_dialog ?? _current).FirstFocus) && Reachable().FirstOrDefault() is { } first)
            Focus(first.Id);
        if (_dialog is null) ShowCurrent();
        ShowNewProblems();
    }

    public bool Focus(string id) {
        if (Reachable(WindowButtons.Owns(id)).FirstOrDefault(b => b.Id == id) is not { } button) return false;
        var before = _focus;
        button.Focus();
        if (_focus == before) _focus = id; // If not, a screen heard about it and may have moved the focus on.
        return true;
    }

    /// <summary>Selects what was selected before the pointer went to a window button. Nobody should close the window by pressing A elsewhere.</summary>
    public void LeaveWindowButtons() {
        if (WindowButtons.Owns(_focus) && !Focus(_focusBeforeWindowButtons)) Focus((_dialog ?? _controller).FirstFocus);
    }

    // The widget in use stands out, and the eyes look at it.
    private void ShowCurrent() {
        _desk.ShowCurrent(_current);
        if (_current == _controller || _current == _windowButtons) return;
        Vector way = _desk.BoundsOf(_current).Center - _desk.BoundsOf(_controller).Center;
        _controller.LookAway(way / Math.Max(1, way.Length));
    }

    private void Cycle(int direction) {
        var order = _desk.Order;
        var index = order.ToList().IndexOf(_current);
        Focus(order[(index + direction + order.Count) % order.Count].FirstFocus);
    }

    private void ShowLive() {
        var reading = Library.Shown == Library.Connected ? Monitor.Latest : default;
        foreach (var piece in _desk.Shown) piece.Screen.Live(reading);
        _light.Follow(PrefersStillness);
        // Behind another window the buttons belong to that one.
        if (_dialog?.IsRecording != true || IsActive) _dialog?.Live(reading);
        Session.IsRecording = _dialog?.IsRecording == true;
    }

    private void Execute(AppCommand command) {
        var screen = _dialog ?? _current;
        if (_dialog is null && _desk.Handle(command, _focus) ||
            !_desk.IsArranging && !WindowButtons.Owns(_focus) && screen.Handle(command, _focus)) return;
        switch (command) {
            case AppCommand.Up:
                Move(0, -1);
                break;
            case AppCommand.Down:
                Move(0, 1);
                break;
            case AppCommand.Left:
                Move(-1, 0);
                break;
            case AppCommand.Right:
                Move(1, 0);
                break;
            case AppCommand.Accept:
                Reachable(WindowButtons.Owns(_focus)).FirstOrDefault(b => b.Id == _focus)?.Press();
                break;
            case AppCommand.Back when _dialog is not null:
            case AppCommand.Controllers when _dialog is ControllersDialog:
                _dialog.Back();
                break;
            case AppCommand.Back:
                Focus(_controller.FirstFocus);
                break;
            case AppCommand.PreviousWidget when _dialog is null:
                Cycle(-1);
                break;
            case AppCommand.NextWidget when _dialog is null:
                Cycle(1);
                break;
            case AppCommand.Controllers when _dialog is null:
                Open(new ControllersDialog(this));
                break;
            case AppCommand.Undo when _dialog is null:
                Undo();
                break;
        }
    }

    private void Move(int right, int down) {
        // The D-pad leaves the window buttons and the X of a screen, but only the pointer goes to them.
        var buttons = Reachable(WindowButtons.Owns(_focus)).Where(b => b.Id != DialogCard.CloseId || b.Id == _focus)
                                                           .ToList();
        var from = buttons.FindIndex(b => b.Id == _focus);
        if (from < 0) {
            Focus((_dialog ?? _current).FirstFocus);
            return;
        }

        var boxes = buttons.ConvertAll(b =>
            b.TransformToVisual(this) is { } place ? new Rect(b.Bounds.Size).TransformToAABB(place) : default
        );
        if (FocusNavigator.Next(boxes, from, right, down) is { } next) Focus(buttons[next].Id);
    }

    private IEnumerable<ActionButton> Reachable(bool withWindowButtons = false) {
        Visual layer = _dialog is null ? _desk.Sheet : _stage.Front;
        var visuals = layer.GetVisualDescendants();
        if (withWindowButtons) visuals = visuals.Concat(_windowButtonLayer.GetVisualDescendants());
        return visuals.OfType<ActionButton>().Where(b => b.Focusable && b.IsEffectivelyEnabled);
    }

    private void OnFocused(object? sender, RoutedEventArgs e) {
        if (_isClearing || e.Source is not ActionButton button) return;
        var isWindowButton = WindowButtons.Owns(button.Id);
        if (isWindowButton && !WindowButtons.Owns(_focus)) _focusBeforeWindowButtons = _focus;
        _focus = button.Id;
        _light.Show(button, _dialog is null ? _body : _stage, PrefersStillness);
        if (_dialog is not null) {
            _dialog.Focused(button.Id);
            return;
        }

        // The bar for arranging belongs to no widget.
        if (isWindowButton) _current = _windowButtons;
        else if (_desk.PieceOf(button) is { } piece) _current = piece.Screen;
        if (_desk.IsArranging) {
            ShowCurrent();
            return;
        }

        if (_current != _controller && _controller.Drop()) {
            Draw(button.Id);
            return;
        }

        _current.Focused(button.Id);
        ShowCurrent();
    }

    // Only a pointer that really moved takes the focus. A page that is built again below a resting one does not.
    private void OnPointerMoved(object? sender, PointerEventArgs e) {
        var position = e.GetPosition(this);
        var isFirst = _pointer is null;
        if (_pointer == position) return;
        _pointer = position;
        if (!isFirst &&
            (e.Source as Visual)?.FindAncestorOfType<ActionButton>(true) is
            { IsFocused: false, IsEffectivelyEnabled: true } button &&
            (button.Focusable || button.StandsFor is not null)) Focus(button.StandsFor ?? button.Id);
    }

    private void OnKeyPressed(object? sender, KeyEventArgs e) {
        if (_dialog?.KeyPressed(e.Key, e.KeyModifiers) == true) {
            e.Handled = true;
            return;
        }

        if (KeyCommands.Find(e.Key, e.KeyModifiers, _dialog is not null) is not { } command) return;
        e.Handled = true;

        // Holding a direction repeats it. Holding anything else does not.
        if (!_heldKeys.Add(e.Key) && command > AppCommand.Right) return;
        Execute(command);
    }

    private void OnTyped(object? sender, TextInputEventArgs e) {
        if (e.Text is { Length: > 0 } text && _dialog?.Typed(text) == true) e.Handled = true;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property != WindowStateProperty && change.Property != IsVisibleProperty ||
            _liveTimer is null) return;
        _liveTimer.IsEnabled = IsVisible && WindowState != WindowState.Minimized;
        // Minimized from outside, such as by its taskbar button. It is asked again later, since showing it passes
        // through here too.
        if (!_liveTimer.IsEnabled && StaysInTray())
            Dispatcher.UIThread.Post(() => {
                    if (IsVisible && WindowState == WindowState.Minimized) PutAway();
                }
            );
        Draw();
    }

    // Raised on the input thread, often many times a second.
    private void OnSessionChanged() {
        if (_shownState is { } shown && shown.Item1 == Session.View.State && shown.Item2 == Session.Abilities) return;
        _shownState = Tuple.Create(Session.View.State, Session.Abilities);
        Dispatcher.UIThread.Post(() => {
                Library.Sync();
                Draw();
            }
        );
    }

    private void Save() {
        Library.Sync();
        Library.Flush();
        _habits.SaveIfDue();
        _folder.KeepKeyboard(Session.KeyboardChoice, Problems);
        ShowNewProblems();
    }

    public void SaveHabits() => _habits.Save();

    /// <summary>Shows how PadShift can fit itself to the user.</summary>
    public void OpenTuning() {
        if (!IsActive) ToggleShown();
        Open(new TuneDialog(this));
    }

    private void ShowNewProblems() {
        if (Problems.Count == _shownProblems) return;
        _shownProblems = Problems.Count;
        Toast(Problems[^1]);
    }
}
