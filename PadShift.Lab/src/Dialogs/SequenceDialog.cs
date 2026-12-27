using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Actions;
using PadShift.Core.Session;
using PadShift.Lab.Actions;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;

namespace PadShift.Lab.Dialogs;

/// <summary>Puts actions in a row: the steps on the left, and every action for the chosen step on the right.</summary>
/// <param name="slot">Where the sequence is wanted.</param>
/// <param name="existing">The sequence to change, or null for a new one.</param>
/// <remarks>The steps live in this screen until they are saved, so it opens itself again after every step.</remarks>
internal sealed class SequenceDialog(AppWindow app, ActionSlot slot, CustomAction? existing = null)
    : BindingBoard(app, Prefix + "0") {
    private const string Prefix = "step:";
    private static readonly int[] Waits = [0, 200, 500, 1000, 2000, 3000, 5000, ActionSequence.LongestWaitMs];

    private readonly List<SequenceStep> _steps = [.. ActionSequence.Parse(existing?.Target)?.Steps ?? []];
    private bool _isChanged;
    private bool _mayDiscard;

    public override string Title => existing?.Name ?? Texts.Of("sequence.several_in_a_row");

    private double Side => IsPage ? 420 : 296;
    private int Chosen => IndexOf(Target);

    protected override bool IsTarget(string id) {
        return id.StartsWith(Prefix, StringComparison.Ordinal);
    }

    // Nothing is left of the steps.
    public override bool Handle(AppCommand command, string focus) {
        return command == AppCommand.Left && IsTarget(focus) || base.Handle(command, focus);
    }

    protected override void Leave() {
        if (_isChanged && !_mayDiscard) {
            _mayDiscard = true;
            App.Toast(Texts.Of("sequence.not_saved_go_back_again"));
        } else slot.Back();
    }

    protected override ActionSlot SlotOf(string target) {
        var at = IndexOf(target);
        var current = at < _steps.Count ? _steps[at].Action : null;
        return new ActionSlot(
            Texts.Of("sequence.step", at + 1), () => Text($"{at + 1}", 30), current, Put, () => App.Open(this)
        ) {
            Now = current is null ? Nothing : App.Actions.NameOf(current),
            Reset = current is null ? null : Texts.Of("sequence.remove_this_step"),
            Hidden = BuiltInActions.QuickMenu,
            IsStep = true
        };

        void Put(string? action) {
            if (action is null) {
                if (at < _steps.Count) _steps.RemoveAt(at);
            } else if (at < _steps.Count) _steps[at] = _steps[at] with { Action = action };
            else {
                // The next one follows at once.
                _steps.Add(new SequenceStep(action, 0));
                Target = Prefix + Math.Min(at + 1, ActionSequence.MostSteps - 1);
            }

            Changed();
            App.Open(this);
        }
    }

    protected override Control BuildTargets() {
        var cards = Column(6);
        for (var i = 0; i < Math.Min(_steps.Count + 1, ActionSequence.MostSteps); i++) cards.Children.Add(Card(i));

        var side = Column(
            14, Column(3, Heading(Title, 28), Text(Texts.Of("sequence.for", slot.Title), 16, Theme.Quiet)),
            new ScrollViewer { MaxHeight = 330, Content = cards }
        );
        if (Chosen < _steps.Count) {
            var wait = Array.IndexOf(Waits, Waits.Last(w => w <= _steps[Chosen].WaitMs));
            side.Children.Add(
                Column(
                    8,
                    Row(
                        8, Tool("earlier", Texts.Of("sequence.move_up"), Chosen > 0, () => Move(-1)),
                        Tool("later", Texts.Of("sequence.move_down"), Chosen < _steps.Count - 1, () => Move(1))
                    ),
                    Row(
                        8, Tool("less", Texts.Of("sequence.wait_less"), wait > 0, () => Wait(Waits[wait - 1])),
                        Tool(
                            "more", Texts.Of("sequence.wait_longer"), wait < Waits.Length - 1,
                            () => Wait(Waits[wait + 1])
                        )
                    )
                )
            );
        }

        if (_steps.Count > 0)
            side.Children.Add(Row(0, Button("save", ButtonLook.Action, Texts.Of("common.save"), Save)));
        side.Width = Side;
        return side;
    }

    private static int IndexOf(string target) {
        return int.Parse(
            target.AsSpan(Prefix.Length), CultureInfo.InvariantCulture
        );
    }

    private ActionButton Card(int at) {
        var id = Prefix + at;
        var isNew = at == _steps.Count;
        var name = isNew ? Texts.Of("sequence.add_a_step") : App.Actions.NameOf(_steps[at].Action);
        var wait = isNew || _steps[at].WaitMs == 0
            ? ""
            : Texts.Of("sequence.after_s", $"{_steps[at].WaitMs / 1000.0:0.#}");
        var face = Row(
            12, Text($"{at + 1}", 15, Theme.Quiet),
            new IconView(isNew ? Icons.Add : ActionIcons.PathOf(_steps[at].Action), 20),
            Text(name, 17, isNew ? Theme.Quiet : 1)
        );
        if (wait.Length > 0) face.Children.Add(Text(wait, 14, Theme.Quiet));
        return new ActionButton(
            id, ButtonLook.Item, Theme, face, () => Choose(id), Texts.Of("sequence.step_2", at + 1, name, wait)
        ) {
            IsFilled = true, IsOpen = id == Target, Padding = new Thickness(14, 9),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
    }

    // Stays where it is when there is nothing to do, so the focus never jumps away.
    private ActionButton Tool(string id, string name, bool isUseful, Action press) {
        var button = Button(
            id, ButtonLook.Action, name, () => {
                if (isUseful) press();
            }
        );
        button.Opacity = isUseful ? 1 : 0.35;
        return button;
    }

    private void Move(int by) {
        var at = Chosen;
        (_steps[at], _steps[at + by]) = (_steps[at + by], _steps[at]);
        Target = Prefix + (at + by);
        Changed();
        App.Draw(by < 0 ? "earlier" : "later");
    }

    private void Wait(int milliseconds) {
        var isLonger = milliseconds > _steps[Chosen].WaitMs;
        _steps[Chosen] = _steps[Chosen] with { WaitMs = milliseconds };
        Changed();
        App.Draw(isLonger ? "more" : "less");
    }

    private void Changed() {
        (_isChanged, _mayDiscard) = (true, false);
    }

    private void Save() {
        var target = new ActionSequence([.. _steps]).ToString();
        if (existing is not null) {
            App.Actions.Change(existing.Id, target);
            slot.Back();
            return;
        }

        var suggestion = string.Join(", ", _steps.Select(s => App.Actions.NameOf(s.Action)));
        App.Open(
            new NameDialog(
                App, Texts.Of("common.name_your_action"), UserActions.Shorten(suggestion).TrimEnd(',', ' '),
                UserActions.NameProblem, name => {
                    if (App.Actions.Add(name, ActionKind.Sequence, target) is not { } action) return "";
                    slot.Put(action.Id);
                    return null;
                }, () => App.Open(this), Texts.Of("sequence.for", slot.Title)
            )
        );
    }
}
