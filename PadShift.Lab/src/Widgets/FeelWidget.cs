using Avalonia;
using Avalonia.Controls;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>The five values that change the pointer most, beside the curve they make.</summary>
/// <remarks>With a controller, a value is taken hold of before it moves, so passing over it never changes anything.</remarks>
internal sealed class FeelWidget(AppWindow app) : Screen(app) {
    private const string Prefix = "value:";
    private const double RowHeight = 30;

    // Kept between builds, so they can slide to a new value.
    private readonly Dictionary<string, ValueSlider> _sliders = [];
    private bool _isHeld;
    private string _last = Prefix + Values[0].Id;
    private ResponsePlot? _plot;

    /// <summary>The values that change the pointer most.</summary>
    public static (string Id, string Label, bool IsPercent)[] Values => [
        ("pointer.speed", Texts.Of("feel.speed"), false), ("pointer.curve", Texts.Of("feel.curve"), false),
        ("stick.left_inner", Texts.Of("feel.deadzone"), true),
        ("magnet.pull", Texts.Of("feel.snapping"), true), ("pointer.smoothing", Texts.Of("feel.smoothing"), false)
    ];

    public override string Title => Texts.Of("feel.pointer");
    public override string FirstFocus => _last;

    public override void Focused(string id) {
        if (id != _last) _isHeld = false;
        _last = id;
    }

    public override bool Handle(AppCommand command, string focus) {
        var parameter = Find(focus);
        switch (command) {
            case AppCommand.Left or AppCommand.Right when _isHeld:
                Set(
                    parameter,
                    Math.Round(
                        parameter.Get(App.Library.Current.Settings) +
                        (command == AppCommand.Left ? -1 : 1) * parameter.Step, 6
                    )
                );
                return true;
            case AppCommand.Up or AppCommand.Down when _isHeld:
                return true;
            case AppCommand.Back when _isHeld:
                Hold(focus, false);
                return true;
            case AppCommand.Reset:
                Set(parameter, parameter.Default);
                return true;
            default:
                return false;
        }
    }

    public override void Live(in PadState reading) {
        if (_plot is not null) _plot.Tilt = reading.LeftStick.Length();
    }

    public override Control Build() {
        _plot = new ResponsePlot(App.Library.Current.Settings)
            { Width = 118, Height = 124, Margin = new Thickness(0, 0, 14, 0) };
        var row = Row(0, _plot, Column(0, [.. Values.Select(v => BuildSlider(v.Id, v.Label, v.IsPercent))]));
        ShowCurve();
        return row;
    }

    private static Parameter Find(string focus) {
        return ParameterCatalog.Find(focus[Prefix.Length..])!;
    }

    private ActionButton BuildSlider(string id, string label, bool isPercent) {
        var parameter = ParameterCatalog.Find(id)!;
        var current = parameter.Get(App.Library.Current.Settings);
        if (!_sliders.TryGetValue(id, out var slider)) {
            _sliders[id] = slider = new ValueSlider(parameter, current, isPercent) { Width = 248, Height = RowHeight };
            slider.Slid += ShowCurve;
            slider.Moved += next => Set(parameter, next);
        }

        (slider.Parent as Panel)?.Children.Remove(slider);
        slider.Set(current, _isHeld && _last == Prefix + id, App.PrefersStillness);
        var name = Text(label, 14.5, Theme.Quiet);
        name.Width = 82;
        return new ActionButton(
            Prefix + id, ButtonLook.Part, Theme, Row(0, name, slider), () => Hold(Prefix + id, !_isHeld),
            $"{label}, {slider.Reading}"
        ) {
            Width = 346, Height = RowHeight, CornerRadius = new CornerRadius(10)
        };
    }

    // Follows the sliders while they move, so the curve bends with them.
    private void ShowCurve() {
        _plot!.Settings = _sliders.Aggregate(
            App.Library.Current.Settings,
            (settings, slider) => ParameterCatalog.Find(slider.Key)!.Apply(settings, slider.Value.Shown)
        );
    }

    private void Hold(string focus, bool isHeld) {
        _isHeld = isHeld;
        App.Draw(focus);
    }

    private void Set(Parameter parameter, double value) {
        if (parameter.Get(App.Library.Current.Settings) == value) return;
        App.Library.Change(
            Values.First(v => v.Id == parameter.Id).Label, p => p with { Settings = parameter.Apply(p.Settings, value) }
        );
    }
}
