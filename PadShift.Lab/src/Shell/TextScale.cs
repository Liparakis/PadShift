using Avalonia;
using Avalonia.Controls;

namespace PadShift.Lab.Shell;

/// <summary>How large the user wants text, handed down to everything that shows some.</summary>
internal static class TextScale {
    public static readonly AttachedProperty<double> FactorProperty =
        AvaloniaProperty.RegisterAttached<Visual, double>("Factor", typeof(TextScale), 1, true);

    public static void Use(Visual root, double factor) {
        root.SetValue(FactorProperty, factor);
    }

    public static double Of(Visual visual) {
        return visual.GetValue(FactorProperty);
    }
}

/// <summary>A text that follows the text size of the user.</summary>
internal sealed class SizedText : TextBlock {
    public SizedText(string text, double size) {
        (Text, Points) = (text, size);
    }

    /// <summary>Its size at 100 percent.</summary>
    private double Points {
        get;
        init {
            field = value;
            FontSize = value;
        }
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property == TextScale.FactorProperty) FontSize = Points * TextScale.Of(this);
    }
}
