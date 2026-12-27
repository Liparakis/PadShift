using Avalonia.Controls;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Lab.Widgets;

namespace PadShift.Lab.Dialogs;

/// <summary>Every button the user made, to change it or to make another.</summary>
internal sealed class OwnButtonsDialog(AppWindow app) : Screen(app) {
    private const string AddId = "new_button";

    public override string Title => Texts.Of("own_button.your_buttons");
    public override string FirstFocus => App.Desk.Buttons is [var first, ..] ? "edit:" + first.Id : AddId;

    public override void Back() {
        Pages.OpenSettings(App, SettingsList.ButtonsId);
    }

    public override Control Build() {
        var list = Column(6);
        foreach (var button in App.Desk.Buttons) {
            var name = OwnButtonWidget.NameOf(App, button);
            list.Children.Add(
                Choice(
                    "edit:" + button.Id, Row(12, new IconView(ActionIcons.PathOf(button.Action), 22), Text(name, 18)),
                    false, () => App.Open(new OwnButtonDialog(App, button)), name
                )
            );
        }

        var add = Button(
            AddId, ButtonLook.Action, Texts.Of("own_button.new"), () => App.Open(new OwnButtonDialog(App))
        );
        return Column(18, Heading(Title, 28), Scroll(list, 380), Row(0, add));
    }
}
