using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     The three pages behind the tabs, and the frame of every smaller menu. The shoulder buttons go from one page to
///     the
///     next.
/// </summary>
internal static class Pages {
    public const string Controller = "controller";
    public const string Menu = "menu";
    public const string Settings = "settings";

    /// <summary>Where the names of the tabs begin too.</summary>
    public const double Left = 40;

    /// <summary>How wide the controller beside the settings and the smaller menus is. The window cuts it off on the
    /// right.</summary>
    private const double PadWidth = 980;

    // With less of it than this, it says nothing any more.
    private const double LeastPad = 240;
    private const double TabsLeft = 30, TabsTop = 14;
    private static readonly string[] Order = [Controller, Menu, Settings];

    public static void Open(AppWindow app, string page) {
        if (page == Settings) OpenSettings(app);
        else if (page == Menu) app.Open(new QuickMenuDialog(app));
        else app.CloseDialog(toFront: true);
    }

    /// <param name="start">The ID of the setting to start with.</param>
    public static void OpenSettings(AppWindow app, string start = SettingsList.LookId) {
        app.Open(new SettingsPage(app, start));
    }

    /// <summary>Goes to the page before or after this one.</summary>
    /// <returns>Whether the command does that.</returns>
    public static bool Handle(AppWindow app, AppCommand command, string here) {
        if (command is not (AppCommand.PreviousWidget or AppCommand.NextWidget)) return false;
        var step = command == AppCommand.NextWidget ? 1 : Order.Length - 1;
        Open(app, Order[(Array.IndexOf(Order, here) + step) % Order.Length]);
        return true;
    }

    /// <summary>Where a page can put things: below the tabs, and above what the buttons do.</summary>
    public static Rect BodyOf(AppWindow app) {
        return BodyOf(app.Room.Room, app.Room.View);
    }

    private static Rect BodyOf(Size room, ViewSize view) {
        var isShort = room.Height < 560;
        var (left, top) = (LeftOf(room), TabsTop + view.Row(44) + (isShort ? 8 : 30));
        return new Rect(
            left, top, room.Width - 2 * left, Math.Max(80, HintsTopOf(room, view) - (isShort ? 6 : 14) - top)
        );
    }

    private static double LeftOf(Size room) {
        return room.Width < 900 ? 24 : Left;
    }

    private static double HintsTopOf(Size room, ViewSize view) {
        return room.Height - 18 - view.Row(28);
    }

    /// <summary>A page for a smaller menu, with the controller beside it.</summary>
    /// <param name="pad">Drawn again with every build, so that one is enough for all of them.</param>
    public static Canvas Frame(AppWindow app, Screen menu, PadPreview pad) {
        // One that listens to the controller has other uses for its buttons.
        Hint[] hints = menu.IsRecording || menu.IsFixed
            ? []
            : [
                new Hint(PadControl.A, Texts.Of("stage.select"), () => app.RequestCommand(AppCommand.Accept)),
                new Hint(PadControl.B, Texts.Of("stage.back"), menu.Back)
            ];
        if (menu.IsFixed) {
            var whole = BuildFixed(app, menu.Tab, hints);
            Place(
                whole, new Border { Width = menu.Width, Child = menu.Build() },
                (ViewSize.Sheet.Width - menu.Width) / 2, 88
            );
            return whole;
        }

        var page = Build(app, menu.Tab, hints);
        var body = BodyOf(app);
        var width = Math.Min(menu.Width * Math.Max(1, app.Room.View.TextFactor), body.Width);
        PlacePad(app, page, pad, body.X + width + 100);
        pad.Show(app.Library.Shown, app.Skin, true);
        // What is higher than the window scrolls. The room on the right is for the bar.
        Place(
            page, new ScrollViewer {
                MaxHeight = body.Height,
                Content = new Border { Width = width, Child = menu.Build(), Margin = new Thickness(0, 0, 20, 0) }
            }, body.X, body.Y
        );
        return page;
    }

    /// <summary>Puts the controller beside a list, as far as there is room for it.</summary>
    /// <param name="left">Where the list ends.</param>
    public static void PlacePad(AppWindow app, Canvas page, PadPreview pad, double left) {
        (pad.Parent as Panel)?.Children.Remove(pad);
        var room = app.Room.Room;
        var scale = Math.Clamp(room.Height / ViewSize.Sheet.Height, 0.5, 1.5);
        pad.Width = PadWidth * scale;
        if (room.Width - left < LeastPad) return;
        // Behind the rest, since its edge comes close to the tabs.
        page.Children.Insert(0, pad);
        Canvas.SetLeft(pad, left);
        Canvas.SetTop(pad, 40 * scale);
    }

    /// <summary>An empty page with the tabs at the top, and at the bottom what the buttons do.</summary>
    public static Canvas Build(AppWindow app, string here, params IReadOnlyList<Hint> hints) {
        return Build(app, here, app.Room.Room, app.Room.View, hints);
    }

    /// <summary>The same for one whose parts have fixed places on a sheet of the usual size.</summary>
    public static Canvas BuildFixed(AppWindow app, string here, params IReadOnlyList<Hint> hints) {
        return Build(app, here, ViewSize.Sheet, ViewSize.Default, hints);
    }

    private static Canvas Build(AppWindow app, string here, Size room, ViewSize view, IReadOnlyList<Hint> hints) {
        var sheet = new Canvas { Width = room.Width, Height = room.Height };
        var tabs = new TabsWidget(app, here).Build();
        (tabs.Width, tabs.Height) = (room.Width - 2 * TabsLeft, view.Row(44));
        Place(sheet, tabs, TabsLeft, TabsTop);
        var line = BuildHints(app, hints);
        line.Width = room.Width - LeftOf(room);
        Place(sheet, line, 0, HintsTopOf(room, view));
        return sheet;
    }

    /// <summary>One line at the bottom left, beside what the buttons do.</summary>
    public static void PlaceNote(AppWindow app, Canvas page, Control note, double left) {
        note.Height = app.Room.View.Row(28);
        Place(page, note, left, HintsTopOf(app.Room.Room, app.Room.View));
    }

    public static void Place(Canvas sheet, Control control, double x, double y) {
        Canvas.SetLeft(control, x);
        Canvas.SetTop(control, y);
        sheet.Children.Add(control);
    }

    public static Panel BuildHints(AppWindow app, params IReadOnlyList<Hint> hints) {
        var row = new StackPanel {
            Orientation = Orientation.Horizontal, Spacing = 26, HorizontalAlignment = HorizontalAlignment.Right
        };
        foreach (var hint in hints) {
            var face = new StackPanel {
                Orientation = Orientation.Horizontal, Spacing = 9,
                Children = {
                    app.Glyph(hint.Role, 22),
                    new SizedText(hint.Text, 16) { VerticalAlignment = VerticalAlignment.Center }
                }
            };
            // Only for the pointer. The controller has the button itself.
            row.Children.Add(
                new ActionButton(
                    "hint:" + hint.Role, ButtonLook.Quiet, app.Skin, face, hint.Press ?? (() => { }), hint.Text
                ) { Focusable = false, IsHitTestVisible = hint.Press is not null, LightsUp = true, Padding = default }
            );
        }

        return new Panel { Children = { row } };
    }
}

/// <summary>What a button of the controller does on a page.</summary>
/// <param name="Press">Does the same for a click. Null when there is nothing to click.</param>
internal sealed record Hint(PadControl Role, string Text, Action? Press = null);
