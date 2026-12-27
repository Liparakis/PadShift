using Avalonia.Controls;
using PadShift.Core.Habits;
using PadShift.Lab.Calibration;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>How PadShift fits itself to the user: by itself over time, or at once with a calibration.</summary>
internal sealed class TuneDialog(AppWindow app) : Screen(app) {
    private HabitMemory Habits => App.Session.Habits;

    public override string Title => Texts.Of("tune.make_it_yours");
    public override string FirstFocus => CanCalibrate ? "calibrate" : "learn";
    private bool CanCalibrate => App.Monitor.Device is not null && App.Library.Shown == App.Library.Connected;

    private string Status {
        get {
            if (!Habits.IsOn) return Texts.Of("tune.off_padshift_feels_the_same");
            // Only what it changed, in words.
            var speed = Math.Round((Habits.Coach.Tuning.Speed - 1) * 100);
            var pointer = speed == 0 ? "" : " " + Texts.Of(speed > 0 ? "tune.faster" : "tune.slower", Math.Abs(speed));
            return Texts.Of("tune.learning") + pointer;
        }
    }

    public override Control Build() {
        var learned = Row(12);
        if (Habits.Count > 0 || Habits.Coach.Tuning != Tuning.None)
            learned.Children.Add(Button("forget", ButtonLook.Action, Texts.Of("tune.forget_what_it_learned"), Forget));
        learned.Children.Add(Button("done", ButtonLook.Action, Texts.Of("common.done"), () => App.CloseDialog()));
        var calibrate = Row(12);
        if (CanCalibrate) {
            calibrate.Children.Add(
                Button(
                    "calibrate", ButtonLook.Action, Texts.Of("tune.start"), () => App.Open(new CalibrationDialog(App))
                )
            );
        }

        return Column(
            18,
            Heading(Title, 28),
            Text(
                CanCalibrate ? Texts.Of("tune.play_a_one_minute_test") : Texts.Of("tune.wake_up_your_controller_to"), 18
            ),
            calibrate,
            Past(),
            Switch("learn", Texts.Of("tune.keep_learning_how_i_move"), Habits.IsOn, Toggle),
            Text(Status, 16, Theme.Quiet),
            learned
        );
    }

    // Two are enough to choose from without reading a list. The start is always one of them.
    private StackPanel Past() {
        var all = App.Calibrations.For(App.Library.Shown.Id, App.Library.Current.Settings);
        if (all.Count == 0) return Row(0);
        var buttons = Row(10, Text(Texts.Of("tune.go_back_to"), 16, Theme.Quiet));
        foreach (var (past, index) in all.Take(1).Concat(all.Skip(1).Where(p => p.IsStart)).Select((p, i) => (p, i))) {
            buttons.Children.Add(
                Button(
                    $"past:{index}", ButtonLook.Action, past.Name, () => {
                        App.Library.Change(
                            Texts.Of("tune.calibration"), p => p with { Settings = past.ApplyTo(p.Settings) }
                        );
                        App.Draw(FirstFocus);
                        App.Toast(Texts.Of("tune.your_earlier_values_are_back"));
                    }
                )
            );
        }

        return buttons;
    }

    private void Toggle() {
        Habits.IsOn = !Habits.IsOn;
        App.SaveHabits();
        App.Draw();
    }

    private void Forget() {
        Habits.Forget();
        App.SaveHabits();
        App.Draw(FirstFocus);
        App.Toast(Texts.Of("tune.forgotten"));
    }
}
