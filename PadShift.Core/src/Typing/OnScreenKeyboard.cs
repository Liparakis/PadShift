using System.Numerics;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;

namespace PadShift.Core.Typing;

/// <summary>PadShift's own keyboard. While it is open the pointer stays where it is. See <see cref="KeyboardStyle"/> for how keys are chosen.</summary>
/// <remarks>
/// It types into the app in front, which never loses the focus. The word being typed is kept only in memory, only to
/// suggest its ending, and is dropped with the word. In a password field it is not kept at all. Input thread only, except <see cref="View"/>, which is immutable.
/// </remarks>
/// <param name="talk">Asks for what the user says next, which comes back through <see cref="Say"/>.</param>
internal sealed class OnScreenKeyboard(IDesktop desktop, Action talk) {
    private enum Shift {
        Off,
        Once,
        Locked
    }

    // All that a view is made of. Compared on every reading, so a view is only made when something in it changed.
    private readonly record struct Shown(
        (int, int) At,
        bool IsShifted,
        Shift Shift,
        string[] Words,
        double PressedAt,
        KeyboardChoice Choice,
        Vector2 Place,
        KeyboardOption? Option,
        int Tool,
        (int, int) Left,
        (int, int) Right,
        int? Group,
        bool IsNumbers,
        bool IsGreek
    );

    private const double StickThreshold = 0.5;
    private const double ShiftDepth = 0.5;
    private const int LongestWord = 32;

    private const string GreekAccent = "\u0384";

    // A group stays chosen this long after the stick springs back, so a letter pressed a moment late still counts.
    private const double GroupSeconds = 0.12;

    // After a pause the sticks go on from where they were instead of leaping.
    private const double LongestStep = 0.05;
    private static readonly (int Row, int Index) FirstKey = (2, 4);

    private readonly DirectionRepeater _repeater = new();
    private volatile KeyboardChoice _choice = KeyboardChoice.Default;
    private readonly KeyboardOptions _options = new();
    private Vector2 _place;
    private double _updatedAt;
    private readonly HalfAim _left = new(isRight: false);
    private readonly HalfAim _right = new(isRight: true);
    private readonly TriggerSwitch _leftTrigger = new();
    private int? _group;
    private double _groupUntil;
    private bool _isNumbers;

    private (int Row, int Index) _at = FirstKey;

    // Kept while moving up and down, so passing a wide key does not lose the column.
    private double _column;
    private Shift _shift;
    private bool _isShiftHeld;
    private string _word = "";
    private string[] _words = [];
    private double _pressedAt;

    private double _nextRepeat;

    // An accent key was typed. It belongs to the next letter.
    private bool _hasAccent;
    private bool _hasPressed;

    private Shown _shown;

    public bool IsOpen => View is not null;
    public KeyboardView? View { get; private set; }

    /// <summary>View opens the options that change it. Safe from any thread, so the app can save it.</summary>
    public KeyboardChoice Choice {
        get => _choice;
        set => _choice = value;
    }

    private KeyboardStyle Style => _choice.Style;

    /// <summary>Whether the right stick types or moves the keyboard, so it cannot scroll.</summary>
    public bool NeedsRightStick => IsOpen && (Style == KeyboardStyle.TwoSticks || _options.Chosen is not null);

    private bool IsShifted => _isShiftHeld || _shift != Shift.Off;

    public void Open() {
        desktop.WatchTextField(true);
        (_at, _shift, _isShiftHeld, _pressedAt) = (FirstKey, Shift.Off, false, double.NegativeInfinity);
        _column = KeyboardLayout.Rows[_at.Row][_at.Index].Center;
        _repeater.Reset();
        _leftTrigger.Reset();
        _group = null;
        _isNumbers = false;
        SetWord("");
        Show();
    }

    public void Close() {
        View = null;
        desktop.WatchTextField(false);
        _options.Close();
        SetWord("");
    }

    /// <summary>Types what was said. A word that was begun before is over then.</summary>
    public void Say(string text) {
        desktop.TypeText(text);
        SetWord("");
    }

    /// <param name="isPulled">True when the trigger that clicks was just pulled. It types too.</param>
    /// <returns>True when a key was pressed.</returns>
    public bool Update(
        LayerArbiter input,
        bool isPulled,
        Vector2 left,
        Vector2 right,
        in PadState reading,
        double now,
        LabSettings settings
    ) {
        const InputLayer layer = InputLayer.Base;
        _hasPressed = false;
        var seconds = Math.Clamp(now - _updatedAt, 0, LongestStep);
        var reach = seconds * _choice.KeysPerSecond;
        _updatedAt = now;
        if (_options.Chosen is not null) {
            UpdateOptions(input, left, right, reading.LeftTrigger, seconds, now, settings);
            Show();
            return _hasPressed;
        }

        if (_word.Length > 0 && desktop.IsTextFieldPrivate) SetWord("");
        _isShiftHeld = Style != KeyboardStyle.TwoSticks && reading.LeftTrigger >= ShiftDepth;
        switch (Style) {
            case KeyboardStyle.OneByOne:
                var held = input.HeldButtons(layer) & PadButtons.DPad;
                if (held == 0) held = DirectionOf(left);
                if (_repeater.Update(
                        held, now, settings.RepeatDelayMs / 1000, settings.RepeatIntervalMs / 1000,
                        settings.RepeatAcceleration, settings.RepeatFastestMs / 1000
                    ) is { } step) Step(step.Direction);
                if (isPulled || input.Pressed(layer, PadButtons.A)) PressSelected(now);
                break;
            case KeyboardStyle.TwoSticks:
                var wasDown = _leftTrigger.IsDown;
                _leftTrigger.Update(reading.LeftTrigger, settings.ClickPressPoint, settings.ClickReleasePoint);
                var isLeftPulled = _leftTrigger.IsDown && !wasDown;
                _left.Update(left, reading.LeftTrigger, isLeftPulled, reach);
                _right.Update(right, reading.RightTrigger, isPulled, reach);
                if (isLeftPulled) PressKey(_left.At, now);
                if (isPulled) PressKey(_right.At, now);
                break;
            default:
                TypeRadial(input, left, reading.RightTrigger, now);
                break;
        }

        // While a group is chosen, the four main buttons are its letters.
        if (_group is null) UpdateMainButtons(input, now, settings);
        if (Style == KeyboardStyle.OneByOne) {
            RepeatWith(input, PadButtons.LeftBumper, KeyKind.Left, now, settings);
            RepeatWith(input, PadButtons.RightBumper, KeyKind.Right, now, settings);
        } else UpdateFreeHands(input, now, settings);

        if (input.Released(layer, PadButtons.Menu)) Press(KeyKind.Enter, now);
        if (input.Pressed(layer, PadButtons.LeftStick)) Press(KeyKind.Shift, now);
        if (input.Pressed(layer, PadButtons.RightStick)) Press(KeyKind.Talk, now);
        if (input.Pressed(layer, PadButtons.View)) _options.Open();
        if (IsOpen) Show();
        return _hasPressed;
    }

    private void UpdateMainButtons(LayerArbiter input, double now, LabSettings settings) {
        RepeatWith(input, PadButtons.X, KeyKind.Backspace, now, settings);
        if (input.Pressed(InputLayer.Base, PadButtons.Y)) Press(KeyKind.Space, now);
        if (input.Pressed(InputLayer.Base, PadButtons.B)) Press(KeyKind.Close, now);
    }

    // The thumbs are busy, so the fingers get the most frequent keys. The D-pad has what is needed less.
    private void UpdateFreeHands(LayerArbiter input, double now, LabSettings settings) {
        const InputLayer layer = InputLayer.Base;
        RepeatWith(input, PadButtons.LeftBumper, KeyKind.Backspace, now, settings);
        if (input.Pressed(layer, PadButtons.RightBumper)) Press(KeyKind.Space, now);
        RepeatWith(input, PadButtons.Left, KeyKind.Left, now, settings);
        RepeatWith(input, PadButtons.Right, KeyKind.Right, now, settings);
        if (input.Pressed(layer, PadButtons.Down)) Press(KeyKind.Language, now);
        if (input.Pressed(layer, PadButtons.Up) && _words.Length > 0) TypeWord(0, now);
    }

    private void RepeatWith(LayerArbiter input, PadButtons button, KeyKind key, double now, LabSettings settings) {
        var isPressed = input.Pressed(InputLayer.Base, button);
        if (!isPressed && (!input.Held(InputLayer.Base, button) || now < _nextRepeat)) return;
        Press(key, now);
        _nextRepeat = now + (isPressed ? settings.RepeatDelayMs : settings.RepeatFastestMs) / 1000;
    }

    private void TypeRadial(LayerArbiter input, Vector2 stick, double depth, double now) {
        _isNumbers = depth >= ShiftDepth;
        if (stick.Length() >= StickThreshold) (_group, _groupUntil) = (EightWays.Of(stick, _group), now + GroupSeconds);
        else if (now > _groupUntil) _group = null;
        if (_group is not { } group) return;
        for (var place = 0; place < RadialKeys.Buttons.Count; place++) {
            if (input.Pressed(InputLayer.Base, RadialKeys.Buttons[place]) &&
                RadialKeys.At(group, place, _isNumbers, IsGreek()) is { } code) TypeCharacter(code, now);
        }
    }

    private bool IsGreek() => Style == KeyboardStyle.Radial &&
                              RadialKeys.IsGreek(desktop.CharacterOf(RadialKeys.KeyOfA, false));

    private void UpdateOptions(
        LayerArbiter input,
        Vector2 left,
        Vector2 right,
        double leftDepth,
        double seconds,
        double now,
        LabSettings settings
    ) {
        // Followed here too, so a trigger held while the options close does not type.
        _leftTrigger.Update(leftDepth, settings.ClickPressPoint, settings.ClickReleasePoint);
        var before = _choice;
        var tool = _options.Chosen == KeyboardOption.Edit && input.Pressed(InputLayer.Base, PadButtons.A)
            ? KeyboardOptions.Tools[_options.Tool]
            : (DesktopKey?) null;
        _choice = _options.Update(input, left, right, before, _place, seconds, now, settings);
        _hasPressed = _choice with { Place = before.Place } != before;
        if (tool is { } key) Send(key, now);
        if (_choice.Style == before.Style) return;
        _group = null;
        _isNumbers = false;
    }

    // Away from the pointer, which is usually on the text field.
    private void FindPlace() {
        if (_choice.Place is { } chosen) {
            _place = chosen;
            return;
        }

        var pointer = desktop.PointerPosition;
        var area = desktop.WorkAreaAt(pointer);
        _place = new Vector2(0.5f, pointer.Y < (area.Top + area.Bottom) / 2f ? 1 : 0);
    }

    public static PadButtons DirectionOf(Vector2 stick) => stick.Length() < StickThreshold ? PadButtons.None
        : Math.Abs(stick.X) > Math.Abs(stick.Y) ? stick.X > 0 ? PadButtons.Right : PadButtons.Left
        : stick.Y > 0 ? PadButtons.Down : PadButtons.Up;

    private void Step(Direction direction) {
        if (direction is Direction.Left or Direction.Right) {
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

    private double CenterOf((int Row, int Index) at) => at.Row >= 0
        ? KeyboardLayout.Rows[at.Row][at.Index].Center
        : (at.Index + 0.5) * KeyboardLayout.Columns / WordList.Most;

    private void PressSelected(double now) {
        if (_at.Row < 0) TypeWord(_at.Index, now);
        else PressKey(_at, now);
    }

    private void TypeWord(int index, double now) {
        // Words are found without their accents, so the start may have to be written again.
        var (word, same) = (_words[index], 0);
        while (same < _word.Length && char.ToLowerInvariant(_word[same]) == word[same]) same++;
        if (same == 0 && char.IsUpper(_word[0])) word = char.ToUpperInvariant(word[0]) + word[1..];
        for (var i = same; i < _word.Length; i++) desktop.PressKey(DesktopKey.Backspace);
        desktop.TypeText(word[same..] + " ");
        SetWord("");
        Pressed(now);
    }

    private void PressKey((int Row, int Index) at, double now) {
        var key = KeyboardLayout.Rows[at.Row][at.Index];
        if (key.Kind == KeyKind.Character) TypeCharacter(key.ScanCode, now);
        else Press(key.Kind, now);
    }

    private void TypeCharacter(int scanCode, double now) {
        var typed = desktop.CharacterOf(scanCode, IsShifted);
        desktop.TypeKey(scanCode, IsShifted);
        if (_shift == Shift.Once) _shift = Shift.Off;
        Pressed(now);
        if (typed == GreekAccent) {
            _hasAccent = true;
            return;
        }

        if (_hasAccent && typed is [var plain]) typed = WordList.WithAccent(plain)?.ToString();
        SetWord(
            typed is [var letter] && (char.IsLetter(letter) || (letter == '\'' && _word.Length > 0)) &&
            _word.Length < LongestWord
                ? _word + typed
                : ""
        );
    }

    private void Press(KeyKind kind, double now) {
        switch (kind) {
            case KeyKind.Shift:
                _shift = _shift == Shift.Locked ? Shift.Off : _shift + 1;
                Pressed(now);
                break;
            case KeyKind.Backspace:
                var left = _word.Length > 0 ? _word[..^1] : "";
                Send(DesktopKey.Backspace, now);
                SetWord(left);
                break;
            case KeyKind.Talk:
                Pressed(now);
                talk();
                break;
            case KeyKind.Close:
                Close();
                _hasPressed = true;
                break;
            default:
                Send(
                    kind switch {
                        KeyKind.Language => DesktopKey.NextLanguage,
                        // As on every keyboard, Shift selects.
                        KeyKind.Left => IsShifted ? DesktopKey.SelectLeft : DesktopKey.Left,
                        KeyKind.Right => IsShifted ? DesktopKey.SelectRight : DesktopKey.Right,
                        KeyKind.Enter => DesktopKey.Enter,
                        _ => DesktopKey.Space,
                    }, now
                );
                break;
        }
    }

    private void Send(DesktopKey key, double now) {
        desktop.PressKey(key);
        SetWord("");
        Pressed(now);
    }

    private void Pressed(double now) => (_pressedAt, _hasPressed) = (now, true);

    private void SetWord(string word) {
        _hasAccent = false;
        if (desktop.IsTextFieldPrivate) word = "";
        _word = word;
        var words = WordList.Complete(word);
        if (words.Length > 0 || _words.Length > 0) _words = words;

        // The words above the keys changed, so none of them stays selected by accident.
        if (_at.Row < 0) (_at, _column) = (FirstKey, KeyboardLayout.Rows[FirstKey.Row][FirstKey.Index].Center);
    }

    private void Show() {
        FindPlace();
        var shown = new Shown(
            _at, IsShifted, _shift, _words, _pressedAt, _choice, _place, _options.Chosen, _options.Tool, _left.At,
            _right.At, _group, _isNumbers, IsGreek()
        );
        if (View is not null && shown == _shown) return;
        _shown = shown;
        View = new KeyboardView(_at.Row, _at.Index, IsShifted, _shift == Shift.Locked, _words, _pressedAt) {
            Style = Style, StickSpeed = _choice.StickSpeed, Place = _place, Option = _options.Chosen, Left = _left.At,
            Right = _right.At, Group = _group, IsNumbers = _isNumbers,
            IsGreek = shown.IsGreek, Tool = _options.Tool, Size = _choice.Size, Opacity = _choice.Opacity,
        };
    }
}
