using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PadShift.Lab.Arrangement;

namespace PadShift.Lab.Shell;

/// <summary>A screen that is open over the window, with a small X in its corner. Pressing beside it closes it too.</summary>
internal sealed class DialogCard : Panel {
    /// <summary>Only the pointer goes to the X. On the controller, B closes from anywhere.</summary>
    public const string CloseId = "dialog:close";

    // The X lies in the empty edge around the screen, so it never covers anything.
    private const double CloseSize = 28;
    private const double Growth = 0.07;
    private static readonly TimeSpan Entering = TimeSpan.FromMilliseconds(48), Leaving = TimeSpan.FromMilliseconds(28);
    private readonly Border _shade;
    private readonly Panel _sheet;
    private readonly ScaleTransform _size = new();
    private bool _keepsShade;

    /// <param name="origin">What it grows from.</param>
    public DialogCard(Screen dialog, Theme theme, Action close, Point origin) {
        IsPage = dialog.IsPage;
        if (IsPage) {
            // Nothing is behind a page, and its tabs lead away from it.
            (_shade, _sheet) = (new Border(), new Panel { Children = { dialog.Build() } });
            Children.Add(_sheet);
            return;
        }

        var card = new Border {
            Width = dialog.Width, Padding = new Thickness(38, 30), CornerRadius = new CornerRadius(theme.Style.Dialog),
            Background = theme.Panel, Child = dialog.Build(),
            BorderBrush = theme.Line, BorderThickness = new Thickness(1),
            BoxShadow = new BoxShadows(new BoxShadow { Blur = 40, OffsetY = 12, Color = Color.FromArgb(120, 0, 0, 0) })
        };
        AutomationProperties.SetName(card, dialog.Title);
        var x = new ActionButton(
            CloseId, ButtonLook.Label, theme, new IconView(Icons.CloseWindow, 14, 2), close, Texts.Of("common.close")
        ) {
            Width = CloseSize, Height = CloseSize, Margin = new Thickness(12),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top
        };

        // Larger than the sheet, so the shade also covers a window of another shape.
        _shade = new Border {
            Background = new ImmutableSolidColorBrush(Colors.Black, theme.IsGlass ? 0.32 : 0.6),
            Margin = new Thickness(-DeskLayout.Sheet.Width)
        };
        _shade.PointerPressed += (_, _) => close();
        var middle = new Panel {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Children = { card, x }
        };
        _sheet = new Panel {
            Children = { middle }, RenderTransform = _size,
            RenderTransformOrigin = new RelativePoint(origin, RelativeUnit.Absolute)
        };
        Children.AddRange([_shade, _sheet]);
    }

    /// <summary>Whether it fills the window.</summary>
    public bool IsPage { get; }

    /// <summary>How far it is open, from 0 to 1.</summary>
    public double Shown { get; private set; } = 1;

    /// <param name="keepsShade">True when another screen was open, so the window behind is dark already.</param>
    public void Enter(double from, bool keepsShade, bool isStill) {
        _keepsShade = keepsShade;
        if (!isStill) Move(from, 1, Entering, () => { });
    }

    /// <summary>Shrinks away. It can no longer be used meanwhile.</summary>
    public void Leave(Action left, bool isStill) {
        (IsHitTestVisible, _keepsShade) = (false, false);
        if (isStill) left();
        else Move(Shown, 0, Leaving, left);
    }

    private void Move(double from, double to, TimeSpan pace, Action arrived) {
        Glide? glide = null;
        glide = new Glide(
            this, from, () => {
                Apply(glide!.Value);
                if (glide.Value == to) arrived();
            }, pace
        );
        Apply(from);
        glide.To(to, false);
    }

    private void Apply(double shown) {
        Shown = shown;
        _sheet.Opacity = shown;
        _shade.Opacity = _keepsShade ? 1 : shown;
        _size.ScaleX = _size.ScaleY = 1 - Growth * (1 - shown);
    }
}
