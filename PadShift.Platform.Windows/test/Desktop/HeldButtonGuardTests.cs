using PadShift.Platform.Windows.Desktop;

namespace PadShift.Platform.Windows.Tests.Desktop;

public class HeldButtonGuardTests {
    [Theory]
    // .NET, a driver, quitting, the Task Manager, Stop-Process, signing out, and a crash right after the start.
    [InlineData(0xE0434352, 60, true)]
    [InlineData(0xC0000005, 5000, true)]
    [InlineData(0, 5000, false)]
    [InlineData(1, 5000, false)]
    [InlineData(0xFFFFFFFF, 5000, false)]
    [InlineData(0x40010004, 5000, false)]
    [InlineData(0xE0434352, 59, false)]
    public void OnlyACrashAfterAWhileStartsPadShiftAgain(uint exitCode, int seconds, bool expected) {
        Assert.Equal(
            expected, HeldButtonGuard.HasCrashed(unchecked((int) exitCode), TimeSpan.FromSeconds(seconds))
        );
    }
}
