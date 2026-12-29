using Avalonia.Media;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Tests.Storage;

public sealed class SkinShelfTests : IDisposable {
    private const string Good =
        """{ "version": 1, "name": "Mine", "look": "light", "accent": 30, "tint": 200, "backdrop": "none", "glass": 40, "soft": true, "roundness": 0 }""";

    private readonly List<string> _problems = [];
    private readonly string _root = Directory.CreateTempSubdirectory("padshift-skins-").FullName;

    public void Dispose() {
        Directory.Delete(_root, true);
    }

    private SkinShelf Open() {
        return new SkinShelf(new LabFolder(_root), _problems);
    }

    private void Put(string name, string text) {
        Directory.CreateDirectory(Path.Combine(_root, "skins"));
        File.WriteAllText(Path.Combine(_root, "skins", name), text);
    }

    [Fact]
    public void ThereAreThreeToChooseFrom() {
        var shelf = Open();
        Assert.Equal(["Glass", "Void", "Light"], shelf.All.Select(s => s.Name));
        Assert.Equal([true, false, false], shelf.All.Select(s => Theme.Of(s).IsGlass));
        foreach (var skin in shelf.All) {
            shelf.Keep(Theme.Of(skin with { Accent = 30 }));
            Assert.Equal(skin with { Accent = 30 }, Open().Load().Definition);
        }

        Assert.Empty(_problems);
    }

    [Fact]
    public void ASkinThatCameWithAPageBelongsToItAndLeavesTheOthersAlone() {
        var shelf = Open();
        var usual = shelf.All[1] with { Accent = 276 };
        shelf.Keep(Theme.Of(usual));
        var theirs = shelf.Add(usual with { Name = "Theirs", IsDark = false, Tint = 40, Roundness = 25 }, null);
        shelf.Keep(Theme.Of(theirs));

        shelf = Open();
        Assert.Equal(theirs, shelf.Load().Definition);
        Assert.Equal(theirs, shelf.For(theirs.Id, usual));
        Assert.Equal(usual, shelf.For(null, theirs));
        Assert.Equal(shelf.All[2], shelf.For(null, shelf.All[2]));
        Assert.Equal(usual, shelf.For("user:skin/gone", theirs));
        Assert.Empty(_problems);

        shelf.Remove(theirs);
        Assert.Empty(Directory.GetFiles(Path.Combine(_root, "skins")));
    }

    [Fact]
    public void AMissingSkinIsReportedAndTheUsualOneIsUsed() {
        Put("mine.json", Good);
        var shelf = Open();
        shelf.Keep(Theme.Of(shelf.All[3]));
        File.Delete(Path.Combine(_root, "skins", "mine.json"));
        Assert.False(Open().Load().Definition.IsOwn);
        Assert.Single(_problems);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("\"version\": 1", "\"version\": 2")]
    [InlineData("\"accent\": 30", "\"accent\": 360")]
    [InlineData("\"glass\": 40", "\"glass\": 101")]
    [InlineData("\"roundness\": 0", "\"roundness\": -1")]
    [InlineData("\"none\"", "\"video\"")]
    [InlineData("\"light\"", "\"sepia\"")]
    [InlineData("\"Mine\"", "\"\"")]
    public void ABadFileIsReportedAndStaysAsItIs(string part, string? instead = null) {
        var text = instead is null ? part : Good.Replace(part, instead);
        Put("bad.json", text);
        Put("good.json", Good);
        Assert.Equal(["user:skin/good"], Open().All.Where(s => s.IsOwn).Select(s => s.Id));
        Assert.Contains("bad.json", Assert.Single(_problems));
        Assert.Equal(text, File.ReadAllText(Path.Combine(_root, "skins", "bad.json")));
    }

    [Fact]
    public void EveryColorOfTheUserCanBeRead() {
        foreach (var isDark in new[] { true, false }) {
            for (var tint = AccentColor.Neutral; tint < AccentColor.Hues; tint += 7) {
                for (var accent = AccentColor.Neutral; accent < AccentColor.Hues; accent += 7) {
                    var theme = Theme.Of(SkinDefinition.BuiltIn(isDark, accent, false) with { Tint = tint });
                    Assert.True(AccentColor.Contrast(theme.Highlight, theme.Background) >= 4.5, $"{tint} {accent}");
                    Assert.True(AccentColor.Contrast(theme.Foreground, theme.Background) >= 12, $"{tint}");
                }
            }
        }
    }

    // The worst a picture can do is to be white behind a dark skin, or black behind a light one.
    [Fact]
    public void TextStaysReadableOnAnyPicture() {
        foreach (var isDark in new[] { true, false }) {
            var theme = Theme.Of(SkinDefinition.BuiltIn(isDark, 215, true) with { Glass = 100 });
            var veil = (ISolidColorBrush) theme.Veil;
            var worst = isDark ? 255 : 0;
            var seen = Color.FromRgb(Mix(veil.Color.R), Mix(veil.Color.G), Mix(veil.Color.B));
            Assert.True(AccentColor.Contrast(theme.Foreground, seen) >= 4.5, $"{isDark}");

            byte Mix(byte color) {
                return (byte) Math.Round(color * veil.Opacity + worst * (1 - veil.Opacity));
            }
        }
    }
}
