using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     The three pages behind the tabs, and the frame of every smaller menu. The shoulder buttons go from one page to the
///     next.
/// </summary>
internal static class Pages {
    public const string Controller = "controller";
    public const string Menu = "menu";
    public const string Settings = "settings";

    /// <summary>Where the names of the tabs begin too.</summary>
    public const double Left = 40;

    /// <summary>The controller beside the settings and the smaller menus. The window cuts it off on the right.</summary>
    public const double PadWidth = 980, PadLeft = 700, PadTop = 40;

    private const double Top = 88;
    private const double HintsTop = 672;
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

    /// <summary>A page for a smaller menu, with the controller beside it.</summary>
    /// <param name="pad">Drawn again with every build, so that one is enough for all of them.</param>
    public static Canvas Frame(AppWindow app, Screen menu, PadPreview pad) {
        var isWide = menu.Width > Screen.MenuWidth;
        // One that listens to the controller has other uses for its buttons.
        var page = menu.IsRecording || isWide
            ? Build(app, menu.Tab)
            : Build(
                app, menu.Tab,
                new Hint(PadControl.A, Texts.Of("stage.select"), () => app.RequestCommand(AppCommand.Accept)),
                new Hint(PadControl.B, Texts.Of("stage.back"), menu.Back)
            );
        if (!isWide) {
            (pad.Parent as Panel)?.Children.Remove(pad);
            pad.Width = PadWidth;
            pad.Show(app.Library.Shown, app.Skin, true);
            // Behind the rest, since its edge comes close to the tabs.
            page.Children.Insert(0, pad);
            Canvas.SetLeft(pad, PadLeft);
            Canvas.SetTop(pad, PadTop);
        }

        Place(
            page, new Border { Width = menu.Width, Child = menu.Build() },
            isWide ? (DeskLayout.Sheet.Width - menu.Width) / 2 : Left, Top
        );
        return page;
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
