using Avalonia.Controls;
using PadShift.Lab.Profiles;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Dialogs;

/// <summary>Chooses for single apps whether PadShift rests or stays on, where it guesses wrong.</summary>
internal sealed class RestDialog : RowScreen {
    private const string Prefix = "rest:";
    private readonly IReadOnlyList<string> _apps;
    private readonly RestShelf _rest;

    public RestDialog(AppWindow app, RestShelf rest) : base(app) {
        _rest = rest;
        // Kept in place while the screen is open, so nothing moves under the user's thumb.
        _apps = [.. rest.Apps, .. AppWindows.Open().Except(rest.Apps)];
    }

    public override string Title => Texts.Of("rest.title");
    public override string FirstFocus => _apps.Count > 0 ? Prefix + _apps[0] : "";

    public override Control Build() {
        var rows = BuildRows();
        // Room for the scroll bar.
        rows.Margin = new Avalonia.Thickness(0, 0, 14, 0);
        return Column(
            16,
            Column(
                3, Heading(Title, 34),
                Text(Texts.Of(_apps.Count > 0 ? "rest.about" : "rest.open_an_app"), 16, Theme.Quiet)
            ),
            new ScrollViewer { MaxHeight = 380, Content = rows }
        );
    }

    protected override List<Line> Rows() {
        return [
            .. _apps.Select(app => Pick(
                    Prefix + app, AppNames.Of(app),
                    [Texts.Of("rest.automatic"), Texts.Of("settings.rest"), Texts.Of("settings.stay_on")],
                    _rest.Of(app) switch { null => 0, true => 1, _ => 2 }, choice => Use(app, choice)
                )
            )
        ];
    }

    private void Use(string app, int choice) {
        if (!_rest.Choose(app, choice == 0 ? null : choice == 1)) App.Toast(Texts.Of("rest.not_saved"));
        App.Draw();
    }
}
