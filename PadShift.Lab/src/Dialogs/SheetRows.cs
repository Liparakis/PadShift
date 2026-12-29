using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PadShift.Lab.Actions;
using PadShift.Lab.Shell;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Dialogs;

/// <summary>The pages of a design in the editor, and what can be set about the one that is open.</summary>
internal sealed class SheetRows(StudioDialog studio, PieceRows rows) {
    private bool _mayDelete;

    /// <summary>The names of the pages to go to, and what adds one.</summary>
    public StackPanel BuildBar() {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var sheet in studio.Design.Sheets)
            bar.Children.Add(
                Tool("sheet:" + sheet.Id, sheet.Name, () => studio.Show(sheet.Id), sheet.Id == studio.Sheet)
            );
        if (studio.Design.Sheets.Count >= Sheet.Most) return bar;
        bar.Children.Add(Tool("add-page", "+ " + Texts.Of("design.page"), () => Add(false), false));
        bar.Children.Add(Tool("add-panel", "+ " + Texts.Of("design.panel"), () => Add(true), false));
        return bar;
    }

    private ActionButton Tool(string id, string name, Action press, bool isOpen) {
        return new ActionButton(
            id, ButtonLook.Quiet, studio.Window.Skin,
            new SizedText(name, 16) { FontWeight = isOpen ? FontWeight.SemiBold : FontWeight.Normal }, press, name
        ) { LightsUp = true, RestOpacity = isOpen ? 1 : 0.6 };
    }

    public void Forget() {
        _mayDelete = false;
    }

    public IEnumerable<RowScreen.Line> Build() {
        var design = studio.Design;
        if (design.IsPage)
            yield return studio.PickRow(
                "adapts", Texts.Of("design.in_other_windows"),
                [Texts.Of("design.enlarge_it"), Texts.Of("design.adapt_it")], design.Adapts ? 1 : 0,
                i => studio.Change(studio.Design with { Adapts = i == 1 })
            );
        if (design.Sheets.FirstOrDefault(s => s.Id == studio.Sheet) is not { } sheet) yield break;
        yield return studio.WordRow(
            "sheet-name", Texts.Of("design.name"), sheet.Name, () => rows.Ask(
                Texts.Of("design.name"), sheet.Name, UserActions.NameProblem,
                name => studio.Change(Sheets.Rename(studio.Design, sheet.Id, name)), "sheet-name"
            )
        );
        if (!sheet.IsPanel && design.PageOf(null) != sheet.Id)
            yield return studio.WordRow(
                "sheet-first", Texts.Of("design.open_this_first"), "",
                () => studio.Change(Sheets.MakeFirst(studio.Design, sheet.Id))
            );
        if (design.Sheets.Count < Sheet.Most)
            yield return studio.WordRow(
                "sheet-double", Texts.Of("design.double"), "", () => Use(Sheets.Double(studio.Design, sheet.Id))
            );
        if (Sheets.CanRemove(design, sheet.Id))
            yield return studio.WordRow("sheet-delete", Texts.Of("page_menu.delete"), "", () => Delete(sheet.Id));
    }

    /// <summary>The colors that pieces can share, so that all of them change at once.</summary>
    public IEnumerable<RowScreen.Line> BuildColors() {
        for (var i = 0; i < Paint.Own.Count; i++) {
            var at = i;
            // The second row is the hue of the first, which needs no name.
            foreach (
                var row in rows.BuildColor(
                    $"own-{i + 1}", Texts.Of("design.color_number", i + 1), studio.Design.Colors[i], Use, canShare: false
                )
            )
                yield return row.Id.EndsWith("-hue") ? row with { Name = "" } : row;

            void Use(string? color) {
                var colors = studio.Design.Colors.ToArray();
                colors[at] = color ?? Paint.Accent;
                studio.Change(studio.Design with { Colors = colors });
            }
        }
    }

    private void Add(bool isPanel) {
        Use(Sheets.Add(studio.Design, isPanel));
    }

    private void Use((Studio.Design Design, string Added) made) {
        studio.Change(made.Design);
        studio.Show(made.Added);
    }

    private void Delete(string id) {
        if (!_mayDelete && studio.Design.Elements.Any(e => e.Sheet == id)) {
            _mayDelete = true;
            studio.Window.Toast(Texts.Of("design.press_again_to_delete_page"));
            return;
        }

        _mayDelete = false;
        studio.Change(Sheets.Remove(studio.Design, id));
        studio.Show(null);
    }
}
