using Avalonia.Controls;
using PadShift.Core.Session;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>The values that change the pointer most.</summary>
internal sealed class FineTuneDialog : Shell.Screen
{
    private readonly (string Name, StepSlider Slider)[] _rows;

    public FineTuneDialog(AppWindow app) : base(app)
    {
        _rows =
        [
            Row("pointer.speed", "Speed", 200, _ => ""), Row("pointer.curve", "Boost when pushed far", 0.2, _ => ""), Row("magnet.pull", "Snap to items", 0.1, null),
            Row("pointer.smoothing", "Smoothness", 10, _ => ""), Row("stick.left_inner", "Ignore stick drift", 0.02, null),
        ];

        (string, StepSlider) Row(string id, string name, double step, Func<double, string>? words) => (name, new StepSlider(app, id, name, step, 200, words, isPercent: words is null));
    }

    public override string Title => "Pointer";
    public override string FirstFocus => _rows[0].Slider.MoreId;
    public override double Width => 760;

    public override bool Handle(AppCommand command, string focus) => command == AppCommand.Reset && _rows.Any(r => r.Slider.Reset(focus));

    public override Control Build()
    {
        return Column(22, Heading(Title, 28), Column(10, [.. _rows.Select(BuildRow)]), Row(0, Button("done", ButtonLook.Action, "Done", () => App.CloseDialog())));
    }

    private static StackPanel BuildRow((string Name, StepSlider Slider) row)
    {
        var name = Text(row.Name, 17);
        name.Width = 184;
        return Row(10, name, row.Slider.Less("Less"), row.Slider.Line(), row.Slider.More("More"));
    }
}
