using System.Numerics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Core.Input;
using PadShift.Lab.Calibration;
using PadShift.Lab.Shell;
using PadShift.Platform.Windows.Native;

namespace PadShift.Lab.Dialogs;

/// <summary>Teaches the main controls by letting the user try each one, then offers to calibrate. Shown at the first start.</summary>
/// <param name="seen">Called when it closes, however that happens.</param>
/// <remarks>While a control is tried it does nothing else, so nobody opens or closes something by learning.</remarks>
internal sealed class WelcomeDialog(AppWindow app, Action? seen = null) : Shell.Screen(app)
{
    private enum Try { Tilt, Press, Hold }

    /// <param name="With">What is moved while the control is held.</param>
    private sealed record Lesson(PadControl Role, Try Try, string Title, string Text, PadControl? With = null);

    private const float Tilted = 0.5f;
    private const double TiltSeconds = 0.35, HoldSeconds = 0.35, DoneSeconds = 0.6;

    private static readonly Lesson[] Lessons =
    [
        new(PadControl.LeftStick, Try.Tilt, "Move the pointer", "Push the stick"),
        new(PadControl.RightTrigger, Try.Press, "Click", "Pull it. Keep it pulled to drag"),
        new(PadControl.DPad, Try.Press, "Jump from item to item", "Press any direction"),
        new(PadControl.RightStick, Try.Tilt, "Scroll", "Push the stick"),
        new(PadControl.LeftBumper, Try.Hold, "Move a window", "Hold it and push the stick", PadControl.LeftStick),
        new(PadControl.Y, Try.Press, "Type", "It opens the keyboard"),
        new(PadControl.Menu, Try.Hold, "Quick menu", "Hold it, point with the stick, let go", PadControl.LeftStick),
    ];

    private readonly PressReader _reader = new();
    private readonly Border _tick = new() { Height = 34 };
    private int _at;
    private bool _hadDevice;
    private double? _since;
    private double? _doneAt;

    private bool IsLast => _at == Lessons.Length;

    public override string Title => "Welcome";
    public override string FirstFocus => !IsLast ? "skip" : CanCalibrate ? "calibrate" : "done";
    public override bool IsRecording => !IsLast;
    private bool CanCalibrate => App.Monitor.Device is not null && App.Library.Shown == App.Library.Connected;

    public override void Closed() => seen?.Invoke();

    // Circle is in no lesson, so it is free to skip them. In the end it closes as everywhere.
    public override void Back()
    {
        if (IsLast) App.CloseDialog();
        else Go(Lessons.Length);
    }

    public override bool KeyPressed(Key key, KeyModifiers modifiers)
    {
        if (IsLast) return false;
        if (key == Key.Escape) Back();
        return key is not (Key.Enter or Key.Space or Key.Tab);
    }

    public override Control Build()
    {
        _hadDevice = App.Monitor.Device is not null;
        return IsLast ? BuildEnd() : BuildLesson(Lessons[_at]);
    }

    public override void Live(in PadState reading)
    {
        if (_hadDevice != App.Monitor.Device is not null) App.Draw(FirstFocus);
        if (IsLast) return;
        var now = MonotonicClock.Now;
        _reader.Read(reading);
        var map = App.Library.Current.Settings.Controls;
        if (_reader.Released.Contains(map.ControlFor(PadControl.B)))
        {
            Back();
            return;
        }

        if (_doneAt is { } done)
        {
            if (now - done >= DoneSeconds) Go(_at + 1);
            return;
        }

        var lesson = Lessons[_at];
        var control = map.ControlFor(lesson.Role);
        if (lesson.Try == Try.Press)
        {
            if (IsPressed(control)) Done(now);
            return;
        }

        var isOn = lesson.Try == Try.Tilt ? TiltOf(control, reading).Length() >= Tilted
            : _reader.IsDown(control) && TiltOf(map.ControlFor(lesson.With!.Value), reading).Length() >= Tilted;
        if (!isOn) _since = null;
        else if (now - (_since ??= now) >= (lesson.Try == Try.Tilt ? TiltSeconds : HoldSeconds)) Done(now);
    }

    private bool IsPressed(PadControl control) => control == PadControl.DPad
        ? _reader.Pressed.Exists(c => c is >= PadControl.DPadUp and <= PadControl.DPadRight) : _reader.Pressed.Contains(control);

    // The role of a stick can also be on the D-pad.
    private static Vector2 TiltOf(PadControl control, in PadState reading) => control switch
    {
        PadControl.LeftStick => reading.LeftStick,
        PadControl.RightStick => reading.RightStick,
        _ => (reading.Buttons & PadButtons.DPad) != 0 ? Vector2.UnitX : Vector2.Zero,
    };

    private void Done(double now)
    {
        _doneAt = now;
        _tick.Child = new IconView(Icons.Tick, 30, 2.6);
    }

    private void Go(int lesson)
    {
        (_at, _since, _doneAt, _tick.Child) = (lesson, null, null, null);
        App.Draw(FirstFocus);
    }

    private StackPanel BuildLesson(Lesson lesson)
    {
        (_tick.Parent as Panel)?.Children.Remove(_tick);
        var controls = Row(22, Glyph(lesson.Role, 76));
        if (lesson.With is { } with)
        {
            controls.Children.Add(Text("+", 30, Theme.Quiet));
            controls.Children.Add(Glyph(with, 76));
        }

        var note = App.Monitor.Device is null ? "Wake up your controller first" : lesson.Text;
        var page = Column(18, Dots(), controls, Heading(lesson.Title, 32), Text(note, 19, Theme.Quiet), _tick,
            Button("skip", ButtonLook.Action, Row(8, Glyph(PadControl.B), Text("Skip", 17)), Back, "Skip"));
        return Centered(page);
    }

    private StackPanel BuildEnd()
    {
        var stop = Row(14, Glyph(PadControl.View, 40), Text("+", 22, Theme.Quiet), Glyph(PadControl.Menu, 40));
        var buttons = Row(12);
        if (CanCalibrate) buttons.Children.Add(Button("calibrate", ButtonLook.Action, "Fit it to my hands", () => App.Open(new CalibrationDialog(App))));
        buttons.Children.Add(Button("done", ButtonLook.Action, "Done", () => App.CloseDialog()));
        return Centered(Column(18, Heading("One more thing", 32), stop, Text("Hold both for a second to stop PadShift, and again to go on", 19), Text("You find this again under Make it yours", 16, Theme.Quiet), buttons));
    }

    private StackPanel Dots() => Row(8, [.. Lessons.Select((_, i) => new Border { Width = 9, Height = 9, CornerRadius = new Avalonia.CornerRadius(5), Background = Theme.Ink, Opacity = i <= _at ? 1 : 0.22 })]);

    private static StackPanel Centered(StackPanel page)
    {
        foreach (var child in page.Children)
        {
            child.HorizontalAlignment = HorizontalAlignment.Center;
            if (child is TextBlock text) text.TextAlignment = TextAlignment.Center;
        }

        return page;
    }
}
