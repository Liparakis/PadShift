using Avalonia.Controls;

namespace PadShift.Lab.Shell;

/// <summary>Minimize, maximize, and close.</summary>
/// <remarks>
/// The window frame could draw these, but then they are outside PadShift's focus: the pointer would be on one of them
/// while another control still looks selected, and A would press that one.
/// </remarks>
internal sealed class WindowButtons(AppWindow app) : Screen(app) {
    private const string Prefix = "window:";

    // One pixel wide, at the size of the icons.
    private const double Thin = 4 / 3.0;

    public override string Title => Texts.Of("window_buttons.window");
    public override string FirstFocus => Prefix + "minimize";

    public static bool Owns(string id) => id.StartsWith(Prefix, StringComparison.Ordinal);

    public override Control Build() {
        var isMaximized = App.WindowState == WindowState.Maximized;
        return Row(
            6,
            WindowButton("minimize", Icons.Minimize, App.PutAway, Texts.Of("window_buttons.minimize")),
            WindowButton(
                "maximize", isMaximized ? Icons.Restore : Icons.Maximize,
                () => App.WindowState = isMaximized ? WindowState.Normal : WindowState.Maximized,
                isMaximized ? Texts.Of("window_buttons.restore") : Texts.Of("window_buttons.maximize")
            ),
            WindowButton("close", Icons.CloseWindow, App.Close, Texts.Of("common.close"))
        );
    }

    // Leaves the button first, so it is not still selected when the window is shown again.
    private ActionButton WindowButton(string id, string icon, Action press, string label) =>
        new(
            Prefix + id, ButtonLook.Part, Theme, new IconView(icon, 18, Thin), () => {
                App.LeaveWindowButtons();
                press();
            }, label
        ) { Width = 40, Height = 28 };
}
