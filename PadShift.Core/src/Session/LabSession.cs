using System.Numerics;
using PadShift.Core.Actions;
using PadShift.Core.Diagnostics;
using PadShift.Core.Discovery;
using PadShift.Core.Habits;
using PadShift.Core.Input;
using PadShift.Core.Motion;
using PadShift.Core.Navigation;
using PadShift.Core.Scene;
using PadShift.Core.Settings;
using PadShift.Core.Typing;
using PadShift.Core.Windowing;

namespace PadShift.Core.Session;

/// <summary>
/// Turns controller readings into desktop actions. The heart of the interaction lab.
/// </summary>
/// <remarks>
/// <para><see cref="Update"/> runs on the input thread and never waits. <see cref="Settings"/>,
/// <see cref="Abilities"/>, and <see cref="ToggleStopped"/> may be used from any thread and take effect on the
/// next update. Events are raised on the input thread.</para>
/// <para>There is one pointer. Choosing a target moves the pointer onto it, and moving the pointer
/// by any other means, including the real mouse, drops the choice.</para>
/// </remarks>
public sealed class LabSession {
    private const double MaximumStep = 0.05;
    private const float LandingTolerance = 2.5f, PrecisePull = 0.3f;

    private readonly IDesktop _desktop;
    private readonly IDiscovery _discovery;
    private readonly LayerArbiter _input = new();
    private readonly TriggerSwitch _trigger = new();
    private readonly ButtonActions _buttons;
    private readonly ControlRemapper _remapper = new();
    private readonly DirectionControls _directions;
    private readonly PointerMotion _motion = new();
    private readonly ClickStabilizer _stabilizer = new();
    private readonly PointerAssist _assist;
    private readonly HabitTracker _habits;
    private readonly HighlightChooser _highlight = new();
    private readonly OnScreenKeyboard _keyboard;
    private readonly QuickMenu _menu = new();
    private readonly Wheels _wheels;
    private readonly WindowManipulation _windows = new();
    private readonly ScrollMotion _scroll = new();
    private readonly SessionGate _gate = new();
    private readonly ClickController _clicks;
    private readonly OwnWindow _ownWindow = new();
    private readonly SequencePlayer _sequence;
    private readonly PointerWatch _watch;
    private readonly ViewBoard _board;

    private volatile LabSettings _settings = LabSettings.Default;
    private volatile int _abilities;
    private ControlMap _controls = ControlMap.Default;
    private bool _inApp, _wasRecording;
    private volatile PracticeTarget? _practice;
    private int _toggleRequested, _rumbleTried;
    private string? _announcement;
    private double _now;
    private Vector2 _pointer;
    private Vector2 _landing;
    private Target? _focus;
    private double _lastTargetUse = double.NegativeInfinity;
    private UsageCounts _usage = new(0, 0, 0, 0);

    public LabSession(IDesktop desktop, IDiscovery discovery, LabTimings timings) {
        _desktop = desktop;
        _discovery = discovery;
        Timings = timings;
        _board = new ViewBoard(() => ViewChanged?.Invoke());
        _sequence = new SequencePlayer(Carry);
        _watch = new PointerWatch(desktop);
        _directions = new DirectionControls(discovery, timings);
        _clicks = new ClickController(desktop, discovery, timings);
        _buttons = new ButtonActions(
            desktop, Run, Notify,
            () => !_inApp && !_clicks.IsHeld && PlainSpot.IsAt(
                discovery.Current, _pointer, _settings.WindowHandleHeight
            )
        );
        _wheels = new Wheels(desktop, _menu, text => Notify(text, NoticeKind.Info));
        _keyboard = new OnScreenKeyboard(desktop);
        _habits = new HabitTracker(Habits);
        _assist = new PointerAssist(discovery, _habits);
    }

    public LabTimings Timings { get; }
    public LabView View => _board.View;
    public UsageCounts Usage => Volatile.Read(ref _usage);

    public LabSettings Settings {
        get => _settings;
        set => _settings = value;
    }

    public Abilities Abilities {
        get => (Abilities) _abilities;
        set => _abilities = (int) value;
    }

    /// <summary>A target in PadShift's own window that acts like an item of an app, to measure how the user hits it.</summary>
    public PracticeTarget? Practice {
        get => _practice;
        set => _practice = value;
    }

    /// <summary>How the user likes to type. The controller changes it, and the app saves it.</summary>
    public KeyboardChoice KeyboardChoice {
        get => _keyboard.Choice;
        set => _keyboard.Choice = value;
    }

    /// <summary>What was learned about the user. Shared with the app, which saves it.</summary>
    public HabitMemory Habits { get; } = new();

    /// <summary>
    /// True while PadShift's own window has focus. While the pointer is on it, the buttons and D-pad arrive as
    /// <see cref="AppCommandRequested"/>. The pointer, RT, scrolling, and LB keep working. See <see cref="OwnWindow"/>.
    /// </summary>
    public bool IsAppInFront {
        get => _ownWindow.IsInFront;
        set => _ownWindow.IsInFront = value;
    }

    /// <summary>See <see cref="OwnWindow.IsRecording"/>. The stop gesture keeps working.</summary>
    public bool IsRecording {
        set => _ownWindow.IsRecording = value;
    }

    // They need items read from other apps, so PadShift's own window has a plain pointer.
    private Abilities Active => _inApp ? Abilities.None : Abilities;

    public event Action? ViewChanged;
    public event Action<AppCommand>? AppCommandRequested;
    public event Action<LabCommand>? CommandRequested;

    /// <summary>Asks to run an action that the session cannot carry out itself, by its ID. The handler must return at once and says itself what went wrong.</summary>
    public event Action<string>? ActionRequested;

    /// <summary>Asks for a short rumble. The value is a relative strength from 0 to 1.</summary>
    public event Action<double>? RumbleRequested;

    /// <summary>Stops or resumes PadShift, for example from the keyboard shortcut.</summary>
    public void ToggleStopped() => Interlocked.Exchange(ref _toggleRequested, 1);

    /// <summary>Rumbles once on the next update, so its strength can be felt.</summary>
    public void TryRumble() => Interlocked.Exchange(ref _rumbleTried, 1);

    /// <summary>Shows a short message on the next update, for example after a configuration changed.</summary>
    public void Announce(string text) => Interlocked.Exchange(ref _announcement, text);

    public OutsideRequests Requests { get; } = new();

    /// <summary>Does an action, as if a button had asked for it. Input thread only.</summary>
    public void Do(string action) => Run(action);

    /// <summary>Plays a sequence, or stops it when it is playing. Input thread only.</summary>
    /// <returns>False when a step of a sequence asked for it.</returns>
    public bool Play(string id, ActionSequence sequence) => _sequence.Start(id, sequence, _now);

    /// <summary>Leaves out the steps that are left. Input thread only.</summary>
    public void StopSequence() => _sequence.Cancel();

    /// <summary>Releases everything held. Call from the input thread before it ends.</summary>
    public void Shutdown() => Release(default);

    /// <param name="pad">The latest reading, or null when no controller is connected.</param>
    /// <param name="now">Seconds on a clock that only moves forward.</param>
    public void Update(PadState? pad, double now) {
        var seconds = Math.Clamp(now - _now, 0, MaximumStep);
        _now = now;
        Requests.Update(pad ?? default);
        var settings = Habits.IsOn ? Habits.Coach.Apply(_settings) : _settings;

        // The profile can change with the app in front. Buttons in use keep their meaning until all are let go.
        if (View.State == SessionState.Running && pad is { } raw && (raw.Buttons != PadButtons.None || _trigger.IsDown))
            settings = settings.WithControls(_controls);
        var toggle = Interlocked.Exchange(ref _toggleRequested, 0) == 1;
        var fullscreen = settings.SilentInFullscreen > 0 && _desktop.IsFullscreenAppActive;
        if (Interlocked.Exchange(ref _announcement, null) is { } text) Notify(text, NoticeKind.Info);
        // The gate gets the real buttons, so no remapping can take the stop gesture away.
        var isRecording = _ownWindow.IsRecording;
        var mayRun = !isRecording && pad is not null && View.State == SessionState.Running && !_inApp;
        // LB counts from the same reading on, so a button pressed together with it still reaches the window controls.
        var mayReplace = _input.Modifier == InputLayer.Base && !_keyboard.IsOpen && !_menu.IsOpen &&
                         pad?.IsDown(settings.Controls.ControlFor(PadControl.LeftBumper)) != true;
        var reading = _remapper.Apply(
            pad ?? default, settings.Controls, mayRun, mayReplace, settings.GestureTimes, now,
            mayRun && !_keyboard.IsOpen && !_menu.IsOpen
        );
        if (isRecording) reading = default;
        var state = _gate.Update(pad, toggle, fullscreen, now, out var toggled);
        if (_gate.WantsReset) CommandRequested?.Invoke(LabCommand.ResetControls);
        if (toggled || _gate.WantsReset || Interlocked.Exchange(ref _rumbleTried, 0) != 0) RumbleRequested?.Invoke(1);
        if (state != SessionState.Running) {
            _sequence.Cancel();
            if (View.State != state) Release(reading);
            if (View.State != state || View.Abilities != Abilities)
                _board.Publish(View with { State = state, Abilities = Abilities }, now);
            return;
        }

        var isRemapped = !_controls.Equals(settings.Controls) || _remapper.TookOver || isRecording != _wasRecording;
        _wasRecording = isRecording;
        _controls = settings.Controls;
        if (isRemapped) Release(reading);
        if (isRemapped || View.State != SessionState.Running) {
            // Inputs already held when PadShift wakes up or changes its controls are not new presses.
            _input.Reset(reading);
            _trigger.Update(reading.RightTrigger, settings.ClickPressPoint, settings.ClickReleasePoint);
        }

        _pointer = _desktop.PointerPosition;
        if (_ownWindow.Owns(_trigger.IsDown || _input.Modifier != InputLayer.Base, _pointer, _desktop) != _inApp)
            ChangeOwner(reading);
        if (_focus is not null && Vector2.Distance(_pointer, _landing) > LandingTolerance) DropFocus();
        for (var i = 0; i < _remapper.Started.Count; i++) Run(_remapper.Started[i]);
        Requests.DoPosted();
        _sequence.Update(now);

        var wasDown = _trigger.IsDown;
        _trigger.Update(reading.RightTrigger, settings.ClickPressPoint, settings.ClickReleasePoint);
        _input.Update(
            reading, _trigger.IsDown && !wasDown, settings.ChordStickThreshold, now, settings.GestureHoldMs / 1000,
            !_keyboard.IsOpen
        );
        var left = StickFilter.Apply(reading.LeftStick, settings.LeftInnerDeadzone, settings.LeftOuterDeadzone);
        var right = StickFilter.Apply(reading.RightStick, settings.RightInnerDeadzone, settings.RightOuterDeadzone);

        _windows.Update(_input, left, right, seconds, now, _desktop, settings);
        if (_windows.Problem is { } problem) Notify(problem, NoticeKind.Warning);
        if (_windows.IsActive) {
            // The pointer travels with the window. Its targets are wanted again as soon as it stands still.
            _pointer = _desktop.PointerPosition;
            if (now - _lastTargetUse < settings.DiscoveryIdleSeconds) _lastTargetUse = now;
        }

        var isPulled = _trigger.IsDown && !wasDown;
        var isTyping = _keyboard.IsOpen;
        var isChoosing = !isTyping && UpdateMenu(reading, left, right, isPulled, settings);
        var baseLeft = _input.OwnsLeftStick(InputLayer.Base) && !_menu.OwnsSticks ? left : Vector2.Zero;
        var baseRight = _input.OwnsRightStick(InputLayer.Base) && !_menu.OwnsSticks ? right : Vector2.Zero;
        if (isTyping) UpdateKeyboard(reading, baseLeft, baseRight, isPulled, settings);
        else
            UpdatePointer(
                reading, baseLeft,
                _input.Modifier == InputLayer.Base && !_menu.OwnsSticks
                    ? HandMotion.Step(pad ?? default, reading.LeftTrigger, seconds, settings)
                    : Vector2.Zero, seconds, settings
            );

        // The press that closed the keyboard or the menu must not click as well.
        if (!isTyping && !isChoosing) {
            UpdateDirections(reading.LeftTrigger > PrecisePull, settings);
            UpdateClicks(wasDown, settings);
            if (_inApp) AppCommands.Send(_input, AppCommandRequested);
            else UpdateButtons(settings);
        }

        UpdateScroll(_keyboard.NeedsRightStick ? Vector2.Zero : baseRight, seconds, settings);

        var wanted = settings.DiscoveryEnabled > 0 && Active != Abilities.None &&
                     now - _lastTargetUse < settings.DiscoveryIdleSeconds;
        _discovery.SetDemand(new DiscoveryDemand(wanted, _pointer));
        PublishView();
    }

    private void Release(PadState current) {
        _clicks.Cancel();
        _input.Reset(current);
        _trigger.Reset();
        _buttons.Reset();
        _directions.Reset();
        _motion.Stop();
        _windows.Reset();
        _highlight.Reset();
        _habits.Reset();
        _keyboard.Close();
        _menu.Reset();
        _lastTargetUse = double.NegativeInfinity;
        DropFocus();
        _assist.Forget();
        _discovery.SetDemand(default);
        _board.View = _board.View with {
            Layer = InputLayer.Base, Keyboard = null, Menu = null, Highlight = null, WindowOutline = null,
            WindowEdges = WindowEdges.None, CloseProgress = 0
        };
    }

    // PadShift's own window gained or lost the controller. Anything held stays with the previous owner.
    private void ChangeOwner(in PadState reading) {
        _inApp = !_inApp;
        _sequence.Cancel();
        _input.Reset(reading);
        _buttons.Reset();
        _directions.Reset();
        _keyboard.Close();
        _menu.Reset();
        DropFocus();

        // RT keeps its click, since pulling it on a window is what brings that window to the front.
        if (_clicks.IsWaiting || !_trigger.IsDown) _clicks.Cancel();
    }

    private void UpdatePointer(PadState reading, Vector2 stick, Vector2 hand, double seconds, LabSettings settings) {
        var steady = _stabilizer.Update(reading.RightTrigger, _trigger.IsDown, stick, _now, settings);
        var velocity = _motion.Update(stick, reading.LeftTrigger, seconds, settings);
        if (stick != Vector2.Zero || hand != Vector2.Zero) _lastTargetUse = _now;
        velocity = _assist.Adjust(
            velocity, stick, _pointer, Active, _inApp ? _practice : null, _now - _lastTargetUse, !_inApp, _now, seconds,
            settings
        );

        if (steady) {
            _motion.Stop();
            return;
        }

        var step = velocity * (float) seconds + hand;
        if (step == Vector2.Zero) return;
        if (_focus is not null) DropFocus();
        _directions.StopWaiting();
        Move(_pointer + step);
    }

    private void UpdateDirections(bool isPrecise, LabSettings settings) {
        var mayJump = !_inApp && !_buttons.IsSelecting && (Abilities & Abilities.Jumps) != 0;
        var step = _directions.Update(
            _input.HeldButtons(InputLayer.Base), mayJump, _pointer, _focus ?? _assist.Item, _now, settings
        );
        if (step.HasLooked) _lastTargetUse = _now;
        if (step.Selection is { } selection)
            _board.View = _board.View with { LastSelection = selection, DecidedAt = _now };
        if (step.Target is { } target) {
            Focus(target);
            _usage = _usage with { Jumps = _usage.Jumps + 1 };
        }

        if (step.IsAtEdge) RumbleRequested?.Invoke(0.5 * settings.RumbleAtEnds);
        if (step.Press is { } press && _inApp) AppCommandRequested?.Invoke(AppCommands.Of(press));
        else if (step.Press is { } arrow) _buttons.PressArrow(arrow, isPrecise);
        if (step.Message is { } message) Notify(message, step.IsAtEdge ? NoticeKind.Info : NoticeKind.Warning);
    }

    private void UpdateClicks(bool triggerWasDown, LabSettings settings) {
        // A window action owns LB, but clicking still works while it is held.
        var pulled = _trigger.IsDown && !triggerWasDown;
        var pressed = Pressed(PadButtons.A);
        if (pulled || pressed) {
            _usage = pulled
                ? _usage with { TriggerClicks = _usage.TriggerClicks + 1 }
                : _usage with { ButtonClicks = _usage.ButtonClicks + 1 };
            Click(PointerButton.Primary);
        } else if (Pressed(PadButtons.X)) Click(PointerButton.Secondary);
        else if (Pressed(PadButtons.RightStick)) Click(PointerButton.Middle);

        var triggerReleased = triggerWasDown && !_trigger.IsDown;
        if ((triggerReleased || _input.Released(InputLayer.Base, PadButtons.A)) &&
            !_trigger.IsDown && (_inApp || !_input.Held(InputLayer.Base, PadButtons.A))) _clicks.Release();

        switch (_clicks.Update(_now, settings.VerifyTimeoutMs / 1000)) {
            case ClickResult.Pressed:
                RumbleRequested?.Invoke(0.6 * settings.RumbleOnClicks);
                _habits.Clicked(_discovery.Current, _focus, true);
                break;
            case ClickResult.Refused:
                _usage = _usage with { RefusedClicks = _usage.RefusedClicks + 1 };
                RumbleRequested?.Invoke(1);
                Notify(Texts.Of("lab_session.not_clicked_the_target_changed"), NoticeKind.Warning);
                if (_focus is { } focus) _discovery.ReportChange(focus.WindowId);
                DropFocus();
                break;
        }
    }

    // In PadShift's own window the buttons are commands, so they never click.
    private bool Pressed(PadButtons button) => !_inApp && _input.Pressed(InputLayer.Base, button);

    private void Click(PointerButton button) {
        if (_clicks.Press(button, _focus, _now) != ClickResult.Pressed) return;
        RumbleRequested?.Invoke(0.6 * _settings.RumbleOnClicks);
        if (_assist.Item?.Visible.Contains(_pointer) == true) _habits.Clicked(_discovery.Current, _assist.Item, false);
    }

    private void UpdateButtons(LabSettings settings) {
        _buttons.Update(_input, _now, settings);
        if (_input.Pressed(InputLayer.Base, PadButtons.Y)) OpenKeyboard();

        if (!_input.Pressed(InputLayer.Base, PadButtons.LeftStick) ||
            _desktop.GetActiveWindow() is not { } window) return;
        DropFocus();
        Move(window.Bounds.Center);
    }

    private void OpenKeyboard() {
        _buttons.Reset();
        _clicks.Cancel();
        DropFocus();
        _motion.Stop();
        _keyboard.Open();
    }

    /// <summary>Returns true while the menu has the buttons, including the update in which it closes.</summary>
    private bool UpdateMenu(in PadState reading, Vector2 left, Vector2 right, bool isPulled, LabSettings settings) {
        var step = _menu.Update(
            _input, left, right, isPulled, !_trigger.IsDown, _inApp ? null : settings.Menu, _now,
            settings.MenuHoldMs / 1000
        );
        if (step.HasMoved) RumbleRequested?.Invoke(0.3 * settings.RumbleOnSteps);
        if (step.IsOver) {
            _input.Reset(reading);
            _directions.Reset();
        }

        if (_menu.IsOpen) _buttons.Cancel();
        if (step.Tapped is { } role) _buttons.Tap(role, _inApp ? ControlMap.Default : settings.Controls);
        if (step.Run is { } action) Run(action);
        return _menu.IsOpen || step.IsOver;
    }

    private void UpdateKeyboard(in PadState reading, Vector2 left, Vector2 right, bool isPulled, LabSettings settings) {
        if (_keyboard.Update(_input, isPulled, left, right, reading, _now, settings))
            RumbleRequested?.Invoke(0.3 * settings.RumbleOnSteps);
        if (_keyboard.IsOpen) return;

        // What closed it belongs to the keyboard until it is let go.
        _input.Reset(reading);
        _directions.Reset();
    }

    private void UpdateScroll(Vector2 stick, double seconds, LabSettings settings) {
        var (horizontal, vertical) = _scroll.Update(stick, seconds, settings);
        if (horizontal == 0 && vertical == 0) return;
        _desktop.Scroll(vertical, horizontal);
        _highlight.Scrolled(_now);
        DropFocus();
        if (_discovery.Current.WindowAt(_pointer) is { } window) _discovery.ReportChange(window.Id);
    }

    private void Focus(Target target) {
        Move(target.Visible.Center);
        _landing = _pointer;

        // An unread window is only a place to start from. Its targets are found once it is read.
        _focus = target.Id.StartsWith(JumpNavigator.WindowPrefix, StringComparison.Ordinal) ? null : target;
        _motion.Stop();
    }

    private void DropFocus() => _focus = null;

    private void Move(Vector2 position) {
        var before = _pointer;
        _desktop.MovePointer(position);

        // Read back, since the desktop may limit the position to the edge of a display.
        _pointer = _desktop.PointerPosition;
        if (_watch.Check(before, position, _pointer, _now))
            Notify(Texts.Of("lab_session.another_program_is_blocking_the"), NoticeKind.Warning);
    }

    // A drag that is going on keeps the button.
    private void ClickOnce() {
        if (_clicks.IsHeld) return;
        Click(PointerButton.Primary);
        _clicks.Release();
    }

    private void Run(string action) {
        if (action != BuiltInActions.Nothing) RumbleRequested?.Invoke(0.6 * _settings.RumbleOnClicks);
        Carry(action);
    }

    private void Carry(string action) {
        Requests.Start();
        if (_buttons.Do(action) || _wheels.Do(action, _settings, _now)) return;
        if (action == BuiltInActions.Click) ClickOnce();
        else if (action == BuiltInActions.RightClick) Click(PointerButton.Secondary);
        else if (action == BuiltInActions.MiddleClick) Click(PointerButton.Middle);
        else if (action == BuiltInActions.Keyboard) OpenKeyboard();
        else if (LabCommands.Of(action) is { } command) CommandRequested?.Invoke(command);
        else if (LabCommands.AbilityOf(action) is not Abilities.None and var ability) {
            Abilities ^= ability;
            Notify(
                Texts.Of(
                    Abilities.HasFlag(ability) ? "session.ability_on" : "session.ability_off",
                    BuiltInActions.Find(action)!.Name
                ), NoticeKind.Info
            );
        } else ActionRequested?.Invoke(action);
    }

    private void Notify(string text, NoticeKind kind) => _board.Notify(text, kind, _now);

    private void PublishView() {
        var (highlight, suspect) = _highlight.Choose(
            _focus, _windows.IsActive || _keyboard.IsOpen ? null : _assist.Nearby, _discovery.Current, _now
        );
        var state = _clicks.IsWaiting ? HighlightState.Checking :
            suspect ? HighlightState.Suspect : HighlightState.Current;
        _board.Publish(
            new ViewUpdate(
                Abilities, _input.Modifier, _keyboard.View, _menu.View, highlight, state, _windows.Outline,
                _windows.Edges, _windows.CloseProgress
            ), _now
        );
    }
}
