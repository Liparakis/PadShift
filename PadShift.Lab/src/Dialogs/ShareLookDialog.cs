using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using PadShift.Lab.Actions;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Sharing;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Dialogs;

/// <summary>Saves the front page in use, with its skin and buttons, as one file for someone else.</summary>
/// <param name="staying">What its buttons do that is not in the file.</param>
internal sealed class ShareLookDialog(AppWindow app, SharedLook look, IReadOnlyList<string> staying) : Screen(app) {
    public const string FilePattern = "*.padshift";
    private readonly TextBlock _note = Text("", 16);
    private Control? _picture;
    private bool _isCounted;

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
        var column = Column(
            16, Column(
                3, Heading(Title, 34), Text(LookTexts.Credit(look), 17), Text(LookTexts.Summary(look), 16, Theme.Quiet)
            )
        );
        if (outside.Count > 0) {
            column.Children.Add(Text(Texts.Of("look.these_go_along"), 17));
            column.Children.Add(Scroll(Column(2, [.. outside.Select((t, i) => ReadOnlyLine("line:" + i, t))]), 170));
        }

        if (staying.Count > 0) column.Children.Add(
            Text(Texts.Of("look.these_stay_here", string.Join(", ", staying)), 16)
        );
        column.Children.Add(Text(Texts.Of("look.your_controller_is_not_in_it"), 16, Theme.Quiet));
        column.Children.Add(
            Row(
                12, Button("save", ButtonLook.Action, Texts.Of("share.save_file"), Save),
                Button(
                    "author", ButtonLook.Action,
                    look.Author is null ? Texts.Of("look.add_your_name") : Texts.Of("look.change_your_name"), AskAuthor
                ),
                Button("cancel", ButtonLook.Action, Texts.Of("stage.back"), Back)
            )
        );
        column.Children.Add(_note);
        return AddLookDialog.Beside(column, _picture ??= LookPicture.Draw(App, look, AddLookDialog.PictureWidth));
    }

    // It is only in the file when the user typed one.
    private void AskAuthor() {
        App.Open(
            new NameDialog(
                App, Texts.Of("look.your_name"), look.Author ?? "",
                name =>
                    name.Length == 0 || OwnButton.IsName(name) ? null : Texts.Of("look.the_name_is_too_long"), name => {
                    App.Desk.Shelf.Author = name.Length == 0 ? null : name;
                    App.Desk.Save();
                    Return(look with { Author = App.Desk.Shelf.Author });
                    return null;
                }, () => Return(look), Texts.Of("look.shown_to_everyone"), UserActions.LongestName
            )
        );

        void Return(SharedLook now) {
            App.Open(new ShareLookDialog(App, now, staying));
        }
    }

    private byte[] DrawPreview() {
        var size = _picture!.Bounds.Size;
        const int sharper = 2;
        using var image = new RenderTargetBitmap(
            new PixelSize((int) size.Width * sharper, (int) size.Height * sharper), new Vector(96, 96) * sharper
        );
        image.Render(_picture);
        using var stream = new MemoryStream();
        image.Save(stream, PngBitmapEncoderOptions.Default);
        return SkinShelf.Clean(stream.ToArray());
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
            // Before the file is opened, so one that cannot be made leaves what is there alone.
            var content = SharedLookFormat.Write(look, DrawPreview());
            await using (var stream = await file.OpenWriteAsync()) await stream.WriteAsync(content);
            // The same page saved twice from here is still the same edition.
            if (!_isCounted) App.Desk.Shelf.CountEdition(App.Layout, look.Id);
            _isCounted = true;
            App.Desk.Save();
            _note.Text = Texts.Of("share.saved", file.Name);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            _note.Text = e.Message;
        }
    }
}
