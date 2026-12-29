using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>How large the wheels are and where on the display they open, with a small picture of it.</summary>
/// <param name="back">Opens the screen it came from.</param>
internal sealed class WheelPlaceDialog(AppWindow app, Action back) : Screen(app) {
    private const double PictureWidth = 256, PictureHeight = 144;

    private static readonly double[] Sizes = [0.7, 0.85, 1];

    // In the order of the screen, which is not the order of the enum.
    private static readonly WheelPlace[] Places =
        [WheelPlace.Left, WheelPlace.Middle, WheelPlace.Right, WheelPlace.Pointer];

    private readonly Dictionary<string, SegmentView> _segments = [];

    private LabSettings Settings => App.Library.Current.Settings;

    private IReadOnlyList<Setting> All => [
        new(
            "size", Texts.Of("wheel_place.size"),
            [Texts.Of("wheel_place.small"), Texts.Of("common.medium"), Texts.Of("wheel_place.large")],
            Enumerable.Range(0, Sizes.Length).MinBy(i => Math.Abs(Sizes[i] - Settings.WheelSize)),
            i => Change(s => s with { WheelSize = Sizes[i] })
        ),
        new(
            "place", Texts.Of("wheel_place.opens"),
            [
                Texts.Of("wheel_place.left"), Texts.Of("wheel_place.middle"), Texts.Of("wheel_place.right"),
                Texts.Of("wheel_place.at_the_pointer")
            ], Math.Max(0, Array.IndexOf(Places, (WheelPlace) (int) Settings.WheelPlace)),
            i => Change(s => s with { WheelPlace = (double) Places[i] })
        )
    ];

    public override string Title => Texts.Of("wheel_place.size_and_place");
    public override string FirstFocus => "size";

    public override void Back() {
        back();
    }

    public override bool Handle(AppCommand command, string focus) {
        if (command is not (AppCommand.Left or AppCommand.Right)) return false;
        if (All.FirstOrDefault(s => s.Id == focus) is not { } setting) return true;
        var next = setting.Used + (command == AppCommand.Right ? 1 : -1);
        if (next >= 0 && next < setting.Choices.Length) setting.Use(next);
        return true;
    }

    public override Control Build() {
        return Column(
            18,
            Column(3, Heading(Title, 34), Text(Texts.Of("wheel_place.for_the_quick_menu_and"), 16, Theme.Quiet)),
            BuildPicture(),
            Column(0, [.. All.Select(BuildSetting)])
        );
    }

    private Border BuildSetting(Setting setting) {
        if (!_segments.TryGetValue(setting.Id, out var view))
            _segments[setting.Id] = view = new SegmentView(setting.Choices, setting.Used, setting.Use);
        (view.Parent as Panel)?.Children.Remove(view);
        view.Show(setting.Used, Theme, App.PrefersStillness);
        return SettingRow(
            setting.Id, setting.Name, view, () => setting.Use((setting.Used + 1) % setting.Choices.Length),
            $"{setting.Name}: {setting.Choices[setting.Used]}"
        );
    }

    // The same placement as on the real display, only smaller.
    private Border BuildPicture() {
        var pointer = new Point(PictureWidth * 0.36, PictureHeight * 0.6);
        var (middle, scale) = QuickMenuLayer.PlaceOn(
            new Rect(0, 0, PictureWidth, PictureHeight), PictureHeight / 1080 * App.Room.View.OnDesktop,
            Settings, pointer
        );
        var radius = QuickMenuLayer.Radius * scale;
        var wheel = new Ellipse
            { Width = 2 * radius, Height = 2 * radius, Stroke = Theme.Accent, StrokeThickness = radius * 0.5 };
        Canvas.SetLeft(wheel, middle.X - radius);
        Canvas.SetTop(wheel, middle.Y - radius);
        var arrow = new IconView(Icons.Cursor, 18);
        Canvas.SetLeft(arrow, pointer.X - 3);
        Canvas.SetTop(arrow, pointer.Y - 3);
        return new Border {
            Width = PictureWidth, Height = PictureHeight, Background = Theme.Raised,
            CornerRadius = Theme.Round(12), ClipToBounds = true,
            Child = new Canvas { Children = { wheel, arrow } }
        };
    }

    private void Change(Func<LabSettings, LabSettings> change) {
        App.Library.Change(
            Title, p => p with { Settings = change(p.Settings) }
        );
    }

    /// <param name="Used">The choice in use, or the nearest one.</param>
    private sealed record Setting(string Id, string Name, string[] Choices, int Used, Action<int> Use);
}
