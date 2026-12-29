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
internal class PaperWidget(AppWindow app) : HomeScreen(app) {
    private readonly ValueGrip _grip = new(app);
    private Design? _shown; // Asked for with every reading of the controller, so it is kept.
    private DesignView? _view;

    public override string Title => App.Layout.Name();
    public override string FirstFocus =>
        Now.UsedPad is not null ? FocusedId : DesignWidget.FirstOf(Now) ?? "settings";

    /// <summary>Nothing, unless there is a controller on it to select a button of.</summary>
    public override PadControl? Selected => (_shown ??= Now).UsedPad is null ? null : base.Selected;

    /// <summary>The page that is open, and the panel over it.</summary>
    protected virtual (Design Page, Design? Panel) Open => App.Studio.Way.Of(App.Desk.PageDesign);

    /// <summary>What can be used now: the open panel, or else the page.</summary>
    private Design Now => Open.Panel ?? Open.Page;

    public override bool Adapts => Open.Page.Adapts;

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
        if (!IsCarrying && command == AppCommand.Back) return GoBack();

        if (!IsCarrying) return Pages.Handle(App, command, Pages.Controller);
        // There is no button to put it on without a controller.
        if (command != AppCommand.Back && Now.UsedPad is not null) return false;
        Cancel();
        return true;
    }

    /// <summary>Goes back to the page before, or to the editor. Returns false when there is neither.</summary>
    protected virtual bool GoBack() {
        if (App.Studio.Way.Back(App.Desk.PageDesign)) App.Draw(FirstFocus);
        else if (!StudioDialog.Resume(App)) return false;
        return true;
    }

    public override Control Build() {
        var (page, panel) = Open;
        _shown = panel ?? page;
        return _view = new DesignView(
            App, page, _grip, null, Carried is { } carried ? ControlMap.SameKind(carried).ToHashSet() : null,
            panel: panel, room: App.Desk.Adapts ? App.Room.Room : null
        );
    }

    public override Control BuildCard() {
        return new DesignView(App, App.Desk.PageDesign.At(null), null) { IsHitTestVisible = false };
    }

    public override void Live(in PadState reading) {
        _view?.Live(reading);
    }
}
