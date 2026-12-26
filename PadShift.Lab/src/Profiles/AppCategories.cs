namespace PadShift.Lab.Profiles;

/// <summary>A kind of app that can share one profile, such as every browser.</summary>
/// <param name="Id">Saved in place of an app name. No program file can have a colon in its name, so the two never mix.</param>
internal sealed record AppCategory(string Id, string Name, IReadOnlySet<string> Apps);

/// <summary>The kinds of apps PadShift knows, by program file name. An app of its own profile never uses the one of its kind.</summary>
internal static class AppCategories
{
    public static IReadOnlyList<AppCategory> All { get; } =
    [
        Of("browsers", "All browsers", "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc", "zen", "librewolf", "chromium"),
        Of("media", "Video and music", "vlc", "mpv", "mpc-hc64", "mpc-hc", "potplayermini64", "wmplayer", "microsoft.media.player", "spotify", "applemusic", "itunes", "plex", "stremio", "kodi"),
        Of("chat", "Chat and calls", "discord", "slack", "telegram", "whatsapp", "whatsapp.root", "signal", "ms-teams", "teams", "zoom"),
        Of("office", "Office and text", "winword", "excel", "powerpnt", "onenote", "outlook", "olk", "notepad", "notepad++", "soffice.bin", "acrobat"),
        Of("stores", "Game launchers", "steam", "steamwebhelper", "epicgameslauncher", "galaxyclient", "eadesktop", "upc", "battle.net", "playnite.desktopapp", "playnite.fullscreenapp"),
    ];

    public static AppCategory? Find(string id) => All.FirstOrDefault(c => c.Id == id);
    public static AppCategory? OfApp(string app) => All.FirstOrDefault(c => c.Apps.Contains(app));

    private static AppCategory Of(string id, string name, params string[] apps) => new("category:" + id, name, apps.ToHashSet(StringComparer.Ordinal));
}
