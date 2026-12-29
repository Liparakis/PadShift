using System.Runtime.InteropServices;

namespace PadShift.Platform.Windows.Desktop;

/// <summary>Whether the user wants less movement on the whole computer.</summary>
/// <remarks>https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfow</remarks>
public static partial class SystemMotion {
    private const uint GetClientAreaAnimation = 0x1042;

    /// <summary>True when "Animation effects" is off in the settings of Windows.</summary>
    public static bool IsReduced => SystemParametersInfo(GetClientAreaAnimation, 0, out var isOn, 0) && isOn == 0;

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint action, uint size, out int value, uint flags);
}
