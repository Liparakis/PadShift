using Avalonia.Controls;
using PadShift.Core.Settings;
using PadShift.Lab.Profiles;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Lists what the current profile sets differently from Default. Pressing one takes it from Default again.</summary>
internal sealed class ChangesDialog(AppWindow app) : Shell.Screen(app)
{
    private const string Prefix = "part:";

    public override string Title => $"What {App.Library.Current.Name} changes";
    public override string FirstFocus => Parts.Count > 0 ? IdOf(Parts[0]) : "done";

    private LabConfiguration General => App.Library.Profiles.First(p => p.Name == ProfileLibrary.DefaultName);
    private IReadOnlyList<ProfilePart> Parts => ProfileParts.Differences(App.Library.Current, General);

    public override void Back() => App.Open(new ProfileDialog(App));

    public override Control Build() => Column(16,
        Column(3, Heading(Title, 28), Text(Parts.Count > 0 ? "Press one to take it from Default again" : "Nothing. It is the same as Default", 16, Theme.Quiet)),
        new ScrollViewer { MaxHeight = 380, Content = Column(2, [.. Parts.Select(BuildPart)]) },
        Row(0, Button("done", ButtonLook.Action, "Done", Back)));

    private static string IdOf(ProfilePart part) => $"{Prefix}{part.Kind}:{part.Id}";

    private ActionButton BuildPart(ProfilePart part)
    {
        var (name, own, general) = (PartTexts.Name(App, part), PartTexts.Value(App, part, App.Library.Current), PartTexts.Value(App, part, General));
        var texts = Column(1, Text(name, 17), Text($"{own}, Default has {general}", 15, Theme.Quiet));
        return Choice(IdOf(part), texts, false, () => Reset(part), $"{name}: {own}, Default has {general}");
    }

    private void Reset(ProfilePart part)
    {
        var at = Parts.ToList().IndexOf(part);
        App.Library.Change("Taken from Default", p => ProfileParts.Take(p, General, [part]));
        App.Draw(Parts.Count == 0 ? "done" : IdOf(Parts[Math.Clamp(at, 0, Parts.Count - 1)]));
    }
}
