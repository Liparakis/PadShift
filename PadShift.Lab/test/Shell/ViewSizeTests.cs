using Avalonia;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Tests.Shell;

public sealed class ViewSizeTests {
    private static readonly Size[] Rooms = [
        new(1280, 720), new(1280, 800), new(3440, 1408), new(810, 1080), new(560, 330), new(3840, 2128), new(640, 360)
    ];

    [Fact]
    public void AnOrdinaryWindowShowsTheWholeSheet() {
        Assert.Equal(1, ViewSize.Default.ScaleIn(ViewSize.Sheet));
        Assert.Equal(1.5, ViewSize.Default.ScaleIn(ViewSize.Sheet * 1.5));
        Assert.Equal(2, (ViewSize.Default with { Interface = 200 }).ScaleIn(ViewSize.Sheet));
    }

    [Fact]
    public void EverySizeLeavesEnoughRoomInEveryWindow() {
        foreach (var room in Rooms) {
            for (var size = ViewSize.Smallest; size <= ViewSize.Largest; size += 5) {
                var page = room / (ViewSize.Default with { Interface = size }).ScaleIn(room);
                Assert.True(page.Width >= 559 && page.Height >= 329, $"{room} at {size}: {page}");
            }
        }
    }

    [Fact]
    public void LargerIsNeverSmaller() {
        foreach (var room in Rooms) {
            var before = 0.0;
            for (var size = ViewSize.Smallest; size <= ViewSize.Largest; size += 5) {
                var scale = (ViewSize.Default with { Interface = size }).ScaleIn(room);
                Assert.True(scale >= before);
                before = scale;
            }
        }
    }

    [Fact]
    public void ActionsGetFewerColumnsWhereThereIsLessRoom() {
        var large = ViewSize.Default with { Text = 200 };
        Assert.Equal(4, ActionList.ColumnsIn(780, ViewSize.Default));
        Assert.Equal(2, ActionList.ColumnsIn(780, large));
        Assert.Equal(1, ActionList.ColumnsIn(200, ViewSize.Default));
        Assert.Equal(0, ActionList.ColumnsIn(200, large));
    }
}
