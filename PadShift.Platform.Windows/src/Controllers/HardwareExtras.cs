using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using SDL;
using static SDL.SDL3;

namespace PadShift.Platform.Windows.Controllers;

/// <summary>The touchpad, gyro, battery, and trigger resistance of the active controller. What it lacks does nothing. Input thread only.</summary>
/// <remarks>
/// The gyro is only on while the profile uses it, since it costs battery. The resistance uses the DualSense's own
/// report, whose layout is known from SDL's test program and not documented by Sony.
/// </remarks>
internal sealed unsafe class HardwareExtras(PadMonitor monitor, LabSession session)
{
    private const double BatteryInterval = 15;
    private const int LowPercent = 15;
    // The touchpad is about this much wider than high, and both sides are reported from 0 to 1.
    private const float TouchpadHeight = 0.5f;

    private SDL_Gamepad* _pad;
    private ControllerFeatures _features;
    private Vector2? _finger;
    private bool _isGyroOn;
    private double _batteryAt;
    private bool _hasWarned;
    private (bool IsLeft, byte Start, byte Strength) _resistance;

    public static ControllerFeatures FeaturesOf(SDL_Gamepad* pad)
    {
        var features = ControllerFeatures.None;
        if (SDL_GetNumGamepadTouchpads(pad) > 0) features |= ControllerFeatures.Touchpad;
        if (SDL_GamepadHasSensor(pad, SDL_SensorType.SDL_SENSOR_GYRO)) features |= ControllerFeatures.Gyro;
        if (SDL_GetRealGamepadType(pad) == SDL_GamepadType.SDL_GAMEPAD_TYPE_PS5) features |= ControllerFeatures.TriggerResistance;
        return features;
    }

    /// <param name="pad">Null when there is none. The one before may already be closed.</param>
    public void Use(SDL_Gamepad* pad)
    {
        _pad = pad;
        _features = pad == null ? ControllerFeatures.None : FeaturesOf(pad);
        (_finger, _isGyroOn, _batteryAt, _hasWarned, _resistance) = (null, false, 0, false, default);
        monitor.Battery = null;
    }

    /// <summary>Lets go of the triggers while the controller is still open.</summary>
    public void Release()
    {
        if (_pad != null) Resist(default);
    }

    /// <summary>Adds what the hands do to a reading.</summary>
    public PadState Read(PadState state)
    {
        if (_features.HasFlag(ControllerFeatures.Touchpad) && session.Settings.TouchpadSpeed > 0) state = state with { Touch = ReadFinger() };
        if (!_isGyroOn) return state;
        var turn = stackalloc float[3];
        if (!SDL_GetGamepadSensorData(_pad, SDL_SensorType.SDL_SENSOR_GYRO, turn, 3)) return state;

        // Radians a second around the axes to the right, up, and toward the user. Turning left and up are positive.
        return state with { Turn = new Vector2(-turn[1], -turn[0]) };
    }

    /// <summary>Follows the profile in use, and looks at the battery now and then.</summary>
    public void Update(double now)
    {
        if (_pad == null) return;
        var settings = session.Settings;
        var isRunning = session.View.State == SessionState.Running;
        var wantsGyro = isRunning && settings.GyroSpeed > 0 && _features.HasFlag(ControllerFeatures.Gyro);
        if (wantsGyro != _isGyroOn)
        {
            _isGyroOn = wantsGyro && SDL_SetGamepadSensorEnabled(_pad, SDL_SensorType.SDL_SENSOR_GYRO, true);
            if (!wantsGyro) SDL_SetGamepadSensorEnabled(_pad, SDL_SensorType.SDL_SENSOR_GYRO, false);
        }

        // Off whenever PadShift rests, so a game never gets a stiff trigger.
        if (_features.HasFlag(ControllerFeatures.TriggerResistance)) Resist(isRunning ? Wanted(settings) : default);
        if (now < _batteryAt) return;
        _batteryAt = now + BatteryInterval;
        ReadBattery();
    }

    private Vector2 ReadFinger()
    {
        SDLBool isDown;
        float x, y, pressure;
        if (!SDL_GetGamepadTouchpadFinger(_pad, 0, 0, &isDown, &x, &y, &pressure) || !isDown)
        {
            _finger = null;
            return Vector2.Zero;
        }

        var finger = new Vector2(x, y * TouchpadHeight);
        var moved = finger - (_finger ?? finger);
        _finger = finger;
        return moved;
    }

    private void ReadBattery()
    {
        int percent;
        var state = SDL_GetGamepadPowerInfo(_pad, &percent);
        var isKnown = percent >= 0 && state is SDL_PowerState.SDL_POWERSTATE_ON_BATTERY or SDL_PowerState.SDL_POWERSTATE_CHARGING or SDL_PowerState.SDL_POWERSTATE_CHARGED;
        var battery = isKnown ? new Battery(Math.Clamp(percent, 0, 100), state != SDL_PowerState.SDL_POWERSTATE_ON_BATTERY) : null;
        if (battery != monitor.Battery) monitor.Battery = battery;
        var isLow = battery is { IsCharging: false, Percent: <= LowPercent };
        if (isLow && !_hasWarned) session.Announce($"Controller battery: {battery!.Percent} %");
        _hasWarned = isLow;
    }

    // The trigger that clicks gets stiff just before the point where it clicks, and gives way after it.
    private static (bool, byte, byte) Wanted(LabSettings settings) => settings.TriggerResistance <= 0 ? default
        : (settings.Controls.ControlFor(PadControl.RightTrigger) == PadControl.LeftTrigger, (byte)Math.Clamp(settings.ClickPressPoint * 255 - 45, 16, 180), (byte)(settings.TriggerResistance * 255));

    private void Resist((bool IsLeft, byte Start, byte Strength) wanted)
    {
        if (wanted == _resistance) return;
        _resistance = wanted;
        const int length = 47, right = 10, left = 21;
        const byte both = 0x04 | 0x08, off = 0x05, section = 0x02;
        const byte width = 45;
        var report = stackalloc byte[length];
        new Span<byte>(report, length).Clear();
        (report[0], report[right], report[left]) = (both, off, off);
        if (wanted.Strength > 0)
        {
            var at = wanted.IsLeft ? left : right;
            (report[at], report[at + 1], report[at + 2], report[at + 3]) = (section, wanted.Start, (byte)(wanted.Start + width), wanted.Strength);
        }

        SDL_SendGamepadEffect(_pad, (nint)report, length);
    }
}
