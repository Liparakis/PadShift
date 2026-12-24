using Avalonia.Controls;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Asks before a profile from outside puts the user's own actions on buttons, since those can run programs.</summary>
/// <param name="add">Adds the profile that was agreed to.</param>
internal sealed class ApproveDialog(AppWindow app, LabConfiguration incoming, Action<LabConfiguration> add) : Shell.Screen(app)
{
    public override string Title => "This profile runs your actions";
    public override string FirstFocus => "without";

    /// <summary>The buttons that would run something that exists here. An action that does not exist cannot run.</summary>
    public static IEnumerable<(PadControl Control, string Action)> Known(AppWindow app, LabConfiguration profile) =>
        profile.Settings.Controls.Actions.Where(a => app.Actions.Find(a.Action) is not null);

    public override Control Build() => Column(16, Heading(Title, 28), new ScrollViewer
    {
        MaxHeight = 260,
        Content = Column(4, [.. Known(App, incoming).Select(a => Text($"{ButtonNames.Of(a.Control, App.Library.Shown)}: {App.Actions.Find(a.Action)!.Name}", 18))]),
    }, Row(10,
        Button("without", ButtonLook.Action, "Add without them", () => add(Without())),
        Button("with", ButtonLook.Action, "Add with them", () => add(incoming)),
        Button("cancel", ButtonLook.Action, "Cancel", () => App.CloseDialog())));

    private LabConfiguration Without() => incoming with
    {
        Settings = incoming.Settings with { Controls = Known(App, incoming).Aggregate(incoming.Settings.Controls, (map, a) => map.WithAction(a.Control, null)) },
    };
}
