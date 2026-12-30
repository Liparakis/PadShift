using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using PadShift.Core.Actions;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Platform.Windows.Actions;

/// <summary>Carries out custom actions. Scripts and programs run on their own, with the same rights as
/// PadShift.</summary>
/// <param name="scripts">The folder with the script files.</param>
/// <param name="report">Tells the user what went wrong. Called from any thread.</param>
/// <remarks>
///     Nothing runs inside PadShift, so a script can neither block the controller nor crash it. See
///     <c>docs/ACTIONS.md</c>.
/// </remarks>
public sealed class ActionRunner(WindowsDesktop desktop, string scripts, Action<string> report) {
    private const int MostRunning = 8;
    private const int LongestOutput = 500;
    private const int FirstWithScripts = 10;
    private static readonly TimeSpan LongestRead = TimeSpan.FromSeconds(30);
    private readonly ConcurrentDictionary<Process, bool> _started = [];
    private int _running;

    /// <summary>How many scripts that an action started still run. On any thread.</summary>
    public int Running => _started.Count;

    /// <summary>Ends them all, with everything they started. For one that hangs. On any thread.</summary>
    public void StopScripts() {
        foreach (var process in _started.Keys) {
            if (!_started.TryRemove(process, out _)) continue;
            // What it started is only found while the process is not disposed, which its end would do.
            process.EnableRaisingEvents = false;
            End(process);
            Interlocked.Decrement(ref _running);
            process.Dispose();
        }
    }

    /// <summary>Returns at once. Input thread only, since keys must not mix with the session's own input.</summary>
    public void Run(CustomAction action) {
        if (action.Kind != ActionKind.Keys) ThreadPool.QueueUserWorkItem(_ => Start(action, false));
        else if (!desktop.PressKeys(action.Target))
            report(Texts.Of("action_runner.these_keys_are_not_known", action.Name));
    }

    /// <summary>Runs a script in a window that stays open, so its output and errors can be read.</summary>
    public void Try(CustomAction action) {
        ThreadPool.QueueUserWorkItem(_ => Start(action, true));
    }

    /// <summary>Runs a script and returns the start of what it printed, or nothing when it failed. Waits for
    /// it.</summary>
    /// <remarks>Reports nothing, since it runs again and again. One that takes too long is ended.</remarks>
    public string Read(CustomAction action) {
        if (!action.IsScript || !File.Exists(Path.Combine(scripts, action.Target))) return "";
        if (Interlocked.Increment(ref _running) > MostRunning) {
            Interlocked.Decrement(ref _running);
            return "";
        }

        try {
            if (CommandFor(action) is not { } command) return "";
            // Programs of the console otherwise print in the old character set of the country.
            var info = new ProcessStartInfo("cmd.exe", $"/d /s /c \"chcp 65001>nul & {command}\"") {
                WorkingDirectory = scripts, CreateNoWindow = true, RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            using var process = Process.Start(info)!;
            using var limit = new Timer(_ => End(process), null, LongestRead, Timeout.InfiniteTimeSpan);
            var output = new char[LongestOutput];
            var length = process.StandardOutput.ReadBlock(output);
            // Nobody reads the rest, so it would wait forever.
            if (length == LongestOutput) End(process);
            process.WaitForExit();
            return new string(output, 0, length).Trim();
        } catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException) {
            return "";
        } finally {
            Interlocked.Decrement(ref _running);
        }

    }

    private static void End(Process process) {
        try {
            process.Kill(true);
        } catch (Exception e) when (e is Win32Exception or InvalidOperationException or AggregateException) {
            // It ended by itself.
        }
    }

    /// <summary>Mutes the microphone, or turns it on again, and says which. Returns at once.</summary>
    public void ToggleMicrophone() {
        ThreadPool.QueueUserWorkItem(_ => {
                try {
                    report(
                        Microphone.Toggle()
                            ? Texts.Of("action_runner.all_microphones_muted")
                            : Texts.Of("action_runner.microphone_on")
                    );
                } catch (Exception e) when (e is COMException or InvalidCastException) {
                    report(Texts.Of("action_runner.the_microphone_could_not_be"));
                }
            }
        );
    }

    /// <summary>Plays sound through the next speakers or headphones, and says which. Returns at once.</summary>
    public void ChangeSoundOutput() {
        ThreadPool.QueueUserWorkItem(_ => {
                try {
                    report(
                        SoundOutput.Next() is { } name
                            ? Texts.Of("action_runner.sound", name)
                            : Texts.Of("action_runner.there_is_no_other_sound")
                    );
                } catch (Exception e) when (e is COMException or InvalidCastException) {
                    report(Texts.Of("action_runner.the_sound_output_could_not"));
                }
            }
        );
    }

    /// <summary>Makes the app in front louder or quieter, or mutes it, and says how loud it is. Returns at
    /// once.</summary>
    /// <param name="by">How much louder, or 0 to mute it or turn it on again. The full volume is 1.</param>
    public void ChangeAppVolume(float by) {
        if (desktop.AppInFront is not { } app) return;
        ThreadPool.QueueUserWorkItem(_ => {
                try {
                    var volume = by == 0 ? null : AppVolume.Change(app, by);
                    var isMuted = by == 0 ? AppVolume.ToggleMute(app) : null;
                    report(
                        volume is { } loud
                            ? Texts.Of("action_runner.this_app", Math.Round(loud * 100))
                            : isMuted is { } muted
                                ? muted
                                    ? Texts.Of("action_runner.this_app_is_muted")
                                    : Texts.Of("action_runner.this_app_is_on")
                                : Texts.Of("action_runner.this_app_plays_no_sound")
                    );
                } catch (Exception e) when (e is COMException or InvalidCastException) {
                    report(Texts.Of("action_runner.the_volume_of_this_app"));
                }
            }
        );
    }

    private void Start(CustomAction action, bool isTrial) {
        try {
            if (!action.IsScript) {
                using var opened = Process.Start(new ProcessStartInfo(action.Target) { UseShellExecute = true });
                return;
            }

            if (!File.Exists(Path.Combine(scripts, action.Target)))
                report(Texts.Of("action_runner.the_script_file_is_missing", action.Name));
            else if (CommandFor(action) is not { } command) {
                report(
                    action.Kind == ActionKind.Bash
                        ? Texts.Of("action_runner.bash_scripts_need_git_for")
                        : Texts.Of("action_runner.c_scripts_need_the_net")
                );
            } else StartScript(action, command, isTrial);
        } catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException) {
            report(Texts.Of("action_runner.could_not_start", action.Name));
        }
    }

    private void StartScript(CustomAction action, string command, bool isTrial) {
        // With /s, cmd removes only the outer quotes, so the inner ones survive.
        var info = new ProcessStartInfo("cmd.exe", $"/d /s {(isTrial ? "/k" : "/c")} \"{command}\"") {
            WorkingDirectory = scripts, UseShellExecute = isTrial, CreateNoWindow = !isTrial
        };
        if (isTrial) {
            using var window = Process.Start(info);
            return;
        }

        if (Interlocked.Increment(ref _running) > MostRunning) {
            Interlocked.Decrement(ref _running);
            report(Texts.Of("action_runner.did_not_start_scripts_are", action.Name, MostRunning));
            return;
        }

        var process = new Process { StartInfo = info, EnableRaisingEvents = true };
        process.Exited += (_, _) => {
            // One that the user stopped did not fail, and is already counted out.
            if (!_started.TryRemove(process, out _)) return;
            Interlocked.Decrement(ref _running);
            if (process.ExitCode != 0)
                report(Texts.Of("action_runner.failed_with_code", action.Name, process.ExitCode));
            process.Dispose();
        };
        try {
            _started[process] = true;
            process.Start();
        } catch {
            // One that the user stopped at this very moment is already counted out.
            if (_started.TryRemove(process, out _)) Interlocked.Decrement(ref _running);
            process.Dispose();
            throw;
        }
    }

    // The file name is made by PadShift from letters and digits, so it needs no escaping.
    private static string? CommandFor(CustomAction action) {
        return action.Kind switch {
            ActionKind.Cmd => $@".\{action.Target}",
            ActionKind.Bash => FindBash() is { } bash ? $"\"{bash}\" {action.Target}" : null,
            _ => FindOnPath("dotnet.exe") is { } dotnet && CanRunSource(Path.GetDirectoryName(dotnet)!)
                ? $"dotnet run {action.Target}"
                : null
        };
    }

    /// <summary>Whether .NET in that folder has the SDK that a C# script needs. PadShift itself only needs the
    /// runtime, which has the same dotnet.exe.</summary>
    internal static bool CanRunSource(string folder) {
        // Some tools put a stand-in on the path, which says nothing about where .NET is.
        if (!Directory.Exists(Path.Combine(folder, "host"))) return true;
        var sdks = Path.Combine(folder, "sdk");
        return Directory.Exists(sdks) && Directory.EnumerateDirectories(sdks).Any(d =>
            int.TryParse(Path.GetFileName(d).Split('.')[0], out var major) && major >= FirstWithScripts
        );
    }

    // Not the bash.exe of Windows itself, which starts Linux and cannot open these files by the same path.
    private static string? FindBash() {
        var folders = new List<string?> {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Git"),
            Path.GetDirectoryName(Path.GetDirectoryName(FindOnPath("git.exe")))
        };
        return folders.OfType<string>().Select(f => Path.Combine(f, @"bin\bash.exe")).FirstOrDefault(File.Exists);
    }

    private static string? FindOnPath(string program) {
        return (Environment.GetEnvironmentVariable("PATH") ?? "")
               .Split(
                   Path.PathSeparator,
                   StringSplitOptions.RemoveEmptyEntries |
                   StringSplitOptions.TrimEntries
               )
               .Select(folder => Path.Combine(folder.Trim('"'), program))
               .FirstOrDefault(File.Exists);
    }
}
