using Avalonia.Controls;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>What the controller vibrates for. How strongly is chosen in Settings.</summary>
internal sealed class VibrationDialog(AppWindow app) : Shell.Screen(app)
{
    private sealed record Reason(string Id, string Name, Func<LabSettings, double> Get, Func<LabSettings, double, LabSettings> Set);

    private static readonly Reason[] Reasons =
    [
        new("clicks", "Clicks and actions", s => s.RumbleOnClicks, (s, v) => s with { RumbleOnClicks = v }),
        new("steps", "Moving on a wheel or the keyboard", s => s.RumbleOnSteps, (s, v) => s with { RumbleOnSteps = v }),
        new("ends", "When the D-pad cannot go further", s => s.RumbleAtEnds, (s, v) => s with { RumbleAtEnds = v }),
    ];

    private LabSettings Settings => App.Library.Current.Settings;

    public override string Title => "Vibrate for";
    public override string FirstFocus => Reasons[0].Id;

    public override void Back() => App.Open(new SettingsDialog(App, SettingsDialog.VibrationId));

    public override bool Handle(AppCommand command, string focus)
    {
        if (command is not (AppCommand.Left or AppCommand.Right)) return false;
        if (Reasons.FirstOrDefault(r => r.Id == focus) is { } reason) Use(reason, command == AppCommand.Right);
        return true;
    }

    public override Control Build() => Column(16,
        Column(3, Heading(Title, 28), Text("Warnings and pausing PadShift always vibrate", 16, Theme.Quiet)),
        Column(0, [.. Reasons.Select(BuildReason)]));

    private Border BuildReason(Reason reason)
    {
        var isOn = reason.Get(Settings) > 0;
        return SettingRow(reason.Id, reason.Name, Knob(reason.Id, isOn), () => Use(reason, !isOn), $"{reason.Name}: {(isOn ? "On" : "Off")}");
    }

    private void Use(Reason reason, bool isOn)
    {
        if (reason.Get(Settings) > 0 == isOn) return;
        App.Library.Change(Title, p => p with { Settings = reason.Set(p.Settings, isOn ? 1 : 0) });
    }
}
