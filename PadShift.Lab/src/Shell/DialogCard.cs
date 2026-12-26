using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media.Immutable;
using Avalonia.Media;
using PadShift.Lab.Arrangement;

namespace PadShift.Lab.Shell;

/// <summary>A screen that is open over the window, with a small X in its corner. Pressing beside it closes it too.</summary>
internal sealed class DialogCard : Panel
{
    /// <summary>Only the pointer goes to the X. On the controller, B closes from anywhere.</summary>
    public const string CloseId = "dialog:close";
    // The X lies in the empty edge around the screen, so it never covers anything.
    private const double CloseSize = 28;
    private static readonly IBrush Shade = new ImmutableSolidColorBrush(Colors.Black, 0.6);

    public DialogCard(Screen dialog, Theme theme, Action close)
    {
        var card = new Border { Width = dialog.Width, Padding = new Thickness(38, 30), CornerRadius = new CornerRadius(20), Background = theme.Panel, Child = dialog.Build() };
        AutomationProperties.SetName(card, dialog.Title);
        var x = new ActionButton(CloseId, ButtonLook.Label, theme, new IconView(Icons.CloseWindow, 14, 2), close, "Close")
        {
            Width = CloseSize, Height = CloseSize, Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
        };

        // Larger than the sheet, so the shade also covers a window of another shape.
        var shade = new Border { Background = Shade, Margin = new Thickness(-DeskLayout.Sheet.Width) };
        shade.PointerPressed += (_, _) => close();
        Children.AddRange([shade, new Panel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { card, x } }]);
    }
}
