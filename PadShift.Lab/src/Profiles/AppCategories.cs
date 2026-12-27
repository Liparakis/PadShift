namespace PadShift.Lab.Profiles;

/// <summary>A kind of app that can share one profile, such as every browser.</summary>
/// <param name="Id">Saved in place of an app name. No program file can have a colon in its name, so the two never mix.</param>
internal sealed record AppCategory(string Id, IReadOnlySet<string> Apps) {
    public string Name => Texts.Of("app_kind." + Id[(Id.IndexOf(':') + 1)..]);
}

/// <summary>
///     The kinds of apps PadShift knows, by program file name. An app of its own profile never uses the one of its
///     kind.
/// </summary>
internal static class AppCategories {
    public static IReadOnlyList<AppCategory> All { get; } = [
        Of(
            "browsers", "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc", "zen", "librewolf",
            "chromium"
        ),
        Of(
            "media", "vlc", "mpv", "mpc-hc64", "mpc-hc", "potplayermini64", "wmplayer", "microsoft.media.player",
            "spotify", "applemusic", "itunes", "plex", "stremio", "kodi"
        ),
        Of("chat", "discord", "slack", "telegram", "whatsapp", "whatsapp.root", "signal", "ms-teams", "teams", "zoom"),
        Of(
            "office", "winword", "excel", "powerpnt", "onenote", "outlook", "olk", "notepad", "notepad++",
            "soffice.bin", "acrobat"
        ),
        Of(
            "stores", "steam", "steamwebhelper", "epicgameslauncher", "galaxyclient", "eadesktop", "upc", "battle.net",
            "playnite.desktopapp", "playnite.fullscreenapp"
        )
    ];

    public static AppCategory? Find(string id) {
        return All.FirstOrDefault(c => c.Id == id);
    }

    public static AppCategory? OfApp(string app) {
        return All.FirstOrDefault(c => c.Apps.Contains(app));
    }

    private static AppCategory Of(string id, params string[] apps) {
        return new AppCategory(
            "category:" + id, apps.ToHashSet(StringComparer.Ordinal)
        );
    }
}
