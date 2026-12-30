using Avalonia.Controls;
using Avalonia.Threading;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Studio;

/// <summary>Moves the pieces of one design that is shown.</summary>
/// <remarks>
///     UI thread only. Costs nothing while nothing moves. What moves all the time rests while another window is in
///     front, such as a game.
/// </remarks>
internal sealed class MotionPlayer {
    private static readonly TimeSpan Smooth = TimeSpan.FromMilliseconds(16);

    // Slow motions look the same with half of the pictures.
    private static readonly TimeSpan Calm = TimeSpan.FromMilliseconds(33);

    private static readonly TimeSpan Longest = TimeSpan.FromMilliseconds(100);

    private readonly AppWindow _app;
    private readonly Control _host;
    private readonly List<Moving> _moving = [];
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render);

    public MotionPlayer(AppWindow app, Control host) {
        (_app, _host) = (app, host);
        _timer.Tick += (_, _) => Step();
        host.AttachedToVisualTree += (_, _) => {
            app.Activated += OnActivated;
            Step();
        };
        host.DetachedFromVisualTree += (_, _) => {
            app.Activated -= OnActivated;
            _timer.Stop();
        };
    }

    public static long Now => Environment.TickCount64;

    /// <summary>Lets a piece come in and move as its design says.</summary>
    /// <param name="since">When it came in.</param>
    /// <param name="reacted">When it reacted last, if it did.</param>
    public void Add(ElementView view, Element element, long since, long? reacted) {
        if (_app.PrefersStillness || (
                element.Appears == Arrival.None && element.Moves == Drift.None && element.Reacts == Reaction.None
            )) return;
        var moving = new Moving(view, element) { Since = since + element.AppearsAfter, Reacted = reacted };
        _moving.Add(moving);
        moving.Show(Now, true);
    }

    public void React(ElementView view) {
        if (_moving.Find(m => m.View == view) is not { } moving) return;
        moving.Reacted = Now;
        Step();
    }

    /// <summary>Shows once what was just chosen in the editor, where nothing moves otherwise.</summary>
    public void Try(ElementView view, Element element) {
        if (_app.PrefersStillness) return;
        _moving.Add(
            new Moving(view, element) { Since = Now, Reacted = Now, Until = Now + Math.Max(
                Motions.Short, element.MovesTime
            ) }
        );
        Step();
    }

    private void OnActivated(object? sender, EventArgs e) {
        Step();
    }

    private void Step() {
        var (now, isBrief, isCalm) = (Now, false, false);
        foreach (var moving in _moving) {
            isBrief |= moving.IsBrief(now);
            isCalm |= moving.Element.Moves != Drift.None && !(moving.Until < now);
            if (_host.IsEffectivelyVisible) moving.Show(now, _app.IsActive || moving.Until is not null);
        }

        if (!isBrief && !(isCalm && _app.IsActive)) {
            _timer.Stop();
            return;
        }

        _timer.Interval = _app.Pace.Of(isBrief ? Smooth : Calm, Longest);
        if (!_timer.IsEnabled && TopLevel.GetTopLevel(_host) is not null) _timer.Start();
    }

    private sealed record Moving(ElementView View, Element Element) {
        public long Since { get; init; }
        public long? Reacted { get; set; }

        /// <summary>When a motion ends that is only tried.</summary>
        public long? Until { get; init; }

        public bool IsBrief(long now) {
            return (Element.Appears != Arrival.None && now < Since + Motions.Short) ||
                   (Element.Reacts != Reaction.None && now < Reacted + Motions.Short) || now < Until;
        }

        public void Show(long now, bool isDrifting) {
            // It stays where it is while it rests, so nothing jumps.
            if (!isDrifting && !IsBrief(now) && Element.Moves != Drift.None) return;
            var pose = Motions.Of(Element.Appears, now - Since);
            if (Reacted is { } reacted) pose = pose.And(Motions.Of(Element.Reacts, now - reacted));
            if (Element.Moves != Drift.None && !(Until < now))
                pose = pose.And(Motions.Of(Element.Moves, (double) now / Element.MovesTime));
            View.Pose = pose;
        }
    }
}
