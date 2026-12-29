using PadShift.Core.Actions;
using PadShift.Lab.Actions;

namespace PadShift.Lab.Studio;

/// <summary>Everything that designs need: their files, and what they show.</summary>
/// <remarks>UI thread only.</remarks>
internal sealed class StudioHost(
    string root, List<string> problems, UserActions actions, Func<CustomAction, string> read
) {
    public DesignShelf Shelf { get; } = new(root, problems);
    public DesignPictures Pictures { get; } = new();
    public SheetWay Way { get; } = new();

    /// <summary>The editor that was left to try what is drawn, so that it can be opened again as it was.</summary>
    public Dialogs.StudioDialog? Trying { get; set; }

    public PieceClipboard Clipboard { get; } = new();
    public DesignFonts Fonts { get; } = new();
    public ScriptOutput Scripts { get; } = new(actions.Find, read);
}
