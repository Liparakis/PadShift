using PadShift.Core.Actions;
using PadShift.Core.Session;
using PadShift.Voice.Commands;
using PadShift.Voice.Messages;

namespace PadShift.Lab.Speech;

/// <summary>Turns what is said into typing or into an action, and decides when the microphone may be on.</summary>
/// <remarks>
/// <para><see cref="Start"/> runs on the input thread, and answers arrive on a background one. All fields are guarded
/// by the gate,
/// which is never held while calling out.</para>
/// <para>What was said is untrusted. It chooses one of the actions that exist, by a whole phrase, or is typed as plain
/// text. It is
/// never logged or saved.</para>
/// </remarks>
/// <param name="send">Passes a request to the voice process. Must return at once.</param>
/// <param name="phrases">The commands the user made. They come before what PadShift understands by itself.</param>
/// <param name="now">In seconds, on a clock that only moves forward.</param>
internal sealed class VoiceControl(
    LabSession session,
    IDesktop desktop,
    Action<VoiceRequest> send,
    Func<string?> whyNot,
    Func<IReadOnlyList<CustomAction>> custom,
    Func<IReadOnlyList<OwnPhrase>> phrases,
    Func<double> now
) {
    // A shorter press counts as a tap, after which silence ends it instead of letting go.
    internal const double TapSeconds = 0.35, SecondsToConfirm = 8;
    private const int LongestShown = 40;

    private sealed record Turn(int Id, bool IsDictation, long? Window, double From);

    private readonly Lock _gate = new();
    private Turn? _turn;
    private bool _isHeld, _hasKeyboard;
    private int _lastId;
    private (string Action, double Until)? _unconfirmed;

    /// <summary>What to show for as long as it is true, or null. Follows the microphone itself and not the
    /// button.</summary>
    public string? Standing { get; private set; }

    /// <summary>From the press of the button until the answer.</summary>
    public bool IsBusy {
        get {
            lock (_gate) return _turn is not null;
        }
    }

    /// <summary><see cref="Standing"/> is different now. On any thread.</summary>
    public event Action? Changed;

    /// <summary>The button was pressed. A second press while listening ends it.</summary>
    public void Start(bool isDictation) {
        Turn? running;
        string? confirmed = null;
        lock (_gate) {
            running = _turn;
            if (running is null && !isDictation && _unconfirmed is { } waiting && now() <= waiting.Until)
                confirmed = waiting.Action;
            _unconfirmed = null;
        }

        if (running is not null) send(new VoiceRequest(running.Id, VoiceRequestKind.Finish));
        else if (confirmed is not null) session.Do(confirmed);
        else if (whyNot() is { } reason) session.Announce(reason);
        else Listen(isDictation);
    }

    /// <summary>Follows the button and what PadShift is doing. Call it often, on any thread. Costs nothing while
    /// nobody speaks.</summary>
    public void Update() {
        VoiceRequestKind? kind = null;
        int id;
        lock (_gate) {
            if (_turn is not { } turn) return;
            id = turn.Id;
            var isClosed = turn.IsDictation && _hasKeyboard && session.View.Keyboard is null;
            _hasKeyboard |= session.View.Keyboard is not null;
            if (isClosed || session.View.State != SessionState.Running) {
                kind = VoiceRequestKind.Cancel;
                End();
            } else if (_isHeld && !session.Requests.IsHeld) {
                _isHeld = false;
                kind = now() - turn.From < TapSeconds ? VoiceRequestKind.FinishAfterSilence : VoiceRequestKind.Finish;
            }
        }

        if (kind is not { } asked) return;
        send(new VoiceRequest(id, asked));
        if (asked == VoiceRequestKind.Cancel) Changed?.Invoke();
    }

    public void Receive(VoiceEvent answer) {
        Turn turn;
        lock (_gate) {
            if (_turn is not { } running || running.Id != answer.Id) return;
            turn = running;
            // Together with the turn, so a late answer cannot bring back the sign of one that was cancelled.
            if (answer.Kind == VoiceEventKind.Listening)
                Standing = Texts.Of(turn.IsDictation ? "voice.listening" : "voice.listening_for_a_command");
            else if (answer.Kind == VoiceEventKind.Thinking) Standing = Texts.Of("voice.one_moment");
            else End();
        }

        Changed?.Invoke();
        if (answer.Kind == VoiceEventKind.Final) {
            // Looked up here, so the input thread does not have to.
            var action = turn.IsDictation ? null : ActionFor(answer.Text);
            session.Requests.Post(() => Deliver(turn, answer.Text, action));
        } else if (answer.Kind == VoiceEventKind.Failed)
            session.Announce(
                Texts.Of(
                    answer.Problem switch {
                        VoiceProblem.NoMicrophone => "voice.no_microphone",
                        VoiceProblem.NothingHeard => "voice.nothing_heard",
                        VoiceProblem.NoModel => "voice.not_downloaded",
                        VoiceProblem.GraphicsCardFailed => "voice.the_graphics_card_stopped",
                        _ => "voice.it_did_not_work",
                    }
                )
            );
    }

    private void Listen(bool isDictation) {
        Turn turn;
        lock (_gate) {
            (_isHeld, _hasKeyboard) = (true, false);
            _turn = turn = new Turn(++_lastId, isDictation, desktop.GetActiveWindow()?.Id, now());
        }

        send(new VoiceRequest(turn.Id, VoiceRequestKind.Listen));
    }

    private string? ActionFor(string said) =>
        new PhraseBook(phrases().Select(p => (p.Phrase, p.Action))).Find(said) ?? new PhraseBook(
        [
            .. custom().Select(a => (a.Name, a.Id)),
            .. SpokenPhrases.All,
            .. BuiltInActions.All
                             .Where(a => a.Id is not (BuiltInActions.Nothing or BuiltInActions.Dictate
                                 or BuiltInActions.VoiceCommand)
                             ).Select(a => (a.Name, a.Id)),
        ]
    ).Find(said);

    // On the input thread.
    private void Deliver(Turn turn, string text, string? action) {
        if (turn.IsDictation) Type(turn, text);
        // Said for the window that was in front then. "Close tab" must not reach another one.
        else if (action is not null && desktop.GetActiveWindow()?.Id != turn.Window)
            session.Announce(Texts.Of("voice.another_window_is_in_front_now"));
        else if (action is null) session.Announce(Texts.Of("voice.no_action_for", Shorten(text)));
        else if (!NeedsConfirming(action, custom().FirstOrDefault(a => a.Id == action))) session.Do(action);
        else {
            lock (_gate) _unconfirmed = (action, now() + SecondsToConfirm);
            session.Announce(
                Texts.Of(
                    "voice.press_again_for",
                    BuiltInActions.Find(action)?.Name ?? custom().FirstOrDefault(a => a.Id == action)?.Name ?? ""
                )
            );
        }
    }

    private void Type(Turn turn, string text) {
        // Closing the keyboard means never mind.
        if (session.View.Keyboard is null) return;
        if (turn.Window is null || desktop.GetActiveWindow()?.Id != turn.Window)
            session.Announce(Texts.Of("voice.another_window_is_in_front"));
        else if (desktop.IsTextFieldPrivate) session.Announce(Texts.Of("voice.not_typed_here"));
        // Without control characters, so speech can never press Enter or Tab.
        else session.Say(string.Concat(text.Select(c => char.IsControl(c) ? ' ' : c)) + " ");
    }

    /// <summary>For what cannot be taken back, or does more than its name says.</summary>
    /// <param name="own">The action, if the user made it.</param>
    public static bool NeedsConfirming(string action, CustomAction? own) =>
        action == BuiltInActions.CloseWindow || own is { IsScript: true } or { Kind: ActionKind.Sequence };

    private static string Shorten(string text) => text.Length <= LongestShown ? text : text[..LongestShown] + "…";

    // Only with the gate held.
    private void End() => (_turn, Standing) = (null, null);
}
