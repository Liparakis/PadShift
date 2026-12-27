using Avalonia.Input;
using PadShift.Core.Session;

namespace PadShift.Lab.Shell;

/// <summary>The keyboard's version of the controller buttons in PadShift's own window.</summary>
internal static class KeyCommands {
    /// <param name="isTyping">True while a dialog is open, where letters are text.</param>
    public static AppCommand? Find(Key key, KeyModifiers modifiers, bool isTyping) {
        if (modifiers != KeyModifiers.None)
            return key == Key.Z && modifiers == KeyModifiers.Control ? AppCommand.Undo : null;
        return key switch {
            Key.Up => AppCommand.Up,
            Key.Down => AppCommand.Down,
            Key.Left => AppCommand.Left,
            Key.Right => AppCommand.Right,
            Key.Enter => AppCommand.Accept,
            Key.Escape => AppCommand.Back,
            Key.Q when !isTyping => AppCommand.PreviousWidget,
            Key.E when !isTyping => AppCommand.NextWidget,
            Key.X when !isTyping => AppCommand.Reset,
            Key.Y when !isTyping => AppCommand.New,
            _ => null,
        };
    }
}
