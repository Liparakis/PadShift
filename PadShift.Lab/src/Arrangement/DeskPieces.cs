using Avalonia;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Arrangement;

/// <summary>What lies on the desk, and where until the user arranges it.</summary>
internal static class DeskPieces {
    /// <summary>From the back to the front.</summary>
    public static Piece[] Of(AppWindow app, ControllerWidget controller) {
        return [
            new Piece(
                "controller", controller, ControllerWidget.Size, new Place(140, 22), false,
                Inset: ControllerWidget.Surroundings
            ),
            new Piece("movement", new MovementWidget(app), new Size(322, 186), new Place(40, 506)),
            new Piece("pointer", new FeelWidget(app), new Size(518, 186), new Place(381, 506)),
            new Piece("profiles", new ProfilesWidget(app), new Size(322, 186), new Place(918, 506)),
            // Arranging starts here, so it always stays.
            new Piece(
                "tools", new ToolsWidget(app), new Size(330, 44), new Place(930, 14), false,
                false
            )
        ];
    }
}
