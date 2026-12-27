using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PadShift.Core.Input;

namespace PadShift.Lab.Shell;

/// <summary>
///     The edge of a button on a controller drawing, on the sheet of <see cref="ControllerArt" />. Traced from the images
///     by
///     <c>design/controllers/outline.py</c>, so the two have to be made together.
/// </summary>
/// <remarks>For the UI thread only.</remarks>
internal sealed class ButtonOutline(Rect box, Func<Geometry> make) {
    private const string FaceName = "face";
    private const string BodyName = "body";
    private static readonly Lazy<Dictionary<string, ButtonOutline>> Traced = new(Load);

    /// <summary>
    ///     Where the button counts as being when going from one to the next. Around the outline, or inside it for the
    ///     arms of a D-pad.
    /// </summary>
    public Rect Box { get; } = box;

    /// <summary>Only made when it is first drawn.</summary>
    public Geometry Shape => field ??= make();

    /// <summary>The outline of a button. An extra button has no picture and so no outline.</summary>
    public static ButtonOutline Of(PadControl control, ControllerType type) {
        return PadControls.IsTouchpadHalf(control)
            ? HalfOf(OfFace(type), control == PadControls.TouchpadLeft)
            : Traced.Value[Key(type, PadControls.IdOf(control))];
    }

    private static ButtonOutline HalfOf(ButtonOutline face, bool isLeft) {
        // A small gap, so the two outlines never lie on each other.
        const double gap = 2;
        var width = face.Box.Width / 2 - gap;
        var box = new Rect(isLeft ? face.Box.X : face.Box.Right - width, face.Box.Y, width, face.Box.Height);
        return new ButtonOutline(
            box, () => new CombinedGeometry(GeometryCombineMode.Intersect, face.Shape, new RectangleGeometry(box))
        );
    }

    /// <summary>The touchpad or middle button that PadShift's eyes are on. Some controllers have neither there.</summary>
    public static ButtonOutline OfFace(ControllerType type) {
        return Traced.Value.GetValueOrDefault(Key(type, FaceName)) ?? Rounded(ControllerArt.Of(type).Face, 16);
    }

    /// <summary>The whole controller without its shoulder buttons.</summary>
    public static ButtonOutline OfBody(ControllerType type) {
        return Traced.Value[Key(type, BodyName)];
    }

    /// <summary>The highest and the lowest point of the edge at a distance from the left.</summary>
    public double TopAt(double x) {
        return MeetFrom(x, 1);
    }

    public double BottomAt(double x) {
        return MeetFrom(x, -1);
    }

    private double MeetFrom(double x, int step) {
        var bounds = Shape.Bounds;
        var y = step > 0 ? bounds.Top : bounds.Bottom;
        while (bounds.Top <= y && y <= bounds.Bottom && !Shape.FillContains(new Point(x, y))) y += step;
        return y;
    }

    /// <summary>Where a level line that comes from one side meets the edge.</summary>
    public Point EdgeAt(double y, bool fromLeft) {
        var bounds = Shape.Bounds;
        var x = fromLeft ? bounds.Left : bounds.Right;
        while (bounds.Left <= x && x <= bounds.Right && !Shape.FillContains(new Point(x, y))) x += fromLeft ? 1 : -1;
        return new Point(x, y);
    }

    private static ButtonOutline Rounded(Rect box, double radius) {
        return new ButtonOutline(box, () => new RectangleGeometry(box, radius, radius));
    }

    private static string Key(ControllerType type, string button) {
        return $"{type.Look.Id[(type.Look.Id.LastIndexOf('/') + 1)..]} {button}";
    }

    private static Dictionary<string, ButtonOutline> Load() {
        using var file = typeof(ButtonOutline).Assembly.GetManifestResourceStream("outlines.txt") ??
                         throw new InvalidOperationException("The outlines are missing from the app.");
        using var reader = new StreamReader(file);
        var outlines = new Dictionary<string, ButtonOutline>();
        while (reader.ReadLine() is { } line) {
            var parts = line.Split(' ', 7);
            var path = parts[6];
            outlines[$"{parts[0]} {parts[1]}"] = new ButtonOutline(
                new Rect(Number(2), Number(3), Number(4), Number(5)), () => Geometry.Parse(path)
            );

            double Number(int i) {
                return double.Parse(parts[i], CultureInfo.InvariantCulture);
            }
        }

        return outlines;
    }
}
