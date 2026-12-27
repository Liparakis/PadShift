using System.Numerics;
using PadShift.Core.Diagnostics;
using PadShift.Core.Discovery;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Scene;
using PadShift.Core.Session;
using PadShift.Core.Settings;

namespace PadShift.Core.Tests.Fixtures;

internal sealed class FakeDesktop : IDesktop {
    public List<string> Log { get; } = [];
    public Vector2 PointerPosition { get; set; } = new(500, 500);
    public bool IsFullscreenAppActive { get; set; }
    public ActiveWindow? Window { get; set; } = new ActiveWindow(1, new PixelRect(100, 100, 900, 700), false);
    public PixelRect? LastBounds { get; private set; }

    /// <summary>Where the pointer really ends up.</summary>
    public Func<Vector2, Vector2> Limit { get; set; } = p => p;

    public void MovePointer(Vector2 position) => PointerPosition = Limit(position);
    public void SetButton(PointerButton button, bool down) => Log.Add($"{button} {(down ? "down" : "up")}");
    public void Scroll(int vertical, int horizontal) => Log.Add("scroll");
    public void PressKey(DesktopKey key) => Log.Add(key.ToString());
    public void TypeKey(int scanCode, bool isShifted) => Log.Add($"type {CharacterOf(scanCode, isShifted)}");
    public bool IsGreek { get; set; }
    public bool IsTextFieldPrivate { get; set; }

    public void WatchTextField(bool isTyping) {
    }

    public string? CharacterOf(int scanCode, bool isShifted) => IsGreek
        ? scanCode == 0x27 ? "\u0384" : "αβψδεφγηιξκλμνοπ;ρστθωςχυζ"[Letter(scanCode) - 'a'].ToString()
        : isShifted
            ? char.ToUpperInvariant(Letter(scanCode)).ToString()
            : Letter(scanCode).ToString();

    public void TypeText(string text) => Log.Add($"text {text}");

    /// <summary>What a key types on a US keyboard.</summary>
    public static char Letter(int scanCode) => scanCode switch {
        >= 0x02 and <= 0x0D => "1234567890-="[scanCode - 0x02],
        >= 0x10 and <= 0x1B => "qwertyuiop[]"[scanCode - 0x10],
        >= 0x1E and <= 0x29 => "asdfghjkl;'`"[scanCode - 0x1E],
        >= 0x2B and <= 0x35 => "\\zxcvbnm,./"[scanCode - 0x2B],
        _ => '|',
    };

    public ActiveWindow? GetActiveWindow() => Window;
    public bool IsWindowBusy { get; set; }

    public PixelRect WorkAreaAt(Vector2 point) =>
        point.X < 0 ? new PixelRect(-1000, 0, 0, 1000) : new PixelRect(0, 0, 2000, 1000);

    bool IDesktop.IsWindowBusy(long windowId) => IsWindowBusy;

    public void SetWindowBounds(long windowId, PixelRect bounds) {
        LastBounds = bounds;
        Window = Window!.Value with { Bounds = bounds };
    }

    public List<OpenWindow> Others { get; } = [];
    public long Shown { get; private set; }
    public IReadOnlyList<OpenWindow> OtherWindows(int most) => [.. Others.Take(most)];
    public void ShowWindow(long windowId) => Shown = windowId;
    public void ToggleMaximized(long windowId) => Log.Add("maximize");
    public void Minimize(long windowId) => Log.Add("minimize");
    public void Close(long windowId) => Log.Add("close");
}

internal sealed class FakeDiscovery : IDiscovery {
    public SceneSnapshot Current { get; set; } = SceneSnapshot.Empty;
    public CheckResult Check { get; set; } = CheckResult.Confirmed;
    public DiscoveryDemand Demand { get; private set; }

    public void SetDemand(DiscoveryDemand demand) => Demand = demand;

    public void ReportChange(long windowId) {
    }

    public void BeginCheck(Target target) {
    }

    public CheckResult PollCheck() => Check;
}

/// <summary>Drives a session with simulated time and controller input.</summary>
internal sealed class SessionHarness {
    private const double Step = 0.004;
    private double _now = 10;

    public SessionHarness(Abilities abilities = Abilities.None) {
        Lab = new LabSession(Desktop, Discovery, new LabTimings()) { Abilities = abilities };
        Idle();
    }

    public FakeDesktop Desktop { get; } = new();
    public FakeDiscovery Discovery { get; } = new();
    public LabSession Lab { get; }
    public List<string> Log => Desktop.Log;

    public void Hold(PadState? pad, double seconds = Step) {
        for (var end = _now + seconds - Step / 2; _now < end;) {
            _now += Step;
            Lab.Update(pad, _now);
        }
    }

    /// <summary>The clock goes on without any update, as while the computer sleeps.</summary>
    public void Sleep(double seconds) => _now += seconds;

    public void Idle(double seconds = Step) => Hold(new PadState(), seconds);

    public void Tap(PadButtons buttons) {
        Hold(new PadState { Buttons = buttons }, 0.05);
        Idle(0.05);
    }

    public static Target MakeTarget(string id, int x, int y, int width = 80, int height = 30, long window = 1) {
        var box = new PixelRect(x, y, x + width, y + height);
        return new Target(id, window, box, box, "Button", id);
    }

    public static SceneSnapshot MakeScene(params Target[] targets) => new(
        1, 0,
        [
            new SceneWindow(1, 1, "app", new PixelRect(0, 0, 2000, 1000), [new PixelRect(0, 0, 2000, 1000)], true) {
                Targets = [.. targets],
                IsRead = true,
            },
        ]
    );
}
