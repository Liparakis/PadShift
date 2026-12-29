using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Studio;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Shell;

/// <summary>
///     The block that shows the controller. Every front page has one: it is where the focus starts and returns to, and
///     where actions are carried from one button to another. How it looks is up to each kind.
/// </summary>
internal abstract class HomeScreen(AppWindow app) : Screen(app) {
    private const string PartPrefix = "part:";
    protected const string LabelPrefix = "label:";
    private const double LongestWay = 210;

    private PadControl? _carried;

    public override string FirstFocus => FocusedId;

    /// <summary>What is focused on it, or was last.</summary>
    protected string FocusedId {
        get;
        set {
            field = value;
            Selected = PartOf(value);
        }
    } = IdOf(PadControl.A);

    /// <summary>The control whose action was picked up and not put down yet.</summary>
    protected PadControl? Carried => _carried;

    public bool IsCarrying => _carried is not null;

    /// <summary>The action that is being carried, in words.</summary>
    public string CarriedText => _carried is { } carried ? Job(carried, true) : "";

    /// <summary>The button that is selected on it, or was last.</summary>
    public virtual PadControl? Selected { get; private set; } = PadControl.A;

    protected ControlMap Map => App.Library.Current.Settings.Controls;

    /// <summary>The button that a place or a label stands for.</summary>
    public static PadControl? PartOf(string id) {
        return id.StartsWith(PartPrefix, StringComparison.Ordinal) ? Enum.Parse<PadControl>(id[PartPrefix.Length..])
            : id.StartsWith(LabelPrefix, StringComparison.Ordinal) ? Enum.Parse<PadControl>(id[LabelPrefix.Length..])
            : null;
    }

    /// <summary>
    ///     What is focused to choose a control. Only the D-pad as a whole has no place on the drawing, so that is its
    ///     label. It is there while something is carried that can go to it.
    /// </summary>
    public static string IdOf(PadControl control) {
        return (control == PadControl.DPad ? LabelPrefix : PartPrefix) + PadControls.PlaceOf(control);
    }

    /// <summary>What the shown controller can do, while it is connected.</summary>
    public static ControllerFeatures FeaturesOf(AppWindow app) {
        return app.Library.Shown == app.Library.Connected
            ? app.Monitor.Device?.Features ?? ControllerFeatures.None
            : ControllerFeatures.None;
    }

    public static string StatusOf(SessionState state) {
        return state switch {
            SessionState.Running => Texts.Of("controller.connected"),
            SessionState.Stopped => Texts.Of("controller.paused"),
            SessionState.Silent => Texts.Of("controller.resting_while_a_full_screen"),
            _ => Texts.Of("controller.connect_a_controller")
        };
    }

    /// <summary>Whether a part of the drawing is pressed on the real controller. A stick stands for its
    /// click.</summary>
    public static bool IsDown(PadControl control, in PadState reading) {
        return control switch {
            PadControl.LeftTrigger => reading.LeftTrigger > 0.3,
            PadControl.RightTrigger => reading.RightTrigger > 0.3,
            PadControl.LeftStick => (reading.Buttons & PadButtons.LeftStick) != 0,
            PadControl.RightStick => (reading.Buttons & PadButtons.RightStick) != 0,
            PadControl.DPad => (reading.Buttons &
                                (PadButtons.Up | PadButtons.Down | PadButtons.Left | PadButtons.Right)) != 0,
            _ => reading.IsDown(control)
        };
    }

    /// <summary>Whether it lays itself out in the room there is, instead of having a fixed size.</summary>
    public virtual bool Adapts => false;

    /// <summary>Lets the eyes look at another block.</summary>
    public abstract void LookAway(Vector direction);

    public void PickUp(PadControl control) {
        _carried = control;
        App.Draw(IdOf(control));
    }

    /// <summary>Puts the carried action back where it was.</summary>
    public void Cancel() {
        if (_carried is not { } carried) return;
        _carried = null;
        App.Draw(IdAfter(carried));
    }

    /// <summary>Like <see cref="Cancel" />, for a caller that draws and focuses itself. Returns whether there was
    /// one.</summary>
    public bool Drop() {
        var had = IsCarrying;
        _carried = null;
        if (PartOf(FocusedId) is { } focused) FocusedId = IdAfter(focused);
        return had;
    }

    /// <summary>Opens the choice of what a button does, or puts the carried action on it. A stick stands for its
    /// click.</summary>
    public void Press(PadControl control) {
        if (_carried is not { } carried) {
            if (PadControls.ClickOf(control) is var button && ControlMap.CanRun(button))
                App.Open(new ActionDialog(App, button));
            else PickUp(control);
            return;
        }

        _carried = null;
        if (carried != control && ControlMap.SameKind(carried).Contains(control))
            App.Library.Change(
                Texts.Of("controller.remapping"),
                p => p with {
                    Settings = p.Settings with {
                        Controls = p.Settings.Controls.Assign(control, p.Settings.Controls.RoleOf(carried))
                    }
                }
            );

        App.Draw(IdAfter(control));
    }

    /// <summary>What a button does when it is pressed on its own.</summary>
    public string Job(PadControl control, bool isShort) {
        return App.Actions.NameFor(control, Map) ??
               (isShort ? RoleTexts.Short(control, Map) : RoleTexts.Of(control, Map));
    }

    /// <summary>What the selected button does, or what happens to the carried action there.</summary>
    public string TextOf(PadControl part) {
        return Carried is not { } carried ? Job(part, true)
            : part == carried ? Texts.Of("controller.put_on_a_lit_button", Job(carried, false))
            : Texts.Of("controller.swap_with", Job(carried, false), Job(part, false));
    }

    /// <summary>
    ///     The same as pieces that the user can change one by one, at their places on this block. They fit the
    ///     controller that is shown now.
    /// </summary>
    public virtual IReadOnlyList<Element> TakeApart() {
        return [];
    }

    /// <summary>What is known about a controller besides its name: how it is, and its battery.</summary>
    public static string StateOf(AppWindow app, ControllerType type) {
        var state = app.Session.View.State;
        return type != app.Library.Connected ? Texts.Of("controller.not_connected")
            : state == SessionState.Running && app.Monitor.Battery is { } battery ? Texts.Of(
                battery.IsCharging ? "controller.charging" : "controller.battery", StatusOf(state), battery.Percent
            ) : StatusOf(state);
    }

    /// <summary>
    ///     One way of pressing a button. An empty one offers to be filled, so it is plain that a button can do more.
    /// </summary>
    protected ActionButton BuildWay(PadControl part, RoleTexts.Way way, Theme? theme = null) {
        theme ??= Theme;
        var (button, isLit) = (PadControls.ClickOf(part), theme.Style.IsLit);
        const double size = 16;
        var when = Text(way.What is null ? $"+ {way.When}" : way.When, size, Theme.Quiet);
        var content = Row(7, when);
        if (way.What is { } name) {
            var what = Text(name, size);
            (what.TextWrapping, what.TextTrimming, what.MaxWidth) =
                (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, LongestWay);
            content.Children.Add(what);
        }

        return new ActionButton(
            way.Target, ButtonLook.Quiet, theme, content, Open,
            $"{way.When}: {way.What ?? Texts.Of("controller.nothing_yet")}"
        ) {
            // The controller opens all of them by pressing the button itself.
            Focusable = false, StandsFor = IdOf(part), LightsUp = isLit,
            Padding = new Thickness(isLit ? 10 : 12, 0), CornerRadius = theme.Round(19), MinHeight = isLit ? 28 : 38
        };

        void Open() => App.Open(
            way.Target == RoleTexts.NewCombo ? new ComboDialog(App, button) : new ActionDialog(App, button, way.Target)
        );
    }

    /// <summary>Every way of pressing a button besides the first, or nothing while an action is carried.</summary>
    public Panel BuildWays(PadControl? part, Theme theme) {
        var row = Row(0);
        row.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
        if (part is not { } control || IsCarrying ||
            PadControls.ClickOf(control) is var button && !ControlMap.CanRun(button)) return row;
        var nothing = App.Actions.NameOf(BuiltInActions.Nothing);
        // A stick is named by what moving it does, so its click is one of the other ways.
        var isStick = control is PadControl.LeftStick or PadControl.RightStick;
        foreach (
            var way in RoleTexts.Ways(button, App.Library.Current, App.Library.Shown, App.Actions.NameOf).Skip(isStick
                ? 0
                : 1)
        )
            row.Children.Add(BuildWay(control, way.What == nothing ? way with { What = null } : way, theme));
        return row;
    }

    /// <summary>What the buttons do on this page now, at the right.</summary>
    public Panel BuildHints(double width) {
        var hints = IsCarrying
            ? Pages.BuildHints(
                App, new Hint(PadControl.A, Texts.Of("stage.put_here")),
                new Hint(PadControl.B, Texts.Of("common.cancel"), Cancel)
            )
            : Pages.BuildHints(App, new Hint(PadControl.A, Texts.Of("stage.change"), ChangeSelected));
        hints.Width = width;
        return hints;
    }

    private void ChangeSelected() {
        if (Selected is { } selected) Press(selected);
    }

    // The D-pad as a whole goes away with its label once nothing is carried.
    private static string IdAfter(PadControl control) {
        return IdOf(control == PadControl.DPad ? PadControl.DPadUp : control);
    }
}
