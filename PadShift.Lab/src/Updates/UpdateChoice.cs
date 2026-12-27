using System.Globalization;
using PadShift.Lab.Storage;
using PadShift.Platform.Windows.Updates;

namespace PadShift.Lab.Updates;

/// <summary>Which versions the user wants, kept between starts, and what the app says about it. UI thread only.</summary>
internal sealed class UpdateChoice {
    private readonly LabFolder _folder;
    private readonly List<string> _problems;
    private readonly AppUpdates _updates;

    public UpdateChoice(AppUpdates updates, LabFolder folder, List<string> problems) {
        (_updates, _folder, _problems) = (updates, folder, problems);
        _updates.Channel = folder.LoadUpdates(problems);
    }

    public UpdateState State => _updates.State;
    public string About => Describe(State);

    public void Use(UpdateChannel channel) {
        _updates.Channel = channel;
        try {
            _folder.SaveUpdates(channel);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            _problems.Add(Texts.Of("update_choice.the_choice_of_updates_was", e.Message));
        }
    }

    public void CheckNow() {
        _updates.CheckNow();
    }

    public void Install() {
        _updates.Install();
    }

    internal static string Describe(UpdateState state) {
        return state switch {
            { CanUpdate: false } => Texts.Of("update_choice.only_works_in_a_padshift"),
            { Channel: UpdateChannel.Off } => Texts.Of("update_choice.padshift_stays_as_it_is"),
            { Progress: { } percent } => Texts.Of("update_choice.downloading", percent),
            { IsChecking: true } => Texts.Of("update_choice.looking_for_a_new_version"),
            { Ready: { } version } => Texts.Of("update_choice.is_ready_it_is_put", version),
            { HasFailed: true } => Texts.Of("update_choice.github_could_not_be_reached"),
            { LastCheck: { } time } => Texts.Of(
                "update_choice.newest", time.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture)
            ),
            { Channel: UpdateChannel.Beta } => Texts.Of("update_choice.new_things_first_but_they"),
            _ => Texts.Of("update_choice.finished_versions_downloaded_from_github")
        };
    }
}
