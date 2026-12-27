using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Core.Actions;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Every action at once, under plain headings in three columns. Nothing has to be opened to find one.</summary>
internal static class ActionList {
    public const double Left = 536;
    public const double Height = 578;
    public const double RowHeight = 23;
    private const double ColumnWidth = 226;

    // The lowest column ends before the hints begin.
    private static readonly ActionGroup[][] Columns = [
        [ActionGroup.Basics, ActionGroup.Browser], [ActionGroup.Sound, ActionGroup.Windows],
        [ActionGroup.Editing, ActionGroup.PadShift]
    ];

    /// <param name="isOffered">Whether a built-in action can be chosen here.</param>
    /// <param name="build">Makes the row of an action.</param>
    /// <param name="own">The rows of the user's own actions.</param>
    public static StackPanel Build(Func<string, bool> isOffered, Func<string, Control> build, IEnumerable<Control> own) {
        var list = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var groups in Columns) {
            var column = new StackPanel { Width = ColumnWidth };
            foreach (var group in groups)
                Add(
                    column, BindingBoard.NameOf(group),
                    BuiltInActions.All.Where(a => a.Group == group && isOffered(a.Id)).Select(a => build(a.Id))
                );
            if (list.Children.Count == 0) Add(column, BindingBoard.Own, own);
            list.Children.Add(column);
        }

        return list;
    }

    private static void Add(StackPanel column, string name, IEnumerable<Control> rows) {
        var heading = new TextBlock {
            Text = name, FontSize = 15, FontWeight = FontWeight.SemiBold, Opacity = Theme.Quiet,
            Margin = new Thickness(8, column.Children.Count == 0 ? 0 : 16, 0, 4)
        };
        column.Children.Add(heading);
        column.Children.AddRange(rows);
    }
}
