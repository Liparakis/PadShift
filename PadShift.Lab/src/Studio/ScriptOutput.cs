using Avalonia.Threading;
using PadShift.Core.Actions;

namespace PadShift.Lab.Studio;

/// <summary>What the user's own scripts print, for a design to show.</summary>
/// <remarks>
///     UI thread only. A script runs again some seconds after it ended, and only while the window shows a design that
///     names it. What it printed last stays until then.
/// </remarks>
/// <param name="find">Finds an action of the user. A script from outside is never one.</param>
/// <param name="read">Runs a script and returns what it printed. Called on another thread.</param>
internal sealed class ScriptOutput(Func<string, CustomAction?> find, Func<CustomAction, string> read) {
    private const long Pause = 10_000;
    private const int MostScripts = 20;
    private readonly Dictionary<string, Entry> _entries = [];

    public string Of(string id) {
        if (!_entries.TryGetValue(id, out var entry)) {
            if (_entries.Count >= MostScripts) return "";
            _entries[id] = entry = new Entry();
        }

        if (entry.IsRunning || Environment.TickCount64 < entry.Next) return entry.Text;
        if (find(id) is not { IsScript: true } action) return "";
        entry.IsRunning = true;
        ThreadPool.QueueUserWorkItem(_ => {
                var text = read(action);
                Dispatcher.UIThread.Post(() => {
                        (entry.Text, entry.IsRunning, entry.Next) = (text, false, Environment.TickCount64 + Pause);
                    }
                );
            }
        );
        return entry.Text;
    }

    private sealed class Entry {
        public bool IsRunning;
        public long Next;
        public string Text = "";
    }
}
