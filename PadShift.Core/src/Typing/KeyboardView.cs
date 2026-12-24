using System.Numerics;

namespace PadShift.Core.Typing;

/// <summary>What the options of the keyboard can change with the left stick.</summary>
public enum KeyboardOption { Style, StickSpeed }

/// <summary>What the on-screen keyboard shows.</summary>
/// <param name="Row">In <see cref="KeyboardStyle.OneByOne"/>: row of the selected key in <see cref="KeyboardLayout.Rows"/>, or -1 for the suggested words.</param>
/// <param name="Index">Of the selected key or word in its row.</param>
/// <param name="IsLocked">Shift stays on until it is pressed again.</param>
/// <param name="Words">Suggested endings of the word being typed.</param>
/// <param name="PressedAt">When a key was last pressed.</param>
public sealed record KeyboardView(int Row, int Index, bool IsShifted, bool IsLocked, IReadOnlyList<string> Words, double PressedAt)
{
    public KeyboardStyle Style { get; init; }
    /// <summary>See <see cref="KeyboardChoice.StickSpeed"/>.</summary>
    public int StickSpeed { get; init; }
    /// <summary>See <see cref="KeyboardChoice.Place"/>. Already decided when the user left it open.</summary>
    public Vector2 Place { get; init; }
    /// <summary>The option being changed, or null while the options are closed.</summary>
    public KeyboardOption? Option { get; init; }
    /// <summary>The keys the two sticks point at, in <see cref="KeyboardLayout.Rows"/>.</summary>
    public (int Row, int Index) Left { get; init; }
    public (int Row, int Index) Right { get; init; }
    /// <summary>The chosen group of <see cref="RadialKeys"/>, or null.</summary>
    public int? Group { get; init; }
    public bool IsNumbers { get; init; }
}
