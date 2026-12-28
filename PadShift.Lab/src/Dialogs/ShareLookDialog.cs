using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using PadShift.Lab.Sharing;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Saves the front page in use, with its skin and buttons, as one file for someone else.</summary>
/// <param name="staying">What its buttons do that is not in the file.</param>
internal sealed class ShareLookDialog(AppWindow app, SharedLook look, IReadOnlyList<string> staying) : Screen(app) {
    public const string FilePattern = "*.padshift";
    private readonly TextBlock _note = Text("", 16);
    private Control? _picture;

    public override string Title => Texts.Of("share.share", look.Name);
    public override string FirstFocus => "save";
    public override double Width => AddLookDialog.PageWidth;

    public override void Back() {
        Pages.OpenSettings(App, SettingsList.PageId);
    }

    public override Control Build() {
        (_note.Parent as Panel)?.Children.Remove(_note);
        AutomationProperties.SetLiveSetting(_note, AutomationLiveSetting.Polite);
        var outside = LookTexts.Outside(look).ToList();
        var column = Column(16, Column(3, Heading(Title, 34), Text(LookTexts.Summary(look), 16, Theme.Quiet)));
        if (outside.Count > 0) {
            column.Children.Add(Text(Texts.Of("look.these_go_along"), 17));
            column.Children.Add(Scroll(Column(2, [.. outside.Select((t, i) => ReadOnlyLine("line:" + i, t))]), 170));
        }

        if (staying.Count > 0) column.Children.Add(Text(Texts.Of("look.these_stay_here", string.Join(", ", staying)), 16));
        column.Children.Add(Text(Texts.Of("look.your_controller_is_not_in_it"), 16, Theme.Quiet));
        column.Children.Add(
            Row(
                12, Button("save", ButtonLook.Action, Texts.Of("share.save_file"), Save),
                Button("cancel", ButtonLook.Action, Texts.Of("stage.back"), Back)
            )
        );
        column.Children.Add(_note);
        return AddLookDialog.Beside(column, _picture ??= LookPicture.Draw(App, look, AddLookDialog.PictureWidth));
    }

    private async void Save() {
        try {
            using var file = await App.StorageProvider.SaveFilePickerAsync(
                new FilePickerSaveOptions {
                    Title = Title, SuggestedFileName = look.Name, DefaultExtension = "padshift",
                    FileTypeChoices = [new FilePickerFileType(Texts.Of("look.file_type")) { Patterns = [FilePattern] }]
                }
            );
            if (file is null) return;
            await using (var stream = await file.OpenWriteAsync()) await stream.WriteAsync(SharedLookFormat.Write(look));
            _note.Text = Texts.Of("share.saved", file.Name);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            _note.Text = e.Message;
        }
    }
}
