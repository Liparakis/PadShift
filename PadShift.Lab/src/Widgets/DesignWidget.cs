using Avalonia;
using Avalonia.Controls;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Shell;
using PadShift.Lab.Studio;
using Design = PadShift.Lab.Studio.Design;

namespace PadShift.Lab.Widgets;

/// <summary>A block that the user drew.</summary>
internal sealed class DesignWidget(AppWindow app, Design design) : Screen(app) {
    private readonly ValueGrip _grip = new(app);
    private DesignView? _view;

    public override string Title => design.Name;

    // One that is only looked at has nothing to select.
    public override string FirstFocus => FirstOf(design) ?? App.Desk.Home.FirstFocus;

    /// <summary>What is focused first in a design, or null when nothing in it can be pressed.</summary>
    public static string? FirstOf(Design design) {
        return design.Elements.FirstOrDefault(e => e.CanBePressed) is { } first
            ? DesignView.IdOf(design, first)
            : null;
    }

    public static Block BlockOf(Design design) {
        return new Block(design.Id, a => new DesignWidget(a, design), design.Size, false);
    }

    public override bool Handle(AppCommand command, string focus) {
        return _view?.Handle(command, focus) == true || Theme.Style.IsLit && Pages.Handle(
            App, command, Pages.Controller
        );
    }

    public override Control Build() {
        return _view = new DesignView(App, design, _grip);
    }

    public override void Focused(string id) {
        _grip.Focused(id);
    }

    public override Control BuildCard() {
        return new DesignView(App, design, null) { IsHitTestVisible = false };
    }

    public override void Live(in PadState reading) {
        _view?.Live(reading);
    }
}

/// <summary>An empty page that the user draws on. There is nothing on it that the user did not put there.</summary>
internal sealed class PaperWidget(AppWindow app) : HomeScreen(app) {
    private readonly ValueGrip _grip = new(app);
    private DesignView? _view;

    public override string Title => App.Layout.Name();
    public override string FirstFocus =>
        Design.UsedPad is not null ? FocusedId : DesignWidget.FirstOf(Design) ?? "settings";

    /// <summary>Nothing, unless there is a controller on it to select a button of.</summary>
    public override PadControl? Selected => Design.UsedPad is null ? null : base.Selected;

    private Design Design => App.Desk.PageDesign;

    public override void LookAway(Vector direction) {
        _view?.Look(direction);
    }

    public override void Focused(string id) {
        _grip.Focused(id);
        if (PartOf(id) is null) return;
        FocusedId = id;
        _view?.ShowChosen();
    }

    public override bool Handle(AppCommand command, string focus) {
        if (_view?.Handle(command, focus) == true) return true;
        if (!IsCarrying) return Pages.Handle(App, command, Pages.Controller);
        // There is no button to put it on without a controller.
        if (command != AppCommand.Back && Design.UsedPad is not null) return false;
        Cancel();
        return true;
    }

    public override Control Build() {
        return _view = new DesignView(
            App, Design, _grip, null, Carried is { } carried ? ControlMap.SameKind(carried).ToHashSet() : null
        );
    }

    public override Control BuildCard() {
        return new DesignView(App, Design, null) { IsHitTestVisible = false };
    }

    public override void Live(in PadState reading) {
        _view?.Live(reading);
    }
}
