using Avalonia;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Arrangement;

/// <summary>A page has one <see cref="Home" /> and one <see cref="Menu" />, and any widgets.</summary>
internal enum BlockKind {
    /// <summary>Can be added to every page.</summary>
    Widget,

    /// <summary>Shows the controller, see <see cref="HomeScreen" />.</summary>
    Home,

    /// <summary>Leads to the settings.</summary>
    Menu
}

/// <summary>Something that can be on the front page. A layout says which ones are, and where.</summary>
/// <param name="Id">Saved in layouts, so it must never change.</param>
/// <param name="HasFrame">False for one that lies directly on the background.</param>
/// <param name="Kind">Which part it has on a page.</param>
/// <param name="Inset">How far inside its edges the outline for arranging lies.</param>
/// <param name="IsFixed">
///     Whether it fills the page and makes room for the others by itself. It cannot be moved, and the widgets stand in
///     a
///     row below it.
/// </param>
internal sealed record Block(
    string Id,
    Func<AppWindow, Screen> Create,
    Size Size,
    bool HasFrame = true,
    BlockKind Kind = BlockKind.Widget,
    Thickness Inset = default,
    bool IsFixed = false
) {
    public const string Prefix = "padshift:block/";
    public const string Controller = Prefix + "controller";
    public const string Movement = Prefix + "movement";
    public const string Pointer = Prefix + "pointer";
    public const string Profiles = Prefix + "profiles";
    public const string Tools = Prefix + "tools";
    public const string Stage = Prefix + "stage";
    public const string Tabs = Prefix + "tabs";
    public const string Paper = Prefix + "paper";

    /// <summary>The way to the settings always stays, since arranging starts there.</summary>
    public bool CanHide => Kind != BlockKind.Menu && !IsFixed;

    /// <summary>Whether the user draws on it. Nothing makes room there, since all of it is up to the user.</summary>
    public bool IsPaper => Id == Paper;

    /// <summary>Every block there is. Adding one here offers it on every page, and changes none of them.</summary>
    public static IReadOnlyList<Block> All { get; } = [
        new(
            Controller, a => new ControllerWidget(a), ControllerWidget.Size, false, BlockKind.Home,
            ControllerWidget.Surroundings
        ),
        new(Movement, a => new MovementWidget(a), new Size(322, 186)),
        new(Pointer, a => new FeelWidget(a), new Size(518, 186)),
        new(Profiles, a => new ProfilesWidget(a), new Size(322, 186)),
        new(Tools, a => new ToolsWidget(a), new Size(330, 44), false, BlockKind.Menu),
        new(Stage, a => new StageWidget(a), DeskLayout.Sheet, false, BlockKind.Home, IsFixed: true),
        new(Tabs, a => new TabsWidget(a), TabsWidget.Size, false, BlockKind.Menu),
        new(Paper, a => new PaperWidget(a), DeskLayout.Sheet, false, BlockKind.Home, IsFixed: true)
    ];
}
