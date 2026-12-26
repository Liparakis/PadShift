using System.Globalization;
using PadShift.Lab.Storage;
using PadShift.Platform.Windows.Updates;

namespace PadShift.Lab.Updates;

/// <summary>Which versions the user wants, kept between starts, and what the app says about it. UI thread only.</summary>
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

    public UpdateState State => _updates.State;
    public string About => Describe(State);

    public void Use(UpdateChannel channel)
    {
        _updates.Channel = channel;
        try
        {
            _folder.SaveUpdates(channel);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _problems.Add($"The choice of updates was not saved: {e.Message}");
        }
    }

    public void CheckNow() => _updates.CheckNow();
    public void Install() => _updates.Install();

    internal static string Describe(UpdateState state) => state switch
    {
        { CanUpdate: false } => "Only works in a PadShift that was set up with the installer",
        { Channel: UpdateChannel.Off } => "PadShift stays as it is and never looks for updates",
        { Progress: { } percent } => $"Downloading, {percent} %",
        { IsChecking: true } => "Looking for a new version",
        { Ready: { } version } => $"{version} is ready. It is put in place when you close PadShift",
        { HasFailed: true } => "GitHub could not be reached. PadShift tries again soon",
        { LastCheck: { } time } => $"You have the newest version. Checked at {time.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture)}",
        { Channel: UpdateChannel.Beta } => "New things first, but they can still have mistakes",
        _ => "Finished versions, downloaded from GitHub by themselves",
    };
}
