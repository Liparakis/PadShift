using Avalonia.Controls;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>One of a list.</summary>
/// <param name="use">Uses the choice with this index, and goes on.</param>
internal sealed class ChoiceDialog(
    AppWindow app, string title, IReadOnlyList<string> choices, int used, Action<int> use, Action back
) : Screen(app) {
    public override string Title => title;
    public override string FirstFocus => "choice:" + Math.Max(0, used);

    public override void Back() {
        back();
    }

    public override Control Build() {
        return Column(
            16, Heading(Title, 34),
            Scroll(Column(2, [.. choices.Select((c, i) => Choice("choice:" + i, c, i == used, () => use(i), c))]), 480)
        );
    }
}
