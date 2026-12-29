using System.Numerics;
using PadShift.Core.Actions;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;
using PadShift.Core.Typing;

namespace PadShift.Core.Tests.Typing;

public class OnScreenKeyboardTests {
    private static SessionHarness Typing() {
        var lab = new SessionHarness(Abilities.Jumps);
        lab.Tap(PadButtons.Y);
        Assert.NotNull(lab.Lab.View.Keyboard);
        lab.Log.Clear();
        return lab;
    }

    // Walks to a key the way a user would.
    private static void Type(SessionHarness lab, string text) {
        foreach (var letter in text) {
            var (row, index) = Find(letter);
            for (var i = 0; i < 30 && lab.Lab.View.Keyboard!.Row != row; i++)
                lab.Tap(lab.Lab.View.Keyboard.Row < row ? PadButtons.Down : PadButtons.Up);
            for (var i = 0; i < 30 && lab.Lab.View.Keyboard!.Index != index; i++)
                lab.Tap(lab.Lab.View.Keyboard.Index < index ? PadButtons.Right : PadButtons.Left);
            lab.Tap(PadButtons.A);
        }
    }

    private static (int Row, int Index) Find(char letter) {
        for (var row = 0; row < KeyboardLayout.Rows.Count; row++) {
            for (var i = 0; i < KeyboardLayout.Rows[row].Count; i++) {
                if (KeyboardLayout.Rows[row][i] is { Kind: KeyKind.Character } key &&
                    FakeDesktop.Letter(key.ScanCode) == letter) return (row, i);
            }
        }

        throw new ArgumentException($"No key types {letter}.");
    }

    [Fact]
    public void EveryRowIsFullAndHasNoOverlap() {
        Assert.All(
            KeyboardLayout.Rows, row => {
                Assert.Equal(KeyboardLayout.Columns, row.Sum(k => k.Width));
                Assert.All(row.Zip(row.Skip(1)), pair => Assert.Equal(pair.First.X + pair.First.Width, pair.Second.X));
            }
        );
    }

    [Fact]
    public void LettersAreTypedAndThePointerStaysWhereItIs() {
        var lab = Typing();
        var pointer = lab.Desktop.PointerPosition;
        Type(lab, "hey");
        lab.Hold(new PadState { LeftStick = new Vector2(1, 0) }, 0.1);
        Assert.Equal(["type h", "type e", "type y"], lab.Log);
        Assert.Equal(pointer, lab.Desktop.PointerPosition);
        Assert.Null(lab.Lab.View.Highlight);
    }

    [Fact]
    public void ShiftSelectsAndHoldingKeepsMoving() {
        var lab = Typing();
        lab.Hold(new PadState { LeftTrigger = 1, Buttons = PadButtons.LeftBumper }, 1);
        Assert.True(lab.Log.Count > 3);
        Assert.All(lab.Log, l => Assert.Equal("SelectLeft", l));
    }

    [Fact]
    public void APasswordIsNeitherKeptNorSuggested() {
        var lab = Typing();
        Type(lab, "th");
        Assert.NotEmpty(lab.Lab.View.Keyboard!.Words);
        lab.Desktop.IsTextFieldPrivate = true;
        lab.Idle(0.05);
        Assert.Empty(lab.Lab.View.Keyboard!.Words);
        Type(lab, "the");
        Assert.Empty(lab.Lab.View.Keyboard!.Words);
        lab.Desktop.IsTextFieldPrivate = false;
        Type(lab, "r");
        Assert.Empty(lab.Lab.View.Keyboard!.Words);
    }

    [Fact]
    public void GreekWordsAreFoundWithoutAccentsAndWrittenWithThem() {
        var lab = Typing();
        lab.Desktop.IsGreek = true;
        // Keys of the Latin letters: ε ι μ.
        Type(lab, "eim");
        Assert.Contains("είμαι", lab.Lab.View.Keyboard!.Words);
        for (var i = 0; i < 9 && lab.Lab.View.Keyboard!.Row != -1; i++) lab.Tap(PadButtons.Up);
        for (var i = 0; i < 3 && lab.Lab.View.Keyboard!.Words[lab.Lab.View.Keyboard.Index] != "είμαι"; i++)
            lab.Tap(PadButtons.Right);
        lab.Log.Clear();
        lab.Tap(PadButtons.A);
        Assert.Equal(["Backspace", "Backspace", "text ίμαι "], lab.Log);

        // The accent key and the letter after it are one letter.
        Type(lab, "e;im");
        Assert.Contains("είμαι", lab.Lab.View.Keyboard!.Words);
    }

    [Fact]
    public void ButtonsHaveTheirTypingJobs() {
        var lab = Typing();
        foreach (var button in (PadButtons[]) [
                     PadButtons.X, PadButtons.Y, PadButtons.LeftBumper, PadButtons.RightBumper, PadButtons.Menu
                 ]) lab.Tap(button);
        Assert.Equal(["Backspace", "Space", "Left", "Right", "Enter"], lab.Log);
    }

    [Theory]
    [InlineData(KeyboardStyle.OneByOne)]
    [InlineData(KeyboardStyle.TwoSticks)]
    [InlineData(KeyboardStyle.Radial)]
    public void TheRightStickAsksToTalkAndWhatIsSaidEndsTheWord(KeyboardStyle style) {
        var lab = Typing();
        var asked = new List<string>();
        lab.Lab.ActionRequested += asked.Add;
        Type(lab, "he");
        lab.Lab.KeyboardChoice = lab.Lab.KeyboardChoice with { Style = style };
        lab.Tap(PadButtons.RightStick);
        Assert.Equal([BuiltInActions.Dictate], asked);
        lab.Lab.Say("Hello there. ");
        lab.Idle();
        Assert.Equal("text Hello there. ", lab.Log[^1]);
        // Or finishing the word would erase what was said.
        Assert.Empty(lab.Lab.View.Keyboard!.Words);
    }

    // The first is a plain press, the second a hold beside a tap that does its usual job.
    [Theory]
    [InlineData(PadControl.DPadUp, PadButtons.Up, false)]
    [InlineData(PadControl.X, PadButtons.X, true)]
    public void TypeByVoiceOpensTheKeyboardAndItsButtonKeepsIt(PadControl control, PadButtons button, bool isHold) {
        var lab = new SessionHarness();
        var map = lab.Lab.Settings.Controls;
        lab.Lab.Settings = lab.Lab.Settings.WithControls(
            isHold
                ? map.WithGesture(new PadGesture(GestureKind.Hold, control), BuiltInActions.Dictate)
                : map.WithAction(control, BuiltInActions.Dictate)
        );
        lab.Idle();
        var asked = new List<string>();
        lab.Lab.ActionRequested += asked.Add;
        for (var i = 1; i <= 2; i++) {
            lab.Hold(new PadState { Buttons = button }, 2);
            Assert.NotNull(lab.Lab.View.Keyboard);
            Assert.True(lab.Lab.Requests.IsHeld);
            lab.Idle(0.1);
            Assert.False(lab.Lab.Requests.IsHeld);
            Assert.Equal(i, asked.Count);
        }

        // No arrow, no right click, and no Backspace.
        Assert.Empty(lab.Log);
        lab.Tap(PadButtons.Menu);
        lab.Tap(PadButtons.X);
        Assert.Equal(["Enter", "Backspace"], lab.Log);
    }

    [Fact]
    public void ShiftWorksHeldOnceAndLocked() {
        var lab = Typing();
        lab.Hold(new PadState { LeftTrigger = 1 }, 0.05);
        lab.Hold(new PadState { LeftTrigger = 1, Buttons = PadButtons.A }, 0.05);
        lab.Idle(0.05);
        lab.Tap(PadButtons.A);
        lab.Tap(PadButtons.LeftStick);
        lab.Tap(PadButtons.A);
        lab.Tap(PadButtons.A);
        lab.Tap(PadButtons.LeftStick);
        lab.Tap(PadButtons.LeftStick);
        Assert.True(lab.Lab.View.Keyboard!.IsLocked);
        lab.Tap(PadButtons.A);
        lab.Tap(PadButtons.A);
        Assert.Equal(["type G", "type g", "type G", "type g", "type G", "type G"], lab.Log);
    }

    [Fact]
    public void ASuggestionFinishesTheWordAndNothingIsKept() {
        var lab = Typing();
        Type(lab, "tomo");
        Assert.Equal("tomorrow", Assert.Single(lab.Lab.View.Keyboard!.Words));
        while (lab.Lab.View.Keyboard!.Row >= 0) lab.Tap(PadButtons.Up);
        lab.Tap(PadButtons.A);
        Assert.Equal("text rrow ", lab.Log[^1]);
        Assert.Empty(lab.Lab.View.Keyboard!.Words);

        // A word that no list knows is never suggested later.
        Type(lab, "zqxjk");
        lab.Tap(PadButtons.Y);
        Type(lab, "zqx");
        Assert.Empty(lab.Lab.View.Keyboard!.Words);
    }

    [Fact]
    public void TheUsersOwnWordsComeFirstAndAreWrittenAsTheyAre() {
        var words = new WordList();
        words.UseOwn(["# tomato", "", "TomTom 9120", "tomboy", "tomorrow", "to\u0007m", "tom", new string('t', 40)]);
        Assert.Equal(4, words.OwnCount);
        Assert.Equal(["TomTom", "tomboy", "tomorrow"], words.Complete("tom"));
        words.UseOwn([]);
        Assert.Equal(["tomorrow"], words.Complete("tomo"));

        var lab = Typing();
        lab.Words.UseOwn(["TomTom"]);
        Type(lab, "tomt");
        while (lab.Lab.View.Keyboard!.Row >= 0) lab.Tap(PadButtons.Up);
        lab.Tap(PadButtons.A);
        Assert.Equal("text TomTom ", lab.Log[^1]);
    }

    [Fact]
    public void ErasingAlsoShortensTheWordBeingGuessed() {
        var lab = Typing();
        Type(lab, "tomx");
        Assert.Empty(lab.Lab.View.Keyboard!.Words);
        lab.Tap(PadButtons.X);
        Assert.Contains("tomorrow", lab.Lab.View.Keyboard!.Words);
    }

    [Fact]
    public void HoldingXKeepsErasingAndStopsWithIt() {
        var lab = Typing();
        lab.Hold(new PadState { Buttons = PadButtons.X }, 1);
        Assert.InRange(lab.Log.Count(l => l == "Backspace"), 8, 20);
        lab.Idle(0.05);
        var count = lab.Log.Count;
        lab.Idle(1);
        Assert.Equal(count, lab.Log.Count);
    }

    [Fact]
    public void ClosingItDoesNotAlsoGoBackAndGivesTheButtonsBack() {
        var lab = Typing();
        lab.Hold(new PadState { Buttons = PadButtons.B }, 1);
        lab.Idle(0.1);
        Assert.Null(lab.Lab.View.Keyboard);
        Assert.Empty(lab.Log);
        lab.Tap(PadButtons.B);
        Assert.Contains("Back down", lab.Log);
    }

    [Fact]
    public void ItClosesWhenTheControllerIsGoneOrPadShiftComesToTheFront() {
        var lab = Typing();
        lab.Hold(null, 0.05);
        Assert.Null(lab.Lab.View.Keyboard);
        lab = Typing();
        lab.Lab.IsAppInFront = true;
        lab.Idle(0.05);
        Assert.Null(lab.Lab.View.Keyboard);
    }

    [Fact]
    public void EveryDirectionAlwaysReachesAKey() {
        var lab = Typing();
        Type(lab, "th");
        var random = new Random(1);
        PadButtons[] ways = [PadButtons.Up, PadButtons.Down, PadButtons.Left, PadButtons.Right];
        for (var i = 0; i < 500; i++) {
            lab.Tap(ways[random.Next(4)]);
            var view = lab.Lab.View.Keyboard!;
            Assert.InRange(view.Index, 0, (view.Row < 0 ? view.Words.Count : KeyboardLayout.Rows[view.Row].Count) - 1);
        }
    }
}
