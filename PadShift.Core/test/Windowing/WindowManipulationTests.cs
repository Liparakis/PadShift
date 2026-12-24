using System.Numerics;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Windowing;

public class WindowManipulationTests
{
    private static readonly PadState Bumper = new() { Buttons = PadButtons.LeftBumper };
    private readonly SessionHarness _lab = new();

    // On the title bar of the test window, which starts at 100, 100.
    public WindowManipulationTests() => _lab.Desktop.PointerPosition = new Vector2(500, 110);

    [Fact]
    public void EveryPressSnapsTheSameWindowAgain()
    {
        Assert.Equal(new PixelRect(0, 0, 1000, 1000), Snap(PadButtons.Left));
        Assert.Equal(new PixelRect(1000, 0, 2000, 1000), Snap(PadButtons.Right));
        Assert.Equal(new PixelRect(1000, 0, 2000, 500), Snap(PadButtons.Up));
        Assert.Equal(new PixelRect(0, 0, 1000, 500), Snap(PadButtons.Left));
        Assert.Equal(new PixelRect(0, 0, 1000, 1000), Snap(PadButtons.Down));
        Assert.Equal(new PixelRect(0, 500, 1000, 1000), Snap(PadButtons.Down));
        Assert.Equal(new PixelRect(-500, 500, 0, 1000), Snap(PadButtons.Left));
        Assert.Empty(_lab.Log);
    }

    [Fact]
    public void MaximizedWindowSnapsOnceItIsRestored()
    {
        _lab.Desktop.Window = new ActiveWindow(1, new PixelRect(0, 0, 2000, 1000), true);
        Assert.Null(Snap(PadButtons.Right));
        Assert.Equal(["maximize"], _lab.Log);
        _lab.Desktop.Window = new ActiveWindow(1, new PixelRect(100, 100, 900, 700), false);
        _lab.Idle();
        Assert.Equal(new PixelRect(1000, 0, 2000, 1000), _lab.Desktop.LastBounds);
    }

    [Fact]
    public void PushingPastAnEdgePreviewsAndLettingGoSnaps()
    {
        _lab.Hold(Bumper);
        _lab.Hold(Bumper with { LeftStick = -Vector2.UnitX }, 0.12);
        Assert.InRange(_lab.Desktop.LastBounds!.Value.Left, -500, -60);
        Assert.Equal(new PixelRect(0, 0, 1000, 1000), _lab.Lab.View.WindowOutline);
        _lab.Hold(Bumper);
        Assert.Equal(new PixelRect(0, 0, 1000, 1000), _lab.Desktop.LastBounds);
    }

    [Fact]
    public void EdgeSnappingCanBeTurnedOff()
    {
        _lab.Lab.Settings = _lab.Lab.Settings with { WindowEdgeDistance = 0 };
        _lab.Hold(Bumper);
        _lab.Hold(Bumper with { LeftStick = -Vector2.UnitX }, 0.12);
        _lab.Idle(0.1);
        Assert.Equal(800, _lab.Desktop.LastBounds?.Width);
    }

    [Fact]
    public void PointerTravelsWithTheWindow()
    {
        var offset = _lab.Desktop.PointerPosition - new Vector2(100, 100);
        _lab.Hold(Bumper);
        _lab.Hold(Bumper with { LeftStick = Vector2.UnitX }, 0.2);
        _lab.Hold(Bumper);
        var bounds = _lab.Desktop.LastBounds!.Value;
        Assert.True(bounds.Left > 200);
        Assert.True(Vector2.Distance(offset, _lab.Desktop.PointerPosition - new Vector2(bounds.Left, bounds.Top)) < 1);
    }

    [Fact]
    public void BusyAppGetsTheWholeDistanceLater()
    {
        _lab.Desktop.IsWindowBusy = true;
        _lab.Hold(Bumper);
        _lab.Hold(Bumper with { LeftStick = Vector2.UnitX }, 0.1);
        Assert.Null(_lab.Desktop.LastBounds);
        _lab.Desktop.IsWindowBusy = false;
        _lab.Hold(Bumper with { LeftStick = Vector2.UnitX });
        Assert.InRange(_lab.Desktop.LastBounds!.Value.Left, 200, 300);
    }

    [Fact]
    public void WindowMovesOnlyByItsTitleBar()
    {
        _lab.Desktop.PointerPosition = new Vector2(500, 500);
        Push(new Vector2(1, 0), 0.2);
        Assert.Null(_lab.Desktop.LastBounds);
        Assert.Contains("title bar", _lab.Lab.View.Notice?.Text);
        _lab.Lab.Settings = _lab.Lab.Settings with { WindowHandleHeight = 0 };
        Push(new Vector2(1, 0), 0.2);
        Assert.NotNull(_lab.Desktop.LastBounds);
    }

    [Fact]
    public void RestoredWindowComesToThePointer()
    {
        _lab.Desktop.Window = new ActiveWindow(1, new PixelRect(0, 0, 2000, 1000), true);
        _lab.Desktop.PointerPosition = new Vector2(1500, 10);
        _lab.Hold(Bumper);
        _lab.Hold(Bumper with { LeftStick = Vector2.UnitY });
        _lab.Desktop.Window = new ActiveWindow(1, new PixelRect(100, 100, 900, 700), false);
        _lab.Hold(Bumper with { LeftStick = Vector2.UnitY }, 0.1);
        var bounds = _lab.Desktop.LastBounds!.Value;
        Assert.Equal((900, 800), (bounds.Left, bounds.Width));
        Assert.True(bounds.Top > 50);
        _lab.Hold(Bumper);
        Assert.Equal(new Vector2(1500, bounds.Top + 10), _lab.Desktop.PointerPosition);
    }

    [Fact]
    public void TitleBarCannotLeaveTheScreenAndPushingUpMaximizes()
    {
        Push(-Vector2.UnitY, 0.5);
        Assert.Equal(-10, _lab.Desktop.LastBounds?.Top);
        Assert.Equal(0, _lab.Desktop.PointerPosition.Y);
        Assert.Equal(["maximize"], _lab.Log);
    }

    private void Push(Vector2 stick, double seconds)
    {
        _lab.Hold(Bumper);
        _lab.Hold(Bumper with { LeftStick = stick }, seconds);
        _lab.Idle(0.02);
    }

    private PixelRect? Snap(PadButtons press)
    {
        _lab.Hold(Bumper);
        _lab.Hold(Bumper with { Buttons = Bumper.Buttons | press }, 0.02);
        _lab.Idle();
        return _lab.Desktop.LastBounds;
    }
}
