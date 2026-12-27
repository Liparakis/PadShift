namespace PadShift.Lab.App;

/// <summary>Lets PadShift run once. Starting it again asks the running one to show itself, or to quit.</summary>
internal sealed class SingleInstance : IDisposable {
    private const string Name = @"Local\PadShift.Lab";
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _quit = new(false, EventResetMode.AutoReset, Name + ".Quit");
    private readonly EventWaitHandle _show = new(false, EventResetMode.AutoReset, Name + ".Show");

    public SingleInstance() {
        _mutex = new Mutex(true, Name, out var isFirst);
        IsFirst = isFirst;
    }

    public bool IsFirst { get; }

    public void Dispose() {
        _mutex.Dispose();
        _show.Dispose();
        _quit.Dispose();
    }

    public void AskToShow() {
        _show.Set();
    }

    public void AskToQuit() {
        _quit.Set();
    }

    /// <summary>Calls back on a pool thread when another start asks for something.</summary>
    public void Listen(Action show, Action quit) {
        ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => show(), null, Timeout.Infinite, false);
        ThreadPool.RegisterWaitForSingleObject(_quit, (_, _) => quit(), null, Timeout.Infinite, true);
    }
}
