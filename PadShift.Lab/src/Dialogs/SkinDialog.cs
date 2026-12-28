using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>Changes the user's own skin that is in use. The whole window shows every change at once.</summary>
internal sealed class SkinDialog(AppWindow app) : Screen(app) {
    private const string BackdropId = "backdrop", PictureId = "picture";
    private const double ControlWidth = 330;
    private const int HueStep = 60;
    private readonly Dictionary<string, Control> _controls = [];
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

    public override bool Handle(AppCommand command, string focus) {
        if (command is not (AppCommand.Left or AppCommand.Right or AppCommand.Reset)) return false;
        // One list, so left and right never leave a row.
        if (Rows().FirstOrDefault(r => r.Id == focus) is { } row)
            row.Step(command == AppCommand.Reset ? 0 : command == AppCommand.Right ? 1 : -1);
        return true;
    }

    public override Control Build() {
        (_note.Parent as Panel)?.Children.Remove(_note);
        var rows = Column(0);
        foreach (var row in Rows()) {
            (row.Control.Parent as Panel)?.Children.Remove(row.Control);
            rows.Children.Add(SettingRow(row.Id, row.Name, row.Control, row.Press ?? (() => row.Step(1)), row.Label));
        }

        return Column(14, Heading(Title, 34), rows, _note);
    }

    private List<Line> Rows() {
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

    private Line Pick(string id, string name, string[] choices, int used, Action<int> use) {
        // The names of the choices never change, but what they do depends on the skin as it is then.
        var view = Kept(id, () => new SegmentView(choices, used, i => Rows().First(r => r.Id == id).Use!(i)));
        view.Show(used, Theme, App.PrefersStillness);
        return new Line(
            id, name, view, way => {
                var next = way == 0 ? 0 : used + way;
                if (next >= 0 && next < choices.Length && next != used) use(next);
            }, () => use((used + 1) % choices.Length), $"{name}: {choices[used]}"
        ) { Use = use };
    }

    private Line Hue(string id, string name, int hue, Action<int> use, int usual) {
        var shown = Theme.Of(Theme.Name, hue, true);
        var bar = Kept(id, () => new AccentBar(shown, use) { Width = ControlWidth });
        bar.Show(shown, App.PrefersStillness);
        return new Line(
            id, name, bar, way => use(way == 0 ? usual : AccentBar.Next(hue, way)),
            () => use(hue < 0 ? 0 : hue + HueStep >= AccentColor.Hues ? AccentColor.Neutral : hue + HueStep),
            hue < 0 ? $"{name}: {Texts.Of("skin.none")}" : $"{name}: {hue}"
        );
    }

    private Line Slide(Parameter parameter, string name, int value, Action<int> use) {
        var slider = Kept(
            parameter.Id, () => {
                var made = new ValueSlider(parameter, value, false) { Width = ControlWidth, Height = 32 };
                made.Moved += next => use((int) next);
                return made;
            }
        );
        slider.Set(value, false, App.PrefersStillness);
        return new Line(
            parameter.Id, name, slider,
            way => use(way == 0 ? (int) parameter.Default : Math.Clamp(value + way * (int) parameter.Step, 0, 100)),
            () => use(value >= 100 ? 0 : Math.Min(100, value + 20)), $"{name}: {slider.Reading}"
        );
    }

    // Kept between builds, so they slide to a new value.
    private T Kept<T>(string id, Func<T> make) where T : Control {
        if (_controls.TryGetValue(id, out var kept)) return (T) kept;
        var made = make();
        made.VerticalAlignment = VerticalAlignment.Center;
        _controls[id] = made;
        return made;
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

    private static Parameter Percent(string id, int usual) {
        return new Parameter(id, "", "%", 0, 100, 5, _ => usual, (settings, _) => settings);
    }

    /// <param name="Step">Goes one on or back, or to the usual value for 0.</param>
    /// <param name="Press">What pressing it does. Null goes one on.</param>
    private sealed record Line(
        string Id, string Name, Control Control, Action<int> Step, Action? Press, string Label
    ) {
        public Action<int>? Use { get; init; }
    }
}
