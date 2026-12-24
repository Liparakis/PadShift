using System.Runtime.InteropServices;

namespace PadShift.Platform.Windows.Actions;

/// <summary>Mutes the default microphones of Windows, for every app at once. Never records anything.</summary>
/// <remarks>Uses the Core Audio API: https://learn.microsoft.com/windows/win32/coreaudio/endpointvolume-api. May take a moment, so not for the input thread.</remarks>
internal static class Microphone
{
    private const int Capture = 1;
    private const int ForEverything = 0, ForCalls = 2;
    private const int InProcess = 1;

    /// <summary>Returns whether they are muted now.</summary>
    /// <exception cref="COMException">There is no microphone.</exception>
    public static bool Toggle()
    {
        var devices = (IDevices)new Devices();
        var volume = Open(devices, ForCalls);
        volume.GetMute(out var isMuted);

        // Windows can have one microphone for calls and one for everything else. They end up the same.
        volume.SetMute(!isMuted, 0);
        Open(devices, ForEverything).SetMute(!isMuted, 0);
        return !isMuted;
    }

    private static IVolume Open(IDevices devices, int role)
    {
        devices.GetDefaultAudioEndpoint(Capture, role, out var device);
        device.Activate(typeof(IVolume).GUID, InProcess, 0, out var volume);
        return (IVolume)volume;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class Devices;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevices
    {
        void EnumAudioEndpoints();
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        void Activate(in Guid type, int context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    // Only the last two are used. The others keep the order of the native interface.
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVolume
    {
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
