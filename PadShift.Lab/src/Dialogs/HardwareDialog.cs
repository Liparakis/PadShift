using System.Globalization;
using Avalonia.Controls;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Turns on what only some controllers have. Only what the connected one has is shown.</summary>
internal sealed class HardwareDialog(AppWindow app) : Shell.Screen(app)
{
    private sealed record Extra(ControllerFeatures Feature, string Parameter, string Name, double[] Levels);

    private static readonly string[] LevelNames = ["Off", "Low", "Medium", "High"];
    private static readonly Extra[] Extras =
    [
        new(ControllerFeatures.Touchpad, "touchpad.speed", "Slide on the touchpad to move the pointer", [0, 0.6, 1, 1.6]),
        new(ControllerFeatures.Gyro, "gyro.speed", "Turn the controller to aim, with {0} held", [0, 0.5, 1, 1.8]),
        new(ControllerFeatures.TriggerResistance, "trigger.resistance", "Feel the click in {1}", [0, 0.35, 0.6, 1]),
    ];

    private IEnumerable<Extra> Shown => Extras.Where(e => FeaturesOf(App).HasFlag(e.Feature));

    public static ControllerFeatures FeaturesOf(AppWindow app) => app.Library.Shown == app.Library.Connected ? app.Monitor.Device?.Features ?? ControllerFeatures.None : ControllerFeatures.None;

    public override string Title => "Touchpad, motion and triggers";
    public override string FirstFocus => Shown.FirstOrDefault() is { } first ? IdOf(first, 0) : "done";

    public override void Back() => App.Open(new ControllersDialog(App));

    public override Control Build() => Column(22,
        [Column(3, Heading(Title, 28), Text($"For the profile {App.Library.Current.Name}", 16, Theme.Quiet)), .. Shown.Select(BuildExtra), Row(0, Button("done", ButtonLook.Action, "Done", Back))]);

    private static string IdOf(Extra extra, int level) => $"{extra.Parameter}:{level}";

    private StackPanel BuildExtra(Extra extra)
    {
        var parameter = ParameterCatalog.Find(extra.Parameter)!;
        var value = parameter.Get(App.Library.Current.Settings);
        // The lab tools can set anything between, so the nearest one is shown.
        var chosen = Enumerable.Range(0, extra.Levels.Length).MinBy(i => Math.Abs(extra.Levels[i] - value));
        var name = string.Format(CultureInfo.InvariantCulture, extra.Name, Name(PadControl.LeftTrigger, App), Name(PadControl.RightTrigger, App));
        return Column(6, Text(name, 18), Row(6, [.. extra.Levels.Select((level, i) => Choice(IdOf(extra, i), LevelNames[i], i == chosen, () =>
        {
            App.Library.Change(name, p => p with { Settings = parameter.Apply(p.Settings, level) });
            App.Draw(IdOf(extra, i));
        }, $"{name}: {LevelNames[i]}"))]));
    }
}
