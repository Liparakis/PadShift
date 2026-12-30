using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Platform.Windows.Desktop;
using PadShift.Platform.Windows.Native;
using SDL;
using static SDL.SDL3;

namespace PadShift.Platform.Windows.Controllers;

/// <summary>
///     Owns the input thread: reads the controller, runs the session, and plays rumble.
/// </summary>
/// <remarks>
///     SDL gives one layout for all controllers. Sticks need regular updates while held, so this polls
///     while in use, slower at rest, and only looks for a new controller a few times a second when there is none. One
///     controller is active at a time. Another takes over when it presses a button while the active one
///     is at rest.
/// </remarks>
public sealed unsafe class ControllerInput : IDisposable {
    private const int ActiveIntervalMs = 4;

    private const int RestIntervalMs = 8;

    // Just below the 15.6 ms of the usual Windows timer, so it is one step of it and not two.
    private const int SlowIntervalMs = 15;

    // SDL_WaitEventTimeout is no choice. Without a window it wakes up a thousand times a second.
    private const int DisconnectedIntervalMs = 250;
    private const double RestAfterSeconds = 2;
    private const double AwayAfterSeconds = 60;
    private const uint RumbleMs = 45;
    private const float RestingStick = 0.25f;

    // Buttons that SDL has no name for follow after the named ones, by their number on the device. That number is
    // saved as part of the button's ID, so it must not depend on which other buttons there are.
    private const int NamedExtras = 6;
    private const ushort SteamVendor = 0x28DE, SteamVirtualPad = 0x11FF;

    private static readonly (SDL_GamepadButton Source, PadButtons Button)[] ButtonMap = [
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH, PadButtons.A),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_EAST, PadButtons.B),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_WEST, PadButtons.X),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_NORTH, PadButtons.Y),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_SHOULDER, PadButtons.LeftBumper),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER, PadButtons.RightBumper),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_STICK, PadButtons.LeftStick),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_STICK, PadButtons.RightStick),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_BACK, PadButtons.View),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START, PadButtons.Menu),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_UP, PadButtons.Up),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_DOWN, PadButtons.Down),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_LEFT, PadButtons.Left),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT, PadButtons.Right)
    ];

    private static readonly (SDL_GamepadButton Source, PadControl Extra)[] ExtraMap = [
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_PADDLE1, PadControl.LeftPaddle1),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_PADDLE1, PadControl.RightPaddle1),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_PADDLE2, PadControl.LeftPaddle2),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_PADDLE2, PadControl.RightPaddle2),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_MISC1, PadControls.Extra(1)),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_MISC2, PadControls.Extra(2)),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_MISC3, PadControls.Extra(3)),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_MISC4, PadControls.Extra(4)),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_MISC5, PadControls.Extra(5)),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_MISC6, PadControls.Extra(6)),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_TOUCHPAD, PadControls.Touchpad)
    ];

    // Everything else counts as an Xbox controller. The user can set one up as their own.
    private static readonly Dictionary<SDL_GamepadType, ControllerType> KnownTypes = new() {
        [SDL_GamepadType.SDL_GAMEPAD_TYPE_PS5] = ControllerType.DualSense,
        [SDL_GamepadType.SDL_GAMEPAD_TYPE_PS4] = ControllerType.DualShock4,
        [SDL_GamepadType.SDL_GAMEPAD_TYPE_PS3] = ControllerType.DualShock4,
        [SDL_GamepadType.SDL_GAMEPAD_TYPE_XBOX360] = ControllerType.Xbox360,
        [SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_PRO] = ControllerType.SwitchPro,
        [SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_PAIR] = ControllerType.JoyCons
    };

    private readonly ControllerChoice _choice = new();
    private readonly WindowsDesktop _desktop;
    private readonly HardwareExtras _hardware;
    private readonly Dictionary<SDL_JoystickID, nint> _pads = [];

    private readonly LabSession _session;
    private readonly Thread _thread;
    private readonly List<(int Source, UInt128 Bit)> _unnamed = [];
    private SDL_JoystickID _active;
    private bool _isTimerFine;
    private volatile bool _stopping;

    public ControllerInput(LabSession session, WindowsDesktop desktop) {
        _session = session;
        _desktop = desktop;
        _hardware = new HardwareExtras(Monitor, session);
        session.RumbleRequested += Rumble;
        _thread = new Thread(Run)
            { IsBackground = true, Name = "PadShift input", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    /// <summary>Which controller is active and what it is doing right now.</summary>
    public PadMonitor Monitor { get; } = new();

    public void Dispose() {
        _stopping = true;
        _thread.Join(1000);
    }

    /// <summary>Raised on the input thread after another controller became active. Handlers must return at once.</summary>
    public event Action? DeviceChanged;

    /// <summary>The error that ended the input thread, if any.</summary>
    public event Action<Exception>? Failed;

    private void Run() {
        try {
            // PadShift is never the focused app, so it needs input while in the background.
            SDL_SetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, "1");
            // Started from Steam, SDL is told to see only Steam's copy of the controller. That copy goes quiet as soon as
            // another window is in front, which is where PadShift is used.
            SDL_SetHintWithPriority(SDL_HINT_GAMECONTROLLER_IGNORE_DEVICES, "", SDL_HintPriority.SDL_HINT_OVERRIDE);
            SDL_SetHintWithPriority(
                SDL_HINT_GAMECONTROLLER_IGNORE_DEVICES_EXCEPT, "", SDL_HintPriority.SDL_HINT_OVERRIDE
            );
            if (!SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD))
                throw new InvalidOperationException($"SDL: {SDL_GetError()}");
            Loop();
        } catch (Exception e) {
            Failed?.Invoke(e);
        } finally {
            _session.Shutdown();
            _hardware.Release();
            foreach (var pad in _pads.Values) SDL_CloseGamepad((SDL_Gamepad*) pad);
            UseFineTimer(false);
            SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD);
        }
    }

    private void Loop() {
        var lastInput = 0.0;
        while (!_stopping) {
            var received = HandleEvents();
            var reading = Read() is { } read ? _hardware.Read(read) : (PadState?) null;
            var now = MonotonicClock.Now;
            if (reading is { } state && IsInUse(state)) lastInput = now;
            Monitor.Latest = reading ?? default;
            _session.Update(_desktop.IsAvailable ? reading : null, now);
            _hardware.Update(now);
            if (received > 0) _session.Timings.Processing.Add((SDL_GetTicksNS() - received) / 1e6);
            var interval = IntervalFor(now - lastInput);
            UseFineTimer(interval < SlowIntervalMs);
            Thread.Sleep(interval);
        }
    }

    private int IntervalFor(double rested) {
        return _pads.Count == 0 ? DisconnectedIntervalMs
            : _session.View.State != SessionState.Running || rested > AwayAfterSeconds ? SlowIntervalMs
            : rested > RestAfterSeconds ? RestIntervalMs : ActiveIntervalMs;
    }

    // It makes Windows wake the processor more often, so it is only on while the controller is in use, and never during
    // a game.
    private void UseFineTimer(bool isFine) {
        if (isFine == _isTimerFine) return;
        _isTimerFine = isFine;
        if (isFine) Win32.timeBeginPeriod(1);
        else Win32.timeEndPeriod(1);
    }

    /// <summary>Returns when the oldest input of this round arrived, on SDL's clock, or zero.</summary>
    private ulong HandleEvents() {
        ulong oldest = 0;
        SDL_Event e;
        while (SDL_PollEvent(&e)) {
            switch (e.Type) {
                case SDL_EventType.SDL_EVENT_GAMEPAD_ADDED:
                    var opened = SDL_OpenGamepad(e.gdevice.which);
                    if (opened == null) break;
                    _pads[e.gdevice.which] = (nint) opened;
                    if (_choice.Connect((uint) e.gdevice.which, IsSteamCopy(opened))) Activate();
                    break;
                case SDL_EventType.SDL_EVENT_GAMEPAD_REMOVED:
                    if (_pads.Remove(e.gdevice.which, out var closed)) SDL_CloseGamepad((SDL_Gamepad*) closed);
                    if (_choice.Disconnect((uint) e.gdevice.which)) Activate();
                    break;
                case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN:
                    if (e.gbutton.which != _active && _choice.Press(
                            (uint) e.gbutton.which, IsAtRest(Read() ?? default)
                        )) Activate();
                    goto case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_UP;
                case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_UP:
                case SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION:
                    if (oldest == 0) oldest = e.common.timestamp;
                    break;
            }
        }

        return oldest;
    }

    // Steam Input makes a second, virtual controller that repeats the real one.
    private static bool IsSteamCopy(SDL_Gamepad* pad) {
        return SDL_GetGamepadSteamHandle(pad) != 0 ||
               (SDL_GetGamepadVendor(pad), SDL_GetGamepadProduct(pad)) == (SteamVendor, SteamVirtualPad);
    }

    private void Activate() {
        var id = (SDL_JoystickID) (_choice.Active ?? 0);
        // The one before may be the one that was just closed.
        if (_pads.ContainsKey(_active)) _hardware.Release();
        // The session sees a disconnect first, which releases everything the old controller held.
        _session.Update(null, MonotonicClock.Now);
        _active = id;
        _unnamed.Clear();
        var isConnected = _pads.TryGetValue(id, out var pad);
        _hardware.Use(isConnected ? (SDL_Gamepad*) pad : null);
        Monitor.Device = isConnected ? Describe((SDL_Gamepad*) pad) : null;
        if (Monitor.Device is not null) DeviceChanged?.Invoke();
    }

    private ControllerDevice Describe(SDL_Gamepad* pad) {
        var name = SDL_GetGamepadName(pad) ?? "Controller";
        // Only a hash is kept. Controllers without a serial number are told apart by model alone.
        var identity =
            $"{SDL_GetGamepadVendor(pad):x4}:{SDL_GetGamepadProduct(pad):x4}:{SDL_GetGamepadSerial(pad) ?? name}";
        var key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..16];
        var extras = new List<PadControl>();
        foreach (var (source, extra) in ExtraMap) {
            if (SDL_GamepadHasButton(pad, source)) extras.Add(extra);
        }

        foreach (var source in UnnamedButtons(pad)) {
            var extra = PadControls.Extra(NamedExtras + 1 + source);
            extras.Add(extra);
            _unnamed.Add((source, PadControls.BitOf(extra)));
        }

        return new ControllerDevice(
            key, name, KnownTypes.GetValueOrDefault(SDL_GetRealGamepadType(pad), ControllerType.Xbox), extras
        ) {
            Features = HardwareExtras.FeaturesOf(pad),
            IsWireless = SDL_GetGamepadConnectionState(pad) switch {
                SDL_JoystickConnectionState.SDL_JOYSTICK_CONNECTION_WIRELESS => true,
                SDL_JoystickConnectionState.SDL_JOYSTICK_CONNECTION_WIRED => false,
                _ => null
            }
        };
    }

    // Buttons of the device that SDL does not count as any part of a gamepad.
    private static List<int> UnnamedButtons(SDL_Gamepad* pad) {
        var known = new HashSet<int>();
        int count;
        var bindings = SDL_GetGamepadBindings(pad, &count);
        if (bindings == null) return [];
        for (var i = 0; i < count; i++) {
            if (bindings[i]->input_type == SDL_GamepadBindingType.SDL_GAMEPAD_BINDTYPE_BUTTON)
                known.Add(bindings[i]->input.button);
        }

        SDL_free(bindings);
        var most = PadControls.TouchpadLeft - PadControls.Extra(NamedExtras + 1);
        return [
            .. Enumerable.Range(0, Math.Clamp(SDL_GetNumJoystickButtons(SDL_GetGamepadJoystick(pad)), 0, most))
                         .Where(i => !known.Contains(i))
        ];
    }

    private PadState? Read() {
        if (!_pads.TryGetValue(_active, out var handle)) return null;
        var pad = (SDL_Gamepad*) handle;
        var buttons = PadButtons.None;
        foreach (var (source, button) in ButtonMap) {
            if (SDL_GetGamepadButton(pad, source)) buttons |= button;
        }

        UInt128 extras = 0;
        foreach (var (source, extra) in ExtraMap) {
            if (SDL_GetGamepadButton(pad, source)) extras |= PadControls.BitOf(extra);
        }

        var device = _unnamed.Count > 0 ? SDL_GetGamepadJoystick(pad) : null;
        foreach (var (source, bit) in _unnamed) {
            if (SDL_GetJoystickButton(device, source)) extras |= bit;
        }

        return new PadState(
            buttons,
            new Vector2(Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX), Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY)),
            new Vector2(Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTX), Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTY)),
            Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFT_TRIGGER),
            Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHT_TRIGGER)
        ) { Extras = extras };

        float Axis(SDL_GamepadAxis axis) {
            return Math.Max(-1, SDL_GetGamepadAxis(pad, axis) / 32767f);
        }
    }

    // A gentle push already moves the pointer, so it gets the full rate too.
    private bool IsInUse(in PadState state) {
        var settings = _session.Settings;
        return !IsAtRest(state) || state.LeftStick.Length() > settings.LeftInnerDeadzone ||
               state.RightStick.Length() > settings.RightInnerDeadzone;
    }

    private static bool IsAtRest(PadState state) {
        return state.Buttons == PadButtons.None && state.Extras == 0 && state.LeftStick.Length() < RestingStick &&
               state.RightStick.Length() < RestingStick &&
               state is { LeftTrigger: < 0.1f, RightTrigger: < 0.1f } && state.Touch == Vector2.Zero;
    }

    // Fixed length, so a motor can never be left running.
    private void Rumble(double strength) {
        if (!_pads.TryGetValue(_active, out var pad)) return;
        _hardware.Pulse(Monitor.Latest);
        var level = (ushort) (Math.Clamp(strength * _session.Settings.RumbleStrength, 0, 1) * ushort.MaxValue);
        if (level > 0) SDL_RumbleGamepad((SDL_Gamepad*) pad, level, level, RumbleMs);
    }
}
