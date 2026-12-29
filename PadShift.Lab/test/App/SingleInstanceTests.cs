using System.Collections.Concurrent;
using PadShift.Lab.App;

namespace PadShift.Lab.Tests.App;

public sealed class SingleInstanceTests {
    [Fact]
    public void TheRunningOneGetsEachFile() {
        var name = "PadShift.Test." + Guid.NewGuid().ToString("N");
        using var opened = new BlockingCollection<string>();
        using var first = new SingleInstance(name);
        first.Listen(() => { }, () => { }, opened.Add);
        foreach (var path in new[] { @"C:\Για σένα\Couch 2.padshift", @"D:\b.padshift" }) {
            using var second = new SingleInstance(name);
            Assert.True(second.AskToOpen(path));
            Assert.True(opened.TryTake(out var got, TimeSpan.FromSeconds(5)));
            Assert.Equal(path, got);
        }
    }
}
