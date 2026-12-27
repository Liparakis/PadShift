using Avalonia;
using Avalonia.Controls;

namespace PadShift.Lab.Shell;

/// <summary>A number that eases to its target. A new target takes over from wherever it is.</summary>
/// <remarks>UI thread only. It asks for frames only while it moves, so it costs nothing at rest.</remarks>
internal sealed class Glide {
    private const double Close = 0.001;
    private static readonly TimeSpan Usual = TimeSpan.FromMilliseconds(65);
    private static readonly TimeSpan LongestStep = TimeSpan.FromMilliseconds(50);
    private readonly Visual _host;
    private readonly Action _moved;
    private readonly TimeSpan _pace;
    private bool _isRunning;
    private TimeSpan? _last;
    private double _target;

    /// <param name="host">What is animated. A page that is built again may remove it and put it back.</param>
    /// <param name="moved">Called after every step.</param>
    /// <param name="pace">How long it takes to cover about two thirds of the way.</param>
    public Glide(Visual host, double start, Action moved, TimeSpan? pace = null) {
        (_host, _moved, Value, _target, _pace) = (host, moved, start, start, pace ?? Usual);
        host.AttachedToVisualTree += (_, _) => Run();
    }

    public double Value { get; private set; }

    public void To(double target, bool atOnce) {
        _target = target;
        if (atOnce) Step(target);
        else Run();
    }

    private void Run() {
        if (_isRunning || Value == _target || TopLevel.GetTopLevel(_host) is not { } top) return;
        _isRunning = true;
        top.RequestAnimationFrame(now => {
                _isRunning = false;
                var passed = _last is { } last && now - last < LongestStep ? now - last : TimeSpan.FromMilliseconds(16);
                _last = now;
                var next = _target + (Value - _target) * Math.Exp(-passed / _pace);
                Step(Math.Abs(next - _target) < Close ? _target : next);
                Run();
            }
        );
    }

    private void Step(double value) {
        if (Value == value) return;
        Value = value;
        _moved();
    }
}
