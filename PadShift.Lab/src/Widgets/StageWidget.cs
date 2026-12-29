using Avalonia;
using Avalonia.Controls;
using PadShift.Lab.Shell;
using PadShift.Lab.Studio;
using Design = PadShift.Lab.Studio.Design;

namespace PadShift.Lab.Widgets;

/// <summary>
///     The page of PadShift that is made of the same pieces that anyone can use, see <see cref="ShippedThemes" />.
///     It is smaller while widgets stand in a row below it.
/// </summary>
internal sealed class StageWidget(AppWindow app) : PaperWidget(app) {
    public override string Title => Texts.Of("controller.controller");

    protected override (Design Page, Design? Panel) Open =>
        (ShippedThemes.Modern.At(App.Desk.HasRow ? ShippedThemes.Small : null), null);

    /// <summary>What nothing else may cover: the controller with its words, the large words, and what the buttons
    /// do.</summary>
    public static Rect[] SolidParts(bool isSmall) {
        return isSmall
            ? [new Rect(170, 60, 940, 334), new Rect(400, 394, 480, 78), new Rect(980, 668, 300, 52)]
            : [
                new Rect(90, 60, 1100, 380), new Rect(210, 440, 860, 110), new Rect(400, 550, 480, 118),
                new Rect(980, 668, 300, 52)
            ];
    }

    /// <summary>Only the controller, without its words.</summary>
    public override Control BuildCard() {
        var page = Open.Page;
        return new DesignView(App, page with { Elements = [page.UsedPad!] }, null) { IsHitTestVisible = false };
    }

    public override IReadOnlyList<Element> TakeApart() {
        return [.. Open.Page.Elements.Select(e => e with { Sheet = null })];
    }

    protected override bool GoBack() {
        return false;
    }
}
