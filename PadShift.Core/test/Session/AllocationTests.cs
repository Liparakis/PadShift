using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Session;

/// <summary>
///     A reading comes up to 250 times a second, so one that changes nothing on screen must create nothing. Garbage
///     would pause the input thread.
/// </summary>
public sealed class AllocationTests {
    public static TheoryData<string> Uses => [
        "rest", "rest on an item", "move between items", "move along a title bar", "keyboard", "wheel", "stopped"
    ];

    [Theory]
    [MemberData(nameof(Uses))]
    public void ReadingsThatChangeNothingCreateNothing(string use) {
        // A lot of items, all away from the pointer except for one.
        var items = Enumerable.Range(0, 500)
                              .Select(i => SessionHarness.MakeTarget($"far{i}", i % 20 * 90, 700 + i / 20 * 10, 60, 8))
                              .Append(SessionHarness.MakeTarget("near", 460, 480));
        var harness = new SessionHarness(StarterProfile.Abilities);
        var scene = SessionHarness.MakeScene([.. items]);
        harness.Discovery.Current = scene with { Windows = [scene.Windows[0] with { HasTitleBar = true }] };
        var pad = new PadState();
        switch (use) {
            case "rest":
                harness.Desktop.PointerPosition = new Vector2(1500, 300);
                break;
            case "move between items":
                harness.Desktop.PointerPosition = new Vector2(1200, 300);
                pad = new PadState { LeftStick = new Vector2(0.3f, 0) };
                break;
            case "move along a title bar":
                harness.Desktop.PointerPosition = new Vector2(1000, 10);
                pad = new PadState { LeftStick = new Vector2(0.3f, 0) };
                break;
            case "keyboard":
                harness.Tap(PadButtons.Y);
                Assert.NotNull(harness.Lab.View.Keyboard);
                break;
            case "wheel":
                pad = new PadState { Buttons = PadButtons.Menu };
                harness.Hold(pad, 0.5);
                Assert.NotNull(harness.Lab.View.Menu);
                break;
            case "stopped":
                harness.Lab.ToggleStopped();
                break;
        }

        harness.Hold(pad, 2);
        var before = GC.GetAllocatedBytesForCurrentThread();
        harness.Hold(pad, 0.4);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
