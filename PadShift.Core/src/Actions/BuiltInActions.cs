using System.Collections.Frozen;
using PadShift.Core.Session;

namespace PadShift.Core.Actions;

/// <summary>Something PadShift can do itself, for a button or the quick menu.</summary>
/// <param name="Id">Saved in profiles, so it must never change.</param>
/// <param name="Key">The key it presses, or null when the session or the app carries it out.</param>
/// <param name="Repeats">Whether it goes on while it stays chosen, such as the volume.</param>
public sealed record BuiltInAction(string Id, string Name, DesktopKey? Key = null, bool Repeats = false);

/// <summary>Every action PadShift comes with. A shared profile can use all of them, so none may harm or start anything.</summary>
/// <remarks>An unknown ID is kept, since it may come from a newer version. Pressing it only shows a message.</remarks>
public static class BuiltInActions
{
    public const string QuickMenu = "padshift:quick_menu";
    public const string Keyboard = "padshift:keyboard";
    public const string MuteMicrophone = "padshift:mute_microphone";
    public const string MovementMenu = "padshift:movement_menu";
    public const string Magnet = "padshift:magnet";
    public const string Slowdown = "padshift:slow_near_items";
    public const string Jumps = "padshift:dpad_jumps";
    public const string Calibrate = "padshift:make_it_yours";
    public const string PreviousProfile = "padshift:previous_profile";
    public const string NextProfile = "padshift:next_profile";
    public const string ToggleApp = "padshift:toggle_padshift";
    public const string DeveloperView = "padshift:developer_view";
    public const string MarkMoment = "padshift:mark_moment";
    private const string Prefix = "padshift:";
    private const int LongestId = 64;

    public static IReadOnlyList<BuiltInAction> All { get; } =
    [
        new("padshift:volume_up", "Volume up", DesktopKey.VolumeUp, true),
        new("padshift:volume_down", "Volume down", DesktopKey.VolumeDown, true),
        new("padshift:mute", "Mute sound", DesktopKey.Mute),
        new(MuteMicrophone, "Mute microphone"),
        new("padshift:play_pause", "Play or pause", DesktopKey.PlayPause),
        new("padshift:next_track", "Next track", DesktopKey.NextTrack),
        new("padshift:previous_track", "Previous track", DesktopKey.PreviousTrack),
        new(QuickMenu, "Quick menu"),
        new(Keyboard, "On-screen keyboard"),
        new("padshift:start_menu", "Start menu", DesktopKey.StartMenu),
        new("padshift:switch_windows", "Switch windows", DesktopKey.SwitchWindows),
        new("padshift:show_desktop", "Show desktop", DesktopKey.ShowDesktop),
        new("padshift:screenshot", "Screenshot", DesktopKey.Screenshot),
        new("padshift:copy", "Copy", DesktopKey.Copy),
        new("padshift:cut", "Cut", DesktopKey.Cut),
        new("padshift:paste", "Paste", DesktopKey.Paste),
        new("padshift:undo", "Undo", DesktopKey.Undo),
        new("padshift:redo", "Redo", DesktopKey.Redo),
        new("padshift:select_all", "Select all", DesktopKey.SelectAll),
        new("padshift:find", "Find", DesktopKey.Find),
        new("padshift:enter", "Enter", DesktopKey.Enter),
        new("padshift:new_tab", "New tab", DesktopKey.NewTab),
        new("padshift:close_tab", "Close tab", DesktopKey.CloseTab),
        new("padshift:reopen_tab", "Reopen tab", DesktopKey.ReopenTab),
        new("padshift:refresh", "Refresh", DesktopKey.Refresh),
        new("padshift:zoom_in", "Zoom in", DesktopKey.ZoomIn, true),
        new("padshift:zoom_out", "Zoom out", DesktopKey.ZoomOut, true),
        new("padshift:full_screen", "Full screen", DesktopKey.FullScreen),
        new(MovementMenu, "Movement menu"),
        new(Magnet, "Magnet"),
        new(Slowdown, "Slow near items"),
        new(Jumps, "D-pad jumps"),
        new(Calibrate, "Make it yours"),
        new(PreviousProfile, "Previous profile"),
        new(NextProfile, "Next profile"),
        new(ToggleApp, "Show or hide PadShift"),
        new(DeveloperView, "Developer view"),
        new(MarkMoment, "Mark this moment"),
    ];

    private static readonly FrozenDictionary<string, BuiltInAction> ById = All.ToFrozenDictionary(a => a.Id);

    public static BuiltInAction? Find(string? id) => id is null ? null : ById.GetValueOrDefault(id);

    /// <summary>Whether a profile may hold this ID: an action of PadShift, known or not, or a custom one.</summary>
    public static bool IsActionId(string? id) => CustomAction.IsId(id) ||
        id is { Length: <= LongestId } && id.Length > Prefix.Length && id.StartsWith(Prefix, StringComparison.Ordinal)
        && id.AsSpan(Prefix.Length).IndexOfAnyExcept("abcdefghijklmnopqrstuvwxyz0123456789_") < 0;
}
