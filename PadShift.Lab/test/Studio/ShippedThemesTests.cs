using PadShift.Lab.Sharing;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Tests.Studio;

public sealed class ShippedThemesTests {
    [Fact]
    public void ModernIsAThemeFileLikeAnyOther() {
        var look = SharedLookFormat.Read(ShippedThemes.FileOf("modern"));

        Assert.Equal("PadShift", look.Author);
        Assert.Equal(0, look.UnknownBlocks);
        Assert.True(look.Designs.Single().Design.IsPage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(ShippedThemes.Small)]
    public void EveryPageOfModernHasAControllerThatCanBeUsed(string? sheet) {
        var page = ShippedThemes.Modern.At(sheet);

        Assert.NotNull(page.UsedPad);
        Assert.Contains(page.Elements, e => e.Kind == ElementKind.Ways);
        Assert.Contains(page.Elements, e => e.Kind == ElementKind.Hints);
    }

    [Fact]
    public void ThePagesOfModernAreDifferent() {
        Assert.NotEqual(ShippedThemes.Modern.At(null).UsedPad, ShippedThemes.Modern.At(ShippedThemes.Small).UsedPad);
    }

    [Fact]
    public void WordsThatWouldTouchMoveApart() {
        var tops = Fitting.Spread([100, 110, 300], [28, 28, 28]);

        Assert.Equal(34, tops[1] - tops[0], 3);
        Assert.Equal(105, (tops[0] + tops[1]) / 2, 3);
        Assert.Equal(300, tops[2], 3);
    }

    [Fact]
    public void WordsStayBelowTheTabs() {
        Assert.Equal(62, Fitting.Spread([20], [28])[0]);
    }

    [Fact]
    public void WhereAPieceStaysIsKept() {
        var page = new Design("user:design/x", "X", 1280, 720, [
            new Element("a", ElementKind.Text, 0, 0, 10, 10, Text: "A", Fits: true, Edge: Edge.BottomRight)
        ], "");

        var read = DesignFormat.Read(DesignFormat.Write(page), page.Id, "").Elements[0];

        Assert.True(read.Fits);
        Assert.Equal(Edge.BottomRight, read.Edge);
    }
}
