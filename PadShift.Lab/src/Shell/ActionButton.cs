using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace PadShift.Lab.Shell;

internal enum ButtonLook
{
    /// <summary>Only its content, with a ring while focused.</summary>
    Quiet,
    /// <summary>A row in a list. Inverted while focused.</summary>
    Item,
    /// <summary>A softly filled pill. Inverted while focused.</summary>
    Action,
    /// <summary>A place that draws itself, such as a button on the controller drawing. A strong ring while focused.</summary>
    Spot,
    /// <summary>A key or a tile. Inverted while focused.</summary>
    Part,
    /// <summary>An action wired to a button of the controller drawing. A soft pill, inverted while lit.</summary>
    Label,
}

/// <summary>Everything that can be focused and pressed in PadShift's own window.</summary>
/// <remarks>Named by <see cref="Id"/>, so focus can return to it after a page was built again.</remarks>
internal sealed class ActionButton : Button
{
    // Capitals of this font sit above the middle of their line.
    private const double FontRise = 1.5;

    private readonly ButtonLook _look;
    private readonly Theme _theme;
    private readonly Border _ring = new() { Margin = new Thickness(-5), BorderThickness = new Thickness(2), IsHitTestVisible = false };
    private readonly Border _face = new();
    private OutlineView? _outline;

    public ActionButton(string id, ButtonLook look, Theme theme, object content, Action press, string? label = null)
    {
        (Id, _look, _theme) = (id, look, theme);
        Content = content;
        Cursor = new Cursor(StandardCursorType.Hand);
        FocusAdorner = null;
        ClipToBounds = false; // The ring is drawn just outside.
        HorizontalContentAlignment = look == ButtonLook.Item ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
        Padding = look switch
        {
            ButtonLook.Item => new Thickness(14, 10),
            ButtonLook.Action => new Thickness(18, 9),
            ButtonLook.Quiet => new Thickness(10, 7),
            _ => default,
        };
        CornerRadius = look == ButtonLook.Item ? new CornerRadius(12) : new CornerRadius(100);
        if ((label ?? content as string) is { } name) AutomationProperties.SetName(this, name);
        Template = new FuncControlTemplate<ActionButton>((_, _) => BuildFace());
        Click += (_, _) => press();
        _ring.BorderThickness = new Thickness(look == ButtonLook.Spot ? 3 : 2);
        ShowState();
    }

    public string Id { get; }

    /// <summary>The shape of a button on the controller drawing. It is what can be clicked, and what the ring follows.</summary>
    public ButtonOutline? Outline { get; init; }

    /// <summary>The ID of the control that is focused instead when a pointer is over this one.</summary>
    public string? StandsFor { get; init; }

    /// <summary>Shown like a focused button.</summary>
    public bool IsLit
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            ShowState();
        }
    }

    /// <summary>What the rest of the screen is about, while something else is focused. Stands out from the filled ones.</summary>
    public bool IsOpen
    {
        get;
        init
        {
            field = value;
            ShowState();
        }
    }

    /// <summary>Gives a row or a tile the background that pills always have.</summary>
    public bool IsFilled
    {
        get;
        init
        {
            field = value;
            ShowState();
        }
    }

    /// <summary>Marks the choice that is in use. Read aloud by screen readers; the check mark shows it.</summary>
    public bool IsChosen
    {
        init
        {
            if (value) AutomationProperties.SetItemStatus(this, "Selected");
        }
    }

    public void Press() => OnClick();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsFocusedProperty) ShowState();
    }

    // A radius far above half the height leaves gaps in a thin ring, so it follows the real size.
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        var radius = Math.Min(CornerRadius.TopLeft, Math.Min(e.NewSize.Width, e.NewSize.Height) / 2);
        _ring.CornerRadius = new CornerRadius(radius + 5);
    }

    private Panel BuildFace()
    {
        var content = new ContentPresenter
        {
            Name = "PART_ContentPresenter",
            [!ContentPresenter.ContentProperty] = this[!ContentProperty],
            [!ContentPresenter.HorizontalContentAlignmentProperty] = this[!HorizontalContentAlignmentProperty],
            [!ContentPresenter.VerticalContentAlignmentProperty] = this[!VerticalContentAlignmentProperty],
            Margin = _look == ButtonLook.Action ? new Thickness(Padding.Left, Padding.Top + FontRise, Padding.Right, Padding.Bottom - FontRise) : Padding,
            // A pill can be taller than its text, and the text belongs in the middle then.
            VerticalAlignment = _look == ButtonLook.Action ? VerticalAlignment.Center : VerticalAlignment.Stretch,
        };
        if (Outline is { } outline)
        {
            var area = new Path { Data = outline.Shape, Fill = Brushes.Transparent };
            Canvas.SetLeft(area, -outline.Box.X);
            Canvas.SetTop(area, -outline.Box.Y);
            _outline = new OutlineView(outline, _theme) { IsVisible = IsFocused };
            return new Panel { Children = { new Canvas { Children = { area } }, content, _outline } };
        }

        _face.Child = content;
        _face.CornerRadius = CornerRadius;
        return new Panel { Children = { _face, _ring } };
    }

    private void ShowState()
    {
        // A theme style cannot be used here, because the colors belong to PadShift's own themes.
        if (_theme is null) return;
        var isInverted = IsLit || IsFocused && _look is not (ButtonLook.Quiet or ButtonLook.Spot);
        _face.Background = isInverted ? _theme.Ink
            : IsOpen ? _theme.Open
            : IsFilled || _look is ButtonLook.Action or ButtonLook.Label ? _theme.Raised
            : Brushes.Transparent;
        if (_outline is not null) _outline.IsVisible = IsFocused;
        _ring.BorderBrush = IsFocused && _look is (ButtonLook.Quiet or ButtonLook.Spot) ? _theme.Ink : Brushes.Transparent;
        // Dark parts stay dark in the light theme, so the ring needs an edge of its own. Half of it is under the ring.
        _ring.BoxShadow = IsFocused && _look == ButtonLook.Spot ? new BoxShadows(new BoxShadow { Spread = 3, Color = _theme.Background }) : default;
        TextElement.SetForeground(this, isInverted ? _theme.Paper : _theme.Ink);
    }
}
