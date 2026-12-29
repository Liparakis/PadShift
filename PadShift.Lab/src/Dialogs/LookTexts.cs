using PadShift.Core.Actions;
using PadShift.Lab.Actions;
using PadShift.Lab.Sharing;

namespace PadShift.Lab.Dialogs;

/// <summary>Says what is in a shared front page.</summary>
internal static class LookTexts {
    /// <summary>What each button does outside PadShift, in full, so that nothing is agreed to unseen.</summary>
    public static IEnumerable<string> Outside(SharedLook look) {
        var pieces = look.Designs.SelectMany(d => d.Design.Elements).Where(e => e.Action is not null)
                         .Select(e => (Name: (string?) null, Action: look.Find(e.Action!)));
        return look.Buttons.Select(b =>
            (b.Name, Action: look.Find(b.Action))).Concat(pieces).Where(b => b.Action is not null)
                   .Select(b => $"{b.Name ?? b.Action!.Name}: {Of(b.Action!, look)}").Distinct();
    }

    public static string Summary(SharedLook look) {
        return look.ButtonCount switch {
            0 => Texts.Of("look.page_and_skin", look.Skin.Name),
            1 => Texts.Of("look.page_skin_and_one_button", look.Skin.Name),
            var count => Texts.Of("look.page_skin_and_buttons", look.Skin.Name, count)
        };
    }

    /// <summary>Who made it, and which edition it is.</summary>
    public static string Credit(SharedLook look) {
        var credit = look.Author is { } author
            ? Texts.Of("look.by_and_version", author, look.Edition)
            : Texts.Of("look.version", look.Edition);
        return look.Maker is { } maker ? Texts.Of("look.first_made_by", credit, maker) : credit;
    }

    private static string Of(CustomAction action, SharedLook look) {
        return action.Kind switch {
            ActionKind.Keys => Texts.Of("look.presses", KeyText.Show(action.Target)),
            ActionKind.Open => Texts.Of("look.opens", action.Target),
            _ => string.Join(
                ", ", (action.Parts ?? []).Select(p => look.Find(p) is { } part
                    ? Of(part, look)
                    : BuiltInActions.Find(p)?.Name ?? p
                )
            )
        };
    }
}
