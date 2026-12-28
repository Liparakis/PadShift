using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Studio;

/// <summary>What a text in a design can say about a button of the controller.</summary>
internal static class ButtonTexts {
    /// <summary>Where the symbol of the button is drawn, since a letter cannot be one.</summary>
    public const char Symbol = '\uFFFC';

    /// <param name="name">One of <see cref="LiveText.OfButton" />.</param>
    /// <param name="isChosen">Whether it is about the selected button, where also nothing is worth saying.</param>
    /// <returns>Empty when there is nothing to say.</returns>
    public static string Of(AppWindow app, string name, PadControl? control, bool isChosen) {
        if (control is not { } button) return "";
        var isStick = button is PadControl.LeftStick or PadControl.RightStick;
        return name switch {
            "symbol" => Symbol.ToString(),
            "button" => ButtonNames.Of(button, app.Library.Shown),
            "does" when isChosen => app.Desk.Home.TextOf(button),
            "does" => !isStick && app.Library.Current.Settings.Controls.ActionOf(button) == BuiltInActions.Nothing
                ? ""
                : app.Desk.Home.Job(button, true),
            // Only a stick can be clicked besides what it does.
            "click" when !isStick => "",
            _ when app.Desk.Home.IsCarrying => "",
            _ =>
                WayOf(app, button, name) is { } way
                    ? way.What is { } what ? $"{way.When}  {what}" : $"+ {way.When}"
                    : ""
        };
    }

    /// <param name="name">Its name in a text or in <see cref="WindowPages" />, which only differ in how they are
    /// written.</param>
    /// <returns>Null when the button cannot be pressed that way.</returns>
    public static RoleTexts.Way? WayOf(AppWindow app, PadControl control, string name) {
        var button = PadControls.ClickOf(control);
        if (!ControlMap.CanRun(button)) return null;
        var ways = RoleTexts.Ways(button, app.Library.Current, app.Library.Shown, app.Actions.NameOf);
        var at = name.ToLowerInvariant() switch {
            "click" => 0, "combo" => ways.Count - 1,
            "hold" => IndexOf(GestureKind.Hold), _ => IndexOf(GestureKind.DoubleTap)
        };
        if (at < 0) return null;
        return ways[at].What == app.Actions.NameOf(BuiltInActions.Nothing) ? ways[at] with { What = null } : ways[at];

        // One that is fixed leads to the page of the plain press instead, and comes right after it.
        int IndexOf(GestureKind kind) {
            for (var i = 1; i < ways.Count - 1; i++)
                if (ways[i].Target == "when:" + kind || (kind == GestureKind.Hold && ways[i].Target == "when:Press"))
                    return i;
            return -1;
        }
    }
}
