using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>Undo, the quick menu, and everything that is not needed every day.</summary>
internal sealed class ToolsWidget(AppWindow app) : Shell.Screen(app)
{
    public override string Title => Texts.Of("tools.tools");
    public override string FirstFocus => "settings";

    public override Control Build()
    {
        var row = Row(8);
        if (App.Library.CanUndo) row.Children.Add(Pill("undo", Texts.Of("common.undo"), App.Undo));
        row.Children.Add(Pill("menu", Texts.Of("common.quick_menu"), () => App.Open(new QuickMenuDialog(App))));
        row.Children.Add(Pill("settings", Texts.Of("common.settings"), () => App.Open(new SettingsDialog(App))));
        row.HorizontalAlignment = HorizontalAlignment.Right;
        return row;
    }

    private ActionButton Pill(string id, string name, Action press)
    {
        var pill = Button(id, ButtonLook.Action, name, press);
        (pill.FontSize, pill.Padding) = (16, new Avalonia.Thickness(15, 8));
        return pill;
    }
}
