using System.Runtime.InteropServices;

namespace PadShift.Platform.Windows.Actions;

/// <summary>Mutes every microphone of Windows, for every app at once. Never records anything.</summary>
/// <remarks>
///     An app such as Discord can use another microphone than the default one, so muting only that would not be safe.
///     Uses the Core Audio API: https://learn.microsoft.com/windows/win32/coreaudio/endpointvolume-api. May take a moment,
///     so not for the input thread.
/// </remarks>
internal static class Microphone {
    private static readonly Lock Gate = new();

    // Those that were on before, so one the user keeps muted stays that way. Guarded by Gate.
    private static readonly HashSet<string> Muted = [];

    /// <summary>Mutes all, or turns on those it muted when none is on. Returns whether all are muted now.</summary>
    /// <exception cref="COMException">There is no microphone, or one cannot be changed.</exception>
    public static bool Toggle() {
        lock (Gate) {
            var all = Open();
            if (all.Count == 0) throw new COMException(Texts.Of("microphone.there_is_no_microphone"));
            var on = all.Where(m => !IsMuted(m.Volume)).ToList();
            if (on.Count > 0) {
                Muted.Clear();
                foreach (var (id, volume) in on) {
                    volume.SetMute(true, 0);
                    Muted.Add(id);
                }
            } else {
                // After a restart it is not known which ones were on.
                var known = all.Where(m => Muted.Contains(m.Id)).ToList();
                foreach (var (_, volume) in known.Count > 0 ? known : all) volume.SetMute(false, 0);
            }

            return all.TrueForAll(m => IsMuted(m.Volume));
        }
    }

    private static bool IsMuted(IVolume volume) {
        volume.GetMute(out var isMuted);
        return isMuted;
    }

    private static List<(string Id, IVolume Volume)> Open() {
        return AudioDevices.Microphones().ConvertAll(device => {
                device.GetId(out var id);
                return (id, AudioDevices.Open<IVolume>(device));
            }
        );
    }

    // Only the last two are used. The others keep the order of the native interface.
    [ComImport]
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVolume {
        void RegisterControlChangeNotify();
        void UnregisterControlChangeNotify();
        void GetChannelCount();
        void SetMasterVolumeLevel();
        void SetMasterVolumeLevelScalar();
        void GetMasterVolumeLevel();
        void GetMasterVolumeLevelScalar();
        void SetChannelVolumeLevel();
        void SetChannelVolumeLevelScalar();
        void GetChannelVolumeLevel();
        void GetChannelVolumeLevelScalar();
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool isMuted, nint context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool isMuted);
    }
}
