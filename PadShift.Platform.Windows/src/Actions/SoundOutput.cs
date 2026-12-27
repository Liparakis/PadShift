using System.Runtime.InteropServices;

namespace PadShift.Platform.Windows.Actions;

/// <summary>Chooses which speakers or headphones Windows plays through. May take a moment, so not for the input thread.</summary>
/// <remarks>
///     Windows documents no way to choose the default device. This is the interface its own sound settings use. It has
///     stayed
///     the same since Windows 7, but a later version may change it. The call then fails, and nothing else depends on it.
/// </remarks>
internal static class SoundOutput {
    // What Windows calls console, multimedia, and communications.
    private const int Roles = 3;

    /// <summary>Goes on to the next one that is connected.</summary>
    /// <returns>Its name, or null when there is no other.</returns>
    public static string? Next() {
        var all = AudioDevices.Speakers().Select(d => (Device: d, Id: AudioDevices.IdOf(d)))
                              .OrderBy(d => d.Id, StringComparer.Ordinal).ToList();
        if (all.Count < 2) return null;
        var current = AudioDevices.IdOf(AudioDevices.Speaker());
        var next = all[(all.FindIndex(d => d.Id == current) + 1) % all.Count];
        for (var role = 0; role < Roles; role++) {
            // Someone who has calls on another device keeps that.
            if (AudioDevices.IdOf(AudioDevices.Speaker(role)) == current) Use(next.Id, role);
        }

        return AudioDevices.NameOf(next.Device);
    }

    internal static void Use(string id, int role) {
        ((IPolicy) new Policy()).SetDefaultEndpoint(id, role);
    }

    [ComImport]
    [Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    private class Policy;

    // Methods that are not used only keep the order of the native interface.
    [ComImport]
    [Guid("F8679F50-850A-41CF-9C72-430F290290C8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicy {
        void GetMixFormat();
        void GetDeviceFormat();
        void ResetDeviceFormat();
        void SetDeviceFormat();
        void GetProcessingPeriod();
        void SetProcessingPeriod();
        void GetShareMode();
        void SetShareMode();
        void GetPropertyValue();
        void SetPropertyValue();
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }
}
