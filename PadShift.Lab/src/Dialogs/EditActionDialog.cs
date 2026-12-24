using Avalonia.Controls;
using PadShift.Core.Input;
using PadShift.Lab.Actions;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Changes or removes one custom action.</summary>
/// <param name="control">The button it was opened from.</param>
/// <param name="clear">Takes the action away from where it was opened.</param>
internal sealed class EditActionDialog(AppWindow app, PadControl control, string id, Func<ControlMap, ControlMap> clear) : Shell.Screen(app)
{
    public override string Title => App.Actions.Find(id)?.Name ?? "";
    public override string FirstFocus => App.Actions.Find(id)?.IsScript == true ? "script" : "rename";

    public override Control Build()
    {
        if (App.Actions.Find(id) is not { } action) return Column(0);
        var tools = Row(10);
        if (action.IsScript)
        {
            tools.Children.Add(Button("script", ButtonLook.Action, "Edit script", () => App.Actions.Edit(action)));
            tools.Children.Add(Button("try", ButtonLook.Action, "Try it", () => App.TryAction(action), "Try it in a window that shows its output"));
        }

        tools.Children.Add(Button("rename", ButtonLook.Action, "Rename", () => App.Open(new NameDialog(App, "Name this action", action.Name, UserActions.NameProblem, name =>
        {
            App.Actions.Rename(id, name);
            return PadControls.IsExtra(control) ? "extras" : Widgets.ControllerWidget.IdOf(control);
        }))));
        tools.Children.Add(Button("remove", ButtonLook.Action, "Remove", () => Remove(action.IsScript)));
        return Column(16, Heading(Title, 28), Text(action.IsScript ? NewActionDialog.NameOf(action.Kind) : action.Kind == Core.Actions.ActionKind.Keys ? KeyText.Show(action.Target) : action.Target, 16, Theme.Quiet), tools);
    }

    private void Remove(bool isScript)
    {
        var name = Title;
        App.Actions.Remove(id);
        ActionDialog.Assign(App, control, clear);
        App.Toast(isScript ? $"Removed {name}. Its script file is kept" : $"Removed {name}");
    }
}
