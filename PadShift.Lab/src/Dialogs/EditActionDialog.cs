using Avalonia.Controls;
using PadShift.Core.Actions;
using PadShift.Lab.Actions;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Changes or removes one custom action.</summary>
/// <param name="slot">Where it was opened from.</param>
internal sealed class EditActionDialog(AppWindow app, ActionSlot slot, string id) : Screen(app) {
    public override string Title => App.Actions.Find(id)?.Name ?? "";

    public override string FirstFocus => App.Actions.Find(id)switch {
        { IsScript: true } => "script", { Kind: ActionKind.Sequence } => "steps",
        { Kind: ActionKind.Wheel } => "wheel", _ => "rename"
    };

    public override void Back() {
        slot.Back();
    }

    public override Control Build() {
        if (App.Actions.Find(id) is not { } action) return Column(0);
        var tools = Row(10);
        if (action.IsScript) {
            tools.Children.Add(
                Button("script", ButtonLook.Action, Texts.Of("edit_action.edit_script"), () => App.Actions.Edit(action))
            );
            tools.Children.Add(
                Button(
                    "try", ButtonLook.Action, Texts.Of("edit_action.try_it"), () => App.TryAction(action),
                    Texts.Of("edit_action.try_it_in_a_window")
                )
            );
        }

        if (action.Kind == ActionKind.Sequence) {
            tools.Children.Add(
                Button(
                    "steps", ButtonLook.Action, Texts.Of("edit_action.change_the_steps"),
                    () => App.Open(new SequenceDialog(App, slot, action))
                )
            );
        }

        if (action.Kind == ActionKind.Wheel) {
            tools.Children.Add(
                Button(
                    "wheel", ButtonLook.Action, Texts.Of("own_wheel.change_the_wheel"),
                    () => App.Open(new OwnWheelDialog(App, slot, id))
                )
            );
        }

        tools.Children.Add(
            Button(
                "rename", ButtonLook.Action, Texts.Of("common.rename"), () => App.Open(
                    new NameDialog(
                        App, Texts.Of("edit_action.name_this_action"), action.Name, UserActions.NameProblem, name => {
                            App.Actions.Rename(id, name);
                            slot.Back();
                            return null;
                        }, () => App.Open(this)
                    )
                )
            )
        );
        tools.Children.Add(
            Button("remove", ButtonLook.Action, Texts.Of("edit_action.delete"), () => Remove(action.IsScript))
        );
        return Column(16, Heading(Title, 34), Text(Describe(action), 16, Theme.Quiet), tools);
    }

    private string Describe(CustomAction action) {
        return action.Kind switch {
            ActionKind.Keys => KeyText.Show(action.Target),
            ActionKind.Open => action.Target,
            ActionKind.Sequence or ActionKind.Wheel => string.Join(", ", (action.Parts ?? []).Select(App.Actions.NameOf)),
            _ => NewActionDialog.NameOf(action.Kind)
        };
    }

    private void Remove(bool isScript) {
        var name = Title;
        App.Actions.Remove(id);
        slot.Put(null);
        App.Toast(
            isScript ? Texts.Of("edit_action.removed_its_script_file_is", name) : Texts.Of("edit_action.removed", name)
        );
    }
}
