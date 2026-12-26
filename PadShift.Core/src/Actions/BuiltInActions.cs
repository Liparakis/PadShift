using System.Collections.Frozen;
using PadShift.Core.Session;

namespace PadShift.Core.Actions;

/// <summary>Something PadShift can do itself, for a button or the quick menu.</summary>
/// <param name="Id">Saved in profiles, so it must never change.</param>
/// <param name="Group">Where it is in lists.</param>
/// <param name="Key">The key it presses, or null when the session or the app carries it out.</param>
/// <param name="Repeats">Whether it goes on while it stays chosen, such as the volume.</param>
public sealed record BuiltInAction(string Id, string Name, ActionGroup Group, DesktopKey? Key = null, bool Repeats = false);

/// <summary>Every action PadShift comes with. A shared profile can use all of them, so none may harm or start anything.</summary>
/// <remarks>An unknown ID is kept, since it may come from a newer version. Pressing it only shows a message.</remarks>
public static class BuiltInActions
{
    public const string QuickMenu = "padshift:quick_menu";
    public const string SecondMenu = "padshift:second_menu";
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
    public const string Click = "padshift:click";
    public const string RightClick = "padshift:right_click";
    public const string MiddleClick = "padshift:middle_click";
    public const string Back = "padshift:back";
    public const string Escape = "padshift:escape";
    public const string PreviousTab = "padshift:previous_tab";
    public const string NextTab = "padshift:next_tab";
    public const string StartMenu = "padshift:start_menu";
    public const string SwitchWindows = "padshift:switch_windows";
    public const string Minimize = "padshift:minimize_window";
    public const string Maximize = "padshift:maximize_window";
    public const string CloseWindow = "padshift:close_window";
    public const string OpenWindows = "padshift:open_windows";
    public const string AppVolumeUp = "padshift:app_volume_up";
    public const string AppVolumeDown = "padshift:app_volume_down";
    public const string AppMute = "padshift:app_mute";
    public const string NextSoundOutput = "padshift:next_sound_output";
    public const string SelectText = "padshift:select_text";
    private const string Prefix = "padshift:";
    private const int LongestId = 64;

    public static IReadOnlyList<BuiltInAction> All { get; } =
    [
        new(Click, "Click", ActionGroup.Basics),
        new(RightClick, "Right-click", ActionGroup.Basics),
        new(MiddleClick, "Middle-click", ActionGroup.Basics),
        new(Back, "Back", ActionGroup.Basics),
        new(Escape, "Escape", ActionGroup.Basics, DesktopKey.Escape),
        new("padshift:volume_up", "Volume up", ActionGroup.Sound, DesktopKey.VolumeUp, true),
        new("padshift:volume_down", "Volume down", ActionGroup.Sound, DesktopKey.VolumeDown, true),
        new("padshift:mute", "Mute sound", ActionGroup.Sound, DesktopKey.Mute),
        new(AppVolumeUp, "This app louder", ActionGroup.Sound, Repeats: true),
        new(AppVolumeDown, "This app quieter", ActionGroup.Sound, Repeats: true),
        new(AppMute, "Mute this app", ActionGroup.Sound),
        new(NextSoundOutput, "Next speakers", ActionGroup.Sound),
        new(MuteMicrophone, "Mute microphone", ActionGroup.Sound),
        new("padshift:play_pause", "Play or pause", ActionGroup.Sound, DesktopKey.PlayPause),
        new("padshift:next_track", "Next track", ActionGroup.Sound, DesktopKey.NextTrack),
        new("padshift:previous_track", "Previous track", ActionGroup.Sound, DesktopKey.PreviousTrack),
        new(QuickMenu, "Quick menu", ActionGroup.PadShift),
        new(SecondMenu, "Second wheel", ActionGroup.PadShift),
        new(Keyboard, "On-screen keyboard", ActionGroup.Editing),
        new(StartMenu, "Start menu", ActionGroup.Windows, DesktopKey.StartMenu),
        new(SwitchWindows, "Switch windows", ActionGroup.Windows, DesktopKey.SwitchWindows),
        new(OpenWindows, "Window wheel", ActionGroup.Windows),
        new("padshift:last_window", "Last window", ActionGroup.Windows, DesktopKey.LastWindow),
        new("padshift:show_desktop", "Show desktop", ActionGroup.Windows, DesktopKey.ShowDesktop),
        new("padshift:screenshot", "Screenshot", ActionGroup.Windows, DesktopKey.Screenshot),
        new("padshift:copy", "Copy", ActionGroup.Editing, DesktopKey.Copy),
        new("padshift:cut", "Cut", ActionGroup.Editing, DesktopKey.Cut),
        new("padshift:paste", "Paste", ActionGroup.Editing, DesktopKey.Paste),
        new("padshift:undo", "Undo", ActionGroup.Editing, DesktopKey.Undo),
        new("padshift:redo", "Redo", ActionGroup.Editing, DesktopKey.Redo),
        new(SelectText, "Select text", ActionGroup.Editing),
        new("padshift:select_all", "Select all", ActionGroup.Editing, DesktopKey.SelectAll),
        new("padshift:find", "Find", ActionGroup.Editing, DesktopKey.Find),
        new("padshift:enter", "Enter", ActionGroup.Basics, DesktopKey.Enter),
        new(PreviousTab, "Previous tab", ActionGroup.Browser, DesktopKey.PreviousTab),
        new(NextTab, "Next tab", ActionGroup.Browser, DesktopKey.NextTab),
        new("padshift:new_tab", "New tab", ActionGroup.Browser, DesktopKey.NewTab),
        new("padshift:close_tab", "Close tab", ActionGroup.Browser, DesktopKey.CloseTab),
        new("padshift:reopen_tab", "Reopen tab", ActionGroup.Browser, DesktopKey.ReopenTab),
        new("padshift:refresh", "Refresh", ActionGroup.Browser, DesktopKey.Refresh),
        new("padshift:zoom_in", "Zoom in", ActionGroup.Browser, DesktopKey.ZoomIn, true),
        new("padshift:zoom_out", "Zoom out", ActionGroup.Browser, DesktopKey.ZoomOut, true),
        new("padshift:full_screen", "Full screen", ActionGroup.Windows, DesktopKey.FullScreen),
        new(Minimize, "Minimize", ActionGroup.Windows),
        new(Maximize, "Maximize", ActionGroup.Windows),
        new(CloseWindow, "Close window", ActionGroup.Windows),
        new(MovementMenu, "Movement menu", ActionGroup.PadShift),
        new(Magnet, "Magnet", ActionGroup.PadShift),
        new(Slowdown, "Slow near items", ActionGroup.PadShift),
        new(Jumps, "D-pad jumps", ActionGroup.PadShift),
        new(Calibrate, "Make it yours", ActionGroup.PadShift),
        new(PreviousProfile, "Previous profile", ActionGroup.PadShift),
        new(NextProfile, "Next profile", ActionGroup.PadShift),
        new(ToggleApp, "Show or hide PadShift", ActionGroup.PadShift),
        new(DeveloperView, "Developer view", ActionGroup.PadShift),
        new(MarkMoment, "Mark this moment", ActionGroup.PadShift),
    ];

    private static readonly FrozenDictionary<string, BuiltInAction> ById = All.ToFrozenDictionary(a => a.Id);

    public static BuiltInAction? Find(string? id) => id is null ? null : ById.GetValueOrDefault(id);

    /// <summary>Whether a profile may hold this ID: an action of PadShift, known or not, or a custom one.</summary>
    public static bool IsActionId(string? id) => CustomAction.IsId(id) ||
        id is { Length: <= LongestId } && id.Length > Prefix.Length && id.StartsWith(Prefix, StringComparison.Ordinal)
        && id.AsSpan(Prefix.Length).IndexOfAnyExcept("abcdefghijklmnopqrstuvwxyz0123456789_") < 0;
}
