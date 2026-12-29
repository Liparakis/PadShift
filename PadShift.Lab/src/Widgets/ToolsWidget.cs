using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>Undo, the quick menu, and everything that is not needed every day.</summary>
internal sealed class ToolsWidget(AppWindow app) : Screen(app) {
    public override string Title => Texts.Of("tools.tools");
    public override string FirstFocus => "settings";

    public override Control Build() {
        var row = Row(8);
        if (App.Library.CanUndo) row.Children.Add(Pill("undo", Texts.Of("common.undo"), App.Undo));
        if (StudioDialog.CanResume(App))
            row.Children.Add(Pill("draw", Texts.Of("design.keep_drawing"), () => StudioDialog.Resume(App)));
        row.Children.Add(Pill("menu", Texts.Of("common.quick_menu"), () => Pages.Open(App, Pages.Menu)));
        row.Children.Add(Pill("settings", Texts.Of("common.settings"), () => Pages.Open(App, Pages.Settings)));
        row.HorizontalAlignment = HorizontalAlignment.Right;
        return row;
    }

    private ActionButton Pill(string id, string name, Action press) {
        var pill = Button(id, ButtonLook.Action, name, press);
        (pill.FontSize, pill.Padding) = (16, new Thickness(15, 8));
        return pill;
    }
}
