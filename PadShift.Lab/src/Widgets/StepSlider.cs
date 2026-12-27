using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>A value as one row: left and right change it in large steps, and a mouse drags it.</summary>
/// <remarks>Kept by its screen between builds, so the knob slides to a new value.</remarks>
internal sealed class StepSlider {
    private const double Room = 10;
    private readonly AppWindow _app;
    private readonly Parameter _parameter;
    private readonly ValueSlider _slider;
    private readonly double _step;
    private readonly string _what;

    /// <param name="what">What is changed, for undo and screen readers.</param>
    /// <param name="step">How far one press goes.</param>
    /// <param name="words">Says a value in words.</param>
    public StepSlider(
        AppWindow app,
        string parameter,
        string what,
        double step,
        double width,
        Func<double, string> words
    ) {
        (_app, _parameter, _what, _step) = (app, ParameterCatalog.Find(parameter)!, what, step);
        _slider = new ValueSlider(_parameter, Value, false) { MinWidth = width - 2 * Room, Height = 40, Words = words };
        _slider.Moved += next => {
            if (IsLocked() && !_slider.WasDragged) _slider.Set(Value, false, _app.PrefersStillness);
            else Set(next);
        };
    }

    public string Id => "slide:" + _parameter.Id;

    /// <summary>Asked before a press counts. Dragging always counts.</summary>
    public Func<bool> IsLocked { get; init; } = () => false;

    /// <summary>The lowest value it goes to.</summary>
    public double Least { get; init; } = double.NegativeInfinity;

    private double Value => _parameter.Get(_app.Library.Current.Settings);

    public ActionButton Build() {
        (_slider.Parent as Panel)?.Children.Remove(_slider);
        _slider.Set(Value, false, _app.PrefersStillness);
        // Pressing goes on to the next step and starts over after the last, like the rows of Settings.
        return new ActionButton(
            Id, ButtonLook.Quiet, _app.Skin, new Panel { Children = { _slider } }, () => {
                if (!IsLocked()) Set(Value >= _parameter.Maximum ? Math.Max(Least, _parameter.Minimum) : After(1));
            }, FormattableString.Invariant($"{_what}: {Value * 100:0} %")
        ) {
            IsFilled = true, Padding = new Thickness(Room, 0), CornerRadius = new CornerRadius(16),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
    }

    public bool Handle(AppCommand command, string focus) {
        if (focus != Id || command is not (AppCommand.Left or AppCommand.Right or AppCommand.Reset)) return false;
        Set(command == AppCommand.Reset ? _parameter.Default : After(command == AppCommand.Right ? 1 : -1));
        return true;
    }

    private double After(int steps) {
        return Math.Clamp(
            Math.Round(Value + steps * _step, 6), _parameter.Minimum, _parameter.Maximum
        );
    }

    private void Set(double value) {
        value = Math.Max(Least, value);
        if (Value != value) _app.Library.Change(_what, p => p with { Settings = _parameter.Apply(p.Settings, value) });
    }
}
