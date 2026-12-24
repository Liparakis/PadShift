using Avalonia.Controls;
using PadShift.Core.Input;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Chooses the button that is pressed together with another one.</summary>
internal sealed class TogetherDialog(AppWindow app, PadControl control) : Shell.Screen(app)
{
    private const string Prefix = "with:";

    private ControlMap Map => App.Library.Current.Settings.Controls;
    private IEnumerable<PadControl> Others => ControllerArt.Spots.Concat(App.Library.Shown.Extras).Where(c => c != control && Map.HasGestures(c));

    public override string Title => $"{ButtonNames.Of(control, App.Library.Shown)} together with";
    public override string FirstFocus => Prefix + Others.OrderBy(c => ActionWith(c) is null).First();

    public override Control Build() => Column(16, Heading(Title, 28), new ScrollViewer { MaxHeight = 420, Content = Column(2, [.. Others.Select(BuildOther)]) });

    private string? ActionWith(PadControl other) => Map.ActionOf(PadGesture.Together(control, other));

    private ActionButton BuildOther(PadControl other)
    {
        var (name, action) = (ButtonNames.Of(other, App.Library.Shown), ActionWith(other));
        var does = action is null ? "" : App.Actions.NameOf(action);
        return Choice(Prefix + other, Row(12, Text(name, 18), Text(does, 15, Theme.Quiet)), action is not null,
            () => App.Open(new ActionDialog(App, control, PadGesture.Together(control, other))), does.Length > 0 ? $"{name}: {does}" : name);
    }
}
