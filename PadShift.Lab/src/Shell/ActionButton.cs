using Avalonia;
using Avalonia.Animation;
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

internal enum ButtonLook {
    /// <summary>Only its content.</summary>
    Quiet,

    /// <summary>A row in a list.</summary>
    Item,

    /// <summary>A softly filled pill.</summary>
    Action,

    /// <summary>A place that draws itself, such as a button on the controller drawing.</summary>
    Spot,

    /// <summary>A key or a tile.</summary>
    Part,

    /// <summary>An action wired to a button of the controller drawing. A soft pill, in the accent while lit.</summary>
    Label
}

/// <summary>Everything that can be focused and pressed in PadShift's own window.</summary>
/// <remarks>
///     Named by <see cref="Id" />, so focus can return to it after a page was built again. The outline around the
///     focused
///     one is
///     <see cref="FocusLight" />; the button itself only gets a little lighter.
/// </remarks>
internal sealed class ActionButton : Button {
    // Capitals of this font sit above the middle of their line.
    private const double FontRise = 1.5;

    // How clear it is while it cannot be used, and while it is held down.
    private const double Off = 0.34, Down = 0.7;

    private static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(90);

    private readonly Border _face = new()
    {
        Transitions = [
            new BrushTransition { Property = Border.BackgroundProperty, Duration = Fade },
            new DoubleTransition { Property = OpacityProperty, Duration = Fade }
        ]
    };

    private readonly ButtonLook _look;
    private readonly Theme _theme;

    private OutlineView? _outline;

    public ActionButton(string id, ButtonLook look, Theme theme, object content, Action press, string? label = null) {
        (Id, _look, _theme) = (id, look, theme);
        Content = content;
        Cursor = new Cursor(StandardCursorType.Hand);
        FocusAdorner = null;
        ClipToBounds = false; // An outline is drawn just outside.
        HorizontalContentAlignment = look == ButtonLook.Item ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
        Padding = look switch {
            ButtonLook.Item => new Thickness(14, 10),
            ButtonLook.Action => new Thickness(18, 9),
            ButtonLook.Quiet => new Thickness(10, 7),
            _ => default
        };
        CornerRadius = new CornerRadius(look == ButtonLook.Item ? theme.Style.Row : theme.Style.Pill);
        if ((label ?? content as string) is { } name) AutomationProperties.SetName(this, name);
        Template = new FuncControlTemplate<ActionButton>((_, _) => BuildFace());
        Click += (_, _) => press();
        ShowState();
    }

    public string Id { get; }

    /// <summary>The shape of a button on the controller drawing. It is what can be clicked, and what the outline
    /// follows.</summary>
    public ButtonOutline? Outline { get; init; }

    /// <summary>Something else shows that it is focused, so it draws no outline.</summary>
    public bool HasOwnLight { get; init; }

    /// <summary>
    ///     A plain word that takes the accent when it is focused, without an outline around it. A pill is filled with
    ///     the
    ///     accent.
    /// </summary>
    public bool LightsUp {
        get;
        init {
            field = value;
            ShowState();
        }
    }

    /// <summary>How clear it is while it is not focused.</summary>
    public double RestOpacity {
        get;
        init {
            field = value;
            ShowState();
        }
    } = 1;

    /// <summary>The ID of the control that is focused instead when a pointer is over this one.</summary>
    public string? StandsFor { get; init; }

    /// <summary>Stands out as the one in use.</summary>
    public bool IsLit {
        get;
        set {
            if (field == value) return;
            field = value;
            ShowState();
        }
    }

    /// <summary>What the rest of the screen is about, while something else is focused. Stands out from the filled
    /// ones.</summary>
    public bool IsOpen {
        get;
        init {
            field = value;
            ShowState();
        }
    }

    /// <summary>Gives a row or a tile the background that pills always have.</summary>
    public bool IsFilled {
        get;
        init {
            field = value;
            ShowState();
        }
    }

    /// <summary>Marks what is on or in use. Read aloud by screen readers too.</summary>
    public bool IsChosen {
        get;
        init {
            field = value;
            ShowState();
            if (value) AutomationProperties.SetItemStatus(this, Texts.Of("action_button.selected"));
        }
    }

    /// <summary>Whether it is focused, and the pointer did not go away from it.</summary>
    private bool IsSelected => IsFocused && !GetValue(PointerFocus.IsAwayProperty);

    public void Press() {
        OnClick();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property == IsFocusedProperty || change.Property == IsPointerOverProperty ||
            change.Property == PointerFocus.IsAwayProperty ||
            change.Property == IsPressedProperty || change.Property == IsEnabledProperty) ShowState();
    }

    private Panel BuildFace() {
        var content = new ContentPresenter {
            Name = "PART_ContentPresenter",
            [!ContentPresenter.ContentProperty] = this[!ContentProperty],
            [!ContentPresenter.HorizontalContentAlignmentProperty] = this[!HorizontalContentAlignmentProperty],
            [!ContentPresenter.VerticalContentAlignmentProperty] = this[!VerticalContentAlignmentProperty],
            Margin = _look == ButtonLook.Action
                ? new Thickness(Padding.Left, Padding.Top + FontRise, Padding.Right, Padding.Bottom - FontRise)
                : Padding,
            // A pill can be taller than its text, and the text belongs in the middle then.
            VerticalAlignment = _look == ButtonLook.Action ? VerticalAlignment.Center : VerticalAlignment.Stretch
        };
        if (Outline is { } outline) {
            var area = new Path { Data = outline.Shape, Fill = Brushes.Transparent };
            Canvas.SetLeft(area, -outline.Box.X);
            Canvas.SetTop(area, -outline.Box.Y);
            _outline = new OutlineView(outline, _theme) { IsVisible = IsSelected && !HasOwnLight };
            return new Panel { Children = { new Canvas { Children = { area } }, content, _outline } };
        }

        _face.Child = content;
        _face.CornerRadius = CornerRadius;
        return new Panel { Children = { _face } };
    }

    private void ShowState() {
        // A theme style cannot be used here, because the colors belong to PadShift's own themes.
        if (_theme is null) return;
        var isUsed = IsSelected || (!Focusable && IsPointerOver);
        var isPill = LightsUp && _look == ButtonLook.Action;
        _face.Opacity = !IsEnabled ? Off : (isUsed || IsChosen ? 1 : RestOpacity) * (IsPressed ? Down : 1);
        _face.Background = IsLit
            ? _theme.Accent
            : isPill ? isUsed ? _theme.Accent : _theme.Raised
            : LightsUp ? !IsChosen ? _theme.Clear : isUsed ? _theme.Accent : _theme.Ink
            : IsOpen || IsChosen
                ? _theme.Open
                // Focus shows the pointer everywhere else, but these never get it.
                : (_look != ButtonLook.Spot && IsSelected) || (_look == ButtonLook.Quiet && !Focusable && IsPointerOver)
                    ? _theme.Hover
                    : IsFilled || _look is ButtonLook.Action or ButtonLook.Label
                        ? _theme.Raised
                        : _theme.Clear;
        if (_outline is not null) _outline.IsVisible = IsSelected && !HasOwnLight;
        TextElement.SetForeground(
            this, IsLit || (isPill && isUsed) ? _theme.OnAccent :
            !LightsUp || !(IsChosen || isUsed) ? _theme.Ink :
            !IsChosen ? _theme.Accent : isUsed ? _theme.OnAccent : _theme.Paper
        );
    }
}
