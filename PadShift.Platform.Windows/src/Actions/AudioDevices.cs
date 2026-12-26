using System.Runtime.InteropServices;

namespace PadShift.Platform.Windows.Actions;

/// <summary>The sound devices of Windows, through the Core Audio API: https://learn.microsoft.com/windows/win32/coreaudio/mmdevice-api.</summary>
internal static class AudioDevices
{
    private const int Playback = 0, Capture = 1, Active = 1, InProcess = 1, ForMultimedia = 1;

    public static List<IDevice> Microphones()
    {
        ((IDevices)new Devices()).EnumAudioEndpoints(Capture, Active, out var devices);
        devices.GetCount(out var count);
        var all = new List<IDevice>();
        for (var i = 0; i < count; i++)
        {
            devices.Item(i, out var device);
            all.Add(device);
        }

        return all;
    }

    /// <exception cref="COMException">There is none.</exception>
    public static IDevice Speaker()
    {
        ((IDevices)new Devices()).GetDefaultAudioEndpoint(Playback, ForMultimedia, out var device);
        return device;
    }

    public static T Open<T>(IDevice device)
    {
        device.Activate(typeof(T).GUID, InProcess, 0, out var opened);
        return (T)opened;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class Devices;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevices
    {
        void EnumAudioEndpoints(int flow, int states, out IDeviceList devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceList
    {
        void GetCount(out int count);
        void Item(int index, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevice
    {
        void Activate(in Guid type, int context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        void OpenPropertyStore();
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
}
