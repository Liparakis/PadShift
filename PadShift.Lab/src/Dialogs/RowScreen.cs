using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>A screen of rows that each hold one value. Left and right change it where it is.</summary>
internal abstract class RowScreen(AppWindow app) : Screen(app) {
    private const int HueStep = 60;
    private readonly Dictionary<string, Control> _controls = [];

    protected virtual double ControlWidth => 330;

    protected abstract List<Line> Rows();

    public override bool Handle(AppCommand command, string focus) {
        if (command is not (AppCommand.Left or AppCommand.Right or AppCommand.Reset)) return false;
        // Left and right never leave a row, but the tabs above them are beside each other.
        if (Rows().FirstOrDefault(r => r.Id == focus) is not { } row) return false;
        row.Step(command == AppCommand.Reset ? 0 : command == AppCommand.Right ? 1 : -1);
        return true;
    }

    protected StackPanel BuildRows() {
        var rows = Column(0);
        foreach (var row in Rows()) {
            (row.Control.Parent as Panel)?.Children.Remove(row.Control);
            rows.Children.Add(SettingRow(row.Id, row.Name, row.Control, row.Press ?? (() => row.Step(1)), row.Label));
        }

        return rows;
    }

    protected Line Pick(string id, string name, string[] choices, int used, Action<int> use) {
        // The names of the choices never change, but what they do depends on the skin as it is then.
        var view = Kept(id, () => new SegmentView(choices, used, i => Rows().First(r => r.Id == id).Use!(i)));
        view.Show(used, Theme, App.PrefersStillness);
        return new Line(
            id, name, view, way => {
                var next = way == 0 ? 0 : used + way;
                if (next >= 0 && next < choices.Length && next != used) use(next);
            }, () => use((used + 1) % choices.Length), used < 0 ? name : $"{name}: {choices[used]}"
        ) { Use = use };
    }

    protected Line Hue(string id, string name, int hue, Action<int> use, int usual) {
        var shown = Theme.Of(Theme.Name, hue, true);
        var bar = Kept(id, () => new AccentBar(shown, use) { Width = ControlWidth });
        bar.Show(shown, App.PrefersStillness);
        return new Line(
            id, name, bar, way => use(way == 0 ? usual : AccentBar.Next(hue, way)),
            () => use(hue < 0 ? 0 : hue + HueStep >= AccentColor.Hues ? AccentColor.Neutral : hue + HueStep),
            hue < 0 ? $"{name}: {Texts.Of("skin.none")}" : $"{name}: {hue}"
        );
    }

    protected Line Slide(Parameter parameter, string name, int value, Action<int> use) {
        // Its ends never change, so one with other ends is another slider.
        var slider = Kept(
            $"{parameter.Id}:{parameter.Minimum}:{parameter.Maximum}", () => {
                var made = new ValueSlider(parameter, value, false) { Width = ControlWidth, Height = 32 };
                made.Moved += next => use((int) next);
                return made;
            }
        );
        slider.Set(value, false, App.PrefersStillness);
        return new Line(
            parameter.Id, name, slider,
            way => use(
                way == 0 ? (int) parameter.Default : (int) Math.Clamp(
                    value + way * parameter.Step, parameter.Minimum, parameter.Maximum
                )
            ),
            () => use(PressedTo(parameter, value)), $"{name}: {slider.Reading}"
        );
    }

    // Kept between builds, so they slide to a new value.
    protected T Kept<T>(string id, Func<T> make) where T : Control {
        if (_controls.TryGetValue(id, out var kept)) return (T) kept;
        var made = make();
        made.VerticalAlignment = VerticalAlignment.Center;
        _controls[id] = made;
        return made;
    }

    protected static Parameter Percent(string id, int usual) {
        return Range(id, 0, 100, 5, usual, "%");
    }

    protected static Parameter Range(string id, int least, int most, int step, int usual, string unit = "") {
        return new Parameter(id, "", unit, least, most, step, _ => usual, (settings, _) => settings);
    }

    // A fifth further, and from the end back to the start.
    private static int PressedTo(Parameter parameter, int value) {
        return (int) (value >= parameter.Maximum
            ? parameter.Minimum
            : Math.Min(parameter.Maximum, value + (parameter.Maximum - parameter.Minimum) / 5));
    }

    /// <param name="Step">Goes one on or back, or to the usual value for 0.</param>
    /// <param name="Press">What pressing it does. Null goes one on.</param>
    internal sealed record Line(
        string Id, string Name, Control Control, Action<int> Step, Action? Press, string Label
    ) {
        public Action<int>? Use { get; init; }
    }
}
