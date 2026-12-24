namespace PadShift.Core.Typing;

/// <summary>What the on-screen keyboard shows.</summary>
/// <param name="Row">Row of the selected key in <see cref="KeyboardLayout.Rows"/>, or -1 for the suggested words.</param>
/// <param name="Index">Of the selected key or word in its row.</param>
/// <param name="IsLocked">Shift stays on until it is pressed again.</param>
/// <param name="Words">Suggested endings of the word being typed.</param>
/// <param name="PressedAt">When a key was last pressed.</param>
public sealed record KeyboardView(int Row, int Index, bool IsShifted, bool IsLocked, IReadOnlyList<string> Words, double PressedAt);
