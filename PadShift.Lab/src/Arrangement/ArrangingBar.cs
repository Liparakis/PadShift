using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Arrangement;

/// <summary>What can be added to a page while it is arranged, and the way out. Takes the place of the tools.</summary>
internal static class ArrangingBar {
    public const string DoneId = "done";
    public const string ShowPrefix = "show:";

    /// <summary>The corner that a block is resized with.</summary>
    public static Border BuildGrip(Piece piece, bool isThere) {
        return new Border {
            Width = 26, Height = 26, Margin = piece.Block.Inset, Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.BottomRightCorner),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Child = new IconView(Icons.Corner, 14, 3), Opacity = 0, IsVisible = isThere
        };
    }

    public static Panel Build(AppWindow app, Desk desk) {
        var row = new StackPanel
            { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        if (desk.Layout.IsBlank)
            row.Children.Add(
                Press(
                    "draw-page",
                    Texts.Of("design.draw_this_page"),
                    () => StudioDialog.Open(app, desk.PageDesign),
                    Texts.Of("design.draw_this_page")
                )
            );
        row.Children.Add(
            Press("new-design", WithPlus(Texts.Of("design.new")), () => StudioDialog.Open(app, null), Texts.Of("design.new"))
        );
        row.Children.Add(
            Press("new-button", WithPlus(Texts.Of("own_button.new")), () => app.Open(new OwnButtonDialog(app)), Texts.Of("own_button.new"))
        );
        foreach (var piece in desk.Hidden)
            row.Children.Add(
                Press(
                    ShowPrefix + piece.Id, WithPlus(piece.Screen.Title), () => desk.Show(piece),
                    Texts.Of("desk.show", piece.Screen.Title)
                )
            );
        if (desk.IsChanged)
            row.Children.Add(
                Press("reset-layout", Texts.Of("common.reset"), desk.Reset, Texts.Of("desk.reset_the_layout"))
            );
        row.Children.Add(Press(DoneId, Texts.Of("common.done"), desk.Finish, Texts.Of("common.done")));
        return new Panel {
            Width = DeskLayout.Sheet.Width - DeskLayout.Margin, Margin = new Thickness(0, 14, 0, 0), Children = { row }
        };

        static StackPanel WithPlus(string name) {
            return new StackPanel {
                Orientation = Orientation.Horizontal, Spacing = 7,
                Children = { new IconView(Icons.Add, 13, 2.6), new TextBlock { Text = name } }
            };
        }

        ActionButton Press(string id, object content, Action press, string label) {
            return new ActionButton(id, ButtonLook.Action, app.Skin, content, press, label) { FontSize = 16 };
        }
    }
}
