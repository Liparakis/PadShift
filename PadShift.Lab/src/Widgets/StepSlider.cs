using Avalonia.Controls;
using Avalonia.Media;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>A value with a button for less and one for more, so there is nothing to take hold of. A mouse can also drag it.</summary>
/// <remarks>Kept by its screen between builds, so the knob slides to a new value.</remarks>
internal sealed class StepSlider
{
    private readonly AppWindow _app;
    private readonly Parameter _parameter;
    private readonly double _step;
    private readonly string _what;

    /// <param name="what">What is changed, for undo and screen readers.</param>
    /// <param name="step">How far one press goes.</param>
    /// <param name="words">Says a value in words, or null for its number.</param>
    public StepSlider(AppWindow app, string parameter, string what, double step, double width, Func<double, string>? words = null, bool isPercent = false)
    {
        (_app, _parameter, _what, _step) = (app, ParameterCatalog.Find(parameter)!, what, step);
        Slider = new ValueSlider(_parameter, Value, isPercent) { Width = width, Height = 34, Words = words };
        Slider.Moved += Set;
    }

    public ValueSlider Slider { get; }
    public string LessId => "less:" + _parameter.Id;
    public string MoreId => "more:" + _parameter.Id;

    /// <summary>Asked before a press counts.</summary>
    public Func<bool> IsLocked { get; set; } = () => false;

    private double Value => _parameter.Get(_app.Library.Current.Settings);

    /// <summary>The slider, free to be placed in what is being built.</summary>
    public ValueSlider Line()
    {
        (Slider.Parent as Panel)?.Children.Remove(Slider);
        Slider.Set(Value, false, _app.PrefersStillness);
        return Slider;
    }

    public ActionButton Less(string name) => Step(LessId, name, -_step);
    public ActionButton More(string name) => Step(MoreId, name, _step);

    /// <summary>Back to the usual value, when one of its buttons is focused.</summary>
    public bool Reset(string focus)
    {
        if (focus != LessId && focus != MoreId) return false;
        Set(_parameter.Default);
        return true;
    }

    private ActionButton Step(string id, string name, double way) => new(id, ButtonLook.Action, _app.Skin, new TextBlock { Text = name, MinWidth = 62, TextAlignment = TextAlignment.Center }, () =>
    {
        if (!IsLocked()) Set(Math.Clamp(Math.Round(Value + way, 6), _parameter.Minimum, _parameter.Maximum));
    }, $"{_what}: {name}") { FontSize = 17 };

    private void Set(double value)
    {
        if (Value != value) _app.Library.Change(_what, p => p with { Settings = _parameter.Apply(p.Settings, value) });
    }
}
