using System.Collections.Concurrent;
using Avalonia.Media;

namespace PadShift.Lab.Overlay;

/// <summary>A drawing for every action of PadShift, 24 by 24. The user's own actions share one.</summary>
internal static class ActionIcons
{
    public const string Wheel = "M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12M15.5 12A3.5 3.5 0 1 1 8.5 12A3.5 3.5 0 1 1 15.5 12M14.5 9.5L18.4 5.6M9.5 9.5L5.6 5.6M14.5 14.5L18.4 18.4M9.5 14.5L5.6 18.4";
    public const string Apps = "M5 5H10V10H5ZM14 5H19V10H14ZM5 14H10V19H5ZM14 14H19V19H14Z";
    public const string Undo = "M9 5L4 10L9 15M4 10H14A5 5 0 0 1 14 20H9";
    private const string Speaker = "M4 9.5H7.5L12 5.5V18.5L7.5 14.5H4Z";
    private const string Tab = "M3 19V8H9L11 5H21V19Z";
    private const string Lens = "M16 10.5A5.5 5.5 0 1 1 5 10.5A5.5 5.5 0 1 1 16 10.5M14.5 14.5L20 20";
    private const string Own = "M13 3L5 13.5H11L10 21L19 10H13Z";
    // One entry for each action at most, so it is bounded.
    private static readonly ConcurrentDictionary<string, Geometry> Parsed = new();

    public static Geometry Shape(string action) => Parsed.GetOrAdd(PathOf(action), Geometry.Parse);

    public static string PathOf(string action) => action switch
    {
        "padshift:volume_up" => Speaker + "M18 9V15M15 12H21",
        "padshift:volume_down" => Speaker + "M15 12H21",
        "padshift:mute" => Speaker + "M15.5 9.5L20.5 14.5M20.5 9.5L15.5 14.5",
        "padshift:mute_microphone" => "M9 6A3 3 0 0 1 15 6V11A3 3 0 0 1 9 11ZM5.5 11A6.5 6.5 0 0 0 18.5 11M12 17.5V21M4 4L20 20",
        "padshift:play_pause" => "M4.5 6V18L13 12ZM16.5 6.5V17.5M20.5 6.5V17.5",
        "padshift:next_track" => "M6 6V18L15 12ZM18.5 6V18",
        "padshift:previous_track" => "M18 6V18L9 12ZM5.5 6V18",
        "padshift:quick_menu" => Wheel,
        "padshift:keyboard" => "M3 7H21V17H3ZM6.5 10.3H7M10 10.3H10.5M13.5 10.3H14M17 10.3H17.5M8 13.8H16",
        "padshift:start_menu" => Apps,
        "padshift:switch_windows" => "M3 8.5H15V19H3ZM8 8.5V4.5H21V15H15",
        "padshift:show_desktop" => "M3 5H21V16H3ZM9 20H15M12 16V20",
        "padshift:screenshot" => "M4 8V4H8M16 4H20V8M20 16V20H16M8 20H4V16M15.5 12A3.5 3.5 0 1 1 8.5 12A3.5 3.5 0 1 1 15.5 12",
        "padshift:copy" => "M9 9H20V20H9ZM15 9V4H4V15H9",
        "padshift:cut" => "M8.5 17.5A2.5 2.5 0 1 1 3.5 17.5A2.5 2.5 0 1 1 8.5 17.5M20.5 17.5A2.5 2.5 0 1 1 15.5 17.5A2.5 2.5 0 1 1 20.5 17.5M7.5 15.5L16 3.5M16.5 15.5L8 3.5",
        "padshift:paste" => "M8 5H5V21H19V5H16M8 3H16V7H8Z",
        "padshift:undo" => Undo,
        "padshift:redo" => "M15 5L20 10L15 15M20 10H10A5 5 0 0 0 10 20H15",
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
        _ => Own,
    };
}
