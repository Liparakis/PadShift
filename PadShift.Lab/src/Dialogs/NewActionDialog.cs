using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using PadShift.Core.Actions;
using PadShift.Core.Settings;
using PadShift.Lab.Actions;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Makes a custom action: first its kind, then what it does, then its name.</summary>
/// <param name="slot">Where the new action is wanted.</param>
internal sealed class NewActionDialog(AppWindow app, ActionSlot slot) : Screen(app) {
    private readonly TextBlock _note = Text("", 16);

    public override string Title => Texts.Of("new_action.make_your_own_action");
    public override string FirstFocus => "kind:" + ActionKind.Keys;
    public override object Identity => (GetType(), slot.Title);

    private static string Script => ActionIcons.PathOf(BuiltInActions.DeveloperView);

    public static string NameOf(ActionKind kind) {
        return kind switch {
            ActionKind.Keys => Texts.Of("new_action.shortcut"),
            ActionKind.Open => Texts.Of("new_action.opens_something"),
            ActionKind.Sequence => Texts.Of("new_action.several_in_a_row"),
            ActionKind.Wheel => Texts.Of("own_wheel.wheel"),
            ActionKind.Cmd => Texts.Of("new_action.cmd_script"),
            ActionKind.Bash => Texts.Of("new_action.bash_script"),
            _ => Texts.Of("new_action.c_script")
        };
    }

    public override Control Build() {
        (_note.Parent as Panel)?.Children.Remove(_note);
        var kinds = Column(
            6,
            Kind(
                ActionKind.Keys, ActionIcons.PathOf(BuiltInActions.Keyboard), Texts.Of("new_action.press_a_shortcut"),
                Texts.Of("new_action.such_as_ctrl_s"), () => App.Open(new KeysDialog(App, slot, Finish))
            ),
            Kind(
                ActionKind.Open, Icons.Window, Texts.Of("new_action.open_an_app_or_file"),
                Texts.Of("new_action.you_choose_it_next"), () => Try(PickFile)
            ),
            Row(
                ActionKind.Open + "link", Icons.Share, Texts.Of("new_action.open_a_website_or_folder"),
                Texts.Of("new_action.copy_its_address_first"), () => Try(PasteLink)
            ),
            Kind(
                ActionKind.Cmd, Script, Texts.Of("new_action.run_a_cmd_script"),
                Texts.Of("new_action.you_write_it_in_notepad"),
                () => AskName(ActionKind.Cmd, "", Texts.Of("new_action.my_script"))
            ),
            Kind(
                ActionKind.Bash, Script, Texts.Of("new_action.run_a_bash_script"),
                Texts.Of("new_action.needs_git_for_windows"),
                () => AskName(ActionKind.Bash, "", Texts.Of("new_action.my_script"))
            ),
            Kind(
                ActionKind.CSharp, Script, Texts.Of("new_action.run_a_c_script"),
                Texts.Of("new_action.needs_the_net_10_sdk"),
                () => AskName(ActionKind.CSharp, "", Texts.Of("new_action.my_script"))
            )
        );
        if (slot.MostLevel >= CustomAction.WheelLevel) {
            kinds.Children.Insert(
                1,
                Kind(
                    ActionKind.Wheel, ActionIcons.PathOf(BuiltInActions.QuickMenu), Texts.Of("own_wheel.open_a_wheel"),
                    Texts.Of("own_wheel.up_to_eight_actions"),
                    () => AskName(ActionKind.Wheel, QuickMenuLayout.Empty.ToString(), Texts.Of("own_wheel.my_wheel"))
                )
            );
        }

        if (slot.MostLevel > 0) {
            kinds.Children.Insert(
                1,
                Kind(
                    ActionKind.Sequence, "M5 6H19M5 12H19M5 18H13", Texts.Of("new_action.do_several_things_in_a"),
                    Texts.Of("new_action.such_as_copy_last_window"), () => App.Open(new SequenceDialog(App, slot))
                )
            );
        }

        return Column(14, BindingBoard.Header(slot, Title), kinds, _note);
    }

    private ActionButton Kind(ActionKind kind, string icon, string name, string detail, Action press) {
        return Row(kind.ToString(), icon, name, detail, press);
    }

    private ActionButton Row(string id, string icon, string name, string detail, Action press) {
        return Choice(
            "kind:" + id, Row(12, new IconView(icon, 22), Text(name, 18), Text(detail, 15, Theme.Quiet)), false, press,
            $"{name}. {detail}"
        );
    }

    private void Finish(string keys) {
        AskName(ActionKind.Keys, keys, KeyText.Show(keys));
    }

    private void AskName(ActionKind kind, string target, string suggestion) {
        App.Open(
            new NameDialog(
                App, Texts.Of("common.name_your_action"), UserActions.Shorten(suggestion), UserActions.NameProblem,
                name => {
                    if (App.Actions.Add(name, kind, target) is not { } action) return "";
                    if (action.IsScript) App.Actions.Edit(action);
                    slot.Put(action.Id);
                    if (kind == ActionKind.Wheel) App.Open(new OwnWheelDialog(App, slot, action.Id));
                    return null;
                }, () => App.Open(new NewActionDialog(App, slot)), Texts.Of("new_action.for", slot.Title)
            )
        );
    }

    private async Task PickFile() {
        if (await App.StorageProvider.OpenFilePickerAsync(
                new FilePickerOpenOptions { Title = Texts.Of("new_action.choose_what_to_open") }
            ) is not [var file, ..]) return;
        using (file) {
            if (file.TryGetLocalPath() is { } path)
                AskName(ActionKind.Open, path, Path.GetFileNameWithoutExtension(path));
        }
    }

    private async Task PasteLink() {
        var copied = (App.Clipboard is { } clipboard ? await clipboard.TryGetTextAsync() : null)?.Trim().Trim('"') ??
                     "";
        if (copied.Length is 0 or > 2000 || copied.Any(char.IsControl))
            _note.Text = Texts.Of("new_action.copy_a_link_or_a");
        else if (Path.IsPathFullyQualified(copied)) {
            if (File.Exists(copied) || Directory.Exists(copied))
                AskName(ActionKind.Open, copied, Path.GetFileNameWithoutExtension(copied.TrimEnd('\\', '/')));
            else _note.Text = Texts.Of("new_action.that_file_or_folder_does");
        } else if (Uri.TryCreate(copied, UriKind.Absolute, out var link))
            AskName(ActionKind.Open, link.AbsoluteUri, link.Host.Length > 0 ? link.Host : link.Scheme);
        else _note.Text = Texts.Of("new_action.what_you_copied_is_not");
    }

    private async void Try(Func<Task> action) {
        try {
            await action();
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException
                                        or ExternalException or TimeoutException) {
            _note.Text = e.Message;
        }
    }
}
