using System.Diagnostics;
using System.Runtime.InteropServices;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>What people know an app by: its name and its icon, as Windows shows them.</summary>
/// <param name="Pixels">The icon, <see cref="Size" /> pixels wide and high, as premultiplied BGRA from the top
/// left.</param>
public sealed record AppFace(string Name, byte[] Pixels) {
    public const int Size = 96;

    private const uint QueryLimitedInformation = 0x1000;
    private const int LongestPath = 1024, IconOnly = 0x4;

    /// <summary>
    ///     Reads it from the files of the app, without asking the app. That takes a while, so not on the input or UI
    ///     thread. Null when Windows does not tell.
    /// </summary>
    public static AppFace? Of(long window) {
        var process = OpenProcess(QueryLimitedInformation, false, AppWindows.ProcessOf((nint) window));
        if (process == 0) return null;
        try {
            // Store apps have an ID, and only Windows knows where their icon is.
            var id = new char[LongestPath];
            var length = (uint) id.Length;
            if (GetApplicationUserModelId(process, ref length, id) == 0 && length > 1 &&
                Read("shell:AppsFolder\\" + new string(id, 0, (int) length - 1), null) is { } face) return face;
            var path = new char[LongestPath];
            length = (uint) path.Length;
            if (!QueryFullProcessImageName(process, 0, path, ref length)) return null;
            var file = new string(path, 0, (int) length);
            var name = FileVersionInfo.GetVersionInfo(file).FileDescription?.Trim();
            return Read(file, string.IsNullOrEmpty(name) ? Path.GetFileNameWithoutExtension(file) : name);
        } catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException) {
            return null;
        } finally {
            CloseHandle(process);
        }
    }

    // https://learn.microsoft.com/windows/win32/api/shobjidl_core/nn-shobjidl_core-ishellitemimagefactory
    private static AppFace? Read(string item, string? name) {
        if (SHCreateItemFromParsingName(item, 0, typeof(IShellItem).GUID, out var found) != 0) return null;
        nint image = 0;
        try {
            if (name is null) {
                if (found.GetDisplayName(0, out var shown) != 0) return null;
                name = Marshal.PtrToStringUni(shown) ?? "";
                Marshal.FreeCoTaskMem(shown);
            }

            var size = new Win32.Point { X = Size, Y = Size };
            if (((IShellItemImageFactory) found).GetImage(size, IconOnly, out image) != 0) return null;
            // Upside down heights mean that the first row is the upper one.
            var header = new Header { Bytes = 40, Width = Size, Height = -Size, Planes = 1, Bits = 32 };
            var pixels = new byte[Size * Size * 4];
            var screen = GetDC(0);
            var rows = GetDIBits(screen, image, 0, Size, pixels, ref header, 0);
            ReleaseDC(0, screen);
            return rows == Size ? new AppFace(name, pixels) : null;
        } finally {
            if (image != 0) DeleteObject(image);
            Marshal.ReleaseComObject(found);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Header {
        public int Bytes, Width, Height;
        public short Planes, Bits;
        public int Compression, ImageBytes, PixelsAcross, PixelsDown, Colors, Important;
        private int _palette;
    }

    [ComImport]
    [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem {
        void BindToHandler();
        void GetParent();

        [PreserveSig]
        int GetDisplayName(uint kind, out nint name);
    }

    [ComImport]
    [Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory {
        [PreserveSig]
        int GetImage(Win32.Point size, int flags, out nint image);
    }

    [DllImport("shell32", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string path, nint context, in Guid kind, out IShellItem item);

    [DllImport("kernel32")]
    private static extern nint OpenProcess(uint access, bool inherit, uint process);

    [DllImport("kernel32")]
    private static extern bool CloseHandle(nint handle);

    [DllImport("kernel32", CharSet = CharSet.Unicode)]
    private static extern int GetApplicationUserModelId(nint process, ref uint length, [Out] char[] id);

    [DllImport("kernel32", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
    private static extern bool QueryFullProcessImageName(nint process, uint flags, [Out] char[] path, ref uint length);

    [DllImport("user32")]
    private static extern nint GetDC(nint window);

    [DllImport("user32")]
    private static extern int ReleaseDC(nint window, nint context);

    [DllImport("gdi32")]
    private static extern int GetDIBits(
        nint context, nint image, uint first, uint rows, [Out] byte[] pixels, ref Header header, uint usage
    );

    [DllImport("gdi32")]
    private static extern bool DeleteObject(nint handle);
}
