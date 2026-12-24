using System.Numerics;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;

namespace PadShift.Core.Typing;

/// <summary>PadShift's own keyboard. While it is open, the left stick and D-pad choose keys and the pointer stays where it is.</summary>
/// <remarks>
/// It types into the app in front, which never loses the focus. The word being typed is kept only in memory, only to
/// suggest its ending, and is dropped with the word. Input thread only, except <see cref="View"/>, which is immutable.
/// </remarks>
internal sealed class OnScreenKeyboard(IDesktop desktop)
{
    private enum Shift { Off, Once, Locked }

    private const double StickThreshold = 0.5;
    private const double ShiftDepth = 0.5;
    private const int LongestWord = 32;
    private static readonly (int Row, int Index) FirstKey = (2, 4);

    private readonly DirectionRepeater _repeater = new();
    private (int Row, int Index) _at = FirstKey;
    // Kept while moving up and down, so passing a wide key does not lose the column.
    private double _column;
    private Shift _shift;
    private bool _isShiftHeld;
    private string _word = "";
    private string[] _words = [];
    private double _pressedAt;
    private double _nextErase;
    private bool _hasPressed;

    public bool IsOpen => View is not null;
    public KeyboardView? View { get; private set; }

    private bool IsShifted => _isShiftHeld || _shift != Shift.Off;

    public void Open()
    {
        (_at, _shift, _isShiftHeld, _pressedAt) = (FirstKey, Shift.Off, false, double.NegativeInfinity);
        _column = KeyboardLayout.Rows[_at.Row][_at.Index].Center;
        _repeater.Reset();
        SetWord("");
        Show();
    }

    public void Close()
    {
        View = null;
        SetWord("");
    }

    /// <param name="isPulled">True when the trigger that clicks was just pulled. It types too.</param>
    /// <param name="shiftDepth">How far the other trigger is pulled. Deep enough means Shift.</param>
    /// <returns>True when a key was pressed.</returns>
    public bool Update(LayerArbiter input, bool isPulled, Vector2 stick, double shiftDepth, double now, LabSettings settings)
    {
        const InputLayer layer = InputLayer.Base;
        _hasPressed = false;
        _isShiftHeld = shiftDepth >= ShiftDepth;
        var held = input.HeldButtons(layer) & PadButtons.DPad;
        if (held == 0) held = DirectionOf(stick);
        if (_repeater.Update(held, now, settings.RepeatDelayMs / 1000, settings.RepeatIntervalMs / 1000, settings.RepeatAcceleration, settings.RepeatFastestMs / 1000) is { } step) Step(step.Direction);

        if (isPulled || input.Pressed(layer, PadButtons.A)) PressSelected(now);
        if (input.Pressed(layer, PadButtons.X)) Erase(settings.RepeatDelayMs);
        else if (input.Held(layer, PadButtons.X) && now >= _nextErase) Erase(settings.RepeatFastestMs);
        if (input.Pressed(layer, PadButtons.Y)) Press(KeyKind.Space, now);
        if (input.LeftBumperTapped) Press(KeyKind.Left, now);
        if (input.Pressed(layer, PadButtons.RightBumper)) Press(KeyKind.Right, now);
        if (input.Released(layer, PadButtons.Menu)) Press(KeyKind.Enter, now);
        if (input.Pressed(layer, PadButtons.LeftStick)) Press(KeyKind.Shift, now);
        if (input.Pressed(layer, PadButtons.RightStick)) Send(DesktopKey.Delete, now);
        if (input.ViewTapped) desktop.PressKey(DesktopKey.SwitchWindows);
        if (input.Pressed(layer, PadButtons.B)) Press(KeyKind.Close, now);
        if (IsOpen) Show();
        return _hasPressed;

        void Erase(double waitMs)
        {
            Press(KeyKind.Backspace, now);
            _nextErase = now + waitMs / 1000;
        }
    }

    private static PadButtons DirectionOf(Vector2 stick) => stick.Length() < StickThreshold ? PadButtons.None
        : Math.Abs(stick.X) > Math.Abs(stick.Y) ? stick.X > 0 ? PadButtons.Right : PadButtons.Left
        : stick.Y > 0 ? PadButtons.Down : PadButtons.Up;

    private void Step(Direction direction)
    {
        if (direction is Direction.Left or Direction.Right)
        {
            var count = _at.Row < 0 ? _words.Length : KeyboardLayout.Rows[_at.Row].Count;
            _at.Index = (_at.Index + (direction == Direction.Right ? 1 : count - 1)) % count;
            _column = CenterOf(_at);
            return;
        }

        var top = _words.Length > 0 ? -1 : 0;
        var row = _at.Row + (direction == Direction.Down ? 1 : -1);
        if (row < top) row = KeyboardLayout.Rows.Count - 1;
        else if (row == KeyboardLayout.Rows.Count) row = top;
        var length = row < 0 ? _words.Length : KeyboardLayout.Rows[row].Count;
        _at = (row, Enumerable.Range(0, length).MinBy(i => Math.Abs(CenterOf((row, i)) - _column)));
    }

    private double CenterOf((int Row, int Index) at) => at.Row >= 0 ? KeyboardLayout.Rows[at.Row][at.Index].Center
        : (at.Index + 0.5) * KeyboardLayout.Columns / WordList.Most;

    private void PressSelected(double now)
    {
        if (_at.Row < 0)
        {
            desktop.TypeText(_words[_at.Index][_word.Length..] + " ");
            SetWord("");
            Pressed(now);
            return;
        }

        var key = KeyboardLayout.Rows[_at.Row][_at.Index];
        if (key.Kind != KeyKind.Character)
        {
            Press(key.Kind, now);
            return;
        }

        var typed = desktop.CharacterOf(key.ScanCode, IsShifted);
        desktop.TypeKey(key.ScanCode, IsShifted);
        SetWord(typed is [var letter] && (char.IsLetter(letter) || (letter == '\'' && _word.Length > 0)) && _word.Length < LongestWord ? _word + typed : "");
        if (_shift == Shift.Once) _shift = Shift.Off;
        Pressed(now);
    }

    private void Press(KeyKind kind, double now)
    {
        switch (kind)
        {
            case KeyKind.Shift:
                _shift = _shift == Shift.Locked ? Shift.Off : _shift + 1;
                Pressed(now);
                break;
            case KeyKind.Backspace:
                var left = _word.Length > 0 ? _word[..^1] : "";
                Send(DesktopKey.Backspace, now);
                SetWord(left);
                break;
            case KeyKind.Close:
                Close();
                _hasPressed = true;
                break;
            default:
                Send(kind switch
                {
                    KeyKind.Language => DesktopKey.NextLanguage,
                    KeyKind.Left => DesktopKey.Left,
                    KeyKind.Right => DesktopKey.Right,
                    KeyKind.Enter => DesktopKey.Enter,
                    _ => DesktopKey.Space,
                }, now);
                break;
        }
    }

    private void Send(DesktopKey key, double now)
    {
        desktop.PressKey(key);
        SetWord("");
        Pressed(now);
    }

    private void Pressed(double now) => (_pressedAt, _hasPressed) = (now, true);

    private void SetWord(string word)
    {
        _word = word;
        var words = WordList.Complete(word);
        if (words.Length > 0 || _words.Length > 0) _words = words;

        // The words above the keys changed, so none of them stays selected by accident.
        if (_at.Row < 0) (_at, _column) = (FirstKey, KeyboardLayout.Rows[FirstKey.Row][FirstKey.Index].Center);
    }

    private void Show()
    {
        var view = new KeyboardView(_at.Row, _at.Index, IsShifted, _shift == Shift.Locked, _words, _pressedAt);
        if (view != View) View = view;
    }
}
