using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Sharing;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     Shows a front page from someone else before it is added, and all that its buttons do outside PadShift. Those
///     only
///     come along when the user says so.
/// </summary>
internal sealed class AddLookDialog(AppWindow app, SharedLook look) : Screen(app) {
    public const double PageWidth = 1200, PictureWidth = 600;

    // The edition of it that the user added before, if there is one.
    private readonly Layout? _earlier = app.Desk.Shelf.AddedAs(look.Id);

    // Read once, since the page is gone when the screen is drawn a last time after an update.
    private readonly int _had = app.Desk.Shelf.AddedAs(look.Id) is { } page
        ? app.Desk.Shelf.ArrivalOf(page)!.Edition
        : look.Edition;

    private bool? _isUpdateChosen;

    private Control? _picture;

    // Its pictures lie there while it is shown. Nothing of it is kept before the user says so.
    private DirectoryInfo? _folder;

    // One that is not newer is most likely wanted as a second page.
    private bool IsUpdate => _isUpdateChosen ?? _had < look.Edition;

    public override string Title => Texts.Of(IsUpdate ? "look.update_it" : "preview.add", look.Name);
    public override string FirstFocus => look.Actions.Count > 0 ? "without" : "add";
    public override double Width => PageWidth;

    /// <summary>Lets the user choose a file, and opens it here.</summary>
    public static async void Choose(AppWindow app) {
        try {
            if (await app.StorageProvider.OpenFilePickerAsync(
                    new FilePickerOpenOptions {
                        Title = Texts.Of("look.add_from_a_file"),
                        FileTypeFilter = [
                            new FilePickerFileType(Texts.Of("look.file_type")) { Patterns = [ShareLookDialog.FilePattern] }
                        ]
                    }
                ) is not [var file, ..]) return;
            using (file) {
                await using var stream = await file.OpenReadAsync();
                app.Open(new AddLookDialog(app, await Task.Run(() => Read(stream))));
            }
        } catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException) {
            app.Toast(e.Message);
        }
    }

    /// <summary>Shows a file that was opened in Windows. Nothing of it is added before the user says so.</summary>
    public static async void Show(AppWindow app, string path) {
        app.Reveal();
        try {
            var look = await Task.Run(() => {
                    using var stream = File.OpenRead(path);
                    return Read(stream);
                }
            );
            if (app.Desk.IsArranging) app.Desk.Finish();
            app.Open(new AddLookDialog(app, look));
        } catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException) {
            app.Toast(e.Message);
        }
    }

    // Never more than a file can have, however large it is.
    private static SharedLook Read(Stream stream) {
        var content = new MemoryStream();
        var part = new byte[64 * 1024];
        for (int length; content.Length <= SharedLookFormat.LargestFile && (length = stream.Read(part)) > 0;)
            content.Write(part, 0, length);
        return SharedLookFormat.Read(content.GetBuffer().AsSpan(0, (int) content.Length));
    }

    public override void Back() {
        Pages.OpenSettings(App, SettingsList.PageId);
    }

    public override void Closed() {
        try {
            _folder?.Delete(true);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            // Windows clears its folder for temporary files.
        }

        (_folder, _picture) = (null, null);
    }

    // The same page with its pictures where they can be read.
    private SharedLook Unpack() {
        if (look.Designs.All(d => d.Files.Count == 0)) return look;
        try {
            _folder ??= Directory.CreateTempSubdirectory("padshift-");
            return look with {
                Designs = [.. look.Designs.Select(
                    (d, i) => d with { Design = d.Unpack(Path.Combine(_folder.FullName, i.ToString())) }
                )]
            };
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            App.Toast(e.Message);
            return look;
        }
    }

    public override Control Build() {
        var column = Column(
            16, Column(
                3, Heading(Title, 34), Text(LookTexts.Credit(look), 17), Text(LookTexts.Summary(look), 16, Theme.Quiet)
            )
        );
        if (look.UnknownBlocks > 0) column.Children.Add(Text(Texts.Of("look.parts_need_a_newer_padshift"), 16));
        if (look.Designs.Any(d => d.Design.Elements.Any(e => e.Sound is not null)))
            column.Children.Add(Text(Texts.Of("look.it_plays_sounds"), 16));
        if (_earlier is not null) {
            column.Children.Add(
                Column(
                    3, Switch("update", Texts.Of("look.replace_the_one_i_have"), IsUpdate, Toggle),
                    Text(
                        Texts.Of(IsUpdate
                            ? "look.you_have_version_changes_go"
                            : "look.you_have_version", _had), 16, Theme.Quiet
                    )
                )
            );
        }

        var buttons = Row(12);
        if (look.Actions.Count > 0) {
            column.Children.Add(Text(Texts.Of("look.its_buttons_do_this_outside"), 17));
            column.Children.Add(
                Scroll(Column(2, [.. LookTexts.Outside(look).Select((t, i) => ReadOnlyLine("line:" + i, t))]), 250)
            );
            buttons.Children.Add(
                Button("without", ButtonLook.Action, Texts.Of("approve.add_without_them"), () => Add(false))
            );
            buttons.Children.Add(Button("with", ButtonLook.Action, Texts.Of("approve.add_with_them"), () => Add(true)));
        } else buttons.Children.Add(
            Button("add", ButtonLook.Action, Texts.Of(IsUpdate ? "look.update" : "preview.add_2"), () => Add(false))
        );

        buttons.Children.Add(Button("cancel", ButtonLook.Action, Texts.Of("common.cancel"), Back));
        column.Children.Add(buttons);
        return Beside(column, _picture ??= LookPicture.Draw(App, Unpack(), PictureWidth));
    }

    public static Grid Beside(Control text, Control picture) {
        (picture.Parent as Panel)?.Children.Remove(picture);
        (picture.VerticalAlignment, picture.HorizontalAlignment) = (VerticalAlignment.Top, HorizontalAlignment.Right);
        Grid.SetColumn(picture, 1);
        return new Grid {
            ColumnDefinitions = new ColumnDefinitions($"*,{PictureWidth}"), ColumnSpacing = 40, Children = { text, picture }
        };
    }

    private void Toggle() {
        _isUpdateChosen = !IsUpdate;
        App.Draw();
    }

    private void Add(bool withActions) {
        try {
            var shelf = App.Desk.Shelf;
            // An update of a page that is only for some apps does not become the page for all of them.
            var usual = IsUpdate && shelf.Usual != _earlier!.Id ? shelf.Usual : null;
            var (page, skin) = new LookSharer(shelf, App.Skins, App.Actions, App.Studio.Shelf).Add(
                look, withActions, IsUpdate ? _earlier : null
            );
            App.UseLayout(page);
            if (usual is not null) {
                shelf.Usual = usual;
                App.Desk.Save();
            }

            App.UseTheme(Theme.Of(skin));
            App.CloseDialog(toFront: true);
            App.Toast(Texts.Of(IsUpdate ? "look.updated" : "share.added", page.Name()));
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            App.Toast(e.Message);
        }
    }
}
