using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using PadShift.Core.Settings;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;

namespace PadShift.Lab.Dialogs;

/// <summary>Gives the current profile to someone else, or takes one in, as a code or a file.</summary>
/// <remarks>What comes in is hostile until <see cref="ShareCode"/> or <see cref="ConfigurationFormat"/> has read it.</remarks>
internal sealed class ShareDialog(AppWindow app) : Shell.Screen(app)
{
    private static readonly FilePickerFileType FileType = new("PadShift profile") { Patterns = ["*.json"] };
    private readonly TextBlock _note = Text("", 16);

    public override string Title => $"Share {App.Library.Current.Name}";
    public override string FirstFocus => "copy";

    public override Control Build()
    {
        (_note.Parent as Panel)?.Children.Remove(_note);
        AutomationProperties.SetLiveSetting(_note, AutomationLiveSetting.Polite);
        return Column(16,
            Heading(Title, 28),
            BuildCode(),
            Row(12, Button("copy", ButtonLook.Action, "Copy code", () => Try(Copy)), Button("save", ButtonLook.Action, "Save file", () => Try(Save))),
            Text("Add a profile", 20),
            Row(12, Button("paste", ButtonLook.Action, "Paste code", () => Try(Paste)), Button("open", ButtonLook.Action, "Open file", () => Try(Open))),
            _note);
    }

    private Border BuildCode()
    {
        string code;
        try
        {
            code = ShareCode.Write(App.Library.Current);
        }
        catch (ConfigurationFormatException e)
        {
            code = e.Message;
        }

        var text = Text(code, 15);
        (text.MaxLines, text.TextTrimming) = (3, TextTrimming.CharacterEllipsis);
        return new Border { Background = Theme.Line, CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10), Child = text };
    }

    private async Task Copy()
    {
        if (App.Clipboard is not { } clipboard) return;
        await clipboard.SetTextAsync(ShareCode.Write(App.Library.Current));
        _note.Text = "Copied";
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
        if (ApproveDialog.Known(App, incoming).Any() && !App.Library.Profiles.Any(p => p.Settings.Controls.Equals(incoming.Settings.Controls) && p.Settings.Menu.Equals(incoming.Settings.Menu) && p.Settings.SecondMenu.Equals(incoming.Settings.SecondMenu))) App.Open(new ApproveDialog(App, incoming, Import));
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
