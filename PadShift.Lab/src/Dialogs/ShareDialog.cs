using System.Runtime.InteropServices;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Dialogs;

/// <summary>Gives the current profile to someone else, or takes one in, as a code or a file.</summary>
/// <param name="isGetting">Whether to take one in.</param>
/// <remarks>What comes in is hostile until <see cref="ShareCode"/> or <see cref="ConfigurationFormat"/> has read it.</remarks>
internal sealed class ShareDialog(AppWindow app, bool isGetting) : Shell.Screen(app)
{
    private static readonly FilePickerFileType FileType = new("PadShift profile") { Patterns = ["*.json"] };
    private readonly TextBlock _note = Text("", 18);

    public override string Title => isGetting ? "Get buttons from a friend" : $"Send {App.Library.Current.Name} to a friend";
    public override string FirstFocus => isGetting ? "paste" : "copy";

    public override void Back() => App.CloseDialog();

    public override Control Build()
    {
        (_note.Parent as Panel)?.Children.Remove(_note);
        AutomationProperties.SetLiveSetting(_note, AutomationLiveSetting.Polite);
        if (_note.Text is null or "") _note.Text = isGetting ? "Copy the code your friend sent, then press Paste code" : "Copy the code, then paste it in a chat";
        return Column(20, Heading(Title, 28), _note, isGetting
            ? Row(12, Button("paste", ButtonLook.Action, "Paste code", () => Try(Paste)), Button("open", ButtonLook.Action, "Open a file", () => Try(Open)))
            : Row(12, Button("copy", ButtonLook.Action, "Copy code", () => Try(Copy)), Button("save", ButtonLook.Action, "Save a file", () => Try(Save))));
    }

    private async Task Copy()
    {
        if (App.Clipboard is not { } clipboard) return;
        await clipboard.SetTextAsync(ShareCode.Write(App.Library.Current));
        _note.Text = "Copied. Now paste it in a chat";
    }

    private async Task Paste()
    {
        if (App.Clipboard is { } clipboard) Add(ShareCode.Read(await clipboard.TryGetTextAsync() ?? ""));
    }

    private async Task Save()
    {
        var profile = App.Library.Current;
        using var file = await App.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Title, SuggestedFileName = profile.Name, DefaultExtension = "json", FileTypeChoices = [FileType],
        });
        if (file is null) return;
        await using (var stream = await file.OpenWriteAsync())
        await using (var writer = new StreamWriter(stream))
        {
            await writer.WriteAsync(ConfigurationFormat.Write(profile with { Follows = false }));
        }

        _note.Text = $"Saved {file.Name}";
    }

    private async Task Open()
    {
        var files = await App.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Add a profile", FileTypeFilter = [FileType] });
        if (files is not [var file, ..]) return;
        using (file)
        {
            await using var stream = await file.OpenReadAsync();
            var content = new byte[LabFolder.LargestFile + 1];
            var length = await stream.ReadAtLeastAsync(content, content.Length, throwOnEndOfStream: false);
            if (length > LabFolder.LargestFile) throw new ConfigurationFormatException("The file is too large.");
            using var reader = new StreamReader(new MemoryStream(content, 0, length));
            Add(ConfigurationFormat.Read(await reader.ReadToEndAsync()));
        }
    }

    private void Add(LabConfiguration incoming) => App.Open(new PreviewDialog(App, incoming, () => Approve(incoming)));

    private void Approve(LabConfiguration incoming)
    {
        if (ApproveDialog.Known(App, incoming).Any() && !App.Library.Profiles.Any(p => p.Settings.Controls.Equals(incoming.Settings.Controls) && p.Settings.Menu.Equals(incoming.Settings.Menu))) App.Open(new ApproveDialog(App, incoming, Import));
        else Import(incoming);
    }

    private void Import(LabConfiguration incoming)
    {
        var (name, isNew) = App.Library.Import(incoming);
        App.CloseDialog("profile:" + name);

        // The one setting that decides whether PadShift acts inside a game, so it is never taken over unseen.
        var warning = App.Library.Current.Settings.SilentInFullscreen == 0 ? ". It stays on in full-screen apps" : "";
        var missing = ApproveDialog.AllOf(App, App.Library.Current).Count(a => App.Actions.IsMissing(a.Action));
        if (missing > 0) warning += $". {missing} of its actions {(missing == 1 ? "is" : "are")} not on this computer";
        App.Toast((isNew ? $"Added {name}" : $"You already have this as {name}") + warning);
    }

    private async void Try(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception e) when (e is ConfigurationFormatException or IOException or UnauthorizedAccessException or ExternalException or TimeoutException)
        {
            _note.Text = e.Message;
        }
    }
}
