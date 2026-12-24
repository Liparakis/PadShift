using System.Runtime.InteropServices;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>An icon next to the taskbar clock. UI thread only.</summary>
/// <remarks>
/// It reports to a window of the program, which passes its messages to <see cref="Handle"/>.
/// See https://learn.microsoft.com/windows/win32/api/shellapi/nf-shellapi-shell_notifyiconw.
/// </remarks>
public sealed class TrayIcon(nint window) : IDisposable
{
    private const uint Message = 0x8000 + 77;
    private const uint Add = 0, Change = 1, Delete = 2, SetVersion = 4;
    private const uint HasMessage = 1, HasIcon = 2, HasTip = 4, ShowsTip = 0x80;
    private const int ContextMenu = 0x7B, Selected = 0x400, SelectedByKey = 0x401;
    private const uint IconFormatVersion = 0x00030000;

    // Explorer sends this after it restarted. All icons are gone then.
    private static readonly uint TaskbarCreated = Win32.RegisterWindowMessage("TaskbarCreated");
    private nint _image;
    private string _tip = "";

    /// <summary>Clicked, or chosen with the keyboard.</summary>
    public event Action? Chosen;

    /// <summary>Right-clicked, at this place on the screen.</summary>
    public event Action<int, int>? MenuRequested;

    /// <summary>False while Windows shows no icon, so nothing may depend on it.</summary>
    public bool IsShown { get; private set; }

    /// <param name="png">A square picture.</param>
    /// <param name="tip">Shown when the pointer rests on the icon.</param>
    public void Show(byte[] png, string tip)
    {
        var old = _image;
        _image = Win32.CreateIconFromResourceEx(png, (uint)png.Length, true, IconFormatVersion, 0, 0, 0);
        _tip = tip;
        if (!IsShown || !Send(Change)) Create();
        if (old != 0) Win32.DestroyIcon(old);
    }

    /// <summary>Looks at a message of the window. Returns true when it was for the icon.</summary>
    public bool Handle(uint message, nint wParam, nint lParam)
    {
        if (message == TaskbarCreated)
        {
            Create();
            return false;
        }

        if (message != Message) return false;
        switch ((int)lParam & 0xFFFF)
        {
            case Selected or SelectedByKey:
                Chosen?.Invoke();
                break;
            case ContextMenu:
                MenuRequested?.Invoke((short)wParam, (short)(wParam >> 16));
                break;
        }

        return true;
    }

    public void Dispose()
    {
        if (IsShown) Send(Delete);
        IsShown = false;
        if (_image != 0) Win32.DestroyIcon(_image);
        _image = 0;
    }

    private void Create() => IsShown = Send(Add) && Send(SetVersion);

    private bool Send(uint action)
    {
        var data = new Win32.NotifyIconData
        {
            Size = (uint)Marshal.SizeOf<Win32.NotifyIconData>(),
            Window = window,
            Id = 1,
            Flags = HasMessage | HasIcon | HasTip | ShowsTip,
            Message = Message,
            Icon = _image,
            Tip = _tip,
            Version = 4,
        };
        return Win32.ShellNotifyIcon(action, ref data);
    }
}
