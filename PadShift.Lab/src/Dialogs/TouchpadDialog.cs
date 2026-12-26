using Avalonia.Controls;
using PadShift.Core.Session;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>Whether the touchpad moves the pointer, and how fast.</summary>
internal sealed class TouchpadDialog : Shell.Screen
{
    private readonly StepSlider _speed;

    public TouchpadDialog(AppWindow app) : base(app) => _speed = new StepSlider(app, "touchpad.speed", "Touchpad speed", 0.2, 320, _ => "");

    public override string Title => "Touchpad";
    public override string FirstFocus => "on";
    private bool IsOn => App.Library.Current.Settings.TouchpadSpeed > 0;

    public override bool Handle(AppCommand command, string focus) => _speed.Handle(command, focus);

    public override Control Build()
    {
        var page = Column(20, Heading(Title, 28), Switch("on", "Slide to move the pointer", IsOn, () =>
            App.Library.Change(Title, p => p with { Settings = p.Settings with { TouchpadSpeed = IsOn ? 0 : 1 } })));
        if (IsOn) page.Children.Add(Column(6, Text("Speed", 16, Theme.Quiet), _speed.Build()));
        page.Children.Add(Row(0, Button("done", ButtonLook.Action, "Done", () => App.CloseDialog())));
        return page;
    }
}
