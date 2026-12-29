using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Core.Actions;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>
///     Every action at once, under plain headings in as many columns as there is room for. Nothing has to be opened to
///     find one.
/// </summary>
internal static class ActionList {
    /// <summary>Between what is set and the actions for it.</summary>
    public const double Gap = 44;

    public const double RowHeight = 27;
    private const double LeastWidth = 188, MostWidth = 240;

    // A group is always in one piece, and the order stays the same however many columns there are.
    private static readonly ActionGroup[][][] Arranged = [
        [
            [
                ActionGroup.Basics, ActionGroup.Editing, ActionGroup.Sound, ActionGroup.Windows, ActionGroup.Browser,
                ActionGroup.PadShift
            ]
        ],
        [
            [ActionGroup.Basics, ActionGroup.Editing, ActionGroup.Browser],
            [ActionGroup.Sound, ActionGroup.Windows, ActionGroup.PadShift]
        ],
        [
            [ActionGroup.Basics, ActionGroup.Browser], [ActionGroup.Sound, ActionGroup.Windows],
            [ActionGroup.Editing, ActionGroup.PadShift]
        ],
        [
            [ActionGroup.Basics, ActionGroup.Editing], [ActionGroup.Sound],
            [ActionGroup.Windows, ActionGroup.Browser], [ActionGroup.PadShift]
        ]
    ];

    /// <summary>How many columns fit beside each other. None when there is not even room for one.</summary>
    public static int ColumnsIn(double width, ViewSize view) {
        return Math.Clamp((int) (width / (LeastWidth * view.TextFactor)), 0, Arranged.Length);
    }

    /// <summary>How wide each of these columns is.</summary>
    public static double WidthOf(int columns, double width, ViewSize view) {
        return Math.Min(MostWidth * view.TextFactor, (width - 20) / columns);
    }

    /// <param name="width">What there is for all columns.</param>
    /// <param name="isOffered">Whether a built-in action can be chosen here.</param>
    /// <param name="build">Makes the row of an action.</param>
    /// <param name="own">The rows of the user's own actions.</param>
    public static StackPanel Build(
        int columns, double width, ViewSize view, Func<string, bool> isOffered, Func<string, Control> build,
        IEnumerable<Control> own
    ) {
        var list = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var groups in Arranged[columns - 1]) {
            var column = new StackPanel { Width = WidthOf(columns, width, view) };
            foreach (var group in groups)
                Add(
                    column, BindingBoard.NameOf(group),
                    BuiltInActions.All.Where(a => a.Group == group && isOffered(a.Id)).Select(a => build(a.Id))
                );
            list.Children.Add(column);
        }

        // Below the shortest of the usual ones, since there can be many.
        Add((StackPanel) list.Children[columns == 4 ? 1 : 0], BindingBoard.Own, own);
        return list;

        void Add(StackPanel column, string name, IEnumerable<Control> rows) {
            column.Children.Add(
                new SizedText(name, 16) {
                    FontWeight = FontWeight.SemiBold,
                    Margin = new Thickness(8, column.Children.Count == 0 ? 0 : 20 * view.Spacing, 0, 5)
                }
            );
            column.Children.AddRange(rows);
        }
    }
}
