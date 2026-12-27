using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>Everything one button does: a card for each way of pressing it, and the actions to choose from.</summary>
/// <param name="target">
///     The card to start with: <c>when:</c> and the way of pressing, or <c>combo:</c> and the ID of a
///     combo.
/// </param>
internal sealed class ActionDialog(
    AppWindow app,
    PadControl control,
    string target = ActionDialog.Prefix + "Press",
    bool isChoosing = false
) : BindingBoard(app, target, isChoosing) {
    private const string Prefix = "when:";

    /// <summary>Starts the ID of a combo's card.</summary>
    public const string ComboPrefix = "combo:";


    private const double UsualVibration = 0.6;

    private long _lastPull = long.MinValue / 2;
    private StepSlider? _slideSpeed;

    // Built once, so the knob slides. Null for everything that cannot get stiff.
    private StepSlider? _stiffness;

    private double Side => IsPage ? 420 : 296;
    private ControllerType Type => App.Library.Shown;
    private ControlMap Map => App.Library.Current.Settings.Controls;

    // The halves of a touchpad are on the picture like every usual button.
    private bool IsExtra => PadControls.IsExtra(control) && !ControllerArt.SpotsOf(Type).Contains(control);

    // The trigger that clicks also clicks while its stiffness is tried out. That must not press the button below the
    // pointer.
    private bool IsTryingOut =>
        Map.RoleOf(control) == PadControl.RightTrigger && Environment.TickCount64 - _lastPull < 250;

    private bool CanSlide => PadControls.IsTouchpadHalf(control) &&
                             HomeScreen.FeaturesOf(App).HasFlag(ControllerFeatures.Touchpad);

    private bool IsSliding => App.Library.Current.Settings.TouchpadSpeed > 0;

    private bool CanTilt => Map.RoleOf(control) == PadControl.LeftTrigger &&
                            HomeScreen.FeaturesOf(App).HasFlag(ControllerFeatures.Gyro);

    public override string Title => ButtonNames.Of(control, Type);

    private bool IsChanged => !StarterProfile.IsUntouched(Map, control) || (IsExtra && Map.RoleOf(control) != control);

    private string UsualHold => RoleTexts.Hold(control, App.Library.Current, Type) ?? Nothing;

    private StepSlider? BuildStiffness() {
        return HomeScreen.FeaturesOf(App).HasFlag(ControllerFeatures.TriggerResistance) &&
               ParameterOf(Map.RoleOf(control)) is { } parameter
            ? new StepSlider(
                App, parameter, Texts.Of("button_screen.stiffness"), 0.2, Side,
                v => v switch {
                    <= 0 => Texts.Of("common.off"), < 0.4 => Texts.Of("button_screen.light"),
                    < 0.75 => Texts.Of("common.medium"), _ => Texts.Of("common.strong")
                }
            ) { IsLocked = () => IsTryingOut }
            : null;
    }

    private static string? ParameterOf(PadControl role) {
        return role switch {
            PadControl.RightTrigger => "trigger.resistance",
            PadControl.LeftTrigger => "trigger.resistance_left",
            _ => null
        };
    }

    public override void Live(in PadState reading) {
        if ((control == PadControl.LeftTrigger ? reading.LeftTrigger : reading.RightTrigger) > 0.1)
            _lastPull = Environment.TickCount64;
    }

    protected override bool IsTarget(string id) {
        return id.StartsWith(Prefix, StringComparison.Ordinal) ||
               id.StartsWith(ComboPrefix, StringComparison.Ordinal);
    }

    // Nothing is left of the cards. Without this, the focus would slip to a narrower button below them.
    public override bool Handle(AppCommand command, string focus) {
        return command == AppCommand.Left && IsTarget(focus) ||
               _stiffness?.Handle(command, focus) == true ||
               _slideSpeed?.Handle(command, focus) == true ||
               base.Handle(command, focus);
    }

    protected override Control BuildTargets() {
        var cards = Column(IsPage ? 2 : 6, Card(Prefix + "Press"));
        if (Map.Allows(control, GestureKind.DoubleTap)) cards.Children.Add(Card(Prefix + "DoubleTap"));
        if (Map.Allows(control, GestureKind.Hold)) cards.Children.Add(Card(Prefix + "Hold"));
        else {
            cards.Children.Add(
                new Border {
                    Padding = new Thickness(14, 9),
                    Child = Column(
                        1, Text("Hold", 14, Theme.Quiet), Text(Texts.Of("button_screen.always", UsualHold), 17)
                    )
                }
            );
        }

        // One that was just recorded has no action yet.
        var combos = Map.Combos.Select(c => c.Combo).Where(c => c.Starter == control).ToList();
        if (ComboOf(Target) is { } recorded && !combos.Contains(recorded)) combos.Add(recorded);
        if (combos.Count > 0) {
            cards.Children.Add(
                new Border {
                    Padding = new Thickness(14, 12, 0, 2),
                    Child = Text(
                        combos.Count == 1 ? "1 combo" : Texts.Of("button_screen.combos", combos.Count), 14, Theme.Quiet
                    )
                }
            );
        }

        foreach (var combo in combos) cards.Children.Add(Card(ComboPrefix + combo.Id));

        var tools = Column(
            IsPage ? 2 : 8, Tool("record", Texts.Of("button_screen.add_a_combo"), () => App.Open(new ComboDialog(App, control)))
        );
        if (Map.Combos.Any(c => c.Combo.Starter == control)) {
            tools.Children.Add(
                Tool(
                    "clear_combos", Texts.Of("button_screen.remove_its_combos"),
                    () => Change(m => m.WithoutCombos(control), Prefix + "Press")
                )
            );
        }

        if (IsChanged) {
            tools.Children.Add(
                Tool("clear", Texts.Of("button_screen.reset", Title), () => Change(Cleared, Prefix + "Press"))
            );
        }

        if (IsExtra) tools.Children.Add(Tool("remove", Texts.Of("button_screen.remove_this_button"), Remove));
        if (PadControls.IsDirection(control)) {
            tools.Children.Add(
                Tool("whole", Texts.Of("button_screen.move_the_whole_d_pad"), () => App.PickUp(PadControl.DPad))
            );
        }

        if (!IsPage) tools.Children.Add(Tool("done", Texts.Of("common.done"), Leave));
        if (Map.RoleOf(control) == PadControl.Menu) {
            tools.Children.Add(
                Tool("menu", Texts.Of("button_screen.change_the_quick_menu"), () => App.Open(new QuickMenuDialog(App)))
            );
        }

        var side = Column(14, IsPage ? Heading(Title, 34) : Row(16, MarkOf(control), Heading(Title, 28)));
        // An extra button is not on the picture.
        if (IsPage && ControllerArt.SpotsOf(Type).Contains(control))
            side.Children.Add(new PadCloseUp(control, Type, Theme, new Size(Side, 160)));
        if ((_stiffness ??= BuildStiffness()) is { } stiffness) {
            side.Children.Add(
                Column(6, Text(Texts.Of("button_screen.how_hard_to_pull"), 16, Theme.Quiet), stiffness.Build())
            );
        }

        if (Map.RoleOf(control) == PadControl.RightTrigger &&
            HomeScreen.FeaturesOf(App).HasFlag(ControllerFeatures.TriggerVibration)) {
            side.Children.Add(
                Switch(
                    "buzz", Texts.Of("button_screen.vibrate_when_it_clicks"),
                    App.Library.Current.Settings.TriggerVibration > 0,
                    () => App.Library.Change(
                        Texts.Of("button_screen.trigger_vibration"),
                        p => p with {
                            Settings = p.Settings with {
                                TriggerVibration = p.Settings.TriggerVibration > 0 ? 0 : UsualVibration
                            }
                        }
                    )
                )
            );
        }

        if (CanSlide) {
            var slide = Column(
                6,
                Switch(
                    "slide", Texts.Of("button_screen.slide_to_move_the_pointer"), IsSliding,
                    () => App.Library.Change(
                        Texts.Of("button_screen.touchpad"),
                        p => p with {
                            Settings = p.Settings with { TouchpadSpeed = p.Settings.TouchpadSpeed > 0 ? 0 : 1 }
                        }
                    )
                )
            );
            // Its lowest step is not off, since the switch does that and the slider would vanish below the focus.
            if (IsSliding) {
                slide.Children.Add(
                    (_slideSpeed ??= new StepSlider(
                        App, "touchpad.speed", Texts.Of("button_screen.touchpad_speed"), 0.4, Side,
                        v => v switch {
                            < 0.8 => Texts.Of("button_screen.slow"), < 1.6 => Texts.Of("common.medium"),
                            _ => Texts.Of("button_screen.fast")
                        }
                    ) { Least = 0.2 }).Build()
                );
            }

            side.Children.Add(slide);
        }

        if (CanTilt) {
            side.Children.Add(
                Switch(
                    "tilt", Texts.Of("button_screen.tilt_to_aim_while_held"),
                    App.Library.Current.Settings.GyroSpeed > 0,
                    () => App.Library.Change(
                        Texts.Of("button_screen.tilt_to_aim"),
                        p => p with { Settings = p.Settings with { GyroSpeed = p.Settings.GyroSpeed > 0 ? 0 : 1 } }
                    )
                )
            );
        }

        side.Children.AddRange([new ScrollViewer { MaxHeight = IsPage ? 210 : IsExtra ? 250 : 400, Content = cards }, tools]);
        if (IsExtra) side.Children.Add(BuildRoles());
        side.Width = Side;
        return side;
    }

    protected override void Leave() {
        if (IsExtra) App.Open(new ExtrasDialog(App, control));
        else App.CloseDialog(HomeScreen.IdOf(control));
    }

    protected override ActionSlot SlotOf(string target) {
        if (ComboOf(target) is { } combo) return SlotOf(combo);
        var gesture = GestureOf(target);
        var press = RoleTexts.Press(control, App.Library.Current, Type);
        var usual = gesture?.Kind == GestureKind.Hold ? UsualHold :
            gesture is not null ? Nothing :
            IsExtra ? Map.RoleOf(control) == control ? Nothing : RoleTexts.Name(Map.RoleOf(control)) : press.What;
        var current = gesture is { } g ? Map.ActionOf(g) : Map.ActionOf(control);
        var isChanged = current is not null || (gesture is null && IsExtra && usual != Nothing);
        return new ActionSlot(
            gesture is { } named ? ButtonNames.Of(named, Type) : $"{press.When} {Title}", () => MarkOf(control),
            current, Put, () => App.Open(new ActionDialog(App, control, target))
        ) {
            Now = current is null ? usual : App.Actions.NameOf(current),
            UsualAction = gesture?.Kind == GestureKind.Hold ? ActionPlaces.UsualHold(control, Map) :
                gesture is null && !IsExtra ? ActionPlaces.UsualPress(Map.JobOf(control)) : null,
            Reset = !isChanged ? null :
                usual == Nothing || (IsExtra && gesture is null) ? Texts.Of("common.clear") :
                Texts.Of("button_screen.back_to", usual),
            Note = current is null ? NoteOf(gesture) : null
        };

        void Put(string? action) {
            Change(
                m => {
                    if (gesture is not { } to)
                        return action is null && IsExtra ? m.Assign(control, control) : m.WithAction(control, action);
                    return m.WithGesture(to, action);
                }, target
            );
        }
    }

    private ActionSlot SlotOf(PadCombo combo) {
        var (target, current) = (ComboPrefix + combo.Id, Map.ActionOf(combo));
        return new ActionSlot(
            ButtonNames.Of(combo, Type), () => ComboView.Of(combo.Buttons, Type, 34), current, Put,
            () => App.Open(new ActionDialog(App, control, target))
        ) {
            Now = current is null ? Nothing : App.Actions.NameOf(current),
            Reset = Texts.Of("button_screen.remove_this_combo"),
            Note = NoteOf(combo)
        };

        void Put(string? action) {
            var isFull = action is not null && Map.Combos.Count == ControlMap.MostCombos && current is null;
            Change(m => m.WithCombo(combo, action), action is null ? Prefix + "Press" : target);
            if (isFull) App.Toast(Texts.Of("button_screen.a_profile_can_have_combos", ControlMap.MostCombos));
        }
    }

    // Everything the user gave this button. What PadShift came with comes back.
    private ControlMap Cleared(ControlMap map) {
        var cleared = map.WithoutCombos(control);
        foreach (var (gesture, _) in map.Gestures.Where(g => g.Gesture.Uses(control)))
            cleared = cleared.WithGesture(gesture, null);
        if (IsExtra) return cleared.Assign(control, control);
        var starter = StarterProfile.Settings.Controls;
        foreach (var (gesture, action) in starter.Gestures.Where(g => g.Gesture.Uses(control)))
            cleared = cleared.WithGesture(gesture, action);
        return cleared.WithAction(control, starter.ActionOf(control));
    }

    private void Remove() {
        Change(Cleared, Prefix + "Press");
        var type = App.Library.Shown;
        App.Library.SetUp(
            ControllerType.Custom(type.Device, type.Name, type.Look, type.Extras.Where(e => e != control))
        );
        App.Open(new ExtrasDialog(App));
    }

    private static PadCombo? ComboOf(string target) {
        return target.StartsWith(ComboPrefix, StringComparison.Ordinal)
            ? PadCombo.Find(target[ComboPrefix.Length..])
            : null;
    }

    private PadGesture? GestureOf(string target) {
        return target switch {
            Prefix + "Press" => null,
            Prefix + "DoubleTap" => new PadGesture(GestureKind.DoubleTap, control),
            Prefix + "Hold" => new PadGesture(GestureKind.Hold, control),
            _ => PadGesture.Find(target)
        };
    }

    private void Change(Func<ControlMap, ControlMap> change, string line) {
        App.Library.Change(
            Texts.Of("button_screen.changed"),
            p => p with { Settings = p.Settings with { Controls = change(p.Settings.Controls) } }
        );
        App.Open(new ActionDialog(App, control, line));
    }

    /// <summary>What a gesture changes about the button, since that is easy to miss until it annoys.</summary>
    private string? NoteOf(PadGesture? gesture) {
        var settings = App.Library.Current.Settings;
        return gesture?.Kind switch {
            GestureKind.Hold when UsualHold == Nothing => Texts.Of("button_screen.with_an_action_here_a"),
            GestureKind.DoubleTap => Texts.Of("button_screen.with_an_action_here_a_2", Seconds(settings.DoubleTapMs)),
            _ => null
        };

        static string Seconds(double milliseconds) {
            return (milliseconds / 1000).ToString(
                "0.##", CultureInfo.InvariantCulture
            );
        }
    }

    /// <summary>What is easy to miss about a combo.</summary>
    private string? NoteOf(PadCombo combo) {
        if (Map.Combos.Any(c =>
                c.Combo.Buttons.Count > combo.Buttons.Count &&
                c.Combo.Buttons.Take(combo.Buttons.Count).SequenceEqual(combo.Buttons)
            )) {
            return Texts.Of(
                "button_screen.it_waits_s_since_a", $"{App.Library.Current.Settings.ComboPauseMs / 1000:0.##}"
            );
        }

        if (Map.RoleOf(combo.Starter) is PadControl.B or PadControl.LeftBumper or PadControl.View or PadControl.Menu)
            return null;
        return Texts.Of("button_screen.alone_then_acts_when_you", ButtonNames.Of(combo.Starter, Type));
    }

    private GlyphView MarkOf(PadControl shown) {
        return new GlyphView(shown, Type.Symbols, 44)
            { VerticalAlignment = VerticalAlignment.Center };
    }

    private ActionButton Card(string id) {
        var slot = SlotOf(id);
        var combo = ComboOf(id);
        var gesture = combo is null ? GestureOf(id) : null;
        var when = combo is not null
            ? slot.Title
            : gesture switch {
                null => RoleTexts.Press(control, App.Library.Current, Type).When,
                { Kind: GestureKind.DoubleTap } => Texts.Of("button_screen.double_tap"),
                _ => Texts.Of("common.hold")
            };
        if (IsPage) return Line(id, combo is null ? Text(when, 16) : ComboView.Of(combo.Buttons, Type, 20), when, slot);
        var does = Row(9);
        if ((slot.Current ?? slot.UsualAction) is { } action)
            does.Children.Add(new IconView(ActionIcons.PathOf(action), 20));
        does.Children.Add(Text(slot.Now, 17, slot.Now == Nothing ? Theme.Quiet : 1));
        var face = new Grid {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Children = {
                Column(
                    combo is null ? 2 : 5,
                    combo is null ? Text(when, 14, Theme.Quiet) : ComboView.Of(combo.Buttons, Type, 20), does
                )
            }
        };
        if (id == Target) {
            var arrow = new IconView("M9 5L16 12L9 19", 18);
            Grid.SetColumn(arrow, 1);
            face.Children.Add(arrow);
        }

        return new ActionButton(id, ButtonLook.Item, Theme, face, () => Choose(id), $"{when}: {slot.Now}") {
            IsFilled = true, IsOpen = id == Target, Padding = new Thickness(14, 9),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
    }

    // On a page: how it is pressed on the left, and what it does then on the right.
    private ActionButton Line(string id, Control way, string when, ActionSlot slot) {
        var does = Row(9);
        if ((slot.Current ?? slot.UsualAction) is { } action)
            does.Children.Add(new IconView(ActionIcons.PathOf(action), 19));
        does.Children.Add(Text(slot.Now, 16, slot.Now == Nothing && id != Target ? Theme.Quiet : 1));
        Grid.SetColumn(does, 1);
        return new ActionButton(
            id, ButtonLook.Quiet, Theme,
            new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { way, does } },
            () => Choose(id), $"{when}: {slot.Now}"
        ) {
            LightsUp = true, IsChosen = id == Target, Height = 38, Padding = new Thickness(8, 0),
            CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
    }

    private ActionButton Tool(string id, string name, Action press) {
        if (IsPage) return Word(id, null, name, press);
        var button = Button(id, ButtonLook.Action, name, press);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        return button;
    }

    // An extra button can also be a copy of another one, which even drags and holds like it.
    private StackPanel BuildRoles() {
        var row = new WrapPanel();
        foreach (var role in ControlMap.ExtraRoles) {
            var shown = Map.ControlFor(role);
            var (name, isUsed) = ($"{ButtonNames.Of(shown, Type)}: {RoleTexts.Of(shown, Map)}",
                Map.ActionOf(control) is null && Map.RoleOf(control) == role);
            var button = new ActionButton(
                "role:" + role, ButtonLook.Part, Theme, new GlyphView(shown, Type.Symbols, 24),
                () => Change(m => m.Assign(control, role), Prefix + "Press"), Texts.Of("button_screen.copy", name)
            ) { Width = 46, Height = 40, CornerRadius = new CornerRadius(12), IsOpen = isUsed, IsChosen = isUsed };
            ToolTip.SetTip(button, name);
            row.Children.Add(button);
        }

        return Column(4, Text(Texts.Of("button_screen.or_copy_another_button"), 14, Theme.Quiet), row);
    }
}
