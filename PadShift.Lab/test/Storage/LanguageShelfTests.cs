using PadShift.Core.Languages;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Tests.Storage;

public sealed class LanguageShelfTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("padshift-languages-").FullName;

    public void Dispose()
    {
        Texts.Use(Texts.English);
        Directory.Delete(_root, true);
    }

    private void Put(string name, string text)
    {
        Directory.CreateDirectory(Path.Combine(_root, "languages"));
        File.WriteAllText(Path.Combine(_root, "languages", name), text);
    }

    private static string German(string done) => $$"""{ "format": 1, "language": "Deutsch", "texts": { "common.done": "{{done}}" } }""";

    [Fact]
    public void AFileInTheFolderCanBeUsedAndIsRemembered()
    {
        Put("deutsch.json", German("Fertig"));
        var shelf = new LanguageShelf(new LabFolder(_root));
        shelf.Use(shelf.All.Single(l => l.Name == "Deutsch"));
        Assert.Equal(("Fertig", "Cancel"), (Texts.Of("common.done"), Texts.Of("common.cancel")));

        Texts.Use(Texts.English);
        shelf = new LanguageShelf(new LabFolder(_root));
        Assert.Equal("Fertig", Texts.Of("common.done"));

        Put("deutsch.json", German("Erledigt"));
        shelf.Reload();
        Assert.Equal("Erledigt", Texts.Of("common.done"));
    }

    [Fact]
    public void ABrokenFileIsReportedAndTheOthersStillWork()
    {
        Put("broken.json", "{");
        Put("deutsch.json", German("Fertig"));
        Put("english.json", German("Never"));
        var shelf = new LanguageShelf(new LabFolder(_root));
        Assert.Equal(["English", "Deutsch"], shelf.All.Select(l => l.Name));
        Assert.Contains("broken.json", Assert.Single(shelf.Problems));
        Assert.Equal("Done", Texts.Of("common.done"));
    }

    [Fact]
    public void AMissingLanguageFallsBackToEnglishAndSaysSo()
    {
        new LabFolder(_root).SaveLanguage("gone");
        var shelf = new LanguageShelf(new LabFolder(_root));
        Assert.Contains("gone", Assert.Single(shelf.Problems));
        Assert.Same(Texts.English, Texts.Current);
    }
}
