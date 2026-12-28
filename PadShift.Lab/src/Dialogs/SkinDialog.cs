using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>Changes the user's own skin that is in use. The whole window shows every change at once.</summary>
internal sealed class SkinDialog(AppWindow app) : RowScreen(app) {
    private const string BackdropId = "backdrop", PictureId = "picture";
    private readonly TextBlock _note = Text("", 15);
    private bool _isPicking;

    private static readonly Parameter Glass = Percent("glass", SkinDefinition.UsualGlass);
    private static readonly Parameter Roundness = Percent("roundness", 100);

    public override string Title => Skin.Name;
    public override string FirstFocus => "base";
    private SkinDefinition Skin => Theme.Definition;

    public override void Back() {
        Pages.OpenSettings(App);
    }

    public override Control Build() {
        (_note.Parent as Panel)?.Children.Remove(_note);
        return Column(14, Heading(Title, 34), BuildRows(), _note);
    }

    protected override List<Line> Rows() {
        var skin = Skin;
        List<Line> rows = [
            Pick(
                "base", Texts.Of("skin.base"), [Texts.Of("skin.dark"), Texts.Of("skin.light")], skin.IsDark ? 0 : 1,
                i => Change(skin with { IsDark = i == 0 })
            ),
            Hue(
                "accent", Texts.Of("settings.color"), skin.Accent, hue => Change(Skin with { Accent = hue }),
                AccentColor.Default
            ),
            Hue(
                "tint", Texts.Of("skin.background"), skin.Tint, hue => Change(Skin with { Tint = hue }),
                AccentColor.Neutral
            ),
            Pick(
                BackdropId, Texts.Of("skin.behind"),
                [Texts.Of("skin.nothing"), Texts.Of("skin.wallpaper"), Texts.Of("skin.picture")], (int) skin.Backdrop,
                i => UseBackdrop((Backdrop) i)
            )
        ];
        if (skin.Backdrop == Backdrop.Picture) {
            rows.Add(
                new Line(
                    PictureId, Texts.Of("skin.choose_a_picture"), new IconView(Icons.Open, 12, 2.4), _ => { },
                    PickPicture, Texts.Of("skin.choose_a_picture")
                )
            );
            rows.Add(
                Pick(
                    "soft", Texts.Of("skin.look_of_the_picture"), [Texts.Of("skin.sharp"), Texts.Of("skin.soft")],
                    skin.IsSoft ? 1 : 0, i => Change(skin with { IsSoft = i == 1 })
                )
            );
        }

        if (skin.Backdrop != Backdrop.None)
            rows.Add(Slide(Glass, Texts.Of("skin.shows_through"), skin.Glass, v => Change(Skin with { Glass = v })));
        rows.Add(
            Slide(Roundness, Texts.Of("skin.round_corners"), skin.Roundness, v => Change(Skin with { Roundness = v }))
        );
        return rows;
    }

    private void Change(SkinDefinition skin) {
        _note.Text = "";
        if (skin != Skin) App.UseTheme(Theme.Of(skin));
    }

    private void UseBackdrop(Backdrop backdrop) {
        if (backdrop == Backdrop.Picture && Skin.Picture is null) PickPicture();
        else Change(Skin with { Backdrop = backdrop });
    }

    private async void PickPicture() {
        if (_isPicking) return;
        _isPicking = true;
        var skin = Skin;
        try {
            if (await App.StorageProvider.OpenFilePickerAsync(
                    new FilePickerOpenOptions {
                        Title = Texts.Of("skin.choose_a_picture"),
                        FileTypeFilter = [
                            new FilePickerFileType(Texts.Of("skin.pictures"))
                                { Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp", "*.bmp"] }
                        ]
                    }
                ) is not [var file, ..]) return;
            using (file) {
                await using var stream = await file.OpenReadAsync();
                var added = await Task.Run(() => App.Skins.AddPicture(skin, stream));
                // Another skin can be in use by now.
                if (Skin.Id != skin.Id) return;
                // Not only when the skin changed, since a new picture replaces the old one under the same name.
                _note.Text = "";
                App.UseTheme(Theme.Of(Skin with { Picture = added.Picture, Backdrop = Backdrop.Picture }));
            }
        } catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException) {
            _note.Text = e.Message;
        } finally {
            _isPicking = false;
        }
    }
}
