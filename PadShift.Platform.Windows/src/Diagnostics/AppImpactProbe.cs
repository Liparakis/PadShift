using System.Diagnostics;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Diagnostics;

/// <param name="CpuMs">Processor time of every process with the app's name, since browsers use many.</param>
/// <param name="LongestStallMs">Longest time the app's window took to answer an empty message.</param>
public readonly record struct AppImpact(double CpuMs, double LongestStallMs, double MemoryMb);

/// <summary>
/// Measures how an app fares over a period. The stall check sends the window an empty message every
/// few milliseconds, which is a small load itself, so it only exists while a measurement runs.
/// </summary>
public sealed class AppImpactProbe : IDisposable
{
    private const int CheckIntervalMs = 5;
    private readonly nint _window;
    private readonly string _process;
    private readonly double _cpuAtStart;
    private readonly Thread _thread;
    private volatile bool _stopping;
    private double _longest;

    private AppImpactProbe(nint window, string process)
    {
        _window = window;
        _process = process;
        _cpuAtStart = Totals().Cpu;
        _thread = new Thread(CheckAnswers) { IsBackground = true, Name = "PadShift impact probe" };
        _thread.Start();
    }

    public string AppName => _process;

    public static AppImpactProbe? Start(long window)
    {
        if (!Win32.IsWindow((nint)window)) return null;
        Win32.GetWindowThreadProcessId((nint)window, out var process);
        return new AppImpactProbe((nint)window, Win32.ProcessName(process));
    }

    public AppImpact Finish()
    {
        _stopping = true;
        _thread.Join();
        var (cpu, memory) = Totals();
        return new AppImpact(cpu - _cpuAtStart, _longest, memory);
    }

    public void Dispose() => _stopping = true;

    private void CheckAnswers()
    {
        const uint abortIfHung = 0x0002;
        while (!_stopping)
        {
            var started = Stopwatch.GetTimestamp();
            Win32.SendMessageTimeoutW(_window, 0, 0, 0, abortIfHung, 2000, out _);
            _longest = Math.Max(_longest, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            Thread.Sleep(CheckIntervalMs);
        }
    }

    private (double Cpu, double Memory) Totals()
    {
        var (cpu, memory) = (0.0, 0.0);
        foreach (var process in Process.GetProcessesByName(_process))
        {
            using (process)
            {
                try
                {
                    cpu += process.TotalProcessorTime.TotalMilliseconds;
                    memory += process.PrivateMemorySize64 / 1048576.0;
                }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // It ended, or belongs to another user.
                }
            }
        }

        return (cpu, memory);
    }
}
