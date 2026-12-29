using System.Text.Json;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Tests.Studio;

public sealed class SheetsTests {
    private static Element Box(string id, string? opens = null) {
        return new Element(id, ElementKind.Box, 0, 0, 10, 10, Opens: opens);
    }

    private static Design Page(params IReadOnlyList<Element> pieces) {
        return new Design("user:design/a", "Mine", 1280, 720, pieces, "") { IsPage = true };
    }

    private static string Ids(Design design) {
        return string.Join(" ", design.Elements.Select(e => e.Id));
    }

    [Fact]
    public void WhatWasThereStaysOnTheFirstPage() {
        var (design, added) = Sheets.Add(Page(Box("a")), false);
        Assert.Equal(["page-1", "page-2"], design.Sheets.Select(s => s.Id));
        Assert.Equal("page-2", added);
        Assert.Equal(("a", ""), (Ids(design.At("page-1")), Ids(design.At("page-2"))));
        Assert.True(design.IsValid());
    }

    [Fact]
    public void APanelOnlyHasItsOwnPieces() {
        var (design, panel) = Sheets.Add(Page(Box("a")), true);
        design = design with { Elements = [.. design.Elements, Box("all"), Box("p") with { Sheet = panel }] };
        Assert.Equal("a all", Ids(design.At(null)));
        Assert.Equal("p", Ids(design.At(panel)));
    }

    [Fact]
    public void NothingLeadsToAPageThatIsGone() {
        var (design, second) = Sheets.Add(Page(Box("a", "page:page-2")), false);
        Assert.True(Sheets.CanRemove(design, second));
        var less = Sheets.Remove(design, second);
        Assert.Null(less.Elements.Single().Opens);
        Assert.True(less.IsValid());
        Assert.False(Sheets.CanRemove(less, "page-1"));
    }

    [Fact]
    public void ACopyOfAPageHasItsOwnPieces() {
        var (design, added) = Sheets.Double(Sheets.Add(Page(Box("box-1")), false).Design, "page-1");
        Assert.Equal(("box-1", "box-2"), (Ids(design.At("page-1")), Ids(design.At(added))));
        Assert.True(design.IsValid());
    }

    [Fact]
    public void ThereIsAWayBack() {
        var (design, second) = Sheets.Add(Page(Box("a")), false);
        (design, var panel) = Sheets.Add(design, true);
        var way = new SheetWay();
        Assert.False(way.Back(design));
        way.Go(design, second);
        way.Go(design, panel);
        Assert.NotNull(way.Of(design).Panel);
        Assert.True(way.Back(design));
        Assert.Equal((Ids(design.At(second)), null), (Ids(way.Of(design).Page), way.Of(design).Panel));
        Assert.True(way.Back(design));
        Assert.Equal("a", Ids(way.Of(design).Page));
        Assert.False(way.Back(design));
    }

    [Fact]
    public void GoingRoundAndRoundDoesNotFillTheMemory() {
        var design = Sheets.Add(Page(Box("a")), false).Design;
        var way = new SheetWay();
        for (var i = 0; i < 1000; i++) way.Go(design, i % 2 == 0 ? "page-2" : "page-1");
        var steps = 0;
        while (way.Back(design)) steps++;
        Assert.InRange(steps, 1, 20);
    }

    [Fact]
    public void PagesAndColorsAreKept() {
        var design = Sheets.Add(Page(Box("a", "page:page-2") with { Color = "color-2" }), true).Design;
        design = Sheets.Add(design, false).Design with { Colors = ["#112233", "accent", "ink", "#445566"] };
        var again = DesignFormat.Read(DesignFormat.Write(design), design.Id, "");
        Assert.Equal(design.Sheets, again.Sheets);
        Assert.Equal(design.Colors, again.Colors);
        Assert.Equal(design.Elements, again.Elements);
        Assert.Equal("accent", again.Colored(again.Elements[0]).Color);
    }

    [Theory]
    [InlineData("\"sheet\": \"page-9\"", "")]
    [InlineData("\"opens\": \"page:page-9\"", "")]
    [InlineData("\"round\": 1", ", \"colors\": [ \"color-1\", \"ink\", \"ink\", \"ink\" ]")]
    [InlineData("\"round\": 1", ", \"colors\": [ \"ink\" ]")]
    [InlineData("\"round\": 1", ", \"sheets\": [ { \"id\": \"p\", \"name\": \"P\", \"isPanel\": true } ]")]
    [InlineData("\"round\": 1", ", \"sheets\": [ null ]")]
    [InlineData("\"round\": 1", ", \"sheets\": [ { \"id\": \"p\", \"name\": \"P\" }, { \"id\": \"p\", \"name\": \"Q\" } ]")]
    public void WhatIsImpossibleIsRefused(string piece, string more) {
        Assert.Throws<JsonException>(() => DesignFormat.Read(
                $$"""
                  { "version": 1, "name": "Mine", "isPage": true, "width": 1280, "height": 720,
                    "elements": [ { "id": "a", "kind": "box", "x": 1, "y": 2, "width": 3, "height": 4, {{piece}} } ]{{more}} }
                  """, "user:design/a", ""
            )
        );
    }

    [Fact]
    public void WhatFillsTheWindowHasNoPlaceOfItsOwn() {
        var design = Page(Box("a"));
        var filled = design.With([design.Elements[0] with { Fills = true, X = 50, Turn = 9 }]).Elements[0];
        Assert.Equal((0.0, 1280.0, 0), (filled.X, filled.Width, filled.Turn));
    }
}
