using Avalonia.Controls;
using PadShift.Core.Habits;
using PadShift.Lab.Calibration;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>How PadShift fits itself to the user: by itself over time, or at once with a calibration.</summary>
internal sealed class TuneDialog(AppWindow app) : Shell.Screen(app)
{
    private HabitMemory Habits => App.Session.Habits;

    public override string Title => "Make it yours";
    public override string FirstFocus => CanCalibrate ? "calibrate" : "learn";
    private bool CanCalibrate => App.Monitor.Device is not null && App.Library.Shown == App.Library.Connected;

    public override Control Build()
    {
        var learned = Row(12);
        if (Habits.Count > 0 || Habits.Coach.Tuning != Tuning.None) learned.Children.Add(Button("forget", ButtonLook.Action, "Forget what it learned", Forget));
        learned.Children.Add(Button("done", ButtonLook.Action, "Done", () => App.CloseDialog()));
        var calibrate = Row(12);
        if (CanCalibrate) calibrate.Children.Add(Button("calibrate", ButtonLook.Action, "Start", () => App.Open(new CalibrationDialog(App))));
        return Column(18,
            Heading(Title, 28),
            Text(CanCalibrate ? "Play a one-minute test, and PadShift adjusts to you." : "Wake up your controller to start.", 18),
            calibrate,
            Past(),
            Switch("learn", "Keep learning how I move", Habits.IsOn, Toggle),
            Text(Status, 16, Theme.Quiet),
            learned);
    }

    // Two are enough to choose from without reading a list. The start is always one of them.
    private StackPanel Past()
    {
        var all = App.Calibrations.For(App.Library.Shown.Id, App.Library.Current.Settings);
        if (all.Count == 0) return Row(0);
        var buttons = Row(10, Text("Go back to", 16, Theme.Quiet));
        foreach (var (past, index) in all.Take(1).Concat(all.Skip(1).Where(p => p.IsStart)).Select((p, i) => (p, i)))
        {
            buttons.Children.Add(Button($"past:{index}", ButtonLook.Action, past.Name, () =>
            {
                App.Library.Change("Calibration", p => p with { Settings = past.ApplyTo(p.Settings) });
                App.Draw(FirstFocus);
                App.Toast("Your earlier values are back");
            }));
        }

        return buttons;
    }

    private string Status
    {
        get
        {
            if (!Habits.IsOn) return "Off. PadShift feels the same everywhere.";
            // Only what it changed, in words.
            var speed = Math.Round((Habits.Coach.Tuning.Speed - 1) * 100);
            var pointer = speed == 0 ? "" : $" Your pointer is {Math.Abs(speed)} % {(speed > 0 ? "faster" : "slower")}.";
            return $"What you click often gets easier to hit. Nothing leaves this computer.{pointer}";
        }
    }

    private void Toggle()
    {
        Habits.IsOn = !Habits.IsOn;
        App.SaveHabits();
        App.Draw();
    }

    private void Forget()
    {
        Habits.Forget();
        App.SaveHabits();
        App.Draw(FirstFocus);
        App.Toast("Forgotten");
    }
}
