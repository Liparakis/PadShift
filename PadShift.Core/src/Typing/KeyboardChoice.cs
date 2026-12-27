using System.Numerics;

namespace PadShift.Core.Typing;

/// <summary>How the user likes to type. It belongs to the person, not to a profile, so it stays the same in every app.</summary>
/// <param name="StickSpeed">
///     How fast the sticks move over the keys in <see cref="KeyboardStyle.TwoSticks" />, from
///     <see cref="Slowest" /> to <see cref="Fastest" />.
/// </param>
/// <param name="Place">
///     Where the keyboard is in the free room of the display, from 0 at the left and top to 1. Null keeps
///     it away from the pointer.
/// </param>
public sealed record KeyboardChoice(KeyboardStyle Style, int StickSpeed, Vector2? Place = null) {
    public const int Slowest = 1;
    public const int Fastest = 9;

    public const int Smallest = 70, Largest = 140, FaintestOpacity = 40, FullOpacity = 100, PercentStep = 10;

    /// <summary>In percent of the usual size.</summary>
    public int Size { get; init; } = 100;

    /// <summary>In percent. Less lets the app shine through.</summary>
    public int Opacity { get; init; } = FullOpacity;

    public static KeyboardChoice Default { get; } = new(KeyboardStyle.OneByOne, 4);

    public double KeysPerSecond => 2 + 3 * StickSpeed;
}
