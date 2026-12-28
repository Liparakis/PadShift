using Avalonia;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Tests.Studio;

public sealed class ArrangingTests {
    private static readonly IReadOnlyList<Element> Three = [Box("a", 0, 0, 20), Box("b", 30, 50, 40), Box("c", 180, 90, 20)];

    private static Element Box(string id, double x, double y, double size, string? group = null) {
        return new Element(id, ElementKind.Box, x, y, size, size, Group: group);
    }

    private static Design Of(params IReadOnlyList<Element> pieces) {
        return new Design("user:design/a", "Mine", 300, 200, pieces, "");
    }

    [Fact]
    public void PiecesLineUpInsideTheBoxAroundThem() {
        Assert.Equal([0.0, 0, 0], Arranging.LineUp(Three, true, Side.Left).Select(p => p.X));
        Assert.Equal([90.0, 80, 90], Arranging.LineUp(Three, true, Side.Middle).Select(p => p.X));
        Assert.Equal([90.0, 70, 90], Arranging.LineUp(Three, false, Side.Right).Select(p => p.Y));
        Assert.Equal(Three.Select(p => p.Y), Arranging.LineUp(Three, true, Side.Left).Select(p => p.Y));
    }

    [Theory]
    [InlineData(Side.Left)]
    [InlineData(Side.Middle)]
    [InlineData(Side.Right)]
    public void WhereTheyAreLinedUpIsKnown(object side) {
        Assert.Null(Arranging.LinedUp(Three, true));
        Assert.Equal((Side) side, Arranging.LinedUp(Arranging.LineUp(Three, true, (Side) side), true));
    }

    [Fact]
    public void GapsBecomeTheSameAndTheEndsStay() {
        // 200 wide with 80 of pieces leaves two gaps of 60.
        Assert.Equal([0.0, 80, 180], Arranging.Spread(Three, true).Select(p => p.X));
        Assert.Equal(Three.Take(2), Arranging.Spread([.. Three.Take(2)], true));
    }

    [Fact]
    public void AGroupIsChosenTogether() {
        var design = Of(Box("a", 0, 0, 9, "g"), Box("b", 0, 0, 9), Box("c", 0, 0, 9, "g"));
        Assert.Equal(["a", "c"], Arranging.GroupOf(design, "c"));
        Assert.Equal(["b"], Arranging.GroupOf(design, "b"));
    }

    [Fact]
    public void CopiesHaveTheirOwnIdsAndGroups() {
        var design = Of(Box("box-1", 0, 0, 9, "g"), Box("box-2", 5, 5, 9, "g"));
        var copies = Arranging.Copies(design, design.Elements, 20);
        Assert.Equal(["box-3", "box-4"], copies.Select(c => c.Id));
        Assert.Equal((20.0, 25.0), (copies[0].X, copies[1].Y));
        Assert.Equal(copies[0].Group, copies[1].Group);
        Assert.NotEqual("g", copies[0].Group);
        Assert.True(Of([.. design.Elements, .. copies]).IsValid());
    }

    [Theory]
    [InlineData("a", 1, "bacd")]
    [InlineData("ab", 1, "cabd")]
    [InlineData("cd", 1, "abcd")]
    [InlineData("bd", -1, "badc")]
    [InlineData("ab", -1, "abcd")]
    public void SeveralMoveOneStepAndKeepTheirOrder(string ids, int way, string expected) {
        var design = Of([.. "abcd".Select(c => Box(c.ToString(), 0, 0, 9))]);
        var moved = Arranging.Reorder(design, [.. ids.Select(c => c.ToString())], way);
        Assert.Equal(expected, string.Concat(moved.Elements.Select(e => e.Id)));
    }

    [Fact]
    public void TheyGrowTogetherFromAPoint() {
        var grown = Arranging.Scale(Three, new Point(0, 0), 2);
        Assert.Equal((60.0, 100.0, 80.0), (grown[1].X, grown[1].Y, grown[1].Width));
    }

    [Fact]
    public void WhatWasUndoneCanComeBackUntilSomethingChanges() {
        var (history, first, second) = (new DesignHistory(), Of(Three[0]), Of(Three[1]));
        history.Remember(first);
        Assert.Equal(first, history.Undo(second));
        Assert.Equal(second, history.Redo(first));
        Assert.Equal(first, history.Undo(second));
        history.Remember(first);
        Assert.Null(history.Redo(first));
    }
}
