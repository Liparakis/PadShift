using Avalonia;
using Avalonia.Controls;

namespace PadShift.Lab.Shell;

/// <summary>
///     Where screens open over the window. A screen grows out of the button that opened it, and shrinks back when it
///     closes.
/// </summary>
internal sealed class DialogStage : Panel {
    // Another screen in place of an open one only changes the content, so it moves less.
    private const double Swapped = 0.45;
    private DialogCard? _card;
    private Screen? _dialog;
    private Point _origin;

    /// <summary>What is in front. A screen that is closing no longer counts.</summary>
    public Visual Front => (Visual?) _card ?? this;

    /// <summary>Builds the open screen again, or closes it.</summary>
    /// <param name="origin">Where the button is that opened it, if anywhere.</param>
    public void Show(Screen? dialog, Theme theme, Action close, Point? origin, bool isStill) {
        var (before, isSame) = (_card, _dialog == dialog);
        _dialog = dialog;
        if (dialog is null) {
            _card = null;
            before?.Leave(() => Children.Remove(before), isStill || before.IsPage);
            return;
        }

        if (before is null) _origin = origin ?? new Point(Bounds.Width / 2, Bounds.Height / 2);
        else Children.Remove(before);
        _card = new DialogCard(dialog, theme, close, _origin);
        Children.Add(_card);
        _card.Enter(
            before is null ? dialog.IsPage ? Swapped : 0 : isSame ? before.Shown : Math.Min(before.Shown, Swapped), before is not null, isStill
        );
    }
}
