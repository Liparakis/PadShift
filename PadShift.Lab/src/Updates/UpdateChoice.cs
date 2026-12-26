using PadShift.Lab.Storage;
using PadShift.Platform.Windows.Updates;

namespace PadShift.Lab.Updates;

/// <summary>Which versions the user wants, kept between starts, and what Settings says about it. UI thread only.</summary>
internal sealed class UpdateChoice
{
    private readonly AppUpdates _updates;
    private readonly LabFolder _folder;
    private readonly List<string> _problems;

    public UpdateChoice(AppUpdates updates, LabFolder folder, List<string> problems)
    {
        (_updates, _folder, _problems) = (updates, folder, problems);
        _updates.Channel = folder.LoadUpdates(problems);
    }

    /// <summary>The version that waits for PadShift to close, or null.</summary>
    public string? Ready => _updates.Ready;

    public UpdateChannel Channel
    {
        get => _updates.Channel;
        set
        {
            _updates.Channel = value;
            try
            {
                _folder.SaveUpdates(value);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _problems.Add($"The choice of updates was not saved: {e.Message}");
            }
        }
    }

    public string About => Describe(Channel, _updates.CanUpdate, _updates.Version, Ready, _updates.HasFailed);

    public void Restart() => _updates.Restart();

    internal static string Describe(UpdateChannel channel, bool canUpdate, string? version, string? ready, bool hasFailed)
    {
        if (!canUpdate) return "Only works in a PadShift that was set up with the installer";
        var state = channel switch
        {
            UpdateChannel.Off => "PadShift stays as it is and never looks for updates",
            _ when ready is not null => $"{ready} is ready. It is put in place when you close PadShift",
            _ when hasFailed => "GitHub could not be reached. PadShift tries again soon",
            UpdateChannel.Beta => "New things first, but they can still have mistakes",
            _ => "Finished versions, downloaded from GitHub by themselves",
        };
        return $"{state}\nYou have {version}";
    }
}
