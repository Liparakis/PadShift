using Avalonia.Controls;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     Asks before a profile from outside puts the user's own actions on buttons or in the quick menu, since those
///     can run programs.
/// </summary>
/// <param name="add">Adds the profile that was agreed to.</param>
internal sealed class ApproveDialog(AppWindow app, LabConfiguration incoming, Action<LabConfiguration> add)
    : Screen(app) {
    public override string Title => Texts.Of("approve.this_profile_runs_your_actions");
    public override string FirstFocus => "without";

    /// <summary>Where it would run something that exists here. An action that does not exist cannot run.</summary>
    public static IEnumerable<(string Place, string Action)> Known(AppWindow app, LabConfiguration profile) {
        return AllOf(app, profile).Where(a => app.Actions.Find(a.Action) is not null);
    }

    /// <summary>Every action of a profile, and where it is.</summary>
    public static IEnumerable<(string Place, string Action)> AllOf(AppWindow app, LabConfiguration profile) {
        return profile.Settings.Controls.Actions.Select(a => (ButtonNames.Of(a.Control, app.Library.Shown), a.Action))
                      .Concat(
                          profile.Settings.Controls.Gestures.Select(g =>
                              (ButtonNames.Of(g.Gesture, app.Library.Shown), g.Action)
                          )
                      )
                      .Concat(
                          profile.Settings.Controls.Combos.Select(c =>
                              (ButtonNames.Of(c.Combo, app.Library.Shown), c.Action)
                          )
                      )
                      .Concat(
                          profile.Settings.Menu.Actions.OfType<string>().Select(a => (Texts.Of("common.quick_menu"), a))
                      )
                      .Concat(
                          profile.Settings.SecondMenu.Actions.OfType<string>()
                                 .Select(a => (Texts.Of("common.second_wheel"), a))
                      );
    }

    public override Control Build() {
        return Column(
            16, Heading(Title, 28), new ScrollViewer {
                MaxHeight = 260,
                Content = Column(
                    4, [.. Known(App, incoming).Select(a => Text($"{a.Place}: {App.Actions.NameOf(a.Action)}", 18))]
                )
            }, Row(
                10,
                Button("without", ButtonLook.Action, Texts.Of("approve.add_without_them"), () => add(Without())),
                Button("with", ButtonLook.Action, Texts.Of("approve.add_with_them"), () => add(incoming)),
                Button("cancel", ButtonLook.Action, Texts.Of("common.cancel"), () => App.CloseDialog())
            )
        );
    }

    private LabConfiguration Without() {
        var controls = incoming.Settings.Controls;
        foreach (var (control, action) in incoming.Settings.Controls.Actions.Where(a => IsMine(a.Action)))
            controls = controls.WithAction(control, null);
        foreach (var (gesture, action) in incoming.Settings.Controls.Gestures.Where(g => IsMine(g.Action)))
            controls = controls.WithGesture(gesture, null);
        foreach (var (combo, action) in incoming.Settings.Controls.Combos.Where(c => IsMine(c.Action)))
            controls = controls.WithCombo(combo, null);
        return incoming with {
            Settings = incoming.Settings with {
                Controls = controls, Menu = Clean(incoming.Settings.Menu),
                SecondMenu = Clean(incoming.Settings.SecondMenu)
            }
        };

        QuickMenuLayout Clean(QuickMenuLayout menu) {
            return QuickMenuLayout.From([.. menu.Actions.Select(a => IsMine(a) ? null : a)])!;
        }

        bool IsMine(string? action) {
            return App.Actions.Find(action) is not null;
        }
    }
}
