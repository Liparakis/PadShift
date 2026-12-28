using PadShift.Lab.Profiles;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Makes, renames, and deletes a profile, for every place that lists them.</summary>
internal sealed class ProfileSteps(AppWindow app) {
    /// <summary>Starts the ID of a profile's row.</summary>
    public const string Prefix = "profile:";

    // A new profile is a copy, ready to use. Naming it can wait. It follows Default until the user says otherwise.
    public void Create() {
        var name = app.Library.SuggestName();
        app.Library.Create(name, app.Library.Current with { Follows = true });
        app.Draw(Prefix + name);
    }

    public void Rename() {
        var name = app.Library.Current.Name;
        app.Open(
            new NameDialog(
                app, Texts.Of("profiles.rename_profile"), name, n => app.Library.NameProblem(n, name), next => {
                    app.Library.Rename(name, next);
                    return Prefix + next;
                }
            )
        );
    }

    // Undo brings it back, so there is no question to answer first.
    public void Delete() {
        var name = app.Library.Current.Name;
        app.Library.Delete(name);
        app.Draw(Prefix + app.Library.Current.Name);
        app.Toast(Texts.Of("profiles.deleted_undo_brings_it_back", name));
    }
}
