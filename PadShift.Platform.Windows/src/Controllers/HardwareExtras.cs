using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using SDL;
using static SDL.SDL3;

namespace PadShift.Platform.Windows.Controllers;

/// <summary>
///     The touchpad, gyro, battery, and trigger resistance of the active controller. What it lacks does nothing.
///     Input thread only.
/// </summary>
/// <remarks>
///     The gyro is only on while the profile uses it, since it costs battery. The resistance uses the DualSense's own
///     report, whose layout is known from SDL's test program and not documented by Sony.
/// </remarks>
internal sealed unsafe class HardwareExtras(PadMonitor monitor, LabSession session) {
    private const double BatteryInterval = 15;
    private const int LowPercent = 15;
    private const int PulseMs = 60;

    private const byte PulseHertz = 40;

    // The touchpad is about this much wider than high, and both sides are reported from 0 to 1.
    private const float TouchpadHeight = 0.5f;
    private readonly TouchpadButton _touchpad = new();
    private double _batteryAt;
    private ControllerFeatures _features;
    private Vector2? _finger;
    private bool _hasWarned;
    private bool _isGyroOn;

    private SDL_Gamepad* _pad;
    private double _pulseUntil;
    private Resistance _resistance = Resistance.None;
    private bool _wantsPulse;

    public static ControllerFeatures FeaturesOf(SDL_Gamepad* pad) {
        var features = ControllerFeatures.None;
        if (SDL_GetNumGamepadTouchpads(pad) > 0) features |= ControllerFeatures.Touchpad;
        if (SDL_GamepadHasSensor(pad, SDL_SensorType.SDL_SENSOR_GYRO)) features |= ControllerFeatures.Gyro;
        if (SDL_GetRealGamepadType(pad) == SDL_GamepadType.SDL_GAMEPAD_TYPE_PS5)
            features |= ControllerFeatures.TriggerResistance | ControllerFeatures.TriggerVibration;
        else if (SDL_GetBooleanProperty(
                     SDL_GetGamepadProperties(pad), SDL_PROP_GAMEPAD_CAP_TRIGGER_RUMBLE_BOOLEAN, false
                 )) features |= ControllerFeatures.TriggerVibration;
        return features;
    }

    /// <param name="pad">Null when there is none. The one before may already be closed.</param>
    public void Use(SDL_Gamepad* pad) {
        _pad = pad;
        _features = pad == null ? ControllerFeatures.None : FeaturesOf(pad);
        (_finger, _isGyroOn, _batteryAt, _hasWarned, _resistance) = (null, false, 0, false, Resistance.None);
        (_wantsPulse, _pulseUntil) = (false, 0);
        monitor.Battery = null;
    }

    /// <summary>Lets go of the triggers while the controller is still open.</summary>
    public void Release() {
        if (_pad != null) Resist(Resistance.None);
    }

    /// <summary>Adds what the hands do to a reading.</summary>
    public PadState Read(PadState state) {
        if (_features.HasFlag(ControllerFeatures.Touchpad)) {
            var finger = FindFinger();
            state = _touchpad.Read(state, session.Settings.Controls, finger?.X);
            if (session.Settings.TouchpadSpeed > 0) state = state with { Touch = Follow(finger) };
        }

        if (!_isGyroOn) return state;
        var turn = stackalloc float[3];
        if (!SDL_GetGamepadSensorData(_pad, SDL_SensorType.SDL_SENSOR_GYRO, turn, 3)) return state;

        // Radians a second around the axes to the right, up, and toward the user. Turning left and up are positive.
        return state with { Turn = new Vector2(-turn[1], -turn[0]) };
    }

    /// <summary>
    ///     Lets the trigger that clicks vibrate for a moment, if the user pulls it and wants that. Starts with the next
    ///     <see cref="Update" />.
    /// </summary>
    public void Pulse(in PadState state) {
        var settings = session.Settings;
        if (settings.TriggerVibration > 0 && _features.HasFlag(ControllerFeatures.TriggerVibration))
            _wantsPulse = (ClicksLeft(settings) ? state.LeftTrigger : state.RightTrigger) >= settings.ClickReleasePoint;
    }

    /// <summary>Follows the profile in use, and looks at the battery now and then.</summary>
    public void Update(double now) {
        if (_pad == null) return;
        var settings = session.Settings;
        var isRunning = session.View.State == SessionState.Running;
        var wantsGyro = isRunning && settings.GyroSpeed > 0 && _features.HasFlag(ControllerFeatures.Gyro);
        if (wantsGyro != _isGyroOn) {
            _isGyroOn = wantsGyro && SDL_SetGamepadSensorEnabled(_pad, SDL_SensorType.SDL_SENSOR_GYRO, true);
            if (!wantsGyro) SDL_SetGamepadSensorEnabled(_pad, SDL_SensorType.SDL_SENSOR_GYRO, false);
        }

        // Off whenever PadShift rests, so a game never gets a stiff trigger.
        if (_wantsPulse && isRunning) StartPulse(settings, now);
        _wantsPulse = false;
        if (_features.HasFlag(ControllerFeatures.TriggerResistance))
            Resist(!isRunning ? Resistance.None : now < _pulseUntil ? Pulsing(settings) : Wanted(settings));
        if (now < _batteryAt) return;
        _batteryAt = now + BatteryInterval;
        ReadBattery();
    }

    private Vector2? FindFinger() {
        SDLBool isDown;
        float x, y, pressure;
        if (!SDL_GetGamepadTouchpadFinger(_pad, 0, 0, &isDown, &x, &y, &pressure) || !isDown) return null;
        return new Vector2(x, y * TouchpadHeight);
    }

    private Vector2 Follow(Vector2? finger) {
        var moved = finger is { } to && _finger is { } from ? to - from : Vector2.Zero;
        _finger = finger;
        return moved;
    }

    private void ReadBattery() {
        int percent;
        var state = SDL_GetGamepadPowerInfo(_pad, &percent);
        var isKnown = percent >= 0 && state is SDL_PowerState.SDL_POWERSTATE_ON_BATTERY
            or SDL_PowerState.SDL_POWERSTATE_CHARGING or SDL_PowerState.SDL_POWERSTATE_CHARGED;
        var battery = isKnown
            ? new Battery(Math.Clamp(percent, 0, 100), state != SDL_PowerState.SDL_POWERSTATE_ON_BATTERY)
            : null;
        if (battery != monitor.Battery) monitor.Battery = battery;
        var isLow = battery is { IsCharging: false, Percent: <= LowPercent };
        if (isLow && !_hasWarned) session.Announce(Texts.Of("hardware_extras.controller_battery", battery!.Percent));
        _hasWarned = isLow;
    }

    // The trigger that clicks gets stiff just before the point where it clicks, and gives way after it. The one that
    // slows
    // the pointer works along its whole way, so it is evenly stiff.
    private static Resistance Wanted(LabSettings settings) {
        const int before = 45, width = 45;
        var start = (byte) Math.Clamp(settings.ClickPressPoint * 255 - before, 16, 180);
        var click = settings.TriggerResistance <= 0
            ? Effect.Off
            : new Effect(Effect.Section, start, (byte) (start + width), Strength(settings.TriggerResistance));
        var slow = settings.LeftTriggerResistance <= 0
            ? Effect.Off
            : new Effect(Effect.Even, 0, Strength(settings.LeftTriggerResistance), 0);
        return ClicksLeft(settings) ? new Resistance(click, slow) : new Resistance(slow, click);
    }

    // The DualSense has no motor in its triggers. It shakes the part that makes them stiff, until it gets another
    // effect.
    private void StartPulse(LabSettings settings, double now) {
        if (_features.HasFlag(ControllerFeatures.TriggerResistance)) {
            _pulseUntil = now + PulseMs / 1000.0;
            return;
        }

        // Fixed length, so a motor can never be left running.
        var level = (ushort) (Math.Clamp(settings.TriggerVibration, 0, 1) * ushort.MaxValue);
        if (ClicksLeft(settings)) SDL_RumbleGamepadTriggers(_pad, level, 0, PulseMs);
        else SDL_RumbleGamepadTriggers(_pad, 0, level, PulseMs);
    }

    private static Resistance Pulsing(LabSettings settings) {
        var shake = new Effect(Effect.Shake, PulseHertz, Strength(settings.TriggerVibration), 0);
        return ClicksLeft(settings) ? Wanted(settings) with { Left = shake } : Wanted(settings) with { Right = shake };
    }

    private static bool ClicksLeft(LabSettings settings) {
        return settings.Controls.ControlFor(PadControl.RightTrigger) == PadControl.LeftTrigger;
    }

    private static byte Strength(double share) {
        return (byte) (Math.Clamp(share, 0, 1) * 255);
    }

    private void Resist(Resistance wanted) {
        if (wanted == _resistance) return;
        _resistance = wanted;
        const int length = 47, right = 10, left = 21;
        const byte both = 0x04 | 0x08;
        var report = stackalloc byte[length];
        var bytes = new Span<byte>(report, length);
        bytes.Clear();
        bytes[0] = both;
        Put(bytes[right..], wanted.Right);
        Put(bytes[left..], wanted.Left);
        SDL_SendGamepadEffect(_pad, (nint) report, length);

        static void Put(Span<byte> place, Effect effect) {
            (place[0], place[1], place[2], place[3]) =
                (effect.Mode, effect.First, effect.Second, effect.Third);
        }
    }

    /// <summary>What one trigger does. The meaning of the other values depends on the mode.</summary>
    private readonly record struct Effect(byte Mode, byte First, byte Second, byte Third) {
        /// <summary>Stiff from a place on, with a strength.</summary>
        public const byte Even = 0x01;

        /// <summary>Stiff between two places, with a strength.</summary>
        public const byte Section = 0x02;

        /// <summary>Shakes: times a second, strength, and from which place on.</summary>
        public const byte Shake = 0x06;

        public static Effect Off => new(0x05, 0, 0, 0);
    }

    private readonly record struct Resistance(Effect Left, Effect Right) {
        public static Resistance None => new(Effect.Off, Effect.Off);
    }
}
