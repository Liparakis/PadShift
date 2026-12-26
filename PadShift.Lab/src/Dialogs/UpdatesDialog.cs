using Avalonia;
using Avalonia.Controls;
using PadShift.Core.Session;
using PadShift.Lab.Shell;
using PadShift.Lab.Updates;
using PadShift.Platform.Windows.Updates;

namespace PadShift.Lab.Dialogs;

/// <summary>Which new versions PadShift gets, and getting one right now.</summary>
internal sealed class UpdatesDialog(AppWindow app, UpdateChoice updates) : Shell.Screen(app)
{
    private const string ChannelId = "channel";
    private const string CheckId = "check";
    private static readonly string[] Channels = ["Off", "Release", "Beta"];
    private SegmentView? _channels;

    public override string Title => "Updates";
    public override string FirstFocus => HasActions ? CheckId : ChannelId;

    private bool HasActions => updates.State is { CanUpdate: true, Channel: not UpdateChannel.Off };

    public override void Back() => App.Open(new SettingsDialog(App, SettingsDialog.UpdatesId));

    public override bool Handle(AppCommand command, string focus)
    {
        if (command is not (AppCommand.Left or AppCommand.Right)) return false;
        // One list, so left and right never leave a row.
        if (focus != ChannelId) return true;
        var next = (int)updates.State.Channel + (command == AppCommand.Right ? 1 : -1);
        if (next >= 0 && next < Channels.Length) Use(next);
        return true;
    }

    public override Control Build()
    {
        var state = updates.State;
        var used = (int)state.Channel;
        _channels ??= new SegmentView(Channels, used, Use);
        (_channels.Parent as Panel)?.Children.Remove(_channels);
        _channels.Show(used, Theme, App.PrefersStillness);

        var column = Column(16,
            Column(3, Heading(Title, 28), Text(state.Version is { } version ? $"You have {version}" : "This PadShift was not installed", 16, Theme.Quiet)),
            SettingRow(ChannelId, "Get new versions", _channels, () => Use((used + 1) % Channels.Length), $"Get new versions: {Channels[used]}"),
            new Border { MinHeight = 48, Padding = new Thickness(16, 0), Child = Text(updates.About, 18) });
        if (HasActions)
        {
            column.Children.Add(Column(0, BuildAction(CheckId, "Check now", Icons.Again, updates.CheckNow), BuildAction("install", "Install and restart", Icons.Download, updates.Install)));
        }

        return column;
    }

    private Border BuildAction(string id, string name, string icon, Action press) =>
        SettingRow(id, name, new IconView(icon, 20) { Margin = new Thickness(0, 0, 4, 0) }, press, name);

    private void Use(int channel)
    {
        updates.Use((UpdateChannel)channel);
        App.Draw();
    }
}
