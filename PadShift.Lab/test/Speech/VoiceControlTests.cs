using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Tests.Fixtures;
using PadShift.Lab.Speech;
using PadShift.Voice.Messages;

namespace PadShift.Lab.Tests.Speech;

public class VoiceControlTests {
    private readonly List<CustomAction> _custom = [];
    private readonly SessionHarness _lab = new();
    private readonly List<OwnPhrase> _phrases = [];
    private readonly List<string> _ran = [];
    private readonly List<VoiceRequest> _sent = [];
    private readonly VoiceControl _voice;
    private double _now;

    public VoiceControlTests() {
        _voice = new VoiceControl(
            _lab.Lab, _lab.Desktop, _sent.Add, () => null, () => _custom, () => _phrases, () => _now
        );
        _lab.Lab.ActionRequested += id => {
            if (id is BuiltInActions.Dictate or BuiltInActions.VoiceCommand) _voice.Start(id == BuiltInActions.Dictate);
            else _ran.Add(id);
        };
    }

    private string? Notice => _lab.Lab.View.Notice?.Text;
    private IEnumerable<VoiceRequestKind> Kinds => _sent.Select(r => r.Kind);

    private void Press(bool isDictation, double seconds = 1) {
        _lab.Hold(new PadState { Extras = 1 }, 0.01);
        _lab.Lab.Do(isDictation ? BuiltInActions.Dictate : BuiltInActions.VoiceCommand);
        _voice.Update();
        _now += seconds;
        _lab.Idle();
        _voice.Update();
    }

    private void Say(string text, bool isDictation) {
        _lab.Log.Clear();
        Press(isDictation);
        Answer(VoiceEventKind.Final, text);
        _lab.Idle();
    }

    private void Answer(VoiceEventKind kind, string text = "", VoiceProblem problem = VoiceProblem.None) {
        _voice.Receive(new VoiceEvent(_sent[^1].Id, kind, text, problem));
    }

    [Fact]
    public void LettingGoFinishesAndATapWaitsForSilence() {
        Press(true);
        Assert.Equal([VoiceRequestKind.Listen, VoiceRequestKind.Finish], Kinds);
        Answer(VoiceEventKind.Final, "x");
        _sent.Clear();
        Press(true, 0.1);
        Assert.Equal([VoiceRequestKind.Listen, VoiceRequestKind.FinishAfterSilence], Kinds);
    }

    [Fact]
    public void DictationIsTypedWithoutEnterOrTab() {
        Say("Hello\r\nyou\t!", true);
        Assert.Equal(["text Hello  you ! "], _lab.Log);
    }

    [Fact]
    public void APasswordFieldGetsNothing() {
        _lab.Desktop.IsTextFieldPrivate = true;
        Say("secret", true);
        Assert.Empty(_lab.Log);
        Assert.DoesNotContain("secret", Notice);
    }

    [Fact]
    public void AnotherWindowGetsNothing() {
        Press(true);
        _lab.Desktop.Window = _lab.Desktop.Window!.Value with { Id = 2 };
        Answer(VoiceEventKind.Final, "for the first window");
        _lab.Idle();
        Assert.Empty(_lab.Log);
    }

    [Fact]
    public void ACommandForAnotherWindowDoesNothing() {
        Press(false);
        _lab.Log.Clear();
        _lab.Desktop.Window = _lab.Desktop.Window!.Value with { Id = 2 };
        Answer(VoiceEventKind.Final, "copy");
        _lab.Idle(0.1);
        Assert.Empty(_lab.Log);
        Assert.Equal("Not done: another window is in front now", Notice);
    }

    [Fact]
    public void PausingCancelsAndALateAnswerDoesNothing() {
        Press(true);
        Answer(VoiceEventKind.Listening);
        Assert.NotNull(_voice.Standing);
        _lab.Lab.ToggleStopped();
        _lab.Idle();
        _voice.Update();
        Assert.Equal(VoiceRequestKind.Cancel, Kinds.Last());
        Assert.Null(_voice.Standing);
        Answer(VoiceEventKind.Listening);
        Answer(VoiceEventKind.Final, "too late");
        _lab.Lab.ToggleStopped();
        _lab.Idle(0.1);
        Assert.Null(_voice.Standing);
        Assert.DoesNotContain(_lab.Log, l => l.StartsWith("text"));
    }

    [Fact]
    public void ClosingTheKeyboardStopsListening() {
        Press(true);
        Answer(VoiceEventKind.Listening);
        _lab.Tap(PadButtons.B);
        Answer(VoiceEventKind.Final, "never mind");
        _lab.Idle();
        Assert.Empty(_lab.Log);
        Press(true);
        Answer(VoiceEventKind.Listening);
        _lab.Tap(PadButtons.B);
        _voice.Update();
        Assert.Equal(VoiceRequestKind.Cancel, Kinds.Last());
        Assert.Null(_voice.Standing);
    }

    [Fact]
    public void ACommandOpensNoKeyboard() {
        Press(false);
        Assert.Null(_lab.Lab.View.Keyboard);
    }

    [Fact]
    public void OnlyAWholePhraseRunsAnAction() {
        Say("Copy this.", false);
        Assert.Equal(["Copy"], _lab.Log);
        Say("don't copy this", false);
        Assert.Empty(_lab.Log);
        Say("format c", false);
        Assert.Empty(_lab.Log);
    }

    [Fact]
    public void ClosingAWindowAsksAndTheSecondPressDoesIt() {
        Say("close this window", false);
        Assert.Empty(_lab.Log);
        _sent.Clear();
        _voice.Start(false);
        Assert.Equal(["close"], _lab.Log);
        Assert.Empty(_sent);

        // The question does not stay open.
        Say("close this window", false);
        _now += VoiceControl.SecondsToConfirm + 1;
        _voice.Start(false);
        Assert.Empty(_lab.Log);
    }

    [Fact]
    public void ScriptsAskAndOtherActionsOfTheUserDoNot() {
        _custom.Add(new CustomAction("user:action/1", "Clean up", ActionKind.Cmd, "1.cmd"));
        _custom.Add(new CustomAction("user:action/2", "Open mail", ActionKind.Keys, "ctrl+m"));
        Say("clean up", false);
        Assert.Empty(_ran);
        _voice.Start(false);
        Assert.Equal(["user:action/1"], _ran);
        Say("open mail", false);
        Assert.Equal(["user:action/1", "user:action/2"], _ran);
    }

    [Fact]
    public void APhraseOfTheUserRunsItsActionBeforeAnythingElse() {
        _custom.Add(new CustomAction("user:action/1", "Clean up", ActionKind.CSharp, "1.cs"));
        _phrases.AddRange(
            [
                new OwnPhrase("Movie time!", "padshift:full_screen"), new OwnPhrase("copy", "padshift:paste"),
                new OwnPhrase("tidy", "user:action/1")
            ]
        );
        Say("movie time.", false);
        Assert.Equal(["FullScreen"], _lab.Log);
        Say("Copy", false);
        Assert.Equal(["Paste"], _lab.Log);
        Say("not movie time", false);
        Assert.Empty(_lab.Log);

        // A script asks first, whatever it is called by.
        Say("tidy", false);
        Assert.Empty(_ran);
        _voice.Start(false);
        Assert.Equal(["user:action/1"], _ran);
    }

    [Fact]
    public void AFailureIsSaidAndTheNextPressWorks() {
        Press(true);
        Answer(VoiceEventKind.Failed, problem: VoiceProblem.NoMicrophone);
        _lab.Idle();
        Assert.NotNull(Notice);
        Assert.False(_voice.IsBusy);
        Say("again", true);
        Assert.Equal(["text again "], _lab.Log);
    }
}
