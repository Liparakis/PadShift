using System.Runtime.InteropServices;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Actions;

/// <summary>Changes how loud one app is, like the volume mixer of Windows. May take a moment, so not for the input thread.</summary>
/// <remarks>
///     https://learn.microsoft.com/windows/win32/api/audiopolicy. Finds an app by its program name, since browsers
///     play sound from a helper process.
/// </remarks>
internal static class AppVolume {
    /// <returns>The new volume from 0 to 1, or null when the app has no sound.</returns>
    public static float? Change(string app, float by) {
        float? volume = null;
        foreach (var session in Of(app)) {
            session.GetMasterVolume(out var now);
            volume ??= Math.Clamp(now + by, 0, 1);
            session.SetMasterVolume(volume.Value, 0);
            if (by > 0) session.SetMute(false, 0);
        }

        return volume;
    }

    /// <returns>Whether it is muted now, or null when the app has no sound.</returns>
    public static bool? ToggleMute(string app) {
        bool? isMuted = null;
        foreach (var session in Of(app)) {
            session.GetMute(out var was);
            isMuted ??= !was;
            session.SetMute(isMuted.Value, 0);
        }

        return isMuted;
    }

    private static List<IVolume> Of(string app) {
        AudioDevices.Open<ISessions>(AudioDevices.Speaker()).GetSessionEnumerator(out var list);
        list.GetCount(out var count);
        var found = new List<IVolume>();
        for (var i = 0; i < count; i++) {
            list.GetSession(i, out var session);
            // The sounds of Windows itself have no process of their own.
            if (((ISession) session).GetProcessId(out var process) != 0 || process == 0) continue;
            if (Win32.ProcessName(process) == app) found.Add((IVolume) session);
        }

        return found;
    }

    // Methods that are not used only keep the order of the native interfaces.
    [ComImport]
    [Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessions {
        void GetAudioSessionControl();
        void GetSimpleAudioVolume();
        void GetSessionEnumerator(out ISessionList sessions);
    }

    [ComImport]
    [Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionList {
        void GetCount(out int count);
        void GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport]
    [Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISession {
        void GetState();
        void GetDisplayName();
        void SetDisplayName();
        void GetIconPath();
        void SetIconPath();
        void GetGroupingParam();
        void SetGroupingParam();
        void RegisterAudioSessionNotification();
        void UnregisterAudioSessionNotification();
        void GetSessionIdentifier();
        void GetSessionInstanceIdentifier();

        [PreserveSig]
        int GetProcessId(out uint process);
    }

    [ComImport]
    [Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVolume {
        void SetMasterVolume(float level, nint context);
        void GetMasterVolume(out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool isMuted, nint context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool isMuted);
    }
}
