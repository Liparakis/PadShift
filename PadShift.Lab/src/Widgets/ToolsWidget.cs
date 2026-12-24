using Avalonia;
using Avalonia.Controls;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>Theme, undo, the quick menu, arranging, and lab tools.</summary>
internal sealed class ToolsWidget(AppWindow app) : Shell.Screen(app)
{
    public override string Title => "Tools";
    public override string FirstFocus => "theme:" + Theme.Name;

    public override Control Build()
    {
        var row = Row(2);
        foreach (var theme in Theme.All)
        {
            var dot = new Border
            {
                Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = theme.Paper,
                BorderBrush = Theme.Edge, BorderThickness = new Thickness(theme == Theme ? 3 : 1),
            };
            row.Children.Add(new ActionButton("theme:" + theme.Name, ButtonLook.Quiet, Theme, dot, () => App.UseTheme(theme), theme.Name + " theme")
            {
                Padding = new Thickness(5), IsChosen = theme == Theme,
            });
        }

        row.Children.Add(new Border { Width = 14 });
        if (App.Library.CanUndo) row.Children.Add(Tool("undo", Icons.Undo, App.Undo, "Undo"));
        row.Children.Add(Tool("menu", Icons.Wheel, () => App.Open(new QuickMenuDialog(App)), "Quick menu"));
        row.Children.Add(Tool("arrange", Icons.Arrange, App.Arrange, "Move, resize, and hide widgets"));
        row.Children.Add(Tool("tools", Icons.Tools, App.OpenTools, "Lab tools: every value, timings, developer view"));
        // Leaves the corner free for resizing.
        row.Margin = new Thickness(0, 0, 26, 0);
        row.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right;
        return row;
    }
}
