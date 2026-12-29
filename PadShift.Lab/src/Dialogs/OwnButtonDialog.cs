using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Actions;
using PadShift.Core.Session;
using PadShift.Lab.Actions;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>Makes a button for the front page, or changes one: what it does on the right, how it looks on the
/// left.</summary>
/// <param name="button">Null for a new one. It is on the page as soon as it has an action.</param>
internal sealed class OwnButtonDialog(AppWindow app, OwnButton? button = null, string? start = null)
    : BindingBoard(app, FaceId, button is null) {
    private const string FaceId = "own";
    private const string ShapeId = "shape";
    private const string ColorId = "button_color";
    private const double Side = 420;
    private AccentBar? _color;
    private bool _mayDelete;
    private SegmentView? _shapes;

    public override string Title => button is null ? Texts.Of("own_button.new") : OwnButtonWidget.NameOf(App, button);
    public override string FirstFocus => start ?? base.FirstFocus;

    protected override bool IsTarget(string id) {
        return id == FaceId;
    }

    public override bool Handle(AppCommand command, string focus) {
        if (button is null || command is not (AppCommand.Left or AppCommand.Right)) return base.Handle(command, focus);
        var way = command == AppCommand.Right ? 1 : -1;
        if (focus == ShapeId) {
            var shape = (int) button.Shape + way;
            if (shape >= 0 && shape < Enum.GetValues<ButtonShape>().Length)
                Change(button with { Shape = (ButtonShape) shape }, focus);
            return true;
        }

        if (focus != ColorId) return command == AppCommand.Left && IsTarget(focus) || base.Handle(command, focus);
        var color = AccentBar.Next(button.Color, way);
        if (color != button.Color) Change(button with { Color = color }, focus);
        return true;
    }

    protected override ActionSlot SlotOf(string target) {
        var action = button?.Action;
        return new ActionSlot(
            Title, () => new IconView(Icons.Add, 28), action, Put, () => App.Open(new OwnButtonDialog(App, button))
        ) { Now = action is null ? Nothing : App.Actions.NameOf(action), Hidden = BuiltInActions.Nothing };

        void Put(string? chosen) {
            if (chosen is null) return;
            if (button is null && App.Desk.Buttons.Count >= OwnButton.Most) {
                App.Toast(Texts.Of("own_button.there_is_room_for", OwnButton.Most));
                return;
            }

            Change(button is null ? new OwnButton(OwnButton.NewId(), chosen) : button with { Action = chosen }, FaceId);
        }
    }

    protected override Control BuildTargets() {
        var side = Column(16, Heading(Title, 34));
        side.Width = TargetsWidth;
        if (button is null) {
            side.Children.Add(Text(Texts.Of("own_button.choose_what_it_does"), 16, Theme.Quiet));
            // Something has to stand for the button that does not exist yet.
            side.Children.Add(Word(FaceId, Icons.Add, Texts.Of("own_button.no_action_yet"), () => Choose(FaceId)));
            return side;
        }

        side.Children.Add(
            new Border {
                Height = 130, Child = new Panel {
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                    Children = { OwnButtonWidget.Draw(App, button, FaceId, () => Choose(FaceId)) }
                }
            }
        );
        side.Children.Add(
            Column(
                4, Line(ShapeId, Texts.Of("own_button.shape"), BuildShapes(), NextShape),
                Line(ColorId, Texts.Of("settings.color"), BuildColor(), NextColor)
            )
        );
        var tools = Column(
            2, Word("name", null, Texts.Of("own_button.rename"), Rename),
            Word("place", null, Texts.Of("own_button.move_it"), Place),
            Word("delete", null, Texts.Of("own_button.delete"), Delete)
        );
        foreach (var tool in tools.Children) tool.HorizontalAlignment = HorizontalAlignment.Left;
        side.Children.Add(tools);
        return side;
    }

    protected override void Leave() {
        App.CloseDialog(button?.Id);
    }

    private ActionButton Line(string id, string name, Control value, Action press) {
        Grid.SetColumn(value, 1);
        return new ActionButton(
            id, ButtonLook.Quiet, Theme,
            new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { Text(name, 16), value } },
            press,
            name
        ) {
            LightsUp = true, Height = 42, Padding = new Thickness(8, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
    }

    private SegmentView BuildShapes() {
        _shapes ??= new SegmentView(
            [Texts.Of("own_button.pill"), Texts.Of("own_button.tile"), Texts.Of("own_button.word")],
            (int) button!.Shape, i => Change(button with { Shape = (ButtonShape) i }, ShapeId)
        ) { VerticalAlignment = VerticalAlignment.Center };
        (_shapes.Parent as Panel)?.Children.Remove(_shapes);
        _shapes.Show((int) button!.Shape, Theme, App.PrefersStillness);
        return _shapes;
    }

    private AccentBar BuildColor() {
        var shown = Theme.Of(Theme.Name, button!.Color, Theme.IsGlass);
        _color ??= new AccentBar(shown, hue => Change(button with { Color = hue }, ColorId))
            { Width = 270, VerticalAlignment = VerticalAlignment.Center };
        (_color.Parent as Panel)?.Children.Remove(_color);
        _color.Show(shown, App.PrefersStillness);
        return _color;
    }

    private void NextShape() {
        var count = Enum.GetValues<ButtonShape>().Length;
        Change(button! with { Shape = (ButtonShape) (((int) button!.Shape + 1) % count) }, ShapeId);
    }

    private void NextColor() {
        Change(button! with { Color = button!.Color < 0 ? 0 : (button!.Color + 60) % AccentColor.Hues }, ColorId);
    }

    private void Rename() {
        App.Open(
            new NameDialog(
                App, Texts.Of("own_button.rename"), UserActions.Shorten(Title), UserActions.NameProblem, name => {
                    Change(button! with { Name = name }, "name");
                    return null;
                }, () => App.Open(new OwnButtonDialog(App, button, "name"))
            )
        );
    }

    private void Place() {
        App.CloseDialog(button!.Id);
        App.Arrange(button.Id);
    }

    private void Delete() {
        if (!_mayDelete) {
            _mayDelete = true;
            App.Toast(Texts.Of("own_button.press_again_to_delete"));
            return;
        }

        App.Change(d => d.Remove(button!));
        App.CloseDialog(HomeScreen.IdOf(Core.Input.PadControl.A));
    }

    private void Change(OwnButton changed, string focus) {
        App.Change(d => d.Keep(changed));
        App.Open(new OwnButtonDialog(App, changed, focus));
    }
}
