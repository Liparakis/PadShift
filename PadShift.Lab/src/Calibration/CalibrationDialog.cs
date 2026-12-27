using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Calibration;
using PadShift.Core.Habits;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Calibration;

/// <summary>A minute of small tests that fits the sticks, the click, and the pointer to this controller and this user.</summary>
/// <remarks>What was measured is tried out at once. The profile only changes when the user accepts the result.</remarks>
internal sealed class CalibrationDialog(AppWindow app) : Screen(app) {
    private const int Pulls = 4;
    private const double Pulled = 0.15, LetGo = 0.08, Steering = 0.2;
    private readonly LabSettings _before = app.Library.Current.Settings;
    private readonly Tuning _learned = app.Session.Habits.Coach.Tuning;
    private readonly StickGauge _left = new(), _right = new();
    private readonly List<double> _peaks = [];
    private TargetField? _field;

    private bool _isUsed;
    private double _peak;
    private PointerRounds? _rounds;
    private Step _step;

    private LabSettings _trial = CalibrationAdvice.Learned(
        app.Library.Current.Settings, app.Session.Habits.Coach.Tuning
    );

    public override string Title => Texts.Of("calibration.calibrate");
    public override double Width => 980;
    public override string FirstFocus => _step == Step.Result && HasChanges ? "use" : "cancel";
    private bool HasChanges => _trial != _before || Added != Abilities.None;
    private Abilities Added => (_rounds?.Abilities ?? Abilities.None) & ~App.Library.Current.Abilities;

    public override Control Build() {
        (string Title, Control Content) shown = _step switch {
            Step.Rest => (Texts.Of("calibration.let_go_of_both_sticks"), Gauges()),
            Step.Round => (Texts.Of("calibration.roll_both_sticks_around_the"), Gauges()),
            Step.Pull => (
                Texts.Of(
                    "calibration.click_with_as_you_usually", Name(PadControl.RightTrigger, App), Pulls
                ), Dots()),
            Step.Aim => (
                _rounds!.Round == 0
                    ? Texts.Of("calibration.click_the_circles_big_and")
                    : Texts.Of("calibration.again_with_a_small_change"),
                _field ??= new TargetField(_rounds.Round, RoundDone)),
            _ => (
                HasChanges
                    ? Texts.Of("calibration.this_fits_you_better")
                    : Texts.Of("calibration.your_settings_already_fit_you"), Result())
        };
        var (title, content) = shown;
        Detach(content);
        content.HorizontalAlignment = HorizontalAlignment.Center;
        var heading = Heading(title, 28);
        heading.HorizontalAlignment = HorizontalAlignment.Center;
        var buttons = Row(12);
        buttons.HorizontalAlignment = HorizontalAlignment.Center;
        if (_step == Step.Result && HasChanges)
            buttons.Children.Add(Button("use", ButtonLook.Action, Texts.Of("calibration.use_these"), Use));
        // A worn stick may never reach the whole edge.
        if (_step == Step.Round)
            buttons.Children.Add(Button("next", ButtonLook.Action, Texts.Of("calibration.next"), SticksDone));
        buttons.Children.Add(
            Button(
                "cancel", ButtonLook.Action,
                _step == Step.Result && !HasChanges ? Texts.Of("common.close") : Texts.Of("common.cancel"),
                () => App.CloseDialog()
            )
        );
        // The pulls also click, and the pointer may well be on a button.
        buttons.IsHitTestVisible = _step != Step.Pull;
        return Column(26, heading, new Border { MinHeight = 400, Child = content }, buttons);
    }

    public override void Live(in PadState reading) {
        // Roles can be on other controls, and each role has its own deadzone.
        var map = _before.Controls;
        var isSwapped = map.ControlFor(PadControl.LeftStick) == PadControl.RightStick;
        var (left, right) =
            isSwapped ? (reading.RightStick, reading.LeftStick) : (reading.LeftStick, reading.RightStick);
        switch (_step) {
            case Step.Rest:
                _left.Rest(left);
                _right.Rest(right);
                if (App.Monitor.Device is not null && _left.IsRested && _right.IsRested) Go(Step.Round);
                break;
            case Step.Round:
                _left.Push(left);
                _right.Push(right);
                if (_left.IsRound && _right.IsRound) SticksDone();
                break;
            case Step.Pull:
                Pull(
                    map.ControlFor(PadControl.RightTrigger) == PadControl.LeftTrigger
                        ? reading.LeftTrigger
                        : reading.RightTrigger
                );
                break;
            case Step.Aim when _field is not null:
                App.Session.Practice = _field.Practice(_rounds!.Abilities);
                if (left.Length() > Steering) _field.Steered();
                break;
        }
    }

    public override bool Handle(AppCommand command, string focus) {
        if (command != AppCommand.Accept || _step is not Step.Aim) return false;
        _field?.Click();
        return true;
    }

    // The tried settings were never saved, so the profile's own come back.
    public override void Closed() {
        App.Session.Practice = null;
        if (!_isUsed) App.Session.Habits.Coach.Set(_learned);
        App.Library.Apply();
    }

    private void SticksDone() {
        Try(CalibrationAdvice.Sticks(_trial, _left.Range, _right.Range));
        Go(Step.Pull);
    }

    private void Pull(double depth) {
        if (depth > Pulled) _peak = Math.Max(_peak, depth);
        else if (depth < LetGo && _peak > 0) {
            _peaks.Add(_peak);
            _peak = 0;
            if (_peaks.Count == Pulls) {
                Try(CalibrationAdvice.Trigger(_trial, _peaks));
                _rounds = new PointerRounds(_trial, App.Library.Current.Abilities);
                Go(Step.Aim);
            } else App.Draw();
        }
    }

    private void RoundDone(IReadOnlyList<AimTry> tries) {
        var isMore = _rounds!.Add(tries);
        App.Session.Practice = null;
        Try(_rounds.Settings);
        Go(isMore ? Step.Aim : Step.Result);
    }

    // What was learned is already part of the tried settings, so it must not count twice.
    private void Try(LabSettings settings) {
        App.Session.Habits.Coach.Set(Tuning.None);
        App.Session.Settings = _trial = settings;
    }

    private void Go(Step step) {
        (_step, _field) = (step, null);
        App.Draw(FirstFocus);
    }

    private void Use() {
        _isUsed = true;
        App.Session.Habits.Coach.Set(Tuning.None);
        try {
            App.Calibrations.Add(App.Library.Shown.Id, _before, _trial, DateTime.Now);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            App.Problems.Add(Texts.Of("calibration.this_calibration_cannot_be_brought", e.Message));
        }

        App.Library.Change(
            Texts.Of("calibration.calibration"), p => p with { Settings = _trial, Abilities = p.Abilities | Added }
        );
        App.CloseDialog();
        App.Toast(Texts.Of("calibration.calibrated"));
    }

    private StackPanel Gauges() {
        Detach(_left);
        Detach(_right);
        var row = Row(90, _left, _right);
        row.VerticalAlignment = VerticalAlignment.Center;
        return row;
    }

    private StackPanel Dots() {
        var row = Row(
            20, [
                .. Enumerable.Range(0, Pulls).Select(i => new Border {
                        Width = 44, Height = 44, CornerRadius = new CornerRadius(22),
                        BorderBrush = Theme.Accent,
                        BorderThickness = new Thickness(2.5),
                        Background = i < _peaks.Count ? Theme.Accent : null
                    }
                )
            ]
        );
        row.VerticalAlignment = VerticalAlignment.Center;
        return row;
    }

    // Every number is in the lab tools. Here it only matters what will feel different.
    private IEnumerable<string> Changes() {
        foreach (var ability in AbilityTexts.All.Where(a => Added.HasFlag(a)))
            yield return Texts.Of("calibration.turned_on", AbilityTexts.NameOf(ability));
        if (_trial.PointerSpeed != _before.PointerSpeed) {
            yield return _trial.PointerSpeed > _before.PointerSpeed
                ? Texts.Of("calibration.faster_pointer")
                : Texts.Of("calibration.slower_pointer");
        }

        if (_trial.PointerCurve != _before.PointerCurve) yield return Texts.Of("calibration.finer_small_movements");
        if (_trial.MagnetPull != _before.MagnetPull || _trial.MagnetSlowdown != _before.MagnetSlowdown)
            yield return Texts.Of("calibration.items_hold_the_pointer_more");
        if (_trial.ClickPressPoint != _before.ClickPressPoint) {
            yield return _trial.ClickPressPoint < _before.ClickPressPoint
                ? Texts.Of("calibration.lighter_click")
                : Texts.Of("calibration.firmer_click");
        }

        if ((_trial.LeftInnerDeadzone, _trial.LeftOuterDeadzone, _trial.RightInnerDeadzone,
                _trial.RightOuterDeadzone) !=
            (_before.LeftInnerDeadzone, _before.LeftOuterDeadzone, _before.RightInnerDeadzone,
                _before.RightOuterDeadzone)) yield return Texts.Of("calibration.fitted_to_your_sticks");
    }

    private StackPanel Result() {
        var rows = Column(14);
        rows.VerticalAlignment = VerticalAlignment.Center;
        if (_rounds is { } rounds) {
            rows.Children.Add(
                Row(
                    70, Misses(Texts.Of("calibration.big_circles"), rounds.LargeMisses),
                    Misses(Texts.Of("calibration.small_circles"), rounds.SmallMisses)
                )
            );
            rows.Children.Add(new Border { Height = 8 });
        }

        foreach (var change in Changes())
            rows.Children.Add(Row(12, new IconView(Icons.Tick, 18, 2.4), Text(change, 18)));
        return rows;
    }

    private StackPanel Misses(string name, (double Before, double After) misses) {
        var (before, after) = (Show(misses.Before), Show(misses.After));
        return Column(
            2, Text(name, 16, Theme.Quiet), Heading(before == after ? after : $"{before} → {after}", 34),
            Text(Texts.Of("calibration.misses_each"), 14, Theme.Quiet)
        );

        static string Show(double each) {
            return each.ToString("0.#", CultureInfo.InvariantCulture);
        }
    }

    private static void Detach(Control control) {
        if (control.Parent is Panel panel) panel.Children.Remove(control);
        else if (control.Parent is Border border) border.Child = null;
    }

    private enum Step {
        Rest,
        Round,
        Pull,
        Aim,
        Result
    }
}
