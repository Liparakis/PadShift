using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using PadShift.Core.Actions;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Platform.Windows.Actions;

/// <summary>Carries out custom actions. Scripts and programs run on their own, with the same rights as PadShift.</summary>
/// <param name="scripts">The folder with the script files.</param>
/// <param name="report">Tells the user what went wrong. Called from any thread.</param>
/// <remarks>Nothing runs inside PadShift, so a script can neither block the controller nor crash it. See <c>docs/ACTIONS.md</c>.</remarks>
public sealed class ActionRunner(WindowsDesktop desktop, string scripts, Action<string> report)
{
    private const int MostRunning = 8;
    private int _running;

    /// <summary>Returns at once. Input thread only, since keys must not mix with the session's own input.</summary>
    public void Run(CustomAction action)
    {
        if (action.Kind != ActionKind.Keys) ThreadPool.QueueUserWorkItem(_ => Start(action, isTrial: false));
        else if (!desktop.PressKeys(action.Target)) report($"{action.Name}: these keys are not known");
    }

    /// <summary>Runs a script in a window that stays open, so its output and errors can be read.</summary>
    public void Try(CustomAction action) => ThreadPool.QueueUserWorkItem(_ => Start(action, isTrial: true));

    /// <summary>Mutes the microphone, or turns it on again, and says which. Returns at once.</summary>
    public void ToggleMicrophone() => ThreadPool.QueueUserWorkItem(_ =>
    {
        try
        {
            report(Microphone.Toggle() ? "All microphones muted" : "Microphone on");
        }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            report("The microphone could not be changed");
        }
    });

    /// <summary>Plays sound through the next speakers or headphones, and says which. Returns at once.</summary>
    public void ChangeSoundOutput() => ThreadPool.QueueUserWorkItem(_ =>
    {
        try
        {
            report(SoundOutput.Next() is { } name ? $"Sound: {name}" : "There is no other sound output");
        }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            report("The sound output could not be changed");
        }
    });

    /// <summary>Makes the app in front louder or quieter, or mutes it, and says how loud it is. Returns at once.</summary>
    /// <param name="by">How much louder, or 0 to mute it or turn it on again. The full volume is 1.</param>
    public void ChangeAppVolume(float by)
    {
        if (desktop.AppInFront is not { } app) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                var volume = by == 0 ? null : AppVolume.Change(app, by);
                var isMuted = by == 0 ? AppVolume.ToggleMute(app) : null;
                report(volume is { } loud ? $"This app: {Math.Round(loud * 100)} %" : isMuted is { } muted ? muted ? "This app is muted" : "This app is on" : "This app plays no sound");
            }
            catch (Exception e) when (e is COMException or InvalidCastException)
            {
                report("The volume of this app could not be changed");
            }
        });
    }

    private void Start(CustomAction action, bool isTrial)
    {
        try
        {
            if (!action.IsScript)
            {
                using var opened = Process.Start(new ProcessStartInfo(action.Target) { UseShellExecute = true });
                return;
            }

            if (!File.Exists(Path.Combine(scripts, action.Target))) report($"{action.Name}: the script file is missing");
            else if (CommandFor(action) is not { } command)
            {
                report(action.Kind == ActionKind.Bash ? "Bash scripts need Git for Windows" : "C# scripts need the .NET 10 SDK");
            }
            else StartScript(action, command, isTrial);
        }
        catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException)
        {
            report($"{action.Name} could not start");
        }
    }

    private void StartScript(CustomAction action, string command, bool isTrial)
    {
        // With /s, cmd removes only the outer quotes, so the inner ones survive.
        var info = new ProcessStartInfo("cmd.exe", $"/d /s {(isTrial ? "/k" : "/c")} \"{command}\"")
        {
            WorkingDirectory = scripts, UseShellExecute = isTrial, CreateNoWindow = !isTrial,
        };
        if (isTrial)
        {
            using var window = Process.Start(info);
            return;
        }

        if (Interlocked.Increment(ref _running) > MostRunning)
        {
            Interlocked.Decrement(ref _running);
            report($"{action.Name} did not start: {MostRunning} scripts are still running");
            return;
        }

        var process = new Process { StartInfo = info, EnableRaisingEvents = true };
        process.Exited += (_, _) =>
        {
            Interlocked.Decrement(ref _running);
            if (process.ExitCode != 0) report($"{action.Name} failed with code {process.ExitCode}");
            process.Dispose();
        };
        try
        {
            process.Start();
        }
        catch
        {
            Interlocked.Decrement(ref _running);
            process.Dispose();
            throw;
        }
    }

    // The file name is made by PadShift from letters and digits, so it needs no escaping.
    private static string? CommandFor(CustomAction action) => action.Kind switch
    {
        ActionKind.Cmd => $@".\{action.Target}",
        ActionKind.Bash => FindBash() is { } bash ? $"\"{bash}\" {action.Target}" : null,
        _ => FindOnPath("dotnet.exe") is null ? null : $"dotnet run {action.Target}",
    };

    // Not the bash.exe of Windows itself, which starts Linux and cannot open these files by the same path.
    private static string? FindBash()
    {
        var folders = new List<string?>
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Git"),
            Path.GetDirectoryName(Path.GetDirectoryName(FindOnPath("git.exe"))),
        };
        return folders.OfType<string>().Select(f => Path.Combine(f, @"bin\bash.exe")).FirstOrDefault(File.Exists);
    }

    private static string? FindOnPath(string program) => (Environment.GetEnvironmentVariable("PATH") ?? "")
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(folder => Path.Combine(folder.Trim('"'), program)).FirstOrDefault(File.Exists);
}
