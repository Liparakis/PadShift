using PadShift.Lab.Speech;

namespace PadShift.Lab.Tests.Speech;

public sealed class OwnPhrasesTests : IDisposable {
    private readonly List<string> _problems = [];
    private readonly string _root = Directory.CreateTempSubdirectory("padshift-phrases-").FullName;

    private string FilePath => Path.Combine(_root, "phrases.json");

    public void Dispose() {
        Directory.Delete(_root, true);
    }

    [Fact]
    public void TheySurviveAndCanBeChangedAndRemoved() {
        var phrases = Open();
        var movie = new OwnPhrase("Movie time", "padshift:full_screen");
        Assert.True(phrases.Put(null, movie));
        Assert.True(phrases.Put(null, new OwnPhrase("Work", "user:action/1")));
        Assert.True(phrases.Put(movie, movie with { Phrase = "Film" }));
        Assert.Equal(["Film", "Work"], Open().All.Select(p => p.Phrase));

        phrases.Remove(phrases.All[0]);
        Assert.Equal("user:action/1", Assert.Single(Open().All).Action);
        Assert.Empty(_problems);
    }

    [Fact]
    public void TwoThatSoundTheSameAreRefused() {
        var phrases = Open();
        var movie = new OwnPhrase("Movie time", "padshift:full_screen");
        phrases.Put(null, movie);

        Assert.NotNull(phrases.ProblemOf("movie  TIME!", null));
        Assert.Null(phrases.ProblemOf("movie  TIME!", movie));
        Assert.NotNull(phrases.ProblemOf("?!", null));
        Assert.NotNull(phrases.ProblemOf(new string('a', OwnPhrases.LongestPhrase + 1), null));
        Assert.Null(phrases.ProblemOf("Movies", null));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"version":2,"phrases":[]}""")]
    [InlineData("""{"version":1,"phrases":[null]}""")]
    [InlineData("""{"version":1,"phrases":[{"phrase":"a","action":"calc.exe"}]}""")]
    [InlineData("""{"version":1,"phrases":[{"phrase":"!","action":"padshift:copy"}]}""")]
    [InlineData(
        """{"version":1,"phrases":[{"phrase":"a","action":"padshift:copy"},{"phrase":"A.","action":"padshift:cut"}]}"""
    )]
    public void AnUnusableFileIsReportedAndNeverReplaced(string content) {
        File.WriteAllText(FilePath, content);
        var phrases = Open();
        Assert.Empty(phrases.All);
        Assert.Single(_problems);
        Assert.False(phrases.Put(null, new OwnPhrase("Movie", "padshift:copy")));
        Assert.Equal(content, File.ReadAllText(FilePath));
    }

    private OwnPhrases Open() {
        return new OwnPhrases(_root, _problems);
    }
}
