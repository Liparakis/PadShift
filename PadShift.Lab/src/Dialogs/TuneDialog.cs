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
        var learned = Row(12, Button("lessons", ButtonLook.Action, "Show me the controls", () => App.Open(new WelcomeDialog(App))));
        if (Habits.Count > 0 || Habits.Coach.Tuning != Tuning.None) learned.Children.Add(Button("forget", ButtonLook.Action, "Forget", Forget));
        learned.Children.Add(Button("done", ButtonLook.Action, "Done", () => App.CloseDialog()));
        var calibrate = Row(12);
        if (CanCalibrate) calibrate.Children.Add(Button("calibrate", ButtonLook.Action, "Calibrate", () => App.Open(new CalibrationDialog(App))));
        return Column(18,
            Heading(Title, 28),
            Choice("learn", "Learn my habits", Habits.IsOn, Toggle, "Learn my habits"),
            Text(Status, 16, Theme.Quiet),
            Text(CanCalibrate ? "Or fit it to your hands now. It takes about a minute." : "Connect your controller to calibrate it.", 18),
            calibrate,
            learned);
    }

    private string Status
    {
        get
        {
            if (!Habits.IsOn) return "Off. PadShift feels the same everywhere.";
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
