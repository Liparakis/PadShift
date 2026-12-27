using System.Numerics;
using PadShift.Core.Typing;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Tests.Storage;

public sealed class KeyboardChoiceTests : IDisposable {
    private readonly List<string> _problems = [];
    private readonly string _root = Path.Combine(Path.GetTempPath(), "padshift-" + Guid.NewGuid().ToString("N"));
    private string AppFile => Path.Combine(_root, "app.json");

    public void Dispose() {
        Directory.Delete(_root, true);
    }

    [Fact]
    public void TheChoiceAndTheThemeAreKeptTogether() {
        var folder = new LabFolder(_root);
        folder.SaveTheme("Light", 120, false);
        foreach (var style in Enum.GetValues<KeyboardStyle>()) {
            var choice = new KeyboardChoice(style, 7, style == KeyboardStyle.Radial ? null : new Vector2(0.123f, 1));
            folder.KeepKeyboard(choice, _problems);
            var reopened = new LabFolder(_root);
            Assert.Equal(choice, reopened.LoadKeyboard(_problems));
            Assert.Equal(("Light", 120, false), reopened.LoadTheme(_problems));
            reopened.SaveTheme("Light", 120, false);
            Assert.Equal(choice, new LabFolder(_root).LoadKeyboard(_problems));
        }

        Assert.Empty(_problems);
    }

    [Fact]
    public void AFileFromBeforeStillWorksAndIsNotRewrittenForNothing() {
        var folder = new LabFolder(_root);
        folder.KeepKeyboard(folder.LoadKeyboard(_problems), _problems);
        Assert.False(File.Exists(AppFile));
        File.WriteAllText(AppFile, """{ "version": 1, "theme": "Void" }""");
        Assert.Equal(KeyboardChoice.Default, new LabFolder(_root).LoadKeyboard(_problems));
        Assert.Empty(_problems);
    }

    [Fact]
    public void ValuesThatMakeNoSenseAreReportedAndNotUsed() {
        var folder = new LabFolder(_root);
        File.WriteAllText(
            AppFile,
            """{ "version": 1, "theme": "Void", "keyboard": "seven_sticks", "stickSpeed": 900, "keyboardX": 4, "keyboardY": 0.5, "accent": 400 }"""
        );
        Assert.Equal(KeyboardChoice.Default, folder.LoadKeyboard(_problems));
        Assert.Equal(3, _problems.Count);
        Assert.Equal(("Void", null, null), folder.LoadTheme(_problems));
        Assert.Equal(4, _problems.Count);
    }
}
