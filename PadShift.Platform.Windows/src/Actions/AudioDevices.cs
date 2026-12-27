using System.Runtime.InteropServices;

namespace PadShift.Platform.Windows.Actions;

/// <summary>
///     The sound devices of Windows, through the Core Audio API:
///     https://learn.microsoft.com/windows/win32/coreaudio/mmdevice-api.
/// </summary>
internal static class AudioDevices {
    private const int Playback = 0, Capture = 1, Active = 1, InProcess = 1, ForMultimedia = 1;
    private const ushort TextType = 31;

    public static List<IDevice> Microphones() {
        return Connected(Capture);
    }

    public static List<IDevice> Speakers() {
        return Connected(Playback);
    }

    public static string IdOf(IDevice device) {
        device.GetId(out var id);
        return id;
    }

    /// <summary>What Windows calls it, such as "Headphones (HyperX)".</summary>
    public static string NameOf(IDevice device) {
        device.OpenPropertyStore(0, out var properties);
        var key = new PropertyKey { Group = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Id = 14 };
        properties.GetValue(key, out var value);
        try {
            return value.Type == TextType ? Marshal.PtrToStringUni(value.Data) ?? "" : "";
        } finally {
            PropVariantClear(ref value);
        }
    }

    private static List<IDevice> Connected(int flow) {
        ((IDevices) new Devices()).EnumAudioEndpoints(flow, Active, out var devices);
        devices.GetCount(out var count);
        var all = new List<IDevice>();
        for (var i = 0; i < count; i++) {
            devices.Item(i, out var device);
            all.Add(device);
        }

        return all;
    }

    /// <exception cref="COMException">There is none.</exception>
    public static IDevice Speaker(int role = ForMultimedia) {
        ((IDevices) new Devices()).GetDefaultAudioEndpoint(Playback, role, out var device);
        return device;
    }

    public static T Open<T>(IDevice device) {
        device.Activate(typeof(T).GUID, InProcess, 0, out var opened);
        return (T) opened;
    }

    [DllImport("ole32")]
    private static extern int PropVariantClear(ref PropertyValue value);

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class Devices;

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevices {
        void EnumAudioEndpoints(int flow, int states, out IDeviceList devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }

    [ComImport]
    [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceList {
        void GetCount(out int count);
        void Item(int index, out IDevice device);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PropertyKey {
        public Guid Group;
        public int Id;
    }

    // As large as the native PROPVARIANT, of which only text is read.
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct PropertyValue {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public nint Data;
    }

    [ComImport]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IProperties {
        void GetCount();
        void GetAt();
        void GetValue(in PropertyKey key, out PropertyValue value);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevice {
        void Activate(
            in Guid type,
            int context,
            nint parameters,
            [MarshalAs(UnmanagedType.IUnknown)] out object result
        );

        void OpenPropertyStore(int access, out IProperties properties);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
}
