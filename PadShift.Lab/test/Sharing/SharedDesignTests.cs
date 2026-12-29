using System.Text.Json;
using PadShift.Lab.Sharing;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Tests.Sharing;

public sealed class SharedDesignTests {
    [Fact]
    public void ASoundIsMadeAgainUnderANewName() {
        var read = Read("ding.wav", SoundFile.Make(0.1, t => Math.Sin(t * 2000)));

        var name = Assert.Single(read.Files).Key;
        Assert.NotEqual("ding.wav", name);
        Assert.Equal(name, read.Design.Elements[0].Sound);
    }

    [Fact]
    public void ASoundOfPadShiftNeedsNoFile() {
        var read = Read("chime", null);

        Assert.Empty(read.Files);
        Assert.Equal("chime", read.Design.Elements[0].Sound);
    }

    [Fact]
    public void ASoundThatIsMissingIsLeftOutAndOneThatIsNoneIsRefused() {
        Assert.Null(Read("ding.wav", null).Design.Elements[0].Sound);
        Assert.Throws<FormatException>(() => Read("ding.wav", new byte[200]));
        Assert.Throws<JsonException>(() => Read("program.exe", null));
        Assert.Throws<JsonException>(() => Read("../ding.wav", null));
    }

    private static SharedDesign Read(string sound, byte[]? content) {
        var piece = new Element("a", ElementKind.Box, 0, 0, 10, 10, ReactsTo: "Pressed", Sound: sound);
        var files = new Dictionary<string, byte[]>();
        if (content is not null) files["ding.wav"] = content;
        return SharedDesign.Read(
            DesignFormat.Write(new Design("user:design/x", "X", 100, 100, [piece], "")), files, action => action
        );
    }
}
