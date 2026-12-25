namespace PadShift.Core.Session;

/// <summary>Holds what the session shows, and tells when it changed. Written on the input thread, read on any.</summary>
internal sealed class ViewBoard(Action changed)
{
    private LabView _view = LabView.Initial;
    private LabView? _published;
    private long _noticeId;
    private double _noticeAt;

    public LabView View
    {
        get => Volatile.Read(ref _view);
        set => Volatile.Write(ref _view, value);
    }

    public void Notify(string text, NoticeKind kind, double now)
    {
        if (kind == NoticeKind.Warning && View.Notice?.Text == text && now - _noticeAt < 1) return;
        _noticeAt = now;
        View = View with { Notice = new Notice(++_noticeId, text, kind) };
        changed();
    }

    public void Publish(LabView view, double now)
    {
        if (view == _view && ReferenceEquals(_published, _view)) return;
        if (view.Highlight != _view.Highlight) view = view with { DecidedAt = now };
        View = view;
        _published = view;
        changed();
    }
}
