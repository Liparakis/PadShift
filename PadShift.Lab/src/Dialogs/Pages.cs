using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     The three pages behind the tabs. In the lit style each fills the window, and the shoulder buttons go from one to
///     the next. In Classic the last two are screens that open over the desk.
/// </summary>
internal static class Pages {
    public const string Controller = "controller";
    public const string Menu = "menu";
    public const string Settings = "settings";
    /// <summary>Where the names of the tabs begin too.</summary>
    public const double Left = 40;

    private const double HintsTop = 672;
    private static readonly string[] Order = [Controller, Menu, Settings];

    public static void Open(AppWindow app, string page) {
        if (page == Settings) OpenSettings(app);
        else if (page == Menu) app.Open(new QuickMenuDialog(app));
        else app.CloseDialog();
    }

    /// <param name="start">The ID of the setting to start with.</param>
    public static void OpenSettings(AppWindow app, string start = SettingsList.LookId) {
        app.Open(app.Skin.Style.IsLit ? new SettingsPage(app, start) : new SettingsDialog(app, start));
    }

    /// <summary>Goes to the page before or after this one.</summary>
    /// <returns>Whether the command does that.</returns>
    public static bool Handle(AppWindow app, AppCommand command, string here) {
        if (command is not (AppCommand.PreviousWidget or AppCommand.NextWidget)) return false;
        var step = command == AppCommand.NextWidget ? 1 : Order.Length - 1;
        Open(app, Order[(Array.IndexOf(Order, here) + step) % Order.Length]);
        return true;
    }

    /// <summary>An empty page with the tabs at the top, and at the bottom what the buttons do.</summary>
    public static Canvas Build(AppWindow app, string here, params IReadOnlyList<Hint> hints) {
        var sheet = new Canvas { Width = DeskLayout.Sheet.Width, Height = DeskLayout.Sheet.Height };
        var tabs = new TabsWidget(app, here).Build();
        (tabs.Width, tabs.Height) = (TabsWidget.Size.Width, TabsWidget.Size.Height);
        Place(sheet, tabs, 30, 14);
        Place(sheet, BuildHints(app, hints), 0, HintsTop);
        return sheet;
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
                    new TextBlock { Text = hint.Text, FontSize = 15, VerticalAlignment = VerticalAlignment.Center }
                }
            };
            // Only for the pointer. The controller has the button itself.
            row.Children.Add(
                new ActionButton(
                    "hint:" + hint.Role, ButtonLook.Quiet, app.Skin, face, hint.Press ?? (() => { }), hint.Text
                ) { Focusable = false, IsHitTestVisible = hint.Press is not null, LightsUp = true, Padding = default }
            );
        }

        return new Panel { Width = DeskLayout.Sheet.Width - DeskLayout.Margin, Children = { row } };
    }
}

/// <summary>What a button of the controller does on a page.</summary>
/// <param name="Press">Does the same for a click. Null when there is nothing to click.</param>
internal sealed record Hint(PadControl Role, string Text, Action? Press = null);
