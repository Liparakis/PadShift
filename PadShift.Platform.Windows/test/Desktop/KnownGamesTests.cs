using PadShift.Platform.Windows.Desktop;

namespace PadShift.Platform.Windows.Tests.Desktop;

public sealed class KnownGamesTests {
    private static readonly IReadOnlySet<string> Known = KnownGames.NamesIn(
        [@"C:\Games\Terraria\Terraria.exe", @"C:\Riot\LeagueClientUx.exe", @"C:\Store\Puzzle.exe", ""]
    );

    [Theory]
    // A game that Windows knows counts in a window too. One that it does not know only when it fills the screen.
    [InlineData("terraria", "terraria", false, true)]
    [InlineData("unknowngame", "unknowngame", false, false)]
    [InlineData("unknowngame", "unknowngame", true, true)]
    // Watching something is no game, and neither is a launcher that Windows takes for one.
    [InlineData("plex", "plex", true, false)]
    [InlineData("stremio", "stremio", true, false)]
    [InlineData("powerpnt", "powerpnt", true, false)]
    [InlineData("leagueclientux", "leagueclientux", false, false)]
    // It reads the controller itself, so every press would count twice.
    [InlineData("kodi", "kodi", true, true)]
    // Store apps are in a frame of Windows.
    [InlineData("netflix", "applicationframehost", true, false)]
    [InlineData("puzzle", "applicationframehost", false, true)]
    public void AGameIsToldFromOtherApps(string app, string program, bool fillsScreen, bool expected) {
        Assert.Equal(expected, KnownGames.IsGame(app, program, fillsScreen, Known));
    }
}
