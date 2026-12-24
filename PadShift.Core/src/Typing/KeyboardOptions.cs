using System.Numerics;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Settings;

namespace PadShift.Core.Typing;

/// <summary>The options of the on-screen keyboard: the left stick or D-pad picks, and the right stick moves the keyboard. Input thread only.</summary>
internal sealed class KeyboardOptions
{
    // Of the free room of the display, so it takes the same time on every screen.
    private const float RoomPerSecond = 0.9f;
    private const float RestTilt = 0.2f;
    private readonly DirectionRepeater _repeater = new();
    private bool _isAtRest;

    /// <summary>The option being changed, or null while the options are closed.</summary>
    public KeyboardOption? Chosen { get; private set; }

    public void Open() => (Chosen, _isAtRest) = (KeyboardOption.Style, false);

    public void Close()
    {
        Chosen = null;
        _repeater.Reset();
    }

    /// <param name="place">Where the keyboard is now, which is where moving starts.</param>
    public KeyboardChoice Update(LayerArbiter input, Vector2 left, Vector2 right, KeyboardChoice choice, Vector2 place, double seconds, double now, LabSettings settings)
    {
        const InputLayer layer = InputLayer.Base;
        if (input.ViewTapped || input.Pressed(layer, PadButtons.A | PadButtons.B))
        {
            Close();
            return choice;
        }

        // A stick that was still choosing a key when the options opened must not change them.
        _isAtRest |= left.Length() < RestTilt;
        var held = input.HeldButtons(layer) & PadButtons.DPad;
        if (held == 0 && _isAtRest) held = OnScreenKeyboard.DirectionOf(left);
        if (_repeater.Update(held, now, settings.RepeatDelayMs / 1000, settings.RepeatIntervalMs / 1000, settings.RepeatAcceleration, settings.RepeatFastestMs / 1000) is { } step) choice = Step(step.Direction, choice);

        if (input.Pressed(layer, PadButtons.RightStick)) return choice with { Place = null };
        if (right == Vector2.Zero) return choice;
        return choice with { Place = Vector2.Clamp(place + right * RoomPerSecond * (float)seconds, Vector2.Zero, Vector2.One) };
    }

    private KeyboardChoice Step(Direction direction, KeyboardChoice choice)
    {
        if (direction is Direction.Up or Direction.Down)
        {
            Chosen = direction == Direction.Down && choice.Style == KeyboardStyle.TwoSticks ? KeyboardOption.StickSpeed : KeyboardOption.Style;
            return choice;
        }

        var by = direction == Direction.Right ? 1 : -1;
        return Chosen == KeyboardOption.StickSpeed
            ? choice with { StickSpeed = Math.Clamp(choice.StickSpeed + by, KeyboardChoice.Slowest, KeyboardChoice.Fastest) }
            : choice with { Style = (KeyboardStyle)Math.Clamp((int)choice.Style + by, 0, (int)KeyboardStyle.Radial) };
    }
}
