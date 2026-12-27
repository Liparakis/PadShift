using Avalonia.Controls;
using PadShift.Core.Settings;
using PadShift.Lab.Profiles;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Lists what the current profile sets differently from Default. Pressing one takes it from Default again.</summary>
internal sealed class ChangesDialog(AppWindow app) : Screen(app) {
    private const string Prefix = "part:";

    public override string Title => Texts.Of("changes.what_changes", App.Library.Current.Name);
    public override string FirstFocus => Parts.Count > 0 ? IdOf(Parts[0]) : "done";

    private LabConfiguration General => App.Library.Profiles.First(p => p.Name == ProfileLibrary.DefaultName);
    private IReadOnlyList<ProfilePart> Parts => ProfileParts.Differences(App.Library.Current, General);

    public override void Back() {
        App.Open(new AppsDialog(App));
    }

    public override Control Build() {
        return Column(
            16,
            Column(
                3, Heading(Title, 28),
                Text(
                    Parts.Count > 0
                        ? Texts.Of("changes.press_one_to_take_it")
                        : Texts.Of("changes.nothing_it_is_the_same"),
                    16, Theme.Quiet
                )
            ),
            new ScrollViewer { MaxHeight = 380, Content = Column(6, [.. Parts.Select(BuildPart)]) },
            Row(0, Button("done", ButtonLook.Action, Texts.Of("common.done"), Back))
        );
    }

    private static string IdOf(ProfilePart part) {
        return $"{Prefix}{part.Kind}:{part.Id}";
    }

    private ActionButton BuildPart(ProfilePart part) {
        var (name, own, general) = (PartTexts.Name(App, part), PartTexts.Value(App, part, App.Library.Current),
            PartTexts.Value(App, part, General));
        var texts = Column(1, Text(name, 17), Text(Texts.Of("changes.default_has", own, general), 15, Theme.Quiet));
        return Choice(
            IdOf(part), texts, false, () => Reset(part), Texts.Of("changes.default_has_2", name, own, general)
        );
    }

    private void Reset(ProfilePart part) {
        var at = Parts.ToList().IndexOf(part);
        App.Library.Change(Texts.Of("changes.taken_from_default"), p => ProfileParts.Take(p, General, [part]));
        App.Draw(Parts.Count == 0 ? "done" : IdOf(Parts[Math.Clamp(at, 0, Parts.Count - 1)]));
    }
}
