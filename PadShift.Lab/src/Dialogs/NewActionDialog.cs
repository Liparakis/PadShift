using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using PadShift.Core.Actions;
using PadShift.Lab.Actions;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Makes a custom action: first its kind, then what it does, then its name.</summary>
/// <param name="use">Gets the ID of the new action, puts it where it was wanted, and goes back there.</param>
internal sealed class NewActionDialog(AppWindow app, Action<string> use) : Shell.Screen(app)
{
    private readonly TextBlock _note = Text("", 16);

    public override string Title => "New action";
    public override string FirstFocus => "kind:" + ActionKind.Keys;

    public static string NameOf(ActionKind kind) => kind switch
    {
        ActionKind.Keys => "Keys",
        ActionKind.Open => "Opens something",
        ActionKind.Cmd => "Cmd script",
        ActionKind.Bash => "Bash script",
        _ => "C# script",
    };

    public override Control Build()
    {
        (_note.Parent as Panel)?.Children.Remove(_note);
        return Column(14, Heading(Title, 28), Column(2,
            Kind(ActionKind.Keys, "Press keys", "A shortcut, or a media key", () => App.Open(new KeysDialog(App, Finish))),
            Kind(ActionKind.Open, "Open an app or file", "", () => Try(PickFile)),
            Row(ActionKind.Open + "link", "Open a copied link or path", "", () => Try(PasteLink)),
            Kind(ActionKind.Cmd, "Cmd script", "", () => AskName(ActionKind.Cmd, "", "My script")),
            Kind(ActionKind.Bash, "Bash script", "Needs Git for Windows", () => AskName(ActionKind.Bash, "", "My script")),
            Kind(ActionKind.CSharp, "C# script", "Needs the .NET 10 SDK", () => AskName(ActionKind.CSharp, "", "My script"))), _note);
    }

    private ActionButton Kind(ActionKind kind, string name, string detail, Action press) => Row(kind.ToString(), name, detail, press);

    private ActionButton Row(string id, string name, string detail, Action press) =>
        Choice("kind:" + id, Row(12, Text(name, 18), Text(detail, 15, Theme.Quiet)), false, press, detail.Length > 0 ? $"{name}. {detail}" : name);

    private void Finish(string keys) => AskName(ActionKind.Keys, keys, KeyText.Show(keys));

    private void AskName(ActionKind kind, string target, string suggestion) =>
        App.Open(new NameDialog(App, "Name this action", UserActions.Shorten(suggestion), UserActions.NameProblem, name =>
        {
            if (App.Actions.Add(name, kind, target) is not { } action) return "";
            if (action.IsScript) App.Actions.Edit(action);
            use(action.Id);
            return null;
        }));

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
