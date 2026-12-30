using System.Collections.Frozen;
using System.Security;
using Microsoft.Win32;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>Tells games from other apps, by program file name in lower case.</summary>
/// <remarks>
///     Windows recognises games for its Game Bar and writes them down for the user. Reading that finds a game in a
///     window too, without touching the game. Microsoft does not document the place, so without it only what fills the
///     screen counts as a game, as for a game that Windows does not know.
///     <see cref="IsGame" /> is for the input thread. The list is read on a pool thread and replaced as a whole.
/// </remarks>
internal sealed class KnownGames {
    private const string Key = @"System\GameConfigStore\Children", PathName = "MatchedExeFullPath";

    // A game that was just installed is written down a moment after its first start.
    private const double RereadSeconds = 30;

    // Couch use and not games, so PadShift stays on in these, also in full screen. A profile for another app can turn
    // the silence off, so the list only has to cover the usual ones. Not in it: Kodi, Plex HTPC and Steam's Big
    // Picture, which use the controller themselves.
    private static readonly FrozenSet<string> NotGames = new[] {
        "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc", "zen", "librewolf", "chromium",
        "vlc", "mpv", "mpc-hc64", "mpc-hc", "mpc-be64", "potplayermini64", "potplayermini", "wmplayer",
        "microsoft.media.player", "spotify", "applemusic", "itunes", "plex", "stremio",
        "powerpnt", "photos", "discord", "slack", "zoom", "teams", "ms-teams", "explorer", "applicationframehost",
        // Covers the whole screen while a part of it is chosen for a screenshot.
        "snippingtool", "screenclippinghost",
        // Windows counts these as games, but they are used with a pointer.
        "robloxstudiobeta", "leagueclientux"
    }.ToFrozenSet();

    private volatile FrozenSet<string> _names = FrozenSet<string>.Empty;
    private double _readAt = double.NegativeInfinity;

    /// <summary>Reads the list again if it is old or another app came to the front. Returns at once. Input thread
    /// only.</summary>
    public void Refresh(double now, bool isNewApp) {
        if (!isNewApp && now - _readAt < RereadSeconds) return;
        _readAt = now;
        ThreadPool.QueueUserWorkItem(_ => _names = Read());
    }

    /// <param name="app">The app itself, also inside the frame that Windows puts around Store apps.</param>
    /// <param name="program">The program that the window belongs to.</param>
    /// <param name="fillsScreen">Whether it covers its display without being maximized.</param>
    public bool IsGame(string app, string program, bool fillsScreen) {
        return IsGame(app, program, fillsScreen, _names);
    }

    internal static bool IsGame(string app, string program, bool fillsScreen, IReadOnlySet<string> known) {
        return !NotGames.Contains(app) && (known.Contains(app) || (fillsScreen && !NotGames.Contains(program)));
    }

    internal static FrozenSet<string> Read() {
        try {
            using var games = Registry.CurrentUser.OpenSubKey(Key);
            if (games is null) return FrozenSet<string>.Empty;
            var paths = new List<string>();
            foreach (var name in games.GetSubKeyNames()) {
                using var game = games.OpenSubKey(name);
                if (game?.GetValue(PathName) is string { Length: > 0 } path) paths.Add(path);
            }

            return NamesIn(paths);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException) {
            return FrozenSet<string>.Empty;
        }
    }

    internal static FrozenSet<string> NamesIn(IEnumerable<string> paths) {
        return paths.Select(p => Path.GetFileNameWithoutExtension(p).ToLowerInvariant())
            .Where(n => n.Length > 0).ToFrozenSet();
    }
}
