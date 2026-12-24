using Avalonia.Controls;

namespace PadShift.Lab.Shell;

/// <summary>Minimize, maximize, and close.</summary>
/// <remarks>
/// The window frame could draw these, but then they are outside PadShift's focus: the pointer would be on one of them
/// while another control still looks selected, and A would press that one.
/// </remarks>
internal sealed class WindowButtons(AppWindow app) : Screen(app)
{
    private const string Prefix = "window:";

    public override string Title => "Window";
    public override string FirstFocus => Prefix + "minimize";

    public static bool Owns(string id) => id.StartsWith(Prefix, StringComparison.Ordinal);

    public override Control Build()
    {
        var isMaximized = App.WindowState == WindowState.Maximized;
        return Row(0,
            WindowButton("minimize", Icons.Minimize, () => App.WindowState = WindowState.Minimized, "Minimize"),
            WindowButton("maximize", isMaximized ? Icons.Restore : Icons.Maximize, () => App.WindowState = isMaximized ? WindowState.Normal : WindowState.Maximized, isMaximized ? "Restore" : "Maximize"),
            WindowButton("close", Icons.CloseWindow, App.Close, "Close"));
    }

    // Leaves the button first, so it is not still selected when the window is shown again.
    private ActionButton WindowButton(string id, string icon, Action press, string label) =>
        new(Prefix + id, ButtonLook.Part, Theme, new IconView(icon, 18), () => { App.LeaveWindowButtons(); press(); }, label) { Width = 46, Height = AppWindow.TitleBarHeight };
}
