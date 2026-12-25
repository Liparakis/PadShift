using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using PadShift.Core.Actions;
using PadShift.Lab.Actions;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Makes a custom action: first its kind, then what it does, then its name.</summary>
/// <param name="slot">Where the new action is wanted.</param>
internal sealed class NewActionDialog(AppWindow app, ActionSlot slot) : Shell.Screen(app)
{
    private readonly TextBlock _note = Text("", 16);

    public override string Title => "Make your own action";
    public override string FirstFocus => "kind:" + ActionKind.Keys;

    public override void Back() => slot.Back();

    public static string NameOf(ActionKind kind) => kind switch
    {
        ActionKind.Keys => "Shortcut",
        ActionKind.Open => "Opens something",
        ActionKind.Sequence => "Several in a row",
        ActionKind.Cmd => "Cmd script",
        ActionKind.Bash => "Bash script",
        _ => "C# script",
    };

    public override Control Build()
    {
        (_note.Parent as Panel)?.Children.Remove(_note);
        var kinds = Column(6,
            Kind(ActionKind.Keys, ActionIcons.PathOf(BuiltInActions.Keyboard), "Press a shortcut", "Such as Ctrl + S", () => App.Open(new KeysDialog(App, slot, Finish))),
            Kind(ActionKind.Open, Icons.Window, "Open an app or file", "You choose it next", () => Try(PickFile)),
            Row(ActionKind.Open + "link", Icons.Share, "Open a website or folder", "Copy its address first", () => Try(PasteLink)),
            Kind(ActionKind.Cmd, Script, "Run a Cmd script", "You write it in Notepad", () => AskName(ActionKind.Cmd, "", "My script")),
            Kind(ActionKind.Bash, Script, "Run a Bash script", "Needs Git for Windows", () => AskName(ActionKind.Bash, "", "My script")),
            Kind(ActionKind.CSharp, Script, "Run a C# script", "Needs the .NET 10 SDK", () => AskName(ActionKind.CSharp, "", "My script")));
        if (!slot.IsStep) kinds.Children.Insert(1, Kind(ActionKind.Sequence, "M5 6H19M5 12H19M5 18H13", "Do several things in a row", "Such as copy, last window, paste", () => App.Open(new SequenceDialog(App, slot))));
        return Column(14, BindingBoard.Header(slot, Title), kinds, _note);
    }

    private static string Script => ActionIcons.PathOf(BuiltInActions.DeveloperView);

    private ActionButton Kind(ActionKind kind, string icon, string name, string detail, Action press) => Row(kind.ToString(), icon, name, detail, press);

    private ActionButton Row(string id, string icon, string name, string detail, Action press) =>
        Choice("kind:" + id, Row(12, new IconView(icon, 22), Text(name, 18), Text(detail, 15, Theme.Quiet)), false, press, $"{name}. {detail}");

    private void Finish(string keys) => AskName(ActionKind.Keys, keys, KeyText.Show(keys));

    private void AskName(ActionKind kind, string target, string suggestion) =>
        App.Open(new NameDialog(App, "Name your action", UserActions.Shorten(suggestion), UserActions.NameProblem, name =>
        {
            if (App.Actions.Add(name, kind, target) is not { } action) return "";
            if (action.IsScript) App.Actions.Edit(action);
            slot.Put(action.Id);
            return null;
        }, () => App.Open(new NewActionDialog(App, slot)), $"For: {slot.Title}"));

    private async Task PickFile()
    {
        if (await App.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Choose what to open" }) is not [var file, ..]) return;
        using (file)
        {
            if (file.TryGetLocalPath() is { } path) AskName(ActionKind.Open, path, Path.GetFileNameWithoutExtension(path));
        }
    }

    private async Task PasteLink()
    {
        var copied = (App.Clipboard is { } clipboard ? await clipboard.TryGetTextAsync() : null)?.Trim().Trim('"') ?? "";
        if (copied.Length is 0 or > 2000 || copied.Any(char.IsControl)) _note.Text = "Copy a link or a path first.";
        else if (Path.IsPathFullyQualified(copied))
        {
            if (File.Exists(copied) || Directory.Exists(copied)) AskName(ActionKind.Open, copied, Path.GetFileNameWithoutExtension(copied.TrimEnd('\\', '/')));
            else _note.Text = "That file or folder does not exist.";
        }
        else if (Uri.TryCreate(copied, UriKind.Absolute, out var link)) AskName(ActionKind.Open, link.AbsoluteUri, link.Host.Length > 0 ? link.Host : link.Scheme);
        else _note.Text = "What you copied is not a link or a full path.";
    }

    private async void Try(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException or TimeoutException)
        {
            _note.Text = e.Message;
        }
    }
}
