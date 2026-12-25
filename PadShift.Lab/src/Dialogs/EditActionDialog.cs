using Avalonia.Controls;
using PadShift.Core.Actions;
using PadShift.Lab.Actions;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Changes or removes one custom action.</summary>
/// <param name="slot">Where it was opened from.</param>
internal sealed class EditActionDialog(AppWindow app, ActionSlot slot, string id) : Shell.Screen(app)
{
    public override string Title => App.Actions.Find(id)?.Name ?? "";
    public override string FirstFocus => App.Actions.Find(id)switch { { IsScript: true } => "script", { Kind: ActionKind.Sequence } => "steps", _ => "rename" };

    public override void Back() => slot.Back();

    public override Control Build()
    {
        if (App.Actions.Find(id) is not { } action) return Column(0);
        var tools = Row(10);
        if (action.IsScript)
        {
            tools.Children.Add(Button("script", ButtonLook.Action, "Edit script", () => App.Actions.Edit(action)));
            tools.Children.Add(Button("try", ButtonLook.Action, "Try it", () => App.TryAction(action), "Try it in a window that shows its output"));
        }

        if (action.Kind == ActionKind.Sequence) tools.Children.Add(Button("steps", ButtonLook.Action, "Change the steps", () => App.Open(new SequenceDialog(App, slot, action))));
        tools.Children.Add(Button("rename", ButtonLook.Action, "Rename", () => App.Open(new NameDialog(App, "Name this action", action.Name, UserActions.NameProblem, name =>
        {
            App.Actions.Rename(id, name);
            slot.Back();
            return null;
        }, () => App.Open(this)))));
        tools.Children.Add(Button("remove", ButtonLook.Action, "Delete", () => Remove(action.IsScript)));
        return Column(16, Heading(Title, 28), Text(Describe(action), 16, Theme.Quiet), tools);
    }

    private string Describe(CustomAction action) => action.Kind switch
    {
        ActionKind.Keys => KeyText.Show(action.Target),
        ActionKind.Open => action.Target,
        ActionKind.Sequence => string.Join(", ", ActionSequence.Parse(action.Target)?.Steps.Select(s => App.Actions.NameOf(s.Action)) ?? []),
        _ => NewActionDialog.NameOf(action.Kind),
    };

    private void Remove(bool isScript)
    {
        var name = Title;
        App.Actions.Remove(id);
        slot.Put(null);
        App.Toast(isScript ? $"Removed {name}. Its script file is kept" : $"Removed {name}");
    }
}
