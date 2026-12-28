using PadShift.Core.Actions;
using PadShift.Lab.Actions;
using PadShift.Lab.Sharing;

namespace PadShift.Lab.Dialogs;

/// <summary>Says what is in a shared front page.</summary>
internal static class LookTexts {
    /// <summary>What each button does outside PadShift, in full, so that nothing is agreed to unseen.</summary>
    public static IEnumerable<string> Outside(SharedLook look) {
        return look.Buttons.Select(b => (Button: b, Action: look.Find(b.Action))).Where(b => b.Action is not null)
                   .Select(b => $"{b.Button.Name ?? b.Action!.Name}: {Of(b.Action!, look)}");
    }

    public static string Summary(SharedLook look) {
        return look.Buttons.Count switch {
            0 => Texts.Of("look.page_and_skin", look.Skin.Name),
            1 => Texts.Of("look.page_skin_and_one_button", look.Skin.Name),
            var count => Texts.Of("look.page_skin_and_buttons", look.Skin.Name, count)
        };
    }

    private static string Of(CustomAction action, SharedLook look) {
        return action.Kind switch {
            ActionKind.Keys => Texts.Of("look.presses", KeyText.Show(action.Target)),
            ActionKind.Open => Texts.Of("look.opens", action.Target),
            _ => string.Join(
                ", ", ActionSequence.Parse(action.Target)!.Steps.Select(s => look.Find(s.Action) is { } step
                    ? Of(step, look)
                    : BuiltInActions.Find(s.Action)?.Name ?? s.Action
                )
            )
        };
    }
}
