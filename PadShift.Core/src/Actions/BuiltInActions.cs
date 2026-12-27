using System.Collections.Frozen;
using PadShift.Core.Session;

namespace PadShift.Core.Actions;

/// <summary>Something PadShift can do itself, for a button or the quick menu.</summary>
/// <param name="Id">Saved in profiles, so it must never change.</param>
/// <param name="Group">Where it is in lists.</param>
/// <param name="Key">The key it presses, or null when the session or the app carries it out.</param>
/// <param name="Repeats">Whether it goes on while it stays chosen, such as the volume.</param>
public sealed record BuiltInAction(string Id, ActionGroup Group, DesktopKey? Key = null, bool Repeats = false) {
    public string Name => Texts.Of("action." + Id[(Id.IndexOf(':') + 1)..]);
}

/// <summary>Every action PadShift comes with. A shared profile can use all of them, so none may harm or start anything.</summary>
/// <remarks>An unknown ID is kept, since it may come from a newer version. Pressing it only shows a message.</remarks>
public static class BuiltInActions {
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

    /// <summary>Turns a button off, so an accidental press does no harm.</summary>
    public const string Nothing = "padshift:nothing";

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
    public const string Dictate = "padshift:dictate";
    public const string VoiceCommand = "padshift:voice_command";
    private const string Prefix = "padshift:";
    private const int LongestId = 64;

    public static IReadOnlyList<BuiltInAction> All { get; } = [
        new(Click, ActionGroup.Basics),
        new(RightClick, ActionGroup.Basics),
        new(MiddleClick, ActionGroup.Basics),
        new(Back, ActionGroup.Basics),
        new(Escape, ActionGroup.Basics, DesktopKey.Escape),
        new(Nothing, ActionGroup.Basics),
        new("padshift:volume_up", ActionGroup.Sound, DesktopKey.VolumeUp, true),
        new("padshift:volume_down", ActionGroup.Sound, DesktopKey.VolumeDown, true),
        new("padshift:mute", ActionGroup.Sound, DesktopKey.Mute),
        new(AppVolumeUp, ActionGroup.Sound, Repeats: true),
        new(AppVolumeDown, ActionGroup.Sound, Repeats: true),
        new(AppMute, ActionGroup.Sound),
        new(NextSoundOutput, ActionGroup.Sound),
        new(MuteMicrophone, ActionGroup.Sound),
        new("padshift:play_pause", ActionGroup.Sound, DesktopKey.PlayPause),
        new("padshift:next_track", ActionGroup.Sound, DesktopKey.NextTrack),
        new("padshift:previous_track", ActionGroup.Sound, DesktopKey.PreviousTrack),
        new(QuickMenu, ActionGroup.PadShift),
        new(SecondMenu, ActionGroup.PadShift),
        new(Keyboard, ActionGroup.Editing),
        new(Dictate, ActionGroup.Editing),
        new(StartMenu, ActionGroup.Windows, DesktopKey.StartMenu),
        new(SwitchWindows, ActionGroup.Windows, DesktopKey.SwitchWindows),
        new(OpenWindows, ActionGroup.Windows),
        new("padshift:last_window", ActionGroup.Windows, DesktopKey.LastWindow),
        new("padshift:show_desktop", ActionGroup.Windows, DesktopKey.ShowDesktop),
        new("padshift:screenshot", ActionGroup.Windows, DesktopKey.Screenshot),
        new("padshift:copy", ActionGroup.Editing, DesktopKey.Copy),
        new("padshift:cut", ActionGroup.Editing, DesktopKey.Cut),
        new("padshift:paste", ActionGroup.Editing, DesktopKey.Paste),
        new("padshift:undo", ActionGroup.Editing, DesktopKey.Undo),
        new("padshift:redo", ActionGroup.Editing, DesktopKey.Redo),
        new(SelectText, ActionGroup.Editing),
        new("padshift:select_all", ActionGroup.Editing, DesktopKey.SelectAll),
        new("padshift:find", ActionGroup.Editing, DesktopKey.Find),
        new("padshift:enter", ActionGroup.Basics, DesktopKey.Enter),
        new(PreviousTab, ActionGroup.Browser, DesktopKey.PreviousTab),
        new(NextTab, ActionGroup.Browser, DesktopKey.NextTab),
        new("padshift:new_tab", ActionGroup.Browser, DesktopKey.NewTab),
        new("padshift:close_tab", ActionGroup.Browser, DesktopKey.CloseTab),
        new("padshift:reopen_tab", ActionGroup.Browser, DesktopKey.ReopenTab),
        new("padshift:refresh", ActionGroup.Browser, DesktopKey.Refresh),
        new("padshift:zoom_in", ActionGroup.Browser, DesktopKey.ZoomIn, true),
        new("padshift:zoom_out", ActionGroup.Browser, DesktopKey.ZoomOut, true),
        new("padshift:full_screen", ActionGroup.Windows, DesktopKey.FullScreen),
        new(Minimize, ActionGroup.Windows),
        new(Maximize, ActionGroup.Windows),
        new(CloseWindow, ActionGroup.Windows),
        new(VoiceCommand, ActionGroup.PadShift),
        new(MovementMenu, ActionGroup.PadShift),
        new(Magnet, ActionGroup.PadShift),
        new(Slowdown, ActionGroup.PadShift),
        new(Jumps, ActionGroup.PadShift),
        new(Calibrate, ActionGroup.PadShift),
        new(PreviousProfile, ActionGroup.PadShift),
        new(NextProfile, ActionGroup.PadShift),
        new(ToggleApp, ActionGroup.PadShift),
        new(DeveloperView, ActionGroup.PadShift),
        new(MarkMoment, ActionGroup.PadShift),
    ];

    private static readonly FrozenDictionary<string, BuiltInAction> ById = All.ToFrozenDictionary(a => a.Id);

    public static BuiltInAction? Find(string? id) => id is null ? null : ById.GetValueOrDefault(id);

    /// <summary>Whether a profile may hold this ID: an action of PadShift, known or not, or a custom one.</summary>
    public static bool IsActionId(string? id) => CustomAction.IsId(id) ||
                                                 id is { Length: <= LongestId } && id.Length > Prefix.Length &&
                                                 id.StartsWith(Prefix, StringComparison.Ordinal)
                                                 && id.AsSpan(Prefix.Length).IndexOfAnyExcept(
                                                     "abcdefghijklmnopqrstuvwxyz0123456789_"
                                                 ) < 0;
}
