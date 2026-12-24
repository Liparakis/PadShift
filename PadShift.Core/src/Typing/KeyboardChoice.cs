namespace PadShift.Core.Typing;

/// <summary>How the user likes to type. It belongs to the person, not to a profile, so it stays the same in every app.</summary>
/// <param name="StickSpeed">How fast the sticks move over the keys in <see cref="KeyboardStyle.TwoSticks"/>, from <see cref="Slowest"/> to <see cref="Fastest"/>.</param>
public sealed record KeyboardChoice(KeyboardStyle Style, int StickSpeed)
{
    public const int Slowest = 1;
    public const int Fastest = 9;

    public static KeyboardChoice Default { get; } = new(KeyboardStyle.OneByOne, 4);

    public double KeysPerSecond => 2 + 3 * StickSpeed;
}
