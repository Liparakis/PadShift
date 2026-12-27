using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.Controls.Documents;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>
/// The connected controller, live, with what each button does wired to it. An action is dragged from one button to
/// another, or picked up and put down.
/// </summary>
internal sealed class ControllerWidget : Shell.Screen {
    private const string PartPrefix = "part:";
    public static readonly Size Size = new(1000, 474);

    /// <summary>The room around the controller itself, where its labels are.</summary>
    public static readonly Thickness Surroundings = new(200, 68, 200, 40);

    private const string LabelPrefix = "label:";
    private const string ExtrasId = "extras";
    private const double PadWidth = 620;

    private const double PadTop = 40;

    // Labels lie in a column on each side of the controller.
    private const double LabelWidth = 196;
    private const double LabelsTop = 58;
    private const double LabelsHeight = 336;

    private const double TallestRow = 45;

    // Between two labels.
    private const double LabelGap = 9;

    // Below the labels, since it can be wider than the room between them.
    private const double CaptionTop = 418;

    // Between the grips.
    private const double ExtrasTop = 368;
    private static readonly double PadLeft = (Size.Width - PadWidth) / 2;

    // A longer name ends in dots.
    private const double LongestWay = 210;

    // A pointer on its way to the boxes below passes other buttons. They only take over the boxes when it rests on
    // them.
    private static readonly TimeSpan Rest = TimeSpan.FromMilliseconds(180);

    private readonly Panel _caption = new() { Width = Size.Width, Height = 58 };
    private readonly DispatcherTimer _rest = new() { Interval = Rest };
    private string? _described;
    private readonly Dictionary<PadControl, ActionButton> _labels = [], _spots = [];
    private ActionButton? _extras;
    private PadView? _pad;
    private EyesView? _eyes;
    private WiringView? _wire;
    private OutlineView? _wholeDPad;
    private PadControl? _carried;
    private PadState _reading;
    private string _focused = IdOf(PadControl.A);

    public ControllerWidget(AppWindow app) : base(app) => _rest.Tick += (_, _) => ShowCaption();

    public override string Title => Texts.Of("controller.controller");
    public override string FirstFocus => _focused;

    /// <summary>What the shown controller can do, while it is connected.</summary>
    public static ControllerFeatures FeaturesOf(AppWindow app) => app.Library.Shown == app.Library.Connected
        ? app.Monitor.Device?.Features ?? ControllerFeatures.None
        : ControllerFeatures.None;

    /// <summary>Whether an action was picked up and not put down yet.</summary>
    public bool IsCarrying => _carried is not null;

    /// <summary>The action that is being carried, in words.</summary>
    public string CarriedText => _carried is { } carried ? Job(carried, isShort: true) : "";

    private ControlMap Map => App.Library.Current.Settings.Controls;
    private SessionState State => App.Session.View.State;

    /// <summary>The button that a place or a label on this widget stands for.</summary>
    public static PadControl? PartOf(string id) =>
        id.StartsWith(PartPrefix, StringComparison.Ordinal) ? Enum.Parse<PadControl>(id[PartPrefix.Length..])
        : id.StartsWith(LabelPrefix, StringComparison.Ordinal) ? Enum.Parse<PadControl>(id[LabelPrefix.Length..])
        : null;

    /// <summary>What is focused to choose a control. Only the D-pad as a whole has no place on the drawing, so that is its label. It is there while something is carried that can go to it.</summary>
    public static string IdOf(PadControl control) =>
        (control == PadControl.DPad ? LabelPrefix : PartPrefix) + PlaceOf(control);

    // The D-pad as a whole goes away with its label once nothing is carried.
    private static string IdAfter(PadControl control) => IdOf(control == PadControl.DPad ? PadControl.DPadUp : control);

    // What a button does when it is pressed on its own.
    private string Job(PadControl control, bool isShort) =>
        App.Actions.NameFor(control, Map) ?? (isShort ? RoleTexts.Short(control, Map) : RoleTexts.Of(control, Map));

    private bool IsChanged(PadControl control) =>
        Map.RoleOf(control) != control || !StarterProfile.IsUntouched(Map, ClickOf(control));

    public override bool Handle(AppCommand command, string focus) {
        if (command != AppCommand.Back || !IsCarrying) return false;
        Cancel();
        return true;
    }

    public override void Focused(string id) {
        _focused = id;
        _rest.Stop();
        if (IsUnderPointer(id)) _rest.Start();
        else if (_described != id) ShowCaption();
        ShowLabels();
        if (_eyes is null) return;
        // They are on the touchpad themselves, and its outline would cut through them.
        Vector target = PartOf(id) is { } part && !PadControls.IsTouchpadHalf(part)
            ? ArtOf().BoxOf(part).Center - ArtOf().Face.Center
            : default;
        _eyes.Look = target == default ? default : target / Math.Max(1, target.Length);
    }

    /// <summary>Lets the eyes look at another widget.</summary>
    public void LookAway(Vector direction) {
        if (_eyes is not null) _eyes.Look = direction;
    }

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

    /// <summary>Like <see cref="Cancel"/>, for a caller that draws and focuses itself. Returns whether there was one.</summary>
    public bool Drop() {
        var had = IsCarrying;
        _carried = null;
        if (PartOf(_focused) is { } focused) _focused = IdAfter(focused);
        return had;
    }

    /// <summary>The click of a stick, or the control itself.</summary>
    public static PadControl ClickOf(PadControl control) => control switch {
        PadControl.LeftStick => PadControl.LeftStickClick,
        PadControl.RightStick => PadControl.RightStickClick,
        _ => control,
    };

    /// <summary>Where a control is on the drawing. A stick click is on its stick.</summary>
    public static PadControl PlaceOf(PadControl control) => control switch {
        PadControl.LeftStickClick => PadControl.LeftStick,
        PadControl.RightStickClick => PadControl.RightStick,
        _ => control,
    };

    /// <summary>Opens the choice of what a button does, or puts the carried action on it. A stick stands for its click.</summary>
    public void Press(PadControl control) {
        if (_carried is not { } carried) {
            if (ClickOf(control) is var button && ControlMap.CanRun(button)) App.Open(new ActionDialog(App, button));
            else PickUp(control);
            return;
        }

        _carried = null;
        if (carried != control && ControlMap.SameKind(carried).Contains(control)) {
            App.Library.Change(
                Texts.Of("controller.remapping"),
                p => p with {
                    Settings = p.Settings with {
                        Controls = p.Settings.Controls.Assign(control, p.Settings.Controls.RoleOf(carried))
                    }
                }
            );
        }

        App.Draw(IdAfter(control));
    }

    private TextBlock? _state;
    private Battery? _battery;

    public override void Live(in PadState reading) {
        if (_pad is not null) _pad.Reading = reading;
        if (_state is not null && _battery != App.Monitor.Battery)
            (_battery, _state.Text) = (App.Monitor.Battery, StateText(App.Library.Shown));
        if (reading.Buttons == _reading.Buttons && reading.Extras == _reading.Extras &&
            (reading.LeftTrigger > 0.3) == (_reading.LeftTrigger > 0.3) &&
            (reading.RightTrigger > 0.3) == (_reading.RightTrigger > 0.3)) return;
        _reading = reading;
        ShowLabels();
    }

    /// <summary>Only the controller, without labels and lines.</summary>
    public override Control BuildCard() => new Border {
        Padding = new Thickness(PadLeft, PadTop, PadLeft, 0),
        Child = new PadView(App.Library.Shown, Theme, PadWidth) { VerticalAlignment = VerticalAlignment.Top },
    };

    public override Control Build() {
        var type = App.Library.Shown;
        var art = ControllerArt.Of(type);
        var allowed = _carried is { } carried ? ControlMap.SameKind(carried).ToHashSet() : null;
        var isAwake = State == SessionState.Running || type != App.Library.Connected;
        var sheet = new Canvas { Width = Size.Width, Height = Size.Height };
        var wires = AddLabels(sheet, type, art, allowed);
        _pad = new PadView(type, Theme, PadWidth) {
            Clear = allowed, IsAwake = isAwake, Reading = type == App.Library.Connected ? App.Monitor.Latest : default,
            Remapped = [.. ControllerArt.SpotsOf(type).Append(PadControl.DPad).Where(IsChanged)],
            IsHitTestVisible = false,
        };
        Place(_pad, PadLeft, PadTop);
        _wire = new WiringView(wires) { Width = Size.Width, Height = Size.Height, IsHitTestVisible = false };
        Place(_wire, 0, 0);
        _eyes = new EyesView(Math.Min(9, Math.Min(art.Face.Width / 14, art.Face.Height / 5)))
            { IsOpen = isAwake, IsHitTestVisible = false };
        var face = ButtonOutline.OfFace(type).Box;
        (_eyes.Width, _eyes.Height) = (face.Width, face.Height);
        Place(_eyes, face.X + PadLeft, face.Y + PadTop + PadView.Headroom);
        foreach (var control in ControllerArt.SpotsOf(type).Where(c => allowed?.Contains(c) != false)) {
            PlaceSpot(
                _spots[control] = new ActionButton(
                    IdOf(control), ButtonLook.Spot, Theme, new Panel(), () => Press(control),
                    $"{ButtonNames.Of(control, type)}: {Job(control, isShort: false)}"
                ) { Outline = ButtonOutline.Of(control, type) }
            );
        }

        var dPad = ButtonOutline.Of(PadControl.DPad, type);
        _wholeDPad = new OutlineView(dPad, Theme);
        Place(_wholeDPad, dPad.Box.X + PadLeft, dPad.Box.Y + PadTop + PadView.Headroom);

        AddHead(sheet, type);
        BuildBelow();
        (_caption.Parent as Panel)?.Children.Remove(_caption);
        Place(_caption, 0, CaptionTop);
        ShowCaption();
        ShowLabels();
        return sheet;

        // What has no button of its own to press on the drawing.
        void BuildBelow() {
            _extras = null;
            if (IsCarrying) return;
            var below = Row(8);
            // One however many there are, since nobody can know where they are on the controller.
            if (type.Extras.Count > 0)
                _extras = Pill(
                    ExtrasId,
                    type.Extras.Count == 1 ? "1 extra button" : Texts.Of("controller.extra_buttons", type.Extras.Count),
                    () => App.Open(new ExtrasDialog(App))
                );
            below.HorizontalAlignment = HorizontalAlignment.Center;
            Place(new Panel { Width = PadWidth, Children = { below } }, PadLeft, ExtrasTop);

            ActionButton Pill(string id, string text, Action press) {
                var pill = new ActionButton(id, ButtonLook.Label, Theme, Text(text, 14.5), press, text)
                    { Padding = new Thickness(14, 5) };
                below.Children.Add(pill);
                return pill;
            }
        }

        void PlaceSpot(ActionButton spot) {
            var box = spot.Outline!.Box;
            (spot.Width, spot.Height) = (box.Width, box.Height);
            (spot.HorizontalContentAlignment, spot.VerticalContentAlignment) =
                (HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            Place(spot, box.X + PadLeft, box.Y + PadTop + PadView.Headroom);
        }

        void Place(Control control, double x, double y) {
            Canvas.SetLeft(control, x);
            Canvas.SetTop(control, y);
            sheet.Children.Add(control);
        }
    }

    /// <summary>
    /// Adds a label for every button and every direction of the D-pad, beside the half of the controller it is on, in an order that
    /// keeps the lines apart. Both sides have the same rows. While something is carried that the D-pad can take, it is one label.
    /// </summary>
    private Dictionary<PadControl, WiringView.Wire> AddLabels(
        Canvas sheet,
        ControllerType type,
        ControllerArt art,
        HashSet<PadControl>? allowed
    ) {
        _labels.Clear();
        _spots.Clear();
        var wires = new Dictionary<PadControl, WiringView.Wire>();
        var dPad = allowed?.Contains(PadControl.DPad) == true
            ? [PadControl.DPad]
            : ControlMap.SameKind(PadControl.DPadUp);
        var buttons = ControllerArt.SpotsOf(type).Where(c => c < PadControl.DPad || PadControls.IsTouchpadHalf(c))
                                   .Concat(dPad).Select(c => (Control: c, Box: art.BoxOf(c))).ToList();
        var most = Math.Max(buttons.Count(b => IsOnLeft(b.Box)), buttons.Count(b => !IsOnLeft(b.Box)));
        var row = Math.Min(TallestRow, LabelsHeight / (most - 1));
        var top = LabelsTop + (LabelsHeight - row * (most - 1)) / 2;
        foreach (var isLeft in new[] { true, false }) {
            var column = buttons.Where(b => IsOnLeft(b.Box) == isLeft)
                                .OrderBy(b => Math.Round(b.Box.Center.Y / 12)).ThenBy(b => isLeft ? b.Box.X : -b.Box.X)
                                .ToList();
            for (var i = 0; i < column.Count; i++) {
                var (control, box) = column[i];
                var middle = top + i * row;
                var height = Math.Min(35, row - LabelGap);
                var label = BuildLabel(control, type, isLeft, height);
                label.Opacity = allowed?.Contains(control) == false ? 0.2 : 1;
                label.IsHitTestVisible = allowed?.Contains(control) != false;
                label.Focusable = control == PadControl.DPad && label.IsHitTestVisible;
                var place = new Panel { Width = LabelWidth, Children = { label } };
                Canvas.SetLeft(place, isLeft ? 0 : Size.Width - LabelWidth);
                Canvas.SetTop(place, middle - height / 2);
                sheet.Children.Add(place);
                _labels[control] = label;
                var toSheet = new Vector(PadLeft, PadTop + PadView.Headroom);
                wires[control] = new WiringView.Wire(
                    new Point(isLeft ? LabelWidth + 4 : Size.Width - LabelWidth - 4, middle),
                    ButtonOutline.Of(control, type).EdgeAt(box.Center.Y, isLeft) + toSheet, box.Translate(toSheet)
                );
            }
        }

        return wires;

        static bool IsOnLeft(Rect box) => box.Center.X < ControllerArt.SheetWidth / 2;
    }

    private ActionButton BuildLabel(PadControl control, ControllerType type, bool isLeft, double height) {
        var text = Text(Job(control, isShort: true), Math.Min(16, height * 0.52));
        text.FontWeight = IsChanged(control) ? FontWeight.Bold : FontWeight.Normal;
        text.TextWrapping = TextWrapping.NoWrap;
        var glyph = new GlyphView(control, type.Symbols, Math.Min(22, height * 0.68));
        return new ActionButton(
            LabelPrefix + control, ButtonLook.Label, Theme, isLeft ? Row(9, text, glyph) : Row(9, glyph, text),
            () => Press(control)
        ) {
            Height = height, Padding = isLeft ? new Thickness(14, 0, 8, 0) : new Thickness(8, 0, 14, 0),
            StandsFor = IdOf(control),
            HorizontalAlignment = isLeft ? HorizontalAlignment.Right : HorizontalAlignment.Left,
        };
    }

    private void AddHead(Canvas sheet, ControllerType type) {
        // Filled while the controller is in use, hollow otherwise. The text says the same.
        var isInUse = type == App.Library.Connected && State == SessionState.Running;
        var light = new IconView(Icons.Light, 14, 2.4, isInUse ? Icons.Light : null);
        if (isInUse) TextElement.SetForeground(light, Theme.Accent);
        var name = Heading(type.Name, 22);
        var state = Text(StateText(type), 13.5, Theme.Quiet);
        (_state, _battery) = (state, App.Monitor.Battery);
        name.HorizontalAlignment = state.HorizontalAlignment = HorizontalAlignment.Center;
        var pick = new ActionButton(
            "type", ButtonLook.Label, Theme, Row(16, light, Column(0, name, state), new IconView(Icons.Open, 14, 2.6)),
            () => App.Open(new ControllersDialog(App)), Texts.Of("controller.controller_2", type.Name, StateText(type))
        ) {
            Padding = new Thickness(20, 6, 20, 8), HorizontalAlignment = HorizontalAlignment.Center,
        };
        // Only as wide as a name needs, so the rest of the row can be dragged.
        var head = Column(0, pick);
        head.Width = 400;
        Canvas.SetLeft(head, (Size.Width - head.Width) / 2);
        sheet.Children.Add(head);
    }

    // One way of pressing a button. An empty one offers to be filled, so it is plain that a button can do more.
    private ActionButton BuildWay(PadControl part, RoleTexts.Way way) {
        var button = ClickOf(part);
        var when = Text(way.What is null ? $"+ {way.When}" : way.When, 16, Theme.Quiet);
        var content = Row(7, when);
        if (way.What is { } name) {
            var what = Text(name, 16);
            (what.TextWrapping, what.TextTrimming, what.MaxWidth) =
                (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, LongestWay);
            content.Children.Add(what);
        }

        return new ActionButton(
            way.Target, ButtonLook.Quiet, Theme, content, Open,
            $"{way.When}: {way.What ?? Texts.Of("controller.nothing_yet")}"
        ) {
            // The controller opens all of them by pressing the button itself.
            Focusable = false, StandsFor = IdOf(part), Padding = new Thickness(12, 0),
            CornerRadius = new CornerRadius(19), Height = 38,
        };

        void Open() => App.Open(
            way.Target == RoleTexts.NewCombo ? new ComboDialog(App, button) : new ActionDialog(App, button, way.Target)
        );
    }

    private ControllerArt ArtOf() => ControllerArt.Of(App.Library.Shown);

    private string StateText(ControllerType type) =>
        type != App.Library.Connected ? Texts.Of("controller.not_connected")
        : State == SessionState.Running && App.Monitor.Battery is { } battery ? Texts.Of(
            battery.IsCharging ? "controller.charging" : "controller.battery", StatusOf(State), battery.Percent
        ) : StatusOf(State);

    public static string StatusOf(SessionState state) => state switch {
        SessionState.Running => Texts.Of("controller.connected"),
        SessionState.Stopped => Texts.Of("controller.paused"),
        SessionState.Silent => Texts.Of("controller.resting_while_a_full_screen"),
        _ => Texts.Of("controller.connect_a_controller"),
    };

    private bool IsUnderPointer(string id) => PartOf(id) is { } part && _labels.TryGetValue(part, out var label) &&
                                              (label.IsPointerOver || _spots.TryGetValue(part, out var spot) &&
                                                  spot.IsPointerOver);

    // The label and the line of the focused button, and of every button that is down on the real controller.
    private void ShowLabels() {
        var focused = PartOf(_focused);
        if (_wholeDPad is not null) _wholeDPad.IsVisible = focused == PadControl.DPad;
        if (_extras is not null) _extras.IsLit = App.Library.Shown.Extras.Any(_reading.IsDown) || _focused == ExtrasId;
        foreach (var (control, label) in _labels) {
            label.IsLit = control == focused || control switch {
                PadControl.LeftTrigger => _reading.LeftTrigger > 0.3,
                PadControl.RightTrigger => _reading.RightTrigger > 0.3,
                PadControl.LeftStick => (_reading.Buttons & PadButtons.LeftStick) != 0,
                PadControl.RightStick => (_reading.Buttons & PadButtons.RightStick) != 0,
                PadControl.DPad => (_reading.Buttons &
                                    (PadButtons.Up | PadButtons.Down | PadButtons.Left | PadButtons.Right)) != 0,
                _ => _reading.IsDown(control),
            };
        }

        _wire?.Show([.. _labels.Where(l => l.Value.IsLit).Select(l => l.Key)]);
    }

    private void ShowCaption() {
        var type = App.Library.Shown;
        _rest.Stop();
        _described = _focused;
        _caption.Children.Clear();
        if (_focused == ExtrasId) {
            Say(Texts.Of("controller.paddles_and_everything_else_your"), 1);
            return;
        }

        if (PartOf(_focused) is not { } part) {
            if (State == SessionState.Stopped)
                Say(
                    Texts.Of(
                        "controller.hold_for_a_second_to", ButtonNames.Of(PadControl.View, type),
                        ButtonNames.Of(PadControl.Menu, type)
                    ), 1
                );
            return;
        }

        if (_carried is { } carried) {
            var job = Job(carried, isShort: false);
            Say(
                part == carried
                    ? Texts.Of("controller.put_on_a_lit_button", job)
                    : Texts.Of("controller.swap_with", job, Job(part, isShort: false)), 1
            );
            return;
        }

        if (!ControlMap.CanRun(ClickOf(part))) {
            Say($"{ButtonNames.Of(part, type)}: {Job(part, isShort: false)}", 1);
            return;
        }

        var symbol = new GlyphView(part, type.Symbols, 26)
            { Margin = new Thickness(6, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        _caption.Children.Add(
            new Border {
                Background = Theme.Raised, CornerRadius = new CornerRadius(24), Height = 48,
                Padding = new Thickness(10, 5),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
                Child = Row(
                    2,
                    [
                        symbol,
                        .. RoleTexts.Ways(ClickOf(part), App.Library.Current, type, App.Actions.NameOf)
                                    .Select(w => BuildWay(part, w))
                    ]
                ),
            }
        );

        void Say(string line, double opacity) {
            var block = Text(line, 18, opacity);
            (block.HorizontalAlignment, block.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Top);
            _caption.Children.Add(block);
        }
    }
}
