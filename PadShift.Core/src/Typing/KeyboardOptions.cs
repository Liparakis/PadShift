using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;

namespace PadShift.Core.Typing;

/// <summary>
///     The options of the on-screen keyboard: the left stick or D-pad picks, and the right stick moves the keyboard.
///     Input thread only.
/// </summary>
public sealed class KeyboardOptions {
    // Of the free room of the display, so it takes the same time on every screen.
    private const float RoomPerSecond = 0.9f;
    private const float RestTilt = 0.2f;
    private readonly DirectionRepeater _repeater = new();
    private bool _isAtRest;

    /// <summary>The option being changed, or null while the options are closed.</summary>
    public KeyboardOption? Chosen { get; private set; }

    /// <summary>What can be done with the text of the app in front.</summary>
    public static IReadOnlyList<DesktopKey> Tools { get; } =
        [
            DesktopKey.Copy, DesktopKey.Cut, DesktopKey.Paste, DesktopKey.SelectAll, DesktopKey.Undo, DesktopKey.Delete
        ];

    /// <summary>The chosen one of <see cref="Tools" />. Paste comes first, since it is what people open this for.</summary>
    internal int Tool { get; private set; }

    internal void Open() {
        (Chosen, Tool, _isAtRest) = (KeyboardOption.Edit, 2, false);
    }

    internal void Close() {
        Chosen = null;
        _repeater.Reset();
    }

    /// <param name="place">Where the keyboard is now, which is where moving starts.</param>
    internal KeyboardChoice Update(
        LayerArbiter input,
        Vector2 left,
        Vector2 right,
        KeyboardChoice choice,
        Vector2 place,
        double seconds,
        double now,
        LabSettings settings
    ) {
        const InputLayer layer = InputLayer.Base;
        if (input.Pressed(layer, PadButtons.A | PadButtons.B | PadButtons.View)) {
            Close();
            return choice;
        }

        // A stick that was still choosing a key when the options opened must not change them.
        _isAtRest |= left.Length() < RestTilt;
        var held = input.HeldButtons(layer) & PadButtons.DPad;
        if (held == 0 && _isAtRest) held = OnScreenKeyboard.DirectionOf(left);
        if (_repeater.Update(
                held, now, settings.RepeatDelayMs / 1000, settings.RepeatIntervalMs / 1000, settings.RepeatAcceleration,
                settings.RepeatFastestMs / 1000
            ) is { } step) choice = Step(step.Direction, choice);

        if (input.Pressed(layer, PadButtons.RightStick)) return choice with { Place = null };
        if (right == Vector2.Zero) return choice;
        return choice with {
            Place = Vector2.Clamp(place + right * RoomPerSecond * (float) seconds, Vector2.Zero, Vector2.One)
        };
    }

    private KeyboardChoice Step(Direction direction, KeyboardChoice choice) {
        if (direction is Direction.Up or Direction.Down) {
            var rows = Rows(choice.Style);
            Chosen = rows[
                Math.Clamp(rows.IndexOf(Chosen!.Value) + (direction == Direction.Down ? 1 : -1), 0, rows.Count - 1)];
            return choice;
        }

        var by = direction == Direction.Right ? 1 : -1;
        switch (Chosen) {
            case KeyboardOption.Edit:
                Tool = Math.Clamp(Tool + by, 0, Tools.Count - 1);
                return choice;
            case KeyboardOption.StickSpeed:
                return choice with {
                    StickSpeed = Math.Clamp(choice.StickSpeed + by, KeyboardChoice.Slowest, KeyboardChoice.Fastest)
                };
            case KeyboardOption.Size:
                return choice with {
                    Size = Math.Clamp(
                        choice.Size + by * KeyboardChoice.PercentStep, KeyboardChoice.Smallest, KeyboardChoice.Largest
                    )
                };
            case KeyboardOption.Opacity:
                return choice with {
                    Opacity = Math.Clamp(
                        choice.Opacity + by * KeyboardChoice.PercentStep, KeyboardChoice.FaintestOpacity,
                        KeyboardChoice.FullOpacity
                    )
                };
            default:
                return choice with {
                    Style = (KeyboardStyle) Math.Clamp((int) choice.Style + by, 0, (int) KeyboardStyle.Radial)
                };
        }
    }

    /// <summary>The options a style has, from the top.</summary>
    public static IReadOnlyList<KeyboardOption> RowsOf(KeyboardStyle style) {
        return Rows(style);
    }

    private static List<KeyboardOption> Rows(KeyboardStyle style) {
        return [
            .. Enum.GetValues<KeyboardOption>()
                   .Where(o => o != KeyboardOption.StickSpeed || style == KeyboardStyle.TwoSticks)
        ];
    }
}
