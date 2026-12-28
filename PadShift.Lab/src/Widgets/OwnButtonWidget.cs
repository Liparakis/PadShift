using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PadShift.Core.Actions;
using PadShift.Core.Session;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Widgets;

/// <summary>A button of the user on the front page. It does its action.</summary>
internal sealed class OwnButtonWidget(AppWindow app, OwnButton button) : Screen(app) {
    public override string Title => NameOf(App, button);
    public override string FirstFocus => button.Id;

    public static Block BlockOf(OwnButton button) {
        return new Block(button.Id, a => new OwnButtonWidget(a, button), SizeOf(button.Shape), false);
    }

    public static Size SizeOf(ButtonShape shape) {
        return shape switch {
            ButtonShape.Tile => new Size(124, 104), ButtonShape.Word => new Size(220, 36), _ => new Size(220, 50)
        };
    }

    public static string NameOf(AppWindow app, OwnButton button) {
        return button.Name ?? app.Actions.NameOf(button.Action);
    }

    public override bool Handle(AppCommand command, string focus) {
        return Theme.Style.IsLit && Pages.Handle(App, command, Pages.Controller);
    }

    public override Control Build() {
        return Draw(App, button, button.Id, Run);
    }

    public override Control BuildCard() {
        var face = Draw(App, button, "", () => { });
        face.IsHitTestVisible = face.Focusable = false;
        return face;
    }

    /// <summary>Makes the button itself, also for where it is only shown.</summary>
    /// <param name="skin">The one it is shown in, when that is not the one in use.</param>
    public static ActionButton Draw(AppWindow app, OwnButton button, string id, Action press, Theme? skin = null) {
        var theme = skin ?? app.Skin;
        var isTile = button.Shape == ButtonShape.Tile;
        var name = new TextBlock {
            Text = NameOf(app, button), FontSize = isTile ? 14.5 : 17, VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = isTile ? TextAlignment.Center : TextAlignment.Left, MaxLines = isTile ? 2 : 1,
            TextWrapping = isTile ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = isTile ? 104 : 166
        };
        var size = SizeOf(button.Shape);
        var face = new Border {
            Width = size.Width, Height = size.Height,
            CornerRadius = theme.Round(isTile ? 20 : size.Height / 2),
            Child = new StackPanel {
                Orientation = isTile ? Orientation.Vertical : Orientation.Horizontal, Spacing = isTile ? 8 : 11,
                HorizontalAlignment = button.Shape == ButtonShape.Word
                    ? HorizontalAlignment.Left
                    : HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { new IconView(ActionIcons.PathOf(button.Action), isTile ? 30 : 21), name }
            }
        };
        var view = new ActionButton(id, ButtonLook.Quiet, theme, face, press, name.Text) {
            LightsUp = true, Padding = default, Width = size.Width, Height = size.Height
        };
        view.GotFocus += (_, _) => Light(true);
        view.LostFocus += (_, _) => Light(false);
        Light(false);
        return view;

        // Lit, it takes the accent like every other word and button of a page. One in a color gets brighter.
        void Light(bool isLit) {
            var isPlain = button.Color == AccentColor.Neutral;
            var color = isPlain ? theme.Highlight : AccentColor.Of(button.Color, theme.IsDark);
            if (!isPlain && isLit) color = Brighter(color);
            var fill = new ImmutableSolidColorBrush(color);
            var isFilled = button.Shape != ButtonShape.Word;
            face.Background = !isFilled ? null : isPlain && !isLit ? theme.Raised : fill;
            TextElement.SetForeground(
                face, isPlain && !isLit ? theme.Ink : isFilled ? theme.OnAccent : fill
            );
        }
    }

    private static Color Brighter(Color color) {
        return Color.FromRgb(Raise(color.R), Raise(color.G), Raise(color.B));

        static byte Raise(byte part) {
            return (byte) (part + (255 - part) * 0.4);
        }
    }

    private void Run() {
        var own = App.Actions.Find(button.Action);
        var builtIn = BuiltInActions.Find(button.Action);
        var state = App.Session.View.State;
        if (own is null && builtIn is null) App.Toast(Texts.Of("lab_host.this_action_is_not_on"));
        else if (state == SessionState.Stopped) App.Toast(Texts.Of("own_button.padshift_is_paused"));
        else if (state == SessionState.NoController &&
                 (own?.Kind == ActionKind.Sequence || WindowRequests.NeedsController(button.Action)))
            App.Toast(Texts.Of("own_button.needs_a_controller"));
        else
            App.Session.FromWindow.Ask(
                button.Action, own?.Kind == ActionKind.Keys || (builtIn is not null && WindowRequests.IsForApp(builtIn))
            );
    }
}
