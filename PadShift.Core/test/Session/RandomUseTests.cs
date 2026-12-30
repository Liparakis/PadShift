using System.Numerics;
using PadShift.Core.Actions;
using PadShift.Core.Discovery;
using PadShift.Core.Geometry;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Fixtures;

namespace PadShift.Core.Tests.Session;

/// <summary>
///     Presses anything for minutes of simulated time, with random profiles, windows and interruptions, and checks what
///     always has to hold: nothing stays pressed, and the user gets control back. A seed that fails, fails again.
/// </summary>
public class RandomUseTests {
    private const int Runs = 12, Steps = 250, MostSteps = 4;
    private const double LongestWait = 0.4;
    private const PadButtons Stop = PadButtons.View | PadButtons.Menu;

    private static readonly PadControl[] Buttons = [.. PadControls.All.Where(ControlMap.CanRun)];

    // Some of them play a sequence of others, and one of those asks for itself.
    private const string Sequence = "user:action/sequence";
    private static readonly string[] Actions = [
        .. BuiltInActions.All.Select(a => a.Id), .. Enumerable.Range(0, 9).Select(i => Sequence + i)
    ];

    public static TheoryData<int> Seeds => [.. Enumerable.Range(1, Runs)];

    [Theory]
    [MemberData(nameof(Seeds))]
    public void NothingStaysPressedAndControlAlwaysComesBack(int seed) {
        var user = new User(seed);
        for (var step = 0; step < Steps; step++) {
            user.DoAnything();
            switch (user.Next(40)) {
                case 0:
                    user.LetGo();
                    break;
                case 1:
                    user.Unplug();
                    break;
                case 2:
                    user.PauseAndResume();
                    break;
            }
        }

        user.StartOver();
    }

    private sealed class User {
        private readonly SessionHarness _lab = new(Abilities.Magnet | Abilities.Slowdown | Abilities.Jumps);
        private readonly Random _random;
        private int _checked;
        private bool _isDown;
        private PadState _pad;

        public User(int seed) {
            _random = new Random(seed);
            _lab.Lab.ActionRequested += action => {
                if (action.StartsWith(Sequence, StringComparison.Ordinal)) _lab.Lab.Play(action, AnySequence());
            };
            _lab.Desktop.Limit = p => Vector2.Clamp(p, Vector2.Zero, new Vector2(1999, 999));
            _lab.Desktop.Others.AddRange([new OpenWindow(2, "Two"), new OpenWindow(3, "Three")]);
            _lab.Discovery.Current = SessionHarness.MakeScene(
                [.. Enumerable.Range(0, 30).Select(i => SessionHarness.MakeTarget($"t{i}", 60 + i % 6 * 300, 80 + i / 6 * 170))]
            );
        }

        public int Next(int most) {
            return _random.Next(most);
        }

        public void DoAnything() {
            switch (Next(25)) {
                case 4:
                    _lab.Lab.Requests.Post(() => _lab.Lab.Say("said"));
                    break;
                case 0:
                    ChangeProfile();
                    break;
                case 1:
                    ChangeSurroundings();
                    break;
                case 2:
                    _lab.Sleep(Next(2) == 0 ? 0.3 : 4000);
                    break;
                case 3:
                    _lab.Lab.Do(Any(Actions));
                    break;
                default:
                    _pad = AnyPad();
                    break;
            }

            _lab.Hold(_pad, Any([0.004, 0.02, 0.06, 0.2, 0.7]));
            CheckButtons();
        }

        // Without anything held, nothing may go on by itself, once a sequence is over.
        public void LetGo() {
            _pad = default;
            _lab.Hold(_pad, 1 + MostSteps * (LongestWait + ActionSequence.Gap));
            CheckButtons();
            Assert.False(_isDown, "The mouse button is still held.");
            CheckNothingHappens(_pad, 3);
        }

        public void Unplug() {
            _lab.Hold(null);
            CheckButtons();
            Assert.False(_isDown, "The mouse button is held without a controller.");
            CheckNothingHappens(null, 1);
        }

        /// <summary>The stop gesture works whatever else is held, and whatever the profile says.</summary>
        public void PauseAndResume() {
            _lab.Desktop.IsFullscreenAppActive = false;
            _lab.Hold(_pad with { Buttons = _pad.Buttons & ~Stop });
            var before = _lab.Lab.View.State;
            _lab.Hold(_pad with { Buttons = _pad.Buttons | Stop }, 1.1);
            CheckButtons();
            Assert.NotEqual(before, _lab.Lab.View.State);
            if (before != SessionState.Running) return;
            Assert.Equal(SessionState.Stopped, _lab.Lab.View.State);
            Assert.False(_isDown, "The mouse button is held while PadShift is stopped.");
            for (var i = 0; i < 5; i++) CheckNothingHappens(AnyPad() with { Buttons = PadButtons.A | PadButtons.LeftBumper }, 0.2);
            _lab.Lab.ToggleStopped();
        }

        /// <summary>After all of it, a new controller with the usual profile clicks and moves as ever.</summary>
        public void StartOver() {
            if (_lab.Lab.View.State == SessionState.Stopped) _lab.Lab.ToggleStopped();
            _lab.Lab.Settings = StarterProfile.Settings;
            _lab.Lab.IsAppInFront = _lab.Lab.IsRecording = _lab.Desktop.IsFullscreenAppActive = false;
            _lab.Discovery.Check = CheckResult.Confirmed;
            _lab.Hold(null, 0.1);
            _lab.Idle(1);
            CheckButtons();
            var from = _lab.Desktop.PointerPosition;
            _lab.Hold(new PadState { LeftStick = new Vector2(from.X > 1000 ? -1 : 1, 0) }, 0.3);
            Assert.NotEqual(from, _lab.Desktop.PointerPosition);
            _lab.Idle(1);
            _lab.Log.Clear();
            _lab.Hold(new PadState { RightTrigger = 1 }, 0.1);
            _lab.Idle(1);
            Assert.Equal(["Primary down", "Primary up"], _lab.Log);
        }

        private ActionSequence AnySequence() {
            return new ActionSequence(
                [
                    .. Enumerable.Range(0, 1 + Next(MostSteps)).Select(_ => new SequenceStep(
                            Any(Actions), (int) (Next(2) * LongestWait * 1000)
                        )
                    )
                ]
            );
        }

        private T Any<T>(IReadOnlyList<T> list) {
            return list[Next(list.Count)];
        }

        private float Pull() {
            return Next(3) == 0 ? (float) _random.NextDouble() : 0;
        }

        private Vector2 Stick() {
            return Next(3) != 0
                ? Vector2.Zero
                : new Vector2(_random.NextSingle() * 2 - 1, _random.NextSingle() * 2 - 1);
        }

        // Some buttons stay held from the reading before, as fingers do.
        private PadState AnyPad() {
            var buttons = _pad.Buttons & (PadButtons) Next(1 << 14);
            for (var i = Next(3); i > 0; i--) buttons |= (PadButtons) (1 << Next(14));
            return new PadState {
                Buttons = buttons, LeftStick = Stick(), RightStick = Stick(), LeftTrigger = Pull(), RightTrigger = Pull()
            };
        }

        private void ChangeProfile() {
            var controls = Next(3) == 0 ? ControlMap.Default : StarterProfile.Settings.Controls;
            for (var i = Next(12); i > 0; i--) {
                var control = Any(Buttons);
                var gesture = new PadGesture((GestureKind) Next(2), control);
                controls = Next(4) switch {
                    0 => controls.WithAction(control, Any(Actions)),
                    1 when controls.Allows(control, gesture.Kind) => controls.WithGesture(gesture, Any(Actions)),
                    2 when PadCombo.Of([control, Any(Buttons)]) is { } combo => controls.WithCombo(combo, Any(Actions)),
                    3 when !PadControls.IsExtra(control) => controls.Assign(control, Any(ControlMap.SameKind(control))),
                    _ => controls
                };
            }

            var settings = StarterProfile.Settings with { Controls = controls };
            for (var i = Next(8); i > 0; i--) {
                var parameter = Any(ParameterCatalog.All);
                settings = parameter.Set(
                    settings, parameter.Minimum + _random.NextDouble() * (parameter.Maximum - parameter.Minimum)
                );
            }

            _lab.Lab.Settings = settings;
        }

        private void ChangeSurroundings() {
            _lab.Lab.IsAppInFront = Next(6) == 0;
            _lab.Lab.IsRecording = Next(12) == 0;
            _lab.Desktop.IsFullscreenAppActive = Next(8) == 0;
            _lab.Desktop.IsWindowBusy = Next(6) == 0;
            _lab.Desktop.IsTextFieldPrivate = Next(4) == 0;
            _lab.Discovery.Check = Any([CheckResult.Confirmed, CheckResult.Pending, CheckResult.Changed]);
            _lab.Desktop.Window = Next(5) == 0
                ? null
                : new ActiveWindow(1 + Next(3), new PixelRect(100, 100, 900, 700), Next(4) == 0);
        }

        private void CheckNothingHappens(PadState? pad, double seconds) {
            var (count, pointer, bounds) = (_lab.Log.Count, _lab.Desktop.PointerPosition, _lab.Desktop.LastBounds);
            _lab.Hold(pad, seconds);
            Assert.Equal([], _lab.Log.Skip(count));
            Assert.Equal((pointer, bounds), (_lab.Desktop.PointerPosition, _lab.Desktop.LastBounds));
        }

        // Every press has exactly one release, and nothing is pressed twice.
        private void CheckButtons() {
            var other = "";
            for (; _checked < _lab.Log.Count; _checked++) {
                var entry = _lab.Log[_checked];
                if (entry.StartsWith("Primary ", StringComparison.Ordinal)) {
                    Assert.Equal(_isDown ? "Primary up" : "Primary down", entry);
                    _isDown = !_isDown;
                } else if (entry.EndsWith(" down", StringComparison.Ordinal)) other = entry[..^5];
                else if (entry.EndsWith(" up", StringComparison.Ordinal)) {
                    Assert.Equal(other, entry[..^3]);
                    other = "";
                }
            }

            Assert.Equal("", other);
            Assert.True(float.IsFinite(_lab.Desktop.PointerPosition.LengthSquared()));
        }
    }
}
