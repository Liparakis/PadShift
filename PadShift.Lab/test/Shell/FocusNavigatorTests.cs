using Avalonia;
using Avalonia.Controls;
using PadShift.Core.Input;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Tests.Shell;

public class FocusNavigatorTests {
    private static readonly (int Right, int Down)[] Directions = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    public static TheoryData<string> Types => [.. ControllerType.All.Select(t => t.Id)];

    [Theory]
    [MemberData(nameof(Types))]
    public void EveryControlOnEveryControllerCanBeReachedFromEveryOther(string id) {
        var type = ControllerType.All.Single(t => t.Id == id);
        var boxes = ControllerArt.SpotsOf(type).Select(c => ButtonOutline.Of(c, type).Box).ToList();
        Assert.Equal(type.Symbols == ButtonSymbols.PlayStation ? 26 : 24, boxes.Count);
        for (var start = 0; start < boxes.Count; start++) {
            var reached = new HashSet<int> { start };
            var open = new Queue<int>([start]);
            while (open.TryDequeue(out var from)) {
                foreach (var (right, down) in Directions) {
                    if (FocusNavigator.Next(boxes, from, right, down) is { } next && reached.Add(next))
                        open.Enqueue(next);
                }
            }

            Assert.Equal(boxes.Count, reached.Count);
        }
    }

    [Fact]
    public void WhatIsHiddenCannotBeReachedButAHiddenWindowHidesNothing() {
        var button = new Border();
        var block = new Panel { Children = { button } };
        var window = new Panel { Children = { block }, IsVisible = false };
        Assert.True(FocusNavigator.IsShown(button, window));
        block.IsVisible = false;
        Assert.False(FocusNavigator.IsShown(button, window));
        (block.IsVisible, button.IsVisible) = (true, false);
        Assert.False(FocusNavigator.IsShown(button, window));
    }

    [Fact]
    public void AWideRowLeadsToTheOneBesideItAndNotToATabAbove() {
        Rect[] boxes = [new(40, 100, 290, 26), new(160, 50, 100, 30), new(374, 100, 290, 26)];
        Assert.Equal(2, FocusNavigator.Next(boxes, 0, 1, 0));
        Assert.Equal(0, FocusNavigator.Next(boxes, 2, -1, 0));
    }

    [Fact]
    public void ATabLeadsToTheOneFarBesideItAndNotToTheRowBelow() {
        Rect[] boxes = [new(40, 50, 100, 30), new(700, 50, 100, 30), new(40, 90, 400, 30)];
        Assert.Equal(1, FocusNavigator.Next(boxes, 0, 1, 0));
    }

    [Fact]
    public void StaysInTheRowAndStopsAtTheEdge() {
        Rect[] boxes = [new(0, 0, 100, 40), new(180, 0, 100, 40), new(110, 60, 100, 40)];
        Assert.Equal(1, FocusNavigator.Next(boxes, 0, 1, 0));
        Assert.Null(FocusNavigator.Next(boxes, 0, -1, 0));
        Assert.Null(FocusNavigator.Next(boxes, 0, 0, -1));
    }
}
