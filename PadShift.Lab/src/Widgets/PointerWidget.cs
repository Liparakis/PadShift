using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Session;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>How fast the pointer is, and the way to fit it to the user.</summary>
internal sealed class PointerWidget : Shell.Screen
{
    private readonly StepSlider _speed;

    public PointerWidget(AppWindow app) : base(app) => _speed = new StepSlider(app, "pointer.speed", "Pointer speed", 200, 220, _ => "");

    public override string Title => "Pointer";
    public override string FirstFocus => _speed.MoreId;

    public override bool Handle(AppCommand command, string focus) => command == AppCommand.Reset && _speed.Reset(focus);

    public override Control Build()
    {
        var speed = Row(14, _speed.Less("Slower"), _speed.Line(), _speed.More("Faster"));
        var more = Row(10, Button("tune", ButtonLook.Action, "Fit to my hands", () => App.Open(new TuneDialog(App))));
        foreach (var row in new[] { speed, more }) row.HorizontalAlignment = HorizontalAlignment.Center;
        var name = Heading("Pointer speed", 22);
        name.HorizontalAlignment = HorizontalAlignment.Center;
        return Column(13, name, speed, more);
    }
}
