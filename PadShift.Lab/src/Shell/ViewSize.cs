using Avalonia;

namespace PadShift.Lab.Shell;

/// <summary>How much room there is between things.</summary>
internal enum Density {
    Tight,
    Normal,
    Wide
}

/// <summary>
///     How large the user wants everything in PadShift's window. It belongs to the user, so no page or theme can change
///     it.
/// </summary>
/// <param name="Interface">In percent of what fits the window.</param>
/// <param name="Text">Only the text and the symbols beside it, in percent and on top of that.</param>
internal sealed record ViewSize(int Interface, int Text, Density Density) {
    public const int Smallest = 75, Largest = 250, SmallestText = 80, LargestText = 200;

    // Below this a window gets less on it instead of smaller letters.
    private const double SmallestFit = 0.85;

    // What every page can still be used on.
    private static readonly Size Least = new(560, 330);

    /// <summary>What a page is made for. At 100 percent a window of this shape shows exactly this much.</summary>
    public static readonly Size Sheet = new(1280, 720);

    public static ViewSize Default { get; } = new(100, 100, Density.Normal);

    /// <summary>Starting points. The names are texts, see <c>size.*</c>.</summary>
    public static IReadOnlyList<ViewSize> Presets { get; } =
        [new(85, 100, Density.Tight), Default, new(130, 115, Density.Wide)];

    public double TextFactor => Text / 100.0;

    /// <summary>For the wheel, the keyboard and the notices on the desktop. Each is enlarged as a whole.</summary>
    public double OnDesktop => Interface * TextFactor / 100;

    /// <summary>For the height of rows and the space between things.</summary>
    public double Spacing => Density switch { Density.Tight => 0.88, Density.Wide => 1.16, _ => 1 };

    /// <summary>The height of a row that holds text.</summary>
    public double Row(double height) {
        return Math.Round(height * Math.Max(1, TextFactor) * Spacing);
    }

    public bool IsValid() {
        return Interface is >= Smallest and <= Largest && Text is >= SmallestText and <= LargestText &&
               Enum.IsDefined(Density);
    }

    /// <summary>How large one step of a page is in a window with this much room.</summary>
    /// <remarks>The room is in the units of Windows, so its own scaling is in there already.</remarks>
    public double ScaleIn(Size room) {
        var most = Math.Max(0.4, Math.Min(room.Width / Least.Width, room.Height / Least.Height));
        return Math.Min(most, Math.Max(SmallestFit, FitIn(room)) * Interface / 100);
    }

    /// <summary>How much larger than a step a page is that cannot adapt. It is enlarged as a whole, and
    /// scrolls.</summary>
    public double FixedScaleIn(Size room) {
        return FitIn(room) * Interface / 100 * TextFactor / ScaleIn(room);
    }

    private static double FitIn(Size room) {
        return Math.Min(room.Width / Sheet.Width, room.Height / Sheet.Height);
    }
}
