using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>Changes a setting with the controller. It is taken hold of first, so passing over it never changes
/// anything.</summary>
internal sealed class ValueGrip(AppWindow app) {
    private bool _isHeld;
    private string? _last;

    public bool IsHeld(string id) {
        return _isHeld && _last == id;
    }

    /// <summary>Lets go when something else is focused.</summary>
    public void Focused(string id) {
        if (id != _last) _isHeld = false;
        _last = id;
    }

    public void Toggle(string id) {
        (_isHeld, _last) = (!IsHeld(id), id);
        app.Draw(id);
    }

    public void Set(Parameter parameter, double value) {
        if (parameter.Get(app.Library.Current.Settings) == value) return;
        app.Library.Change(NameOf(parameter), p => p with { Settings = parameter.Apply(p.Settings, value) });
    }

    /// <summary>The short name of one that has it.</summary>
    public static string NameOf(Parameter parameter) {
        return FeelWidget.Values.FirstOrDefault(v => v.Id == parameter.Id).Label ?? parameter.Label;
    }

    /// <summary>What the controller does while <paramref name="focus" /> is focused. Returns true when it was
    /// used.</summary>
    public bool Handle(AppCommand command, string focus, Parameter parameter) {
        switch (command) {
            case AppCommand.Left or AppCommand.Right when _isHeld:
                var way = command == AppCommand.Left ? -1 : 1;
                Set(
                    parameter,
                    Math.Round(parameter.Get(app.Library.Current.Settings) + way * parameter.Step, 6)
                );
                return true;
            case AppCommand.Up or AppCommand.Down when _isHeld:
                return true;
            case AppCommand.Back when _isHeld:
                Toggle(focus);
                return true;
            case AppCommand.Reset:
                Set(parameter, parameter.Default);
                return true;
            default:
                return false;
        }
    }
}
