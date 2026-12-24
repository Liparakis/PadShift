using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>Ctrl+Alt+F12 stops or resumes PadShift from the keyboard, whatever the controller is doing.</summary>
public sealed class StopShortcut : IDisposable
{
    private const uint HotKeyMessage = 0x0312;
    private const uint QuitMessage = 0x0012;
    private const uint ControlAltNoRepeat = 0x0001 | 0x0002 | 0x4000;
    private const uint F12 = 0x7B;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new();
    private uint _threadId;

    public StopShortcut(Action pressed)
    {
        _thread = new Thread(() => Run(pressed)) { IsBackground = true, Name = "PadShift stop shortcut" };
        _thread.Start();
        _ready.Wait();
    }

    /// <summary>False when another program already uses this shortcut.</summary>
    public bool IsRegistered { get; private set; }

    public void Dispose()
    {
        Win32.PostThreadMessage(_threadId, QuitMessage, 0, 0);
        _thread.Join(500);
        _ready.Dispose();
    }

    private void Run(Action pressed)
    {
        _threadId = Win32.GetCurrentThreadId();
        IsRegistered = Win32.RegisterHotKey(0, 1, ControlAltNoRepeat, F12);
        _ready.Set();
        while (Win32.GetMessage(out var message, 0, 0, 0) > 0)
        {
            if (message.Id == HotKeyMessage) pressed();
        }

        Win32.UnregisterHotKey(0, 1);
    }
}
