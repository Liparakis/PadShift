using Avalonia;
using Avalonia.Controls;
using PadShift.Core.Actions;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Chooses the action for one <see cref="ActionSlot"/>. The same list for buttons and for the quick menu.</summary>
internal sealed class ActionPickerDialog(AppWindow app, ActionSlot slot) : Shell.Screen(app)
{
    private const string Usual = "usual";

    private bool IsUsual => slot.Current is null && !slot.Same.Any(s => s.IsChosen);

    public override string Title => slot.Title;
    public override string FirstFocus => slot.Current is { } id ? "action:" + id : slot.Same.FirstOrDefault(s => s.IsChosen).Id ?? Usual;

    public override void Back() => slot.Back();

    public override Control Build()
    {
        var list = Column(2, Choice(Usual, Line(null, slot.Usual, slot.Usual == ActionDialog.Nothing ? "" : "Usual"), IsUsual, () => slot.Put(null), slot.Usual));
        list.Children.Add(Section("Your actions"));
        list.Children.Add(Choice("new", Line(Icons.Add, "Make your own", "Shortcut, app, website, or script"), false, () => App.Open(new NewActionDialog(App, slot)), "Make your own action"));
        if (slot.Current is { } missing && App.Actions.IsMissing(missing)) list.Children.Add(Row(missing, "Not on this computer"));
        foreach (var action in App.Actions.All) list.Children.Add(Row(action.Id, NewActionDialog.NameOf(action.Kind)));
        foreach (var group in BuiltInActions.All.Where(a => a.Id != slot.Hidden).GroupBy(a => a.Group).OrderBy(g => g.Key))
        {
            list.Children.Add(Section(NameOf(group.Key)));
            foreach (var action in group) list.Children.Add(Row(action.Id, ""));
        }

        if (slot.Same.Count > 0) list.Children.Add(Section("Same as another button"));
        foreach (var (id, name, does, isChosen, use) in slot.Same) list.Children.Add(Choice(id, Line(null, name, does), isChosen, use, $"Same as {name}: {does}"));

        var page = Column(14, Header(slot));
        if (App.Actions.Find(slot.Current) is { } own) page.Children.Add(Row(0, Button("edit", ButtonLook.Action, $"Edit “{own.Name}”", () => App.Open(new EditActionDialog(App, slot, own.Id)))));
        page.Children.Add(new ScrollViewer { MaxHeight = 390, Content = list });
        return page;
    }

    /// <summary>What is being set and what it does now. The same on every step.</summary>
    public static Control Header(ActionSlot slot, string? step = null)
    {
        var texts = Column(3, Heading(step ?? slot.Title, 26), Text(step is null ? $"Now: {slot.Now}" : $"For: {slot.Title}", 16, Theme.Quiet));
        if (step is null && slot.Note is { } note) texts.Children.Add(Text(note, 15, Theme.Quiet));
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 18 };
        row.Children.Add(slot.Mark());
        Grid.SetColumn(texts, 1);
        row.Children.Add(texts);
        return row;
    }

    private static string NameOf(ActionGroup group) => group switch
    {
        ActionGroup.Sound => "Sound and media",
        ActionGroup.Windows => "Windows and desktop",
        ActionGroup.Editing => "Text and editing",
        ActionGroup.Browser => "Browser and pages",
        _ => "PadShift",
    };

    private static TextBlock Section(string name)
    {
        var text = Text(name, 14.5, Theme.Quiet);
        text.Margin = new Thickness(14, 16, 0, 4);
        return text;
    }

    private ActionButton Row(string id, string kind)
    {
        var name = App.Actions.NameOf(id);
        return Choice("action:" + id, Line(ActionIcons.PathOf(id), name, kind), slot.Current == id, () => slot.Put(id), kind.Length > 0 ? $"{name}, {kind}" : name);
    }

    private static StackPanel Line(string? icon, string name, string detail) =>
        Row(12, icon is null ? new Border { Width = 22 } : new IconView(icon, 22), Text(name, 18), Text(detail, 15, Theme.Quiet));
}
