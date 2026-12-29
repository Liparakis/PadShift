using Avalonia;
using Avalonia.Controls;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Dialogs;

namespace PadShift.Lab.Shell;

/// <summary>Where menus open. A page takes the place of what was there, and a drop-down lies over it.</summary>
internal sealed class DialogStage : Panel {
    // It only changes what fills the window, so it moves little.
    private const double Swapped = 0.45;
    private readonly PadPreview _pad = new() { ClipToBounds = false, IsHitTestVisible = false };
    private readonly FixedPage _fixed = new();
    private Rect _anchor;
    private DialogCard? _card;
    private Screen? _dialog;
    private DropDown? _drop;

    /// <summary>What is in front.</summary>
    public Visual Front => (Visual?) _drop ?? (Visual?) _card ?? this;

    /// <summary>Builds the open menu again, or closes it.</summary>
    /// <param name="opener">Where the button is that opened it, if anywhere.</param>
    public void Show(Screen? dialog, AppWindow app, Rect? opener) {
        var before = _drop;
        if (before is not null) Children.Remove(before);
        _drop = null;
        if (dialog is { IsDropDown: true }) {
            // It stays where it opened, whatever is focused in it now.
            if (before is null) _anchor = opener ?? new Rect(Bounds.Center, default(Size));
            _drop = new DropDown(dialog, app.Skin, _anchor, app.Room.Room, app.Room.View.TextFactor);
            Children.Add(_drop);
            if (before is null) _drop.Enter(app.PrefersStillness);
            return;
        }

        var (last, isSame) = (_card, _dialog == dialog);
        if (last is not null) Children.Remove(last);
        last?.Children.Clear();
        (_dialog, _card) = (dialog, null);
        if (dialog is null) return;
        var page = dialog.IsPage ? dialog.Build() : Pages.Frame(app, dialog, _pad);
        Control content = page;
        if (dialog.IsFixed) {
            content = _fixed;
            _fixed.Show(page, ViewSize.Sheet, app.Room.FixedScale, app.Room.Room);
        } else _fixed.Clear();
        _card = new DialogCard(content, dialog.Title, (opener ?? new Rect(Bounds.Size)).Center);
        Children.Add(_card);
        _card.Enter(isSame ? last?.Shown ?? 1 : Swapped, app.PrefersStillness);
    }

    /// <summary>Takes away what is shown. It is built again by the next <see cref="Show" />.</summary>
    public void Clear() {
        Children.Clear();
        _card?.Children.Clear();
        _fixed.Clear();
        (_drop, _dialog, _card) = (null, null, null);
    }

    /// <summary>Moves the controller beside a menu.</summary>
    public void Live(in PadState reading) {
        if (_dialog is { IsPage: false }) _pad.Live(reading);
    }
}
