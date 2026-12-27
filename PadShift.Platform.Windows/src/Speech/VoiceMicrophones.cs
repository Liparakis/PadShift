using System.Runtime.InteropServices;
using PadShift.Platform.Windows.Actions;

namespace PadShift.Platform.Windows.Speech;

/// <param name="Id">What Windows calls it for good, also after it was unplugged.</param>
public sealed record VoiceMicrophone(string Id, string Name);

/// <summary>Which microphone voice listens with. The voice program reads the choice each time it starts to listen. Nothing here ever turns one on.</summary>
/// <remarks>Safe from any thread. <see cref="Changed"/> is raised on the thread that made the change.</remarks>
public sealed class VoiceMicrophones {
    // The ID on the first line, for the voice program, and the name on the second, for when it is not connected.
    private const string FileName = "microphone.txt";
    private readonly string _file;
    private readonly Func<IReadOnlyList<VoiceMicrophone>> _find;
    private volatile VoiceMicrophone? _chosen;
    private volatile IReadOnlyList<VoiceMicrophone> _connected = [];

    /// <param name="folder">The folder the voice program is started with.</param>
    public VoiceMicrophones(string folder) : this(folder, Connect) {
    }

    internal VoiceMicrophones(string folder, Func<IReadOnlyList<VoiceMicrophone>> find) {
        (_file, _find) = (Path.Combine(folder, FileName), find);
        _chosen = Read();
    }

    public event Action? Changed;

    /// <summary>Null for the one Windows uses.</summary>
    public VoiceMicrophone? Chosen => _chosen;

    /// <summary>What <see cref="Find"/> found last.</summary>
    public IReadOnlyList<VoiceMicrophone> Connected => _connected;

    /// <summary>Looks up which ones there are now. May take a moment, so not for the UI thread.</summary>
    public void Find() {
        try {
            _connected = _find();
        } catch (COMException) {
            // Then only the one Windows uses is offered.
            _connected = [];
        }

        Changed?.Invoke();
    }

    /// <exception cref="IOException">The choice could not be saved, so it stays as it was.</exception>
    /// <exception cref="UnauthorizedAccessException">As above.</exception>
    public void Use(VoiceMicrophone? microphone) {
        if (microphone is null) File.Delete(_file);
        else {
            var unfinished = _file + ".part";
            File.WriteAllText(unfinished, $"{microphone.Id}\n{microphone.Name}");
            File.Move(unfinished, _file, overwrite: true);
        }

        _chosen = microphone;
        Changed?.Invoke();
    }

    private VoiceMicrophone? Read() {
        try {
            return File.Exists(_file) && File.ReadAllText(_file).Split('\n', 2) is [{ Length: > 0 } id, var name]
                ? new VoiceMicrophone(id, name)
                : null;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            return null;
        }
    }

    private static IReadOnlyList<VoiceMicrophone> Connect() =>
        AudioDevices.Microphones().ConvertAll(m => new VoiceMicrophone(AudioDevices.IdOf(m), AudioDevices.NameOf(m)));
}
