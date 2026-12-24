using Avalonia;
using Avalonia.Controls;

namespace PadShift.Lab.Shell;

/// <summary>A number that eases to its target. A new target takes over from wherever it is.</summary>
/// <remarks>UI thread only. It asks for frames only while it moves, so it costs nothing at rest.</remarks>
internal sealed class Glide
{
    private static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(65);
    private static readonly TimeSpan LongestStep = TimeSpan.FromMilliseconds(50);
    private const double Close = 0.001;
    private readonly Visual _host;
    private readonly Action _moved;
    private TimeSpan? _last;
    private double _target;
    private bool _isRunning;

    /// <param name="host">What is animated. A page that is built again may remove it and put it back.</param>
    /// <param name="moved">Called after every step.</param>
    public Glide(Visual host, double start, Action moved)
    {
        (_host, _moved, Value, _target) = (host, moved, start, start);
        host.AttachedToVisualTree += (_, _) => Run();
    }

    public double Value { get; private set; }

    public void To(double target, bool atOnce)
    {
        _target = target;
        if (atOnce) Step(target);
        else Run();
    }

    private void Run()
    {
        if (_isRunning || Value == _target || TopLevel.GetTopLevel(_host) is not { } top) return;
        _isRunning = true;
        top.RequestAnimationFrame(now =>
        {
            _isRunning = false;
            var passed = _last is { } last && now - last < LongestStep ? now - last : TimeSpan.FromMilliseconds(16);
            _last = now;
            var next = _target + (Value - _target) * Math.Exp(-passed / Pace);
            Step(Math.Abs(next - _target) < Close ? _target : next);
            Run();
        });
    }

    private void Step(double value)
    {
        if (Value == value) return;
        Value = value;
        _moved();
    }
}
