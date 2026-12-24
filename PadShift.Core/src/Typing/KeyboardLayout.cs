namespace PadShift.Core.Typing;

public enum KeyKind { Character, Shift, Language, Left, Space, Right, Enter, Backspace, Close, Numbers }

/// <param name="ScanCode">Where the key is on a real keyboard. The language in use decides what it types.</param>
/// <param name="X">Left edge, in key widths.</param>
public readonly record struct KeyboardKey(KeyKind Kind, int ScanCode, double X, double Width)
{
    public double Center => X + Width / 2;
}

/// <summary>The keys of the on-screen keyboard. The places match a real keyboard, so every language Windows has works.</summary>
public static class KeyboardLayout
{
    /// <summary>The rows with letters, numbers and signs. The last row has the other keys.</summary>
    public const int CharacterRows = 4;

    /// <summary>In key widths. Every row is this wide.</summary>
    public const int Columns = 12;

    public static IReadOnlyList<IReadOnlyList<KeyboardKey>> Rows { get; } =
    [
        Characters(0x02, 12),
        Characters(0x10, 12),
        [.. Characters(0x1E, 11), new(KeyKind.Character, 0x2B, 11, 1)],
        [new(KeyKind.Character, 0x56, 0, 1), .. Characters(0x2C, 10, 1), new(KeyKind.Character, 0x29, 11, 1)],
        [
            new(KeyKind.Shift, 0, 0, 1.5), new(KeyKind.Language, 0, 1.5, 1), new(KeyKind.Left, 0, 2.5, 1), new(KeyKind.Space, 0, 3.5, 3.5),
            new(KeyKind.Right, 0, 7, 1), new(KeyKind.Enter, 0, 8, 1.5), new(KeyKind.Backspace, 0, 9.5, 1.5), new(KeyKind.Close, 0, 11, 1),
        ],
    ];

    private static KeyboardKey[] Characters(int first, int count, int column = 0) =>
        [.. Enumerable.Range(0, count).Select(i => new KeyboardKey(KeyKind.Character, first + i, column + i, 1))];
}
