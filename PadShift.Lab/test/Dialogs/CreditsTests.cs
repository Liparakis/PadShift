using PadShift.Lab.Dialogs;

namespace PadShift.Lab.Tests.Dialogs;

public class CreditsTests {
    [Fact]
    public void EverythingNamedOnTheScreenIsInTheFileThatShipsWithIt() {
        var file = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, Credits.FileName));
        foreach (var credit in Credits.Pictures.Concat(Credits.Voice).Concat(Credits.Libraries)) {
            Assert.Contains(credit.Work, file);
            Assert.Contains(credit.Address, file);
            Assert.StartsWith("https://", credit.Address);
        }
    }
}
