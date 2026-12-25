using Avalonia.Controls;
using PadShift.Core.Input;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>Chooses the button that is pressed together with another one.</summary>
internal sealed class TogetherDialog(AppWindow app, PadControl control) : Shell.Screen(app)
{
    private const string Prefix = "with:";

    private ControlMap Map => App.Library.Current.Settings.Controls;
    private IEnumerable<PadControl> Others => ControllerArt.Spots.Select(ControllerWidget.ClickOf).Concat(App.Library.Shown.Extras).Where(c => c != control && Map.Allows(c, GestureKind.Together) && (IsComfortable(control, c) || ActionWith(c) is not null));

    public override string Title => $"{ButtonNames.Of(control, App.Library.Shown)} together with";
    public override string FirstFocus => Prefix + Others.OrderBy(c => ActionWith(c) is null).First();

    public override void Back() => App.Open(new ActionDialog(App, control));

    public override Control Build() => Column(16, Column(3, Heading(Title, 26), Text("Choose the second button, then what the two do", 16, Theme.Quiet)), new ScrollViewer { MaxHeight = 420, Content = Column(2, [.. Others.Select(BuildOther)]) });

    private string? ActionWith(PadControl other) => Map.ActionOf(PadGesture.Together(control, other));

    // One thumb can press two buttons of the same group, but not two groups at once.
    private static bool IsComfortable(PadControl a, PadControl b) => GroupOf(a) is not { } first || GroupOf(b) is not { } second || first.IsLeft != second.IsLeft || first == second;

    private static (bool IsLeft, int Group)? GroupOf(PadControl control) => control switch
    {
        PadControl.A or PadControl.B or PadControl.X or PadControl.Y => (false, 0),
        PadControl.Menu => (false, 1),
        PadControl.RightStickClick => (false, 2),
        >= PadControl.DPadUp and <= PadControl.DPadRight => (true, 0),
        PadControl.View => (true, 1),
        PadControl.LeftStickClick => (true, 2),
        _ => null,
    };

    private ActionButton BuildOther(PadControl other)
    {
        var (name, action) = (ButtonNames.Of(other, App.Library.Shown), ActionWith(other));
        var does = action is null ? "" : App.Actions.NameOf(action);
        return Choice(Prefix + other, Row(14, new Border { Width = 34, Child = new GlyphView(other, App.Library.Shown.Symbols, 24) }, Text(name, 18), Text(does, 15, Theme.Quiet)), action is not null,
            () => App.Open(new ActionDialog(App, control, PadGesture.Together(control, other).Id, isChoosing: true)), does.Length > 0 ? $"{name}: {does}" : name);
    }
}
