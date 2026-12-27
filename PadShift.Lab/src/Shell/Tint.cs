using Avalonia;
using Avalonia.Media;

namespace PadShift.Lab.Shell;

/// <summary>The accent color, handed down to every control that draws itself, like the text color is.</summary>
internal static class Tint {
    public static readonly AttachedProperty<IBrush?> AccentProperty =
        AvaloniaProperty.RegisterAttached<Visual, IBrush?>("Accent", typeof(Tint), inherits: true);

    public static readonly AttachedProperty<IBrush?> OnAccentProperty =
        AvaloniaProperty.RegisterAttached<Visual, IBrush?>("OnAccent", typeof(Tint), inherits: true);

    public static void Use(Visual root, Theme theme) {
        root.SetValue(AccentProperty, theme.Accent);
        root.SetValue(OnAccentProperty, theme.OnAccent);
    }

    public static IBrush? Of(Visual visual) {
        return visual.GetValue(AccentProperty);
    }

    /// <summary>For what lies on top of the accent.</summary>
    public static IBrush? On(Visual visual) {
        return visual.GetValue(OnAccentProperty);
    }
}
