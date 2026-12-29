using Avalonia;
using PadShift.Lab.Shell;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Tests.Studio;

public sealed class AdaptingTests {
    private static readonly Element Box = new("box", ElementKind.Box, 100, 100, 200, 50);

    [Theory]
    [InlineData("TopLeft", 100, 100)]
    [InlineData("Top", 200, 100)]
    [InlineData("TopRight", 300, 100)]
    [InlineData("BottomLeft", 100, 200)]
    [InlineData("BottomRight", 300, 200)]
    public void APieceKeepsItsDistanceToItsEdge(string edge, double x, double y) {
        var piece = Laid(Box with { Edge = Enum.Parse<Edge>(edge) });
        Assert.Equal((x, y, 200, 50), (piece.X, piece.Y, piece.Width, piece.Height));
    }

    [Theory]
    [InlineData("Wide", 400, 50)]
    [InlineData("High", 200, 150)]
    [InlineData("Both", 400, 150)]
    public void AGrowingPieceTakesWhatIsLeft(string grows, double width, double height) {
        var piece = Laid(Box with { Edge = Edge.TopLeft, Grows = Enum.Parse<Growth>(grows) });
        Assert.Equal((100, 100, width, height), (piece.X, piece.Y, piece.Width, piece.Height));
    }

    [Fact]
    public void TextGrowsWithTheUserAndStaysOnItsEdge() {
        var text = Box with { Kind = ElementKind.Text, Size = 20, Edge = Edge.Bottom };
        var piece = Adapting.Of(PageWith(text), ViewSize.Sheet, ViewSize.Default with { Text = 150 }).Elements.Single();
        Assert.Equal((30, 75, 75), (piece.Size, piece.Height, piece.Y));
    }

    [Fact]
    public void AHeadlineFitsALowWindow() {
        var text = Box with { X = 190, Width = 900, Kind = ElementKind.Text, Size = 44, Edge = Edge.Bottom };
        var piece = Adapting.Of(PageWith(text), new Size(640, 364), ViewSize.Default).Elements.Single();
        Assert.Equal((29, 16, 608), (piece.Size, piece.X, piece.Width));
    }

    [Fact]
    public void WhatIsForANarrowWindowIsOnlyThere() {
        var page = PageWith(Box with { Shown = "Narrow" }, Box with { Id = "wide", Shown = "!Narrow" });
        Assert.Equal("wide", Adapting.Of(page, ViewSize.Sheet, ViewSize.Default).Elements.Single().Id);
        Assert.Equal("box", Adapting.Of(page, new Size(800, 900), ViewSize.Default).Elements.Single().Id);
    }

    [Fact]
    public void AdaptingIsKeptInTheFile() {
        var page = PageWith(Box with { Grows = Growth.Both });
        var read = DesignFormat.Read(DesignFormat.Write(page), page.Id, "");
        Assert.True(read.Adapts);
        Assert.Equal(Growth.Both, read.Elements.Single().Grows);
        Assert.DoesNotContain("adapts", DesignFormat.Write(page with { Adapts = false, Elements = [Box] }));
    }

    // 200 wider and 100 higher than the sheet.
    private static Element Laid(Element piece) {
        return Adapting.Of(PageWith(piece), new Size(1480, 820), ViewSize.Default).Elements.Single();
    }

    private static Design PageWith(params Element[] pieces) {
        return new Design("1", "Page", 1280, 720, pieces, "") { IsPage = true, Adapts = true };
    }
}
