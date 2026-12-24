using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;
using PadShift.Core.Typing;

namespace PadShift.Core.Tests.Typing;

public class KeyboardStyleTests
{
    private static SessionHarness Typing(KeyboardStyle style)
    {
        var lab = new SessionHarness(Abilities.Jumps);
        lab.Tap(PadButtons.Y);
        while (lab.Lab.View.Keyboard!.Style != style) lab.Tap(PadButtons.View);
        lab.Log.Clear();
        return lab;
    }

    private static Vector2 Way(int place, float length = 1) =>
        new Vector2((float)Math.Sin(place * Math.PI / 4), -(float)Math.Cos(place * Math.PI / 4)) * length;

    // Types letters the way a user would: point with the stick, press, let go.
    private static void TypeRadial(SessionHarness lab, string text)
    {
        foreach (var letter in text)
        {
            var (group, place) = (from g in Enumerable.Range(0, 8) from p in Enumerable.Range(0, 4)
                                  where RadialKeys.At(g, p, false) is { } code && FakeDesktop.Letter(code) == letter select (g, p)).First();
            lab.Hold(new PadState { LeftStick = Way(group) }, 0.03);
            lab.Hold(new PadState { LeftStick = Way(group), Buttons = RadialKeys.Buttons[place] }, 0.03);
            lab.Idle(0.2);
        }
    }

    [Fact]
    public void ViewGoesThroughTheStylesAndTheChoiceStaysForTheNextTime()
    {
        var lab = Typing(KeyboardStyle.TwoSticks);
        lab.Tap(PadButtons.B);
        Assert.Null(lab.Lab.View.Keyboard);
        lab.Tap(PadButtons.Y);
        Assert.Equal(KeyboardStyle.TwoSticks, lab.Lab.View.Keyboard!.Style);
        lab.Tap(PadButtons.View);
        lab.Tap(PadButtons.View);
        Assert.Equal(KeyboardStyle.OneByOne, lab.Lab.View.Keyboard!.Style);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void EachStickAndTriggerTypesItsOwnHalf()
    {
        var lab = Typing(KeyboardStyle.TwoSticks);
        lab.Hold(new PadState { LeftTrigger = 1 }, 0.1);
        lab.Hold(new PadState { RightTrigger = 1 }, 0.1);
        lab.Idle(0.05);

        // Both hands at once, in the far corners.
        var corners = new PadState { LeftStick = new Vector2(-0.71f, 0.71f), RightStick = new Vector2(0.71f, -0.71f) };
        lab.Hold(corners, 0.5);
        lab.Hold(corners with { LeftTrigger = 1, RightTrigger = 1 }, 0.1);
        Assert.Equal(["type d", "type k", "type |", "type ="], lab.Log);
    }

    [Fact]
    public void TwoSticksReachEveryKeyWithLettersNumbersAndSigns()
    {
        var lab = Typing(KeyboardStyle.TwoSticks);
        var seen = new HashSet<(int, int)>();
        for (var length = 0f; length <= 1; length += 0.1f)
        {
            for (var turn = 0.0; turn < 2 * Math.PI; turn += 0.1)
            {
                var stick = new Vector2((float)Math.Cos(turn), (float)Math.Sin(turn)) * length;
                lab.Hold(new PadState { LeftStick = stick, RightStick = stick }, 0.1);
                seen.Add(lab.Lab.View.Keyboard!.Left);
                seen.Add(lab.Lab.View.Keyboard!.Right);
            }
        }

        Assert.Equal(KeyboardLayout.CharacterRows * KeyboardLayout.Columns, seen.Count);
        Assert.Empty(lab.Log);
    }

    [Fact]
    public void PullingATriggerHoldsTheKeyThatWasAimedAt()
    {
        var lab = Typing(KeyboardStyle.TwoSticks);
        lab.Hold(new PadState(), 0.02);
        lab.Hold(new PadState { RightTrigger = 0.3f, RightStick = new Vector2(0.4f, 0) }, 0.02);
        lab.Hold(new PadState { RightTrigger = 0.8f, RightStick = new Vector2(0.4f, 0) }, 0.02);
        Assert.Equal(["type k"], lab.Log);
    }

    [Theory]
    [InlineData(KeyboardStyle.TwoSticks)]
    [InlineData(KeyboardStyle.Radial)]
    public void FingersHaveSpaceAndDeleteAndNothingMovesOrScrolls(KeyboardStyle style)
    {
        var lab = Typing(style);
        var (pointer, window) = (lab.Desktop.PointerPosition, lab.Desktop.Window);
        lab.Tap(PadButtons.RightBumper);
        lab.Hold(new PadState { Buttons = PadButtons.LeftBumper, LeftStick = new Vector2(1, 0), RightStick = style == KeyboardStyle.TwoSticks ? new Vector2(1, 0) : default }, 0.05);
        lab.Idle(0.2);
        lab.Tap(PadButtons.Left);
        lab.Tap(PadButtons.Down);
        Assert.Equal(["Space", "Backspace", "Left", "NextLanguage"], lab.Log);
        Assert.Equal((pointer, window), (lab.Desktop.PointerPosition, lab.Desktop.Window));
    }

    [Fact]
    public void RadialTypesLettersNumbersAndCapitals()
    {
        var lab = Typing(KeyboardStyle.Radial);
        TypeRadial(lab, "hey");
        lab.Hold(new PadState { LeftStick = Way(0), LeftTrigger = 1 }, 0.03);
        lab.Hold(new PadState { LeftStick = Way(0), LeftTrigger = 1, Buttons = PadButtons.X }, 0.03);
        lab.Idle(0.2);
        lab.Hold(new PadState { LeftStick = Way(0), RightTrigger = 1 }, 0.03);
        lab.Hold(new PadState { LeftStick = Way(0), RightTrigger = 1, Buttons = PadButtons.A }, 0.03);
        Assert.Equal(["type h", "type e", "type y", "type A", "type 4"], lab.Log);
    }

    [Fact]
    public void ALetterPressedJustAfterTheStickSpringsBackCountsAndDoesNotClose()
    {
        var lab = Typing(KeyboardStyle.Radial);
        lab.Hold(new PadState { LeftStick = Way(0) }, 0.05);
        lab.Idle(0.06);
        lab.Hold(new PadState { Buttons = PadButtons.B }, 0.03);
        lab.Idle(0.2);
        Assert.Equal(["type c"], lab.Log);
        Assert.NotNull(lab.Lab.View.Keyboard);
        lab.Tap(PadButtons.B);
        Assert.Null(lab.Lab.View.Keyboard);
    }

    [Fact]
    public void RadialHasEveryLetterOnceAndEveryCharacterKeySomewhere()
    {
        var letters = Enumerable.Range(0, 32).Select(i => RadialKeys.At(i / 4, i % 4, false)!.Value).ToList();
        Assert.Equal("abcdefghijklmnopqrstuvwxyz", string.Concat(letters.Take(26).Select(FakeDesktop.Letter)));
        Assert.Equal(letters.Count, letters.Distinct().Count());
        var all = letters.Concat(Enumerable.Range(0, 32).Select(i => RadialKeys.At(i / 4, i % 4, true) ?? 0)).ToHashSet();
        Assert.All(KeyboardLayout.Rows.SelectMany(r => r).Where(k => k.Kind == KeyKind.Character), k => Assert.Contains(k.ScanCode, all));
    }

    [Theory]
    [InlineData(KeyboardStyle.TwoSticks)]
    [InlineData(KeyboardStyle.Radial)]
    public void UpFinishesTheWord(KeyboardStyle style)
    {
        var lab = Typing(KeyboardStyle.Radial);
        TypeRadial(lab, "tomo");
        while (lab.Lab.View.Keyboard!.Style != style) lab.Tap(PadButtons.View);
        lab.Tap(PadButtons.Up);
        Assert.Equal("text rrow ", lab.Log[^1]);
        lab.Tap(PadButtons.Up);
        Assert.Equal("text rrow ", lab.Log[^1]);
        Assert.Equal(5, lab.Log.Count);
    }

    [Fact]
    public void AFullPushGoesOverTheKeysOneByOneAndFasterAtAHigherSpeed()
    {
        var lab = Typing(KeyboardStyle.TwoSticks);
        var push = new PadState { RightStick = new Vector2(1, 0) };
        List<int> Cross()
        {
            var passed = new List<int>();
            for (var i = 0; i < 2000 && lab.Lab.View.Keyboard!.Right.Index < KeyboardLayout.Columns - 1; i++)
            {
                lab.Hold(push);
                passed.Add(lab.Lab.View.Keyboard!.Right.Index);
            }

            lab.Idle(2);
            return passed;
        }

        var normal = Cross();
        Assert.Equal([7, 8, 9, 10, 11], normal.Distinct());
        lab.Lab.KeyboardChoice = lab.Lab.KeyboardChoice with { StickSpeed = KeyboardChoice.Slowest };
        Assert.True(Cross().Count > 2 * normal.Count);
        lab.Lab.KeyboardChoice = lab.Lab.KeyboardChoice with { StickSpeed = KeyboardChoice.Fastest };
        Assert.True(Cross().Count < 0.7 * normal.Count);
    }

    [Fact]
    public void ViewWithUpAndDownChangesTheSpeedAndNothingElse()
    {
        var lab = Typing(KeyboardStyle.TwoSticks);
        var (start, abilities) = (lab.Lab.KeyboardChoice.StickSpeed, lab.Lab.Abilities);
        Chord(PadButtons.Down);
        Assert.Equal(start - 1, lab.Lab.View.Keyboard!.StickSpeed);
        for (var i = 0; i < 20; i++) Chord(PadButtons.Up);
        Assert.Equal(new KeyboardChoice(KeyboardStyle.TwoSticks, KeyboardChoice.Fastest), lab.Lab.KeyboardChoice);
        Assert.Equal(abilities, lab.Lab.Abilities);
        Assert.Empty(lab.Log);

        void Chord(PadButtons way)
        {
            lab.Hold(new PadState { Buttons = PadButtons.View }, 0.02);
            lab.Hold(new PadState { Buttons = PadButtons.View | way }, 0.02);
            lab.Idle(0.05);
        }
    }
}
