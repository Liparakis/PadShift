using System.Runtime.InteropServices;
using Interop.UIAutomationClient;

namespace PadShift.Platform.Windows.Discovery;

/// <summary>Follows whether the focused text field is for a password, while the user types with PadShift.</summary>
/// <remarks>
/// It has a thread of its own, since an app can take long to answer. The thread starts with the first use and sleeps while
/// nobody types. It asks for one property only, never for text. The other members are safe from any thread.
/// </remarks>
internal sealed class PrivateFieldWatch : IDisposable
{
    private const int IntervalMs = 200;
    private readonly ManualResetEventSlim _isTyping = new();
    private readonly CancellationTokenSource _stop = new();
    private Thread? _thread;
    private volatile bool _isPrivate = true;

    /// <summary>True for a password field, and as long as the app has not answered.</summary>
    public bool IsPrivate => _isPrivate;

    public void Watch(bool isTyping)
    {
        _isPrivate = true;
        if (!isTyping)
        {
            _isTyping.Reset();
            return;
        }

        _isTyping.Set();
        if (_thread is not null) return;
        _thread = new Thread(Run) { IsBackground = true, Name = "PadShift private field" };
        _thread.Start();
    }

    // A background thread that ends by itself. Waiting for an app here would delay closing PadShift.
    public void Dispose() => _stop.Cancel();

    private void Run()
    {
        try
        {
            var automation = UiaClient.Create().Automation;
            while (true)
            {
                _isTyping.Wait(_stop.Token);
                var isPrivate = Ask(automation);
                if (_isTyping.IsSet) _isPrivate = isPrivate;
                _stop.Token.WaitHandle.WaitOne(IntervalMs);
            }
        }
        catch (OperationCanceledException)
        {
            // PadShift closes.
        }
        catch (COMException)
        {
            // Without UI Automation nothing is known, so everything stays private.
            _isPrivate = true;
        }
    }

    private static bool Ask(IUIAutomation automation)
    {
        try
        {
            return automation.GetFocusedElement() is not { } field || field.CurrentIsPassword != 0;
        }
        catch (Exception e) when (e is COMException or TimeoutException or UnauthorizedAccessException or InvalidOperationException)
        {
            return true;
        }
    }
}
