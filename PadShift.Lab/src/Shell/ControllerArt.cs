using Avalonia;
using PadShift.Core.Input;

namespace PadShift.Lab.Shell;

/// <summary>
///     Where everything is on a rendered controller, on a 620 by 400 sheet. The numbers come from
///     <c>design/controllers</c> and only fit the images that were rendered with them.
/// </summary>
/// <param name="Face">Where PadShift's eyes are. A touchpad or a middle button where there is one.</param>
/// <param name="Marks">Where the symbols of the two small buttons are.</param>
/// <param name="HasDarkButtons">Whether the buttons are dark in every theme.</param>
/// <param name="Parts">
///     Boxes around the controls up to <see cref="PadControl.DPad" />, in the order of
///     <see cref="PadControl" />. See <see cref="BoxOf" /> for the rest.
/// </param>
internal sealed record ControllerArt(
    Rect Face,
    ControllerArt.MarkPlace Marks,
    bool HasDarkButtons,
    IReadOnlyList<Rect> Parts
) {
    public const double SheetWidth = 620;
    public const double SheetHeight = 400;

    private static readonly ControllerArt DualSense = new(
        At(310, 168.4, 170.5, 75.4), MarkPlace.Above, false,
        [
            At(465.8, 237.5, 34.5, 29), At(502.5, 206.2, 34, 32.5), At(429.2, 208, 34.5, 31),
            At(465.8, 175.5, 34.5, 33),
            At(154, 112.5, 57.6, 36), At(465, 112.5, 57.6, 36), At(159, 79.8, 54.8, 27.5), At(460, 79.8, 54.8, 27.5),
            At(193.2, 159.5, 16.5, 24), At(426.8, 159.5, 16.5, 24), At(230.5, 277.8, 62, 70.6),
            At(389.5, 277.8, 62, 70.6),
            At(153.8, 207, 88.5, 80)
        ]
    );

    private static readonly ControllerArt DualShock4 = new(
        At(310, 184.6, 140.3, 66.8), MarkPlace.Above, false,
        [
            At(463, 251.8, 34, 31.5), At(498.5, 220, 34, 32), At(426.8, 220, 34.5, 32), At(462.8, 189, 34.5, 32),
            At(157.5, 128.5, 48, 25), At(461.5, 128.5, 48, 25), At(161, 96.2, 43.6, 23.5), At(458.5, 96.5, 43.6, 23),
            At(209.5, 175.2, 16, 27.5), At(410.8, 175.5, 15.5, 28), At(231.2, 290.3, 59.5, 76.7),
            At(388.8, 290.3, 59.5, 76.7),
            At(157.2, 220, 81.5, 73)
        ]
    );

    private static readonly ControllerArt Xbox = new(
        At(311.9, 153.3, 39.2, 38.6), MarkPlace.Inside, true,
        [
            At(438.2, 227.8, 36.5, 32.5), At(473.2, 196.2, 34.5, 33.5), At(405.2, 200.8, 36.5, 32.5),
            At(439, 170.5, 36, 33),
            At(187, 111, 81.2, 30), At(437, 110.8, 81.2, 29.5), At(169.5, 76.5, 51.2, 44), At(454.5, 76.8, 50.4, 43.5),
            At(277, 200, 24, 22), At(348.2, 200.5, 23.5, 22), At(188, 214.8, 56, 60.5), At(377.2, 281.5, 55.5, 62),
            At(248.2, 267, 75.5, 66)
        ]
    );

    private static readonly ControllerArt Xbox360 = new(
        At(310, 184.4, 48.8, 46.5), MarkPlace.Inside, false,
        [
            At(446.5, 215, 38, 33), At(485.8, 181.2, 37.5, 35.5), At(410.5, 183.5, 38, 34), At(447, 152.5, 38, 35),
            At(172.5, 97.2, 70.4, 24.5), At(448.5, 98.5, 68.4, 24), At(181.5, 63.5, 22.8, 40),
            At(440, 64.8, 22.8, 40.5),
            At(260.2, 185.5, 27.5, 25), At(360.5, 185.8, 27, 23.5), At(170.2, 199.7, 63.5, 62.4), At(375, 270, 64, 62),
            At(237, 259, 80, 74)
        ]
    );

    private static readonly ControllerArt SwitchPro = new(
        At(310, 152.2, 75.7, 31.3), MarkPlace.Inside, true,
        [
            At(435.8, 216.2, 42.5, 38.5), At(477, 186.2, 43, 39.5), At(397.8, 188, 42.5, 40), At(436, 159, 42, 40),
            At(173, 71, 92, 20), At(444, 69.8, 92.4, 17.5), At(170, 51.2, 58.8, 20.5), At(448, 51.2, 58, 20.5),
            At(248.2, 153.2, 22.5, 20.5), At(371.5, 154.5, 23, 21), At(174.5, 193.7, 61, 61.4),
            At(372.5, 252, 59, 59.1),
            At(242.8, 241.5, 68.5, 65)
        ]
    );

    private static readonly ControllerArt JoyCons = new(
        At(310, 202.5, 96.7, 49.7), MarkPlace.None, true,
        [
            At(416.5, 180.5, 24, 23), At(440.5, 161, 24, 23), At(392.8, 161, 24.5, 23), At(416.5, 141.2, 24, 22.5),
            At(185, 89, 64, 16), At(430.5, 89, 64, 16), At(194.5, 70.2, 54.4, 17.5), At(419, 69.8, 54.8, 17.5),
            At(226, 120.8, 19, 8.5), At(390.8, 120.8, 17.5, 17.5), At(196, 169.6, 48, 52.1), At(421.5, 242, 48, 52.1),
            At(199, 234, 72, 62)
        ]
    );

    /// <summary>
    ///     Everything that can be chosen on a controller drawing. A stick click goes with its stick, so it has no place of its
    ///     own.
    ///     Neither has the D-pad as a whole: there is no button in its middle, so it is chosen by its label.
    /// </summary>
    public static IEnumerable<PadControl> Spots { get; } =
        [.. PadControls.All.Where(c => c <= PadControl.DPadRight && c != PadControl.DPad)];

    /// <summary>The picture of a type.</summary>
    public static ControllerArt Of(ControllerType type) {
        return type.Look == ControllerType.DualSense ? DualSense
            : type.Look == ControllerType.DualShock4 ? DualShock4
            : type.Look == ControllerType.Xbox360 ? Xbox360
            : type.Look == ControllerType.SwitchPro ? SwitchPro
            : type.Look == ControllerType.JoyCons ? JoyCons : Xbox;
    }

    /// <summary>The place of a control. Extra buttons have none, since nobody can know where they are.</summary>
    public Rect BoxOf(PadControl control) {
        if (PadControls.IsTouchpadHalf(control)) {
            return Face.WithWidth(Face.Width / 2)
                       .Translate(new Vector(control == PadControls.TouchpadLeft ? 0 : Face.Width / 2, 0));
        }

        if (!PadControls.IsDirection(control)) return Parts[(int) control];
        var pad = PadControls.PadOf(control);
        var box = Parts[(int) pad];
        // The arms of a D-pad lie inside it. The directions of a stick lie on the edge of its cap.
        var (away, size) = pad == PadControl.DPad ? (box.Width * 0.34, box.Width * 0.32) : (box.Width / 2 - 10, 20);
        // The view is tilted, so everything is less high than wide.
        var tilted = away * 0.87;
        var (x, y) = PadControls.DirectionOf(control) switch {
            Direction.Up => (0, -1),
            Direction.Down => (0, 1),
            Direction.Left => (-1, 0),
            _ => (1, 0)
        };
        return At(box.Center.X + x * away, box.Center.Y + y * tilted, size, size);
    }

    /// <summary>The same with the two halves of the touchpad on a controller that has one there.</summary>
    public static IEnumerable<PadControl> SpotsOf(ControllerType type) {
        return HasTouchpad(type)
            ? Spots.Append(PadControls.TouchpadLeft).Append(PadControls.TouchpadRight)
            : Spots;
    }

    private static bool HasTouchpad(ControllerType type) {
        return type.Look == ControllerType.DualSense || type.Look == ControllerType.DualShock4;
    }

    private static Rect At(double x, double y, double width, double height) {
        return new Rect(x - width / 2, y - height / 2, width, height);
    }

    /// <summary>None means that the button's own shape is the symbol.</summary>
    internal enum MarkPlace {
        None,
        Inside,
        Above
    }
}
