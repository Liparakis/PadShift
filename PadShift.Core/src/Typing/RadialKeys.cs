using PadShift.Core.Input;

namespace PadShift.Core.Typing;

/// <summary>The keys of radial typing: eight groups of four, clockwise from the top, for letters and for numbers.</summary>
/// <remarks>Letters are in the order of the alphabet. As keys of a real keyboard they follow the Windows language too, in the order of its Latin keys.</remarks>
public static class RadialKeys
{
    /// <summary>The buttons of a group, in the order its keys are read: left, up, right, down.</summary>
    public static IReadOnlyList<PadButtons> Buttons { get; } = [PadButtons.X, PadButtons.Y, PadButtons.B, PadButtons.A];

    private static readonly int[] Letters =
    [
        0x1E, 0x30, 0x2E, 0x20, 0x12, 0x21, 0x22, 0x23, 0x17, 0x24, 0x25, 0x26, 0x32, 0x31, 0x18, 0x19,
        0x10, 0x13, 0x1F, 0x14, 0x16, 0x2F, 0x11, 0x2D, 0x15, 0x2C, 0x33, 0x34, 0x28, 0x35, 0x27, 0x0C,
    ];

    // 1 to 0, then the keys that the letters leave over. 0 marks an empty place.
    private static readonly int[] Numbers =
    [
        0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x1A, 0x1B, 0x2B, 0x29,
        0x27, 0x28, 0x33, 0x34, 0x35, 0x56, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
    ];

    /// <summary>The scan code at a place of a group, or null for an empty one.</summary>
    public static int? At(int group, int place, bool isNumbers) =>
        (isNumbers ? Numbers : Letters)[group * Buttons.Count + place] is > 0 and var code ? code : null;
}
