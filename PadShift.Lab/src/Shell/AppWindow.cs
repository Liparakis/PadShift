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
using PadShift.Lab.Profiles;
using PadShift.Lab.Storage;
using PadShift.Lab.Studio;
using PadShift.Lab.Updates;
using PadShift.Platform.Windows.Actions;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Shell;

/// <summary>
/// PadShift's own window: the connected controller and widgets on one desk, which the user arranges. Everything is on
/// this one screen, and works with the controller, the keyboard, or the mouse alone.
/// </summary>
/// <remarks>
/// UI thread only, except <see cref="RequestCommand"/>. Sizes and room are up to <see cref="Room"/>.
/// </remarks>
internal sealed class AppWindow : Window {
    public const double TitleBarHeight = 32;

    // Often enough that a crash loses at most this much of a change.
    private static readonly TimeSpan SaveInterval = TimeSpan.FromMilliseconds(500);

    private readonly LabFolder _folder;
    private readonly Action _openTools;
    private readonly WindowButtons _windowButtons;
    private readonly Panel _windowButtonLayer = new() {
        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
        Background = Brushes.Transparent, Margin = new Thickness(8) // Room for the outline.
    };

    private bool _isClearing;
    private readonly Panel _body = new();
    private readonly DialogStage _stage = new();
    private readonly FocusLight _light = new();
    private readonly ToastView _toast = new();
    private readonly DispatcherTimer _saveTimer;
    // It only runs while the window can be seen, and only draws what changed.
    private readonly DispatcherTimer _liveTimer;
    private readonly HashSet<Key> _heldKeys = [];
    private readonly OpenScreens _screens;
    private Screen _current;
    private string _focus;
    private string _focusBeforeWindowButtons = "";
    private int _shownProblems;
    private readonly HabitKeeper _habits;
    public CalibrationHistory Calibrations { get; }
    public SkinShelf Skins { get; }
    public StudioHost Studio { get; }
    private volatile Tuple<SessionState, Abilities>? _shownState;

    public AppWindow(
        LabSession session,
        ProfileLibrary library,
        LabFolder folder,
        List<string> problems,
        PadMonitor monitor,
        UserActions actions,
        Action<CustomAction> tryAction,
        Func<CustomAction, string> readAction,
        Action openTools
    ) {
        (Session, Library, _folder, Problems, Monitor, Actions, TryAction, _openTools) = (session, library, folder,
            problems, monitor, actions, tryAction, openTools);
        _habits = new HabitKeeper(session.Habits, folder, problems);
        Calibrations = new CalibrationHistory(folder.Root);
        Skins = new SkinShelf(folder, problems);
        Skin = Skins.Load();
        Studio = new StudioHost(folder, problems, actions, readAction);
        // The title still names the window in the taskbar, for switching windows, and for screen readers.
        Title = "PadShift";
        ExtendClientAreaToDecorationsHint = true;
        // Any height makes Windows paint a solid strip there. The handles below do its work.
        ExtendClientAreaTitleBarHeightHint = 0;
        WindowDrawnDecorations.SetTitleBarDecorations(this, TitleBarDecorations.None);
        (Width, Height, MinWidth, MinHeight) = (1280, 760, 800, 480);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Desk = new Desk(this, new LayoutShelf(folder.Root, problems));
        _screens = new OpenScreens(this);
        _current = Desk.Home;
        _focus = _current.FirstFocus;
        _windowButtons = new WindowButtons(this);
        _windowButtonLayer.PointerExited += (_, _) => LeaveWindowButtons();
        _ = new DeskPointer(this, Desk);
        Room = new WindowSheet(this, Desk, new ViewShelf(folder.Root, problems), Draw, _stage, _toast);
        _body.Children.AddRange(
            [
                new WallpaperView(this), .. WindowLook.Handles(TitleBarHeight),
                Room, _windowButtonLayer, _light
            ]
        );
        Content = _body;
        _saveTimer = new DispatcherTimer { Interval = SaveInterval };
        _saveTimer.Tick += (_, _) => Save();
        _saveTimer.Start();
        _liveTimer = LiveClock.For(this, Pace, ShowLive);

        AddHandler(KeyDownEvent, OnKeyPressed, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, e) => _heldKeys.Remove(e.Key), RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnTyped, RoutingStrategies.Tunnel);
        _ = new PointerFocus(this);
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

    /// <summary>How large everything is, and how much room a page has.</summary>
    public WindowSheet Room { get; }

    public DrawingPace Pace { get; } = new(TimeProvider.System, () => Environment.CpuUsage.TotalTime);
    public LabSession Session { get; }
    public ProfileLibrary Library { get; }
    public List<string> Problems { get; }
    public Theme Skin { get; private set; }
    public UpdateChoice? Updates { get; init; }
    public Speech.VoiceFeature? Voice { get; set; }
    public LanguageShelf? Languages { get; init; }
    public RestShelf? Rest { get; init; }
    public ActionRunner? Runner { get; init; }
    public PadMonitor Monitor { get; }
    public UserActions Actions { get; }

    /// <summary>Runs a script in a window that shows its output.</summary>
    public Action<CustomAction> TryAction { get; }

    /// <summary>True when the user turned movement off, here or in Windows. The window then keeps still too.</summary>
    public bool PrefersStillness => Session.Settings.HighlightAnimationMs <= 0 || SystemMotion.IsReduced;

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
        // Nothing is seen now, so everything drawn can go. Reveal builds it again, but not the page behind a menu.
        Content = null;
        Desk.Sheet.Children.Clear();
        _stage.Clear();
        ControllerImages.Release();
        Studio.Pictures.Clear();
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
    /// <param name="block">The ID of the one to pick up right away.</param>
    public void Arrange(string? block = null) => _screens.Arrange(block);

    /// <summary>Where everything is on the front page.</summary>
    public Desk Desk { get; }

    /// <summary>Changes what is on the front page. Its screens are made again.</summary>
    public void Change(Action<Desk> change) {
        change(Desk);
        _current = Desk.Home;
    }

    public void Undo() {
        if (Library.Undo() is { } what) Toast(Texts.Of("app_window.undone", what));
    }

    public void UseTheme(Theme theme) {
        Skin = theme;
        Skins.Keep(theme);
        Draw();
    }

    public Layout Layout => Desk.Layout;

    /// <summary>The tab of the page that is open.</summary>
    public string Tab => _screens.Page?.Tab ?? Dialogs.Pages.Controller;
    public void UseLayout(Layout layout) {
        Desk.Use(layout);
        (_current, _screens.FrontFocus) = (Desk.Home, Desk.Home.FirstFocus);
        UseTheme(Skin);
    }

    private Screen? Dialog => _screens.Shown;
    public string CurrentFocus => _focus;

    /// <summary>How the open screen was reached.</summary>
    public IReadOnlyList<Trail.Step> Way => _screens.Way;

    /// <param name="way">How it was reached before, when it is opened again.</param>
    public void Open(Screen dialog, IReadOnlyList<Trail.Step>? way = null) {
        _toast.Hide();
        _screens.Open(dialog, way);
    }

    /// <summary>Goes back to the screen before.</summary>
    /// <param name="focus">What to focus when that is the front page.</param>
    public void Back(string? focus = null) => _screens.Back(focus);

    /// <summary>Goes back to the page a menu was opened from, or to the front page.</summary>
    public void CloseDialog(string? focus = null, bool toFront = false) => _screens.Close(focus, toFront);

    /// <summary>Picks up what a control does, to put it on another one.</summary>
    public void PickUp(PadControl control) {
        CloseDialog();
        Desk.Home.PickUp(control);
    }

    public void Toast(string text) => _toast.Show(text);

    public void Draw() => Draw(_focus);

    /// <summary>Builds everything again and focuses the control with this ID, or the screen's first one.</summary>
    public void Draw(string focus) {
        if (Content is null) return;
        _shownState = Tuple.Create(Session.View.State, Session.Abilities);
        // Every menu is a page of its own. Only a drop-down has the front page behind it.
        var isFront = _screens.IsFront;
        TextElement.SetForeground(_body, Skin.Ink);
        FontFamily = new FontFamily(Skin.Style.Font);
        Tint.Use(_body, Skin);
        WindowLook.Use(this, _body, Skin);
        RequestedThemeVariant = Skin.Variant;
        _toast.Use(Skin, PrefersStillness);

        // Removing the focused control makes Avalonia focus another one that is about to go too.
        _isClearing = true;
        if (isFront) Desk.Build();
        Room.ShowFront(Desk.Adapts, isFront);
        _stage.Show(Dialog, this, _light.BoxIn(_stage));
        _windowButtonLayer.Children.Clear();
        _isClearing = false;
        _windowButtonLayer.Children.Add(_windowButtons.Build());
        Desk.Sheet.IsEnabled = Dialog is null;
        // Drawing it again behind a page with every step made the menus lag.
        Desk.Sheet.IsVisible = isFront;

        // Lists only contain their rows after a layout pass, and focus needs the rows.
        UpdateLayout();
        if (!Focus(focus) && !Focus((Dialog ?? _current).FirstFocus) && Reachable().FirstOrDefault() is { } first)
            Focus(first.Id);
        if (Dialog is null) ShowCurrent();
        ShowNewProblems();
    }

    public bool Focus(string id) {
        if (Reachable(WindowButtons.Owns(id)).FirstOrDefault(b => b.Id == id) is not { } button) return false;
        var before = _focus;
        button.Focus();
        // A screen that hears about it may move the focus on, or back to where it was.
        if (_focus == before && (FocusManager?.GetFocusedElement() as ActionButton)?.Id != before) _focus = id;
        return true;
    }

    /// <summary>Selects what was selected before a window button. A elsewhere must not close the window.</summary>
    public void LeaveWindowButtons() {
        if (WindowButtons.Owns(_focus) && !Focus(_focusBeforeWindowButtons)) Focus((Dialog ?? Desk.Home).FirstFocus);
    }

    // The widget in use stands out, and the eyes look at it.
    private void ShowCurrent() {
        Desk.ShowCurrent(_current);
        if (_current == Desk.Home || _current == _windowButtons) return;
        Vector way = Desk.BoundsOf(_current).Center - Desk.BoundsOf(Desk.Home).Center;
        Desk.Home.LookAway(way / Math.Max(1, way.Length));
    }

    private void Cycle(int direction) {
        var order = Desk.Order.ToList();
        Focus(order[(order.IndexOf(_current) + direction + order.Count) % order.Count].FirstFocus);
    }

    private void ShowLive() {
        var reading = Library.Shown == Library.Connected ? Monitor.Latest : default;
        foreach (var piece in Desk.Shown) piece.Screen.Live(reading);
        _light.Follow(PrefersStillness);
        _stage.Live(reading);
        // Behind another window the buttons belong to that one.
        if (Dialog?.IsRecording != true || IsActive) Dialog?.Live(reading);
        Session.IsRecording = Dialog?.IsRecording == true;
    }

    private void Execute(AppCommand command) {
        if (PointerFocus.Returns(this, command)) return;
        var screen = Dialog ?? _current;
        if (Dialog is null && Desk.Handle(command, _focus) ||
            !Desk.IsArranging && !WindowButtons.Owns(_focus) && screen.Handle(command, _focus)) return;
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
            case AppCommand.Back when Dialog is not null:
            case AppCommand.Controllers when Dialog is ControllersDialog:
                Dialog.Back();
                break;
            case AppCommand.Back:
                Focus(Desk.Home.FirstFocus);
                break;
            case AppCommand.PreviousWidget when Dialog is null:
                Cycle(-1);
                break;
            case AppCommand.NextWidget when Dialog is null:
                Cycle(1);
                break;
            case AppCommand.Controllers when Dialog is null:
                Open(new ControllersDialog(this));
                break;
            case AppCommand.Undo when Dialog is null:
                Undo();
                break;
        }
    }

    private void Move(int right, int down) {
        // The D-pad leaves the window buttons, but only the pointer goes to them.
        var buttons = Reachable(WindowButtons.Owns(_focus)).ToList();
        var from = buttons.FindIndex(b => b.Id == _focus);
        if (from < 0) {
            Focus((Dialog ?? _current).FirstFocus);
            return;
        }

        if (FocusNavigator.Next(buttons, this, from, right, down) is not { } next) return;
        Focus(next.Id);
        FocusNavigator.Reveal(next);
    }

    private IEnumerable<ActionButton> Reachable(bool withWindowButtons = false) {
        Visual layer = Dialog is null ? Desk.Sheet : _stage.Front;
        var visuals = layer.GetVisualDescendants();
        if (withWindowButtons) visuals = visuals.Concat(_windowButtonLayer.GetVisualDescendants());
        return visuals.OfType<ActionButton>().Where(b => b.Focusable && b.IsEffectivelyEnabled && FocusNavigator.IsShown(b, this));
    }

    private void OnFocused(object? sender, RoutedEventArgs e) {
        if (_isClearing || e.Source is not ActionButton button) return;
        var isWindowButton = WindowButtons.Owns(button.Id);
        if (isWindowButton && !WindowButtons.Owns(_focus)) _focusBeforeWindowButtons = _focus;
        _focus = button.Id;
        _light.Show(button, Dialog is null ? _body : _stage, PrefersStillness);
        if (Dialog is not null) {
            Dialog.Focused(button.Id);
            return;
        }

        // The bar for arranging belongs to no widget.
        if (isWindowButton) _current = _windowButtons;
        else if (Desk.PieceOf(button) is { } piece) _current = piece.Screen;
        if (Desk.IsArranging) {
            ShowCurrent();
            return;
        }

        if (_current != Desk.Home && Desk.Home.Drop()) {
            Draw(button.Id);
            return;
        }

        _current.Focused(button.Id);
        ShowCurrent();
    }

    private void OnKeyPressed(object? sender, KeyEventArgs e) {
        if (Dialog?.KeyPressed(e.Key, e.KeyModifiers) == true) {
            e.Handled = true;
            return;
        }

        if (KeyCommands.Find(e.Key, e.KeyModifiers, Dialog is not null) is not { } command) return;
        e.Handled = true;

        // Holding a direction repeats it. Holding anything else does not.
        if (!_heldKeys.Add(e.Key) && command > AppCommand.Right) return;
        Execute(command);
    }

    private void OnTyped(object? sender, TextInputEventArgs e) {
        if (e.Text is { Length: > 0 } text && Dialog?.Typed(text) == true) e.Handled = true;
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
