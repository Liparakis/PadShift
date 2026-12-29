namespace PadShift.Lab.Overlay;

/// <summary>What one overlay window of a display shows.</summary>
/// <remarks>
///     A window keeps a picture as large as itself, 45 MB for a whole display. So the thin line around another window is
///     made of one small window for each side, and one for what is said in its middle. Messages are at the other end of
///     the display than hints and the keyboard.
/// </remarks>
internal enum OverlayPart {
    Main,
    Message,
    Top,
    Left,
    Right,
    Bottom,
    Middle
}
