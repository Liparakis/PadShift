using PadShift.Core.Settings;
using PadShift.Lab.Overlay;
using PadShift.Lab.Studio;

namespace PadShift.Lab.Dialogs;

/// <summary>What can be set about what a piece of a design does and shows, and how it looks while something is
/// so.</summary>
internal sealed class LiveRows(StudioDialog studio, PieceRows rows) {
    public IEnumerable<RowScreen.Line> Build(Element piece) {
        if (piece.Kind == ElementKind.Slider) {
            var name = ParameterCatalog.Find(piece.Setting ?? "")?.Label;
            yield return studio.WordRow(
                "setting", Texts.Of("design.setting"), name ?? Texts.Of("design.choose"), ChooseSetting
            );
            yield break;
        }

        if (piece.Kind == ElementKind.Controller && studio.Design.IsPage)
            yield return studio.PickRow(
                "used", Texts.Of("design.its_buttons"),
                [Texts.Of("design.only_shown"), Texts.Of("design.can_be_selected")], piece.IsUsed ? 1 : 0,
                i => studio.Set(p => p with { IsUsed = i == 1 })
            );
        yield return studio.WordRow(
            "action", Texts.Of("design.does"),
            piece.Action is { } id ? studio.Window.Actions.NameOf(id) : Texts.Of("binding_board.nothing"),
            () => studio.Window.Open(
                new PieceActionDialog(
                    studio.Window, piece, chosen => studio.Set(p => p with { Action = chosen }),
                    () => studio.Return("action")
                )
            ),
            way => {
                if (way == 0) studio.Set(p => p with { Action = null });
            }
        );
        if (piece.Action is null)
            yield return rows.Cycle(
                "opens", Texts.Of("design.opens"), Places(), piece.Opens, NameOfPage,
                v => studio.Set(p => p with { Opens = v })
            );
        if (piece.Kind == ElementKind.Text)
            yield return studio.WordRow(
                "insert", Texts.Of("design.put_in"), Texts.Of("design.time_battery_and_more"), InsertValue
            );
        if (piece.Kind == ElementKind.Bar)
            yield return rows.Cycle(
                "value", Texts.Of("design.shows"), [.. LiveValue.Names], piece.Value ?? LiveValue.Names[0], NameOfValue,
                v => studio.Set(p => p with { Value = v })
            );
        yield return rows.Cycle(
            "button", Texts.Of("design.belongs_to"),
            [null, LiveValue.Chosen, .. LiveValue.Buttons.Select(LiveValue.NameOf)], piece.Button,
            name => name == LiveValue.Chosen ? Texts.Of("design.the_selected_button")
                : LiveValue.ButtonOf(name) is { } button ? ButtonNames.Of(button, studio.Window.Library.Shown)
                : Texts.Of("binding_board.nothing"),
            v => studio.Set(p => p with { Button = v })
        );
        yield return rows.Cycle(
            "follows", Texts.Of("design.moves_with"), [null, "LeftStick", "RightStick"], piece.Follows,
            name => name is null ? Texts.Of("binding_board.nothing")
                : Texts.Of(name == "LeftStick" ? "design.left_stick" : "design.right_stick"),
            v => studio.Set(p => p with { Follows = v, Reach = p.Reach == 0 ? 20 : p.Reach })
        );
        if (piece.Follows is not null)
            yield return rows.Slide(
                "reach", Texts.Of("design.how_far"), -200, 200, 5, 20, piece.Reach, (p, v) => p with { Reach = v }
            );
    }

    // How it looks while something is so, such as the magnet being on.
    public List<RowScreen.Line> BuildOn(Element piece) {
        var row = StateRow(
            "while", Texts.Of("design.while"), Texts.Of("design.never"), piece.While, v =>
                studio.Set(p => p with { While = v })
        );
        return piece.While is null
            ? [row]
            : [
                row, .. rows.BuildChange(piece.On ?? Change.None, c => studio.Set(p => p with { On = c })).Where(l =>
                    l.Id != "pace"
                )
            ];
    }

    /// <summary>A row for something that has to be so.</summary>
    /// <param name="without">What none is called.</param>
    public RowScreen.Line StateRow(string id, string name, string without, string? state, Action<string?> use) {
        return rows.Cycle(
            id, name, [null, .. LiveValue.States, .. LiveValue.States.Select(s => LiveValue.Not + s)], state,
            s => NameOfState(s, without), use
        );
    }

    public static string NameOfState(string? state, string without) {
        return state switch {
            "Magnet" => Texts.Of("design.the_magnet_is_on"), "Slowdown" => Texts.Of("design.slowing_is_on"),
            "Jumps" => Texts.Of("design.jumping_is_on"), "Connected" => Texts.Of("design.it_is_connected"),
            "Narrow" => Texts.Of("design.the_window_is_narrow"),
            "Short" => Texts.Of("design.the_window_is_low"),
            "Carrying" => Texts.Of("design.an_action_is_moved"),
            "!Carrying" => Texts.Of("design.no_action_is_moved"),
            "Paused" => Texts.Of("design.padshift_is_paused"), "!Magnet" => Texts.Of("design.the_magnet_is_off"),
            "!Slowdown" => Texts.Of("design.slowing_is_off"), "!Jumps" => Texts.Of("design.jumping_is_off"),
            "!Connected" => Texts.Of("design.it_is_not_connected"),
            "!Paused" => Texts.Of("design.padshift_is_not_paused"), _ => without
        };
    }

    private void ChooseSetting() {
        var all = ParameterCatalog.All.Where(p => !p.IsSwitch).ToList();
        studio.Window.Open(
            new ChoiceDialog(
                studio.Window, Texts.Of("design.setting"), [.. all.Select(p => $"{p.Group}: {p.Label}")],
                all.FindIndex(p => p.Id == studio.Piece?.Setting), i => {
                    studio.Set(p => p with { Setting = all[i].Id });
                    studio.Return("setting");
                }, () => studio.Return("setting")
            )
        );
    }

    // The other pages of the design first, since those are what most people want.
    private string?[] Places() {
        var sheets = studio.Design.Sheets;
        return [
            null, .. sheets.Where(s => s.Id != studio.Sheet).Select(s => WindowPages.LinkTo(s.Id)),
            .. WindowPages.Names.OrderBy(n => n != WindowPages.Back).Where(
                n => sheets.Count > 0 || n != WindowPages.Back
            )
        ];
    }

    private string NameOfPage(string? name) {
        if (WindowPages.SheetOf(name) is { } id) return studio.Design.Sheets.First(s => s.Id == id).Name;
        return name switch {
            null => Texts.Of("binding_board.nothing"), WindowPages.Back => Texts.Of("design.the_page_before"),
            "Button" => Texts.Of("design.its_button"),
            "Click" => Texts.Of("live.click"), "Hold" => Texts.Of("live.hold"), "DoubleTap" => Texts.Of("live.double"),
            "Combo" => Texts.Of("live.combo"), "Settings" => Texts.Of("common.settings"),
            "QuickMenu" => Texts.Of("common.quick_menu"), "Controllers" => Texts.Of("design.controllers"),
            "Profiles" => Texts.Of("profiles.profiles"), "Movement" => Texts.Of("movement.make_it_yours"),
            _ => Texts.Of("live.extras")
        };
    }

    private void InsertValue() {
        var scripts = studio.Window.Actions.All.Where(a => a.IsScript).ToList();
        List<string> names = [
            .. LiveText.Names.Select(n => Texts.Of("live." + n)), .. scripts.Select(
                s => Texts.Of("design.output_of", s.Name)
            )
        ];
        studio.Window.Open(
            new ChoiceDialog(
                studio.Window, Texts.Of("design.put_in"), names, -1, i => {
                    var name = i < LiveText.Names.Count
                        ? LiveText.Names[i]
                        : LiveText.Script + scripts[i - LiveText.Names.Count].Id;
                    studio.Set(p => p with { Text = $"{p.Text}{{{name}}}" });
                    studio.Return("insert");
                }, () => studio.Return("insert")
            )
        );
    }

    private static string NameOfValue(string? name) {
        return name switch {
            "Battery" => Texts.Of("live.battery"), "LeftTrigger" => Texts.Of("design.left_trigger"),
            "RightTrigger" => Texts.Of("design.right_trigger"), "LeftStickX" => Texts.Of("design.left_stick_sideways"),
            "LeftStickY" => Texts.Of("design.left_stick_up"), "RightStickX" => Texts.Of("design.right_stick_sideways"),
            _ => Texts.Of("design.right_stick_up")
        };
    }
}
