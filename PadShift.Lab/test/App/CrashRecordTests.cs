using PadShift.Lab.App;

namespace PadShift.Lab.Tests.App;

public class CrashRecordTests {
    [Fact]
    public void ItSaysWhereButNeverWhatWasInTheMessage() {
        try {
            throw new InvalidOperationException("My secret window", new IOException("C:/private.txt"));
        } catch (InvalidOperationException e) {
            var text = CrashRecord.Describe(e);
            Assert.Contains(nameof(InvalidOperationException), text);
            Assert.Contains(nameof(IOException), text);
            Assert.Contains(nameof(ItSaysWhereButNeverWhatWasInTheMessage), text);
            Assert.DoesNotContain("secret", text);
            Assert.DoesNotContain("private.txt", text);
        }
    }
}
