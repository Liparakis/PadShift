using System.Diagnostics;
using System.Text;
using PadShift.Core.Session;
using PadShift.Platform.Windows.Diagnostics;

namespace PadShift.Lab.Measurement;

/// <summary>
///     Compares an app with discovery on and off while the user navigates in it. The two alternate, so
///     that warm-up and other programs affect both equally.
/// </summary>
internal sealed class ImpactComparison(LabSession session) {
    private const int Rounds = 5;
    private static readonly TimeSpan PhaseLength = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

    /// <summary>Runs on the UI thread and yields between phases. Always restores the original setting.</summary>
    public async Task<string> Run(long window, Action<string> progress, CancellationToken stop) {
        var original = session.Settings.DiscoveryEnabled;
        var (with, without) = (new List<Sample>(), new List<Sample>());
        var app = "";
        try {
            for (var phase = 0; phase < Rounds * 2; phase++) {
                // The order flips every round: on off, off on, on off.
                var enabled = (phase + phase / 2) % 2 == 0;
                session.Settings = session.Settings with { DiscoveryEnabled = enabled ? 1 : 0 };
                progress(
                    $"Phase {phase + 1} of {Rounds * 2}: discovery {(enabled ? "on" : "off")}. Keep navigating the same way."
                );
                await Task.Delay(Pause, stop);
                using var probe = AppImpactProbe.Start(window);
                if (probe is null) return "The app's window is gone.";
                app = probe.AppName;
                var own = OwnCpu();
                await Task.Delay(PhaseLength, stop);
                var impact = await Task.Run(probe.Finish, stop);
                (enabled ? with : without).Add(new Sample(impact, OwnCpu() - own));
            }
        } catch (OperationCanceledException) {
            return "Comparison stopped.";
        } finally {
            session.Settings = session.Settings with { DiscoveryEnabled = original };
        }

        var report = new StringBuilder(
            $"{app}, {Rounds} phases of {PhaseLength.TotalSeconds:F0} s each. Median (range).\n"
        );
        Row("App processor time, ms", s => s.App.CpuMs);
        Row("Longest app stall, ms", s => s.App.LongestStallMs);
        Row("App memory, MB", s => s.App.MemoryMb);
        Row("PadShift processor time, ms", s => s.OwnCpuMs);
        return report.ToString();

        void Row(string label, Func<Sample, double> value) {
            report.Append($"{label}\n   off {Describe(without, value)}\n   on  {Describe(with, value)}\n");
        }
    }

    private static string Describe(List<Sample> samples, Func<Sample, double> value) {
        var sorted = samples.Select(value).Order().ToList();
        return $"{sorted[sorted.Count / 2]:F1} ({sorted[0]:F1} to {sorted[^1]:F1})";
    }

    private static double OwnCpu() {
        using var self = Process.GetCurrentProcess();
        return self.TotalProcessorTime.TotalMilliseconds;
    }

    private sealed record Sample(AppImpact App, double OwnCpuMs);
}
