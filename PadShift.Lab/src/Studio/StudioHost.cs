using PadShift.Core.Actions;
using PadShift.Lab.Actions;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Studio;

/// <summary>Everything that designs need: their files, and what they show.</summary>
/// <remarks>UI thread only.</remarks>
internal sealed class StudioHost(
    LabFolder folder, List<string> problems, UserActions actions, Func<CustomAction, string> read
) {
    public DesignShelf Shelf { get; } = new(folder.Root, problems);
    public DesignPictures Pictures { get; } = new();
    public SheetWay Way { get; } = new();

    /// <summary>The editor that was left to try what is drawn, so that it can be opened again as it was.</summary>
    public Dialogs.StudioDialog? Trying { get; set; }

    public MotionMemory Motions { get; } = new();
    public DesignSounds Sounds { get; } = new(folder, problems);

    /// <summary>The piece whose motion is shown once when it is drawn next in the editor.</summary>
    public string? Tried { get; set; }

    public PieceClipboard Clipboard { get; } = new();
    public DesignFonts Fonts { get; } = new();
    public ScriptOutput Scripts { get; } = new(actions.Find, read);
}
