using PadShift.Core.Session;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Platform.Windows.Tests.Desktop;

public sealed class AppWindowsTests {
    [Fact]
    public void WhatWasUsedLastComesFirstAndUnusedOnesInTheTaskbarLast() {
        // From the front to the back. The first is a tool that always stays on top.
        OpenWindow[] windows = [new(1, "Tool"), new(2, "Never used"), new(3, "Mail"), new(4, "Music")];

        var sorted = AppWindows.Sort(windows, [9, 4, 3], id => id is 1 or 4);

        Assert.Equal([4, 3, 2, 1], sorted.Select(w => w.Id));
    }
}
