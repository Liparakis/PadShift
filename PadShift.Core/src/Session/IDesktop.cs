using System.Numerics;
using PadShift.Core.Geometry;

namespace PadShift.Core.Session;

public enum PointerButton {
    Primary,
    Secondary,
    Middle,
    Back
}

/// <summary>Keyboard actions the session can ask for. The platform decides the actual keys.</summary>
public enum DesktopKey {
    Escape,
    Up,
    Down,
    Left,
    Right,
    PreviousTab,
    NextTab,
    StartMenu,
    SwitchWindows,
    LastWindow,
    Backspace,
    Delete,
    Enter,
    Space,
    NextLanguage,
    SelectLeft,
    SelectRight,
    SelectUp,
    SelectDown,
    SelectWordLeft,
    SelectWordRight,
    VolumeUp,
    VolumeDown,
    Mute,
    PlayPause,
    NextTrack,
    PreviousTrack,
    ShowDesktop,
    Screenshot,
    Copy,
    Cut,
    Paste,
    Undo,
    Redo,
    SelectAll,
    Find,
    NewTab,
    CloseTab,
    ReopenTab,
    Refresh,
    ZoomIn,
    ZoomOut,
    FullScreen
}

/// <summary>
///     Everything the session does to the desktop. Called only from the input thread. Implementations
///     must return quickly and never wait for another application.
/// </summary>
public interface IDesktop {
    Vector2 PointerPosition { get; }

    /// <summary>Whether PadShift must leave the controller to the app in front.</summary>
    /// <param name="inGames">Whether it rests in games. What the user chose for this app goes first.</param>
    bool ShouldRest(bool inGames);

    /// <summary>The last known answer. True for a password field, and as long as it is not known.</summary>
    bool IsTextFieldPrivate { get; }

    void MovePointer(Vector2 position);

    /// <summary>Presses or releases a button. Only <see cref="PointerButton.Primary" /> is ever held.</summary>
    void SetButton(PointerButton button, bool down);

    /// <param name="vertical">In 1/120 notches. Positive scrolls down.</param>
    /// <param name="horizontal">In 1/120 notches. Positive scrolls right.</param>
    void Scroll(int vertical, int horizontal);

    /// <summary>Sends a complete key press, so no key can remain held.</summary>
    void PressKey(DesktopKey key);

    /// <summary>Presses the key at this place of a real keyboard once, with Shift if wanted.</summary>
    void TypeKey(int scanCode, bool isShifted);

    /// <summary>What <see cref="TypeKey" /> types in the language of the app in front, or null for nothing.</summary>
    string? CharacterOf(int scanCode, bool isShifted);

    void TypeText(string text);

    /// <summary>Starts or stops following which text field has the focus, for <see cref="IsTextFieldPrivate"
    /// />.</summary>
    void WatchTextField(bool isTyping);

    /// <summary>The focused window, or null when it cannot be controlled, for example because it runs as
    /// administrator.</summary>
    ActiveWindow? GetActiveWindow();

    /// <summary>Asks for a new place or size. The app follows in its own time.</summary>
    void SetWindowBounds(long windowId, PixelRect bounds);

    /// <summary>
    ///     True while the app has not acted on the last request. Asking again before that would build up a
    ///     backlog, and the window would keep moving after the stick is released.
    /// </summary>
    bool IsWindowBusy(long windowId);

    /// <summary>The part of the nearest display that windows can use, without the taskbar.</summary>
    PixelRect WorkAreaAt(Vector2 point);

    /// <summary>The windows the user can switch to, without the one in front. The one used last comes first.</summary>
    IReadOnlyList<OpenWindow> OtherWindows(int most);

    /// <summary>Brings a window to the front, also a minimized one. Does nothing when it is gone.</summary>
    void ShowWindow(long windowId);

    void ToggleMaximized(long windowId);
    void Minimize(long windowId);
    void Close(long windowId);
}

/// <param name="Name">Its title. Only for the screen, never for a log or a file.</param>
/// <param name="App">Tells which windows belong to the same app. Not for the screen.</param>
public readonly record struct OpenWindow(long Id, string Name, string App = "");

/// <param name="Bounds">The visible frame, without the invisible resize border.</param>
public readonly record struct ActiveWindow(long Id, PixelRect Bounds, bool IsMaximized);
