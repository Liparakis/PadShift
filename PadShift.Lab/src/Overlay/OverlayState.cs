using System.Numerics;
using PadShift.Core.Diagnostics;
using PadShift.Core.Input;
using PadShift.Core.Scene;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Platform.Windows.Desktop;
using PadShift.Platform.Windows.Native;

namespace PadShift.Lab.Overlay;

/// <param name="IsAwake">False while PadShift is not acting on the controller.</param>
internal sealed record OverlayMessage(string Text, bool IsWarning, bool IsAwake);

/// <summary>What all overlay windows draw, and for how long. UI thread only.</summary>
internal sealed class OverlayState(
    LabSession session,
    Func<SceneSnapshot> scene,
    Func<Vector2> pointer,
    Func<ControllerType> controller,
    Func<string, string> nameOf
) {
    private const double NoticeSeconds = 1.8;
    private const double StateSeconds = 2;
    private const double WelcomeSeconds = 5;

    public const double LeavingSeconds = 0.18;
    private Guide _guide;
    private double _guideFrom;
    private bool _hadMessage;
    private double _menuFrom;
    private double _messageFrom;
    private long _noticeId;
    private double _noticeUntil;
    private SessionState? _state;
    private double _stateUntil;
    private double _welcomeUntil;

    public LabView View { get; private set; } = LabView.Initial;
    public SceneSnapshot Scene => scene();
    public LabSettings Settings => session.Settings;
    public LabTimings Timings => session.Timings;
    public bool IsDeveloperViewOn { get; set; }

    /// <summary>How large the user wants everything on the desktop. 1 is the usual size.</summary>
    public Func<double> Size { get; set; } = () => 1;
    public ButtonSymbols Symbols => controller().Symbols;
    public Vector2 Pointer { get; private set; }

    /// <summary>Appears only after its button has been held for a moment, so a tap does not flash it.</summary>
    public Guide Guide => MonotonicClock.Now >= _guideFrom ? _guide : Guide.None;

    /// <summary>The name of an action, by its ID.</summary>
    public Func<string, string> NameOf => nameOf;

    public AppFaces Faces { get; } = new(AppFace.Of);

    /// <summary>Where the pointer was when the wheel opened.</summary>
    public Vector2 MenuPointer { get; private set; }

    public double MenuAge => MonotonicClock.Now - _menuFrom;

    /// <summary>Seconds until the hints go by themselves.</summary>
    public double GuideRest => _guide == Guide.Welcome ? _welcomeUntil - MonotonicClock.Now : double.PositiveInfinity;

    public double GuideAge => MonotonicClock.Now - _guideFrom;

    /// <summary>Stays for as long as it is true, such as that the microphone is on. It goes before every
    /// message.</summary>
    public string? Standing { get; set; }

    /// <summary>What a new user can try now. Every message goes before it.</summary>
    public string? Lesson { get; set; }

    /// <summary>One message at a time. Losing or regaining the controller matters more than a notice.</summary>
    public OverlayMessage? Message {
        get {
            var now = MonotonicClock.Now;
            var isAwake = View.State == SessionState.Running;
            // The keyboard shows it itself.
            if (Standing is { } standing &&
                View.Keyboard is not { Option: null }) return new OverlayMessage(standing, false, isAwake);
            if (now < _stateUntil && StateText is { } text) return new OverlayMessage(text, false, isAwake);
            return now < _noticeUntil && View.Notice is { } notice
                ? new OverlayMessage(notice.Text, notice.Kind == NoticeKind.Warning, isAwake)
                : Lesson is { } lesson && isAwake ? new OverlayMessage(lesson, false, true) : null;
        }
    }

    /// <summary>Seconds since the first of the messages that followed each other appeared.</summary>
    public double MessageAge => MonotonicClock.Now - _messageFrom;

    /// <summary>Seconds until no message is left.</summary>
    public double MessageRest => Standing is not null || Lesson is not null
        ? double.PositiveInfinity
        : Math.Max(StateText is null ? 0 : _stateUntil, _noticeUntil) - MonotonicClock.Now;

    private string? StateText => View.State switch {
        SessionState.Running => Texts.Of("overlay_state.padshift_is_on", controller().Name),
        SessionState.Stopped => Texts.Of("overlay_state.padshift_is_stopped_hold_to", StopButtons),
        SessionState.NoController => Texts.Of("overlay_state.no_controller_connected"),
        _ => null
    };

    // The stop gesture uses the real buttons, whatever they were remapped to.
    private string StopButtons =>
        $"{ButtonNames.Of(PadControl.View, controller())} + {ButtonNames.Of(PadControl.Menu, controller())}";

    /// <summary>Seconds until something on screen appears or expires, or null.</summary>
    public double? ExpiresIn {
        get {
            var now = MonotonicClock.Now;
            var next = double.PositiveInfinity;
            foreach (var time in (ReadOnlySpan<double>) [
                         _noticeUntil - LeavingSeconds, _noticeUntil, _stateUntil - LeavingSeconds, _stateUntil,
                         _welcomeUntil - LeavingSeconds, _welcomeUntil, _guideFrom
                     ]) {
                if (time > now) next = Math.Min(next, time);
            }

            return double.IsPositiveInfinity(next) ? null : next - now;
        }
    }

    /// <summary>False when nothing needs drawing, so the overlay can be hidden and cost nothing.</summary>
    public bool HasContent => Standing is not null || (View.State != SessionState.Silent &&
                                                       (Message is not null || (View.State == SessionState.Running &&
                                                           HasInteraction)));

    private bool HasInteraction => Guide != Guide.None ||
                                   View.WindowOutline is not null || View.Keyboard is not null ||
                                   View.Menu is not null || IsDeveloperViewOn;

    public void Refresh() {
        var now = MonotonicClock.Now;
        Pointer = pointer();
        // A wheel stays where it opened, even when the mouse moves on.
        if (View.Menu is null) (_menuFrom, MenuPointer) = (now, Pointer);
        View = session.View;
        if (View.Notice is { } notice && notice.Id != _noticeId) {
            _noticeId = notice.Id;
            _noticeUntil = now + NoticeSeconds;
        }

        if (View.State != _state) {
            _state = View.State;
            _stateUntil = now + StateSeconds;
            _welcomeUntil = View.State == SessionState.Running ? now + WelcomeSeconds : 0;
        }

        var hasMessage = Message is not null;
        if (hasMessage && !_hadMessage) _messageFrom = now;
        _hadMessage = hasMessage;

        var guide = CurrentGuide(now);
        if (guide == _guide) return;
        _guide = guide;
        _guideFrom = guide is Guide.None or Guide.Welcome ? now : now + Settings.GuideDelayMs / 1000;
    }

    private Guide CurrentGuide(double now) {
        return View.State != SessionState.Running ? Guide.None
            : View.Layer == InputLayer.Window ? Guide.Window
            : View.Keyboard is not null || View.Menu is not null ? Guide.None
            : now < _welcomeUntil && Lesson is null ? Guide.Welcome : Guide.None;
    }
}
