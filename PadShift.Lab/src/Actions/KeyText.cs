using System.Globalization;
using Avalonia.Input;

namespace PadShift.Lab.Actions;

/// <summary>Names pressed keys the way a custom action saves them. Must match the names that the platform knows.</summary>
internal static class KeyText {
    private static readonly Dictionary<Key, string> Names = new() {
        [Key.Back] = "backspace", [Key.Tab] = "tab", [Key.Enter] = "enter", [Key.Escape] = "escape",
        [Key.Space] = "space",
        [Key.PageUp] = "page_up", [Key.PageDown] = "page_down", [Key.End] = "end", [Key.Home] = "home",
        [Key.Left] = "left", [Key.Up] = "up", [Key.Right] = "right", [Key.Down] = "down",
        [Key.PrintScreen] = "print_screen", [Key.Insert] = "insert", [Key.Delete] = "delete",
        [Key.OemPlus] = "plus", [Key.OemComma] = "comma", [Key.OemMinus] = "minus", [Key.OemPeriod] = "period",
        [Key.VolumeMute] = "mute", [Key.VolumeDown] = "volume_down", [Key.VolumeUp] = "volume_up",
        [Key.MediaNextTrack] = "next_track", [Key.MediaPreviousTrack] = "previous_track",
        [Key.MediaStop] = "stop_media", [Key.MediaPlayPause] = "play_pause"
    };

    /// <summary>The combination, or null while only Ctrl, Alt, Shift or Windows is down, and for a key without a name.</summary>
    public static string? Of(Key key, KeyModifiers modifiers) {
        var name = key switch {
            >= Key.A and <= Key.Z => key.ToString().ToLowerInvariant(),
            >= Key.D0 and <= Key.D9 => (key - Key.D0).ToString(CultureInfo.InvariantCulture),
            >= Key.F1 and <= Key.F24 => key.ToString().ToLowerInvariant(),
            _ => Names.GetValueOrDefault(key)
        };
        if (name is null) return null;
        var parts = new List<string>();
        if (modifiers.HasFlag(KeyModifiers.Control)) parts.Add("ctrl");
        if (modifiers.HasFlag(KeyModifiers.Alt)) parts.Add("alt");
        if (modifiers.HasFlag(KeyModifiers.Shift)) parts.Add("shift");
        if (modifiers.HasFlag(KeyModifiers.Meta)) parts.Add("win");
        return string.Join('+', parts.Append(name));
    }

    /// <summary>A combination as people write it, such as Ctrl + Shift + S.</summary>
    public static string Show(string combination) {
        return string.Join(
            " + ", combination.Split('+').Select(k => char.ToUpperInvariant(k[0]) + k[1..].Replace('_', ' '))
        );
    }
}
