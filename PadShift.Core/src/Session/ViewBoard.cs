using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Scene;
using PadShift.Core.Settings;
using PadShift.Core.Typing;
using PadShift.Core.Windowing;

namespace PadShift.Core.Session;

/// <summary>
///     What each reading decides anew, as a value, so a reading that changes nothing creates nothing. See
///     <see cref="LabView" />.
/// </summary>
internal readonly record struct ViewUpdate(
    Abilities Abilities,
    InputLayer Layer,
    KeyboardView? Keyboard,
    QuickMenuView? Menu,
    Target? Highlight,
    HighlightState HighlightState,
    PixelRect? WindowOutline,
    WindowEdges WindowEdges,
    double CloseProgress
);

/// <summary>Holds what the session shows, and tells when it changed. Written on the input thread, read on any.</summary>
internal sealed class ViewBoard(Action changed) {
    private double _noticeAt;
    private long _noticeId;
    private LabView? _published;
    private ViewUpdate _update;
    private LabView _view = LabView.Initial;

    public LabView View {
        get => Volatile.Read(ref _view);
        set => Volatile.Write(ref _view, value);
    }

    /// <summary>Takes away everything that belongs to an input. For when PadShift stops acting.</summary>
    public void Clear() {
        View = View with {
            Layer = InputLayer.Base, Keyboard = null, Menu = null, Highlight = null, WindowOutline = null,
            WindowEdges = WindowEdges.None, CloseProgress = 0
        };
    }

    public void Notify(string text, NoticeKind kind, double now) {
        if (kind == NoticeKind.Warning && View.Notice?.Text == text && now - _noticeAt < 1) return;
        _noticeAt = now;
        View = View with { Notice = new Notice(++_noticeId, text, kind) };
        changed();
    }

    /// <summary>For every reading while PadShift runs.</summary>
    public void Publish(in ViewUpdate update, double now) {
        if (update == _update && _view.State == SessionState.Running && ReferenceEquals(_published, _view)) return;
        _update = update;
        Publish(
            _view with {
                State = SessionState.Running,
                Abilities = update.Abilities,
                Layer = update.Layer,
                Keyboard = update.Keyboard,
                Menu = update.Menu,
                Highlight = update.Highlight,
                HighlightState = update.HighlightState,
                WindowOutline = update.WindowOutline,
                WindowEdges = update.WindowEdges,
                CloseProgress = update.CloseProgress
            }, now
        );
    }

    public void Publish(LabView view, double now) {
        if (view == _view && ReferenceEquals(_published, _view)) return;
        if (view.Highlight != _view.Highlight) view = view with { DecidedAt = now };
        View = view;
        _published = view;
        changed();
    }
}
