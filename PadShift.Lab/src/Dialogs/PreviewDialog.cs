using Avalonia.Controls;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Shows what a profile from outside does differently from PadShift's own settings, before it is added.</summary>
/// <param name="add">Goes on with adding it.</param>
internal sealed class PreviewDialog(AppWindow app, LabConfiguration incoming, Action add) : Screen(app) {
    // Its name comes from outside too, and can be long.
    private const int LongestTitle = 40;

    public override string Title => Texts.Of(
        "preview.add", incoming.Name.Length > LongestTitle ? incoming.Name[..LongestTitle] : incoming.Name
    );

    public override string FirstFocus => "add";

    public override void Back() {
        App.Open(new ShareDialog(App));
    }

    public override Control Build() {
        var parts = ProfileParts.Differences(incoming, new LabConfiguration("", Abilities.Jumps, LabSettings.Default));
        var note = parts.Count == 0 ? Texts.Of("preview.same") :
            parts.Count == 1 ? Texts.Of("preview.one_change") : Texts.Of("preview.changes", parts.Count);
        return Column(
            16,
            Column(3, Heading(Title, 28), Text(note, 16, Theme.Quiet)),
            Row(
                12, Button("add", ButtonLook.Action, Texts.Of("preview.add_2"), add),
                Button("cancel", ButtonLook.Action, Texts.Of("common.cancel"), Back)
            ),
            new ScrollViewer {
                MaxHeight = 380,
                Content = Column(
                    7,
                    [.. parts.Select(p => Text($"{PartTexts.Name(App, p)}: {PartTexts.Value(App, p, incoming)}", 17))]
                )
            }
        );
    }
}
