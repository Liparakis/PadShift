using PadShift.Voice.Commands;

namespace PadShift.Voice.Tests.Commands;

public class PhraseBookTests
{
    private static readonly PhraseBook Book = new([("Close this window", "close"), ("Κλείσε το παράθυρο", "close"), ("Next tab", "next"), ("Go", "one"), ("go!", "two"), ("...", "nothing")]);

    [Theory]
    [InlineData("Close this window.", "close")]
    [InlineData("  close  THIS window!", "close")]
    [InlineData("κλεισε το παραθυρο", "close")]
    [InlineData("Don't close this window", null)]
    [InlineData("Close this window now", null)]
    [InlineData("Close", null)]
    [InlineData("Go", null)] // Stands for two things.
    [InlineData("", null)]
    [InlineData("...", null)]
    public void OnlyAWholePhraseWithOneMeaningCounts(string spoken, string? expected) => Assert.Equal(expected, Book.Find(spoken));

    [Fact]
    public void TheSameMeaningTwiceIsStillOneMeaning() => Assert.Equal("a", new PhraseBook([("Copy", "a"), ("copy", "a")]).Find("copy"));
}
