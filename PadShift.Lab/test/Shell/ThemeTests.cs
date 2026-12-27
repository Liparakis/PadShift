using Avalonia.Media;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Tests.Shell;

public sealed class ThemeTests {
    [Fact]
    public void EveryAccentCanBeReadInBothThemes() {
        foreach (var name in Theme.All.Select(t => t.Name)) {
            for (var accent = AccentColor.Neutral; accent < AccentColor.Hues; accent++) {
                var theme = Theme.Of(name, accent, true);
                Assert.True(AccentColor.Contrast(theme.Highlight, theme.Background) >= 4.5, $"{name} {accent}");
                Assert.True(
                    AccentColor.Contrast(theme.Highlight, ((ISolidColorBrush) theme.OnAccent).Color) >= 4.5,
                    $"{name} {accent}"
                );
            }
        }
    }

    [Fact]
    public void AnUnknownLookFallsBackToTheUsualOne() {
        var theme = Theme.Of("Sepia", 999, null);
        Assert.Equal(("Void", AccentColor.Default, true), (theme.Name, theme.AccentHue, theme.IsGlass));
    }

    [Fact]
    public void TheControllerReachesEveryPartOfTheBarAndComesBack() {
        var accent = AccentColor.Neutral;
        for (var i = 0; i < 40; i++) accent = AccentBar.Next(accent, 1);
        Assert.Equal(AccentColor.Hues - 1, accent);
        for (var i = 0; i < 40; i++) accent = AccentBar.Next(accent, -1);
        Assert.Equal(AccentColor.Neutral, accent);
    }
}
