using PadShift.Core.Input;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Studio;

/// <summary>What a piece of a design can open in this window.</summary>
internal static class WindowPages {
    /// <summary>The page before, or what is below a panel.</summary>
    public const string Back = "Back";

    private const string Button = "Button";
    private const string Link = "page:";

    /// <summary>The names are saved, so they must never change. The first ones are about the button of the
    /// piece.</summary>
    public static IReadOnlyList<string> Names { get; } = [
        Button, "Click", "Hold", "DoubleTap", "Combo", "Settings", "QuickMenu", "Controllers", "Profiles", "Movement",
        "Extras", Back
    ];


    public static bool IsKnown(string name) {
        return Names.Contains(name) || (SheetOf(name) is { } sheet && Element.IsId(sheet));
    }

    /// <summary>What leads to another page of the same design.</summary>
    public static string LinkTo(string sheet) {
        return Link + sheet;
    }

    /// <summary>The ID of the page that this leads to, or null when it is something else.</summary>
    public static string? SheetOf(string? name) {
        return name?.StartsWith(Link, StringComparison.Ordinal) == true ? name[Link.Length..] : null;
    }

    /// <summary>Whether it is about the button of the piece, and not about all of PadShift.</summary>
    public static bool IsAboutButton(string? name) {
        return name is Button or "Click" or "Hold" or "DoubleTap" or "Combo";
    }

    /// <param name="control">The button that the piece belongs to, if any.</param>
    public static void Open(AppWindow app, string name, PadControl? control) {
        if (name == Back || SheetOf(name) is not null) {
            var design = app.Desk.PageDesign;
            if (SheetOf(name) is { } sheet) app.Studio.Way.Go(design, sheet);
            else app.Studio.Way.Back(design);
            app.Draw(app.Desk.Home.FirstFocus);
            return;
        }

        Screen? page = name switch {
            "Settings" => new SettingsPage(app, SettingsList.LookId), "QuickMenu" => new QuickMenuDialog(app),
            "Controllers" => new ControllersDialog(app), "Profiles" => new ProfileMenu(app),
            "Movement" => new TuneDialog(app), "Extras" => new ExtrasDialog(app), _ => null
        };
        if (page is not null) app.Open(page);
        else if (control is { } own) OpenButton(app, name, own);
    }

    private static void OpenButton(AppWindow app, string name, PadControl control) {
        if (name != Button && ButtonTexts.WayOf(app, control, name) is { } way) {
            var click = PadControls.ClickOf(control);
            app.Open(
                way.Target == RoleTexts.NewCombo
                    ? new ComboDialog(app, click)
                    : new ActionDialog(app, click, way.Target)
            );
        } else app.Desk.Home.Press(control);
    }
}
