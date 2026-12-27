using System.Collections.Concurrent;
using Avalonia.Media;
using PadShift.Core.Session;

namespace PadShift.Lab.Overlay;

/// <summary>A drawing for every action of PadShift, 24 by 24. The user's own actions share one.</summary>
internal static class ActionIcons {
    public const string Wheel =
        "M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12M15.5 12A3.5 3.5 0 1 1 8.5 12A3.5 3.5 0 1 1 15.5 12M14.5 9.5L18.4 5.6M9.5 9.5L5.6 5.6M14.5 14.5L18.4 18.4M9.5 14.5L5.6 18.4";

    public const string Apps = "M5 5H10V10H5ZM14 5H19V10H14ZM5 14H10V19H5ZM14 14H19V19H14Z";
    public const string Undo = "M9 5L4 10L9 15M4 10H14A5 5 0 0 1 14 20H9";
    public const string Slowdown = "M3 12H7M9.5 12H12.5M14.5 12H16M17.5 12H18.3M21 5V19";
    public const string Tune = "M12 3L13.8 9.2L20 11L13.8 12.8L12 19L10.2 12.8L4 11L10.2 9.2ZM18.5 16V21M16 18.5H21";
    private const string Speaker = "M4 9.5H7.5L12 5.5V18.5L7.5 14.5H4Z";
    private const string Tab = "M3 19V8H9L11 5H21V19Z";
    private const string Lens = "M16 10.5A5.5 5.5 0 1 1 5 10.5A5.5 5.5 0 1 1 16 10.5M14.5 14.5L20 20";
    private const string Pointer = "M6 3L18.5 13H12.5L9.5 19.5Z";
    private const string Mouse = "M5.5 9.5A6.5 6.5 0 0 1 18.5 9.5V14.5A6.5 6.5 0 0 1 5.5 14.5Z";

    private const string Own = "M13 3L5 13.5H11L10 21L19 10H13Z";

    // One entry for each action at most, so it is bounded.
    private static readonly ConcurrentDictionary<string, Geometry> Parsed = new();

    public static Geometry Shape(string action) {
        return Parsed.GetOrAdd(PathOf(action), Geometry.Parse);
    }

    public static string PathOf(string action) {
        return action switch {
            "padshift:click" => Pointer,
            "padshift:right_click" => Mouse + "M12 3V10H18.5V9.5A6.5 6.5 0 0 0 12 3",
            "padshift:middle_click" => Mouse + "M12 6.5V10.5",
            "padshift:last_window" => "M8 4H20V14M4 9H16V20H4ZM7 14.5H12M9.5 12L7 14.5L9.5 17",
            "padshift:back" => "M20 12H5M11 5.5L4.5 12L11 18.5",
            "padshift:escape" => "M5 5H19V19H5ZM9 9L15 15M15 9L9 15",
            "padshift:previous_tab" => Tab + "M14 10.5L10.5 13.5L14 16.5",
            "padshift:next_tab" => Tab + "M10.5 10.5L14 13.5L10.5 16.5",
            "padshift:minimize_window" => "M4 5H20V19H4ZM8 15.5H16",
            "padshift:maximize_window" => "M4 5H20V19H4ZM8 9H16V15H8Z",
            "padshift:close_window" => "M4 5H20V19H4ZM9.5 9.5L14.5 14.5M14.5 9.5L9.5 14.5",
            "padshift:volume_up" => Speaker + "M18 9V15M15 12H21",
            "padshift:volume_down" => Speaker + "M15 12H21",
            "padshift:mute" => Speaker + "M15.5 9.5L20.5 14.5M20.5 9.5L15.5 14.5",
            "padshift:app_volume_up" => Speaker + "M15 5H21V19H15M18 9.5V14.5M15.5 12H20.5",
            "padshift:app_volume_down" => Speaker + "M15 5H21V19H15M15.5 12H20.5",
            "padshift:app_mute" => Speaker + "M15 5H21V19H15M16 10L20 14M20 10L16 14",
            "padshift:next_sound_output" =>
                "M4 14V12A8 8 0 0 1 20 12V14M4 14H7V20H4ZM17 14H20V20H17ZM9 17H15M12.8 14.8L15 17L12.8 19.2",
            "padshift:mute_microphone" =>
                "M9 6A3 3 0 0 1 15 6V11A3 3 0 0 1 9 11ZM5.5 11A6.5 6.5 0 0 0 18.5 11M12 17.5V21M4 4L20 20",
            "padshift:dictate" =>
                "M9 6A3 3 0 0 1 15 6V11A3 3 0 0 1 9 11ZM5.5 11A6.5 6.5 0 0 0 18.5 11M12 17.5V21M8.5 21H15.5",
            "padshift:voice_command" =>
                "M6 7A2.5 2.5 0 0 1 11 7V11A2.5 2.5 0 0 1 6 11ZM3 11A5.5 5.5 0 0 0 14 11M8.5 16.5V20M17 8L21 12L17 16",
            "padshift:play_pause" => "M4.5 6V18L13 12ZM16.5 6.5V17.5M20.5 6.5V17.5",
            "padshift:next_track" => "M6 6V18L15 12ZM18.5 6V18",
            "padshift:previous_track" => "M18 6V18L9 12ZM5.5 6V18",
            "padshift:quick_menu" => Wheel,
            "padshift:keyboard" => "M3 7H21V17H3ZM6.5 10.3H7M10 10.3H10.5M13.5 10.3H14M17 10.3H17.5M8 13.8H16",
            "padshift:start_menu" => Apps,
            "padshift:second_menu" => Wheel,
            "padshift:open_windows" => Wheel,
            "padshift:switch_windows" => "M3 8.5H15V19H3ZM8 8.5V4.5H21V15H15",
            "padshift:show_desktop" => "M3 5H21V16H3ZM9 20H15M12 16V20",
            "padshift:screenshot" =>
                "M4 8V4H8M16 4H20V8M20 16V20H16M8 20H4V16M15.5 12A3.5 3.5 0 1 1 8.5 12A3.5 3.5 0 1 1 15.5 12",
            "padshift:copy" => "M9 9H20V20H9ZM15 9V4H4V15H9",
            "padshift:cut" =>
                "M8.5 17.5A2.5 2.5 0 1 1 3.5 17.5A2.5 2.5 0 1 1 8.5 17.5M20.5 17.5A2.5 2.5 0 1 1 15.5 17.5A2.5 2.5 0 1 1 20.5 17.5M7.5 15.5L16 3.5M16.5 15.5L8 3.5",
            "padshift:paste" => "M8 5H5V21H19V5H16M8 3H16V7H8Z",
            "padshift:undo" => Undo,
            "padshift:redo" => "M15 5L20 10L15 15M20 10H10A5 5 0 0 0 10 20H15",
            "padshift:select_text" => "M5 4H9M7 4V20M5 20H9M12 9H20V15H12Z",
            "padshift:select_all" => "M4 4H20V20H4ZM8 9H16M8 12H16M8 15H13",
            "padshift:find" => Lens,
            "padshift:enter" => "M19 5V12H5M9 8L5 12L9 16",
            "padshift:new_tab" => Tab + "M12 10.5V16.5M9 13.5H15",
            "padshift:close_tab" => Tab + "M9.8 11.3L14.2 15.7M14.2 11.3L9.8 15.7",
            "padshift:reopen_tab" => Tab + "M11 10.5L8.5 13L11 15.5M8.5 13H15.5",
            "padshift:refresh" => "M19.5 12A7.5 7.5 0 1 1 17 6.4M17.5 3V7H13.5",
            "padshift:zoom_in" => Lens + "M10.5 8V13M8 10.5H13",
            "padshift:zoom_out" => Lens + "M8 10.5H13",
            "padshift:full_screen" => "M4 9V4H9M15 4H20V9M20 15V20H15M9 20H4V15",
            "padshift:movement_menu" =>
                "M12 3V21M3 12H21M9.5 5.5L12 3L14.5 5.5M9.5 18.5L12 21L14.5 18.5M5.5 9.5L3 12L5.5 14.5M18.5 9.5L21 12L18.5 14.5",
            "padshift:nothing" => "M12 4A8 8 0 1 1 12 20A8 8 0 1 1 12 4M6.5 6.5L17.5 17.5",
            "padshift:magnet" =>
                "M4.5 4H9.5V12.5A2.5 2.5 0 0 0 14.5 12.5V4H19.5V12.5A7.5 7.5 0 0 1 4.5 12.5ZM4.5 8H9.5M14.5 8H19.5",
            "padshift:slow_near_items" => Slowdown,
            "padshift:dpad_jumps" => "M9 3H15V9H21V15H15V21H9V15H3V9H9Z",
            "padshift:make_it_yours" => Tune,
            "padshift:previous_profile" => "M20 5V19H10V5ZM6.5 8.5L3 12L6.5 15.5",
            "padshift:next_profile" => "M4 5V19H14V5ZM17.5 8.5L21 12L17.5 15.5",
            "padshift:toggle_padshift" => "M4 5H20V19H4ZM9.5 10.5V13.5M14.5 10.5V13.5",
            "padshift:developer_view" => "M8 7L3 12L8 17M16 7L21 12L16 17M13.5 5L10.5 19",
            "padshift:mark_moment" => "M6 3H18V21L12 16.5L6 21Z",
            _ when action.StartsWith(Wheels.WindowPrefix, StringComparison.Ordinal) => "M4 5H20V19H4ZM4 9H20",
            _ => Own
        };
    }
}
