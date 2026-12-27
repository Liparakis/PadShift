using Avalonia;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Arrangement;

/// <summary>Something that can be on the front page. A layout says which ones are, and where.</summary>
/// <param name="Id">Saved in layouts, so it must never change.</param>
/// <param name="HasFrame">False for one that lies directly on the background.</param>
/// <param name="CanHide">False for one that the page cannot do without.</param>
/// <param name="Inset">How far inside its edges the outline for arranging lies.</param>
internal sealed record Block(
    string Id,
    Func<AppWindow, Screen> Create,
    Size Size,
    bool HasFrame = true,
    bool CanHide = true,
    Thickness Inset = default
) {
    public const string Prefix = "padshift:block/";
    public const string Controller = Prefix + "controller";
    public const string Movement = Prefix + "movement";
    public const string Pointer = Prefix + "pointer";
    public const string Profiles = Prefix + "profiles";
    public const string Tools = Prefix + "tools";

    /// <summary>Every block there is. Adding one here offers it on every page, and changes none of them.</summary>
    public static IReadOnlyList<Block> All { get; } = [
        new(
            Controller, a => new ControllerWidget(a), ControllerWidget.Size, false,
            Inset: ControllerWidget.Surroundings
        ),
        new(Movement, a => new MovementWidget(a), new Size(322, 186)),
        new(Pointer, a => new FeelWidget(a), new Size(518, 186)),
        new(Profiles, a => new ProfilesWidget(a), new Size(322, 186)),
        // Arranging starts here, so it always stays.
        new(Tools, a => new ToolsWidget(a), new Size(330, 44), false, false)
    ];
}
