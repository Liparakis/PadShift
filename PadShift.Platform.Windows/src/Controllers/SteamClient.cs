using System.ComponentModel;
using System.Diagnostics;

namespace PadShift.Platform.Windows.Controllers;

/// <summary>What PadShift needs to know about Steam to explain a conflict. It never changes anything there.</summary>
public static class SteamClient {
    public static bool IsRunning {
        get {
            var found = Process.GetProcessesByName("steam");
            foreach (var process in found) process.Dispose();
            return found.Length > 0;
        }
    }

    /// <summary>Asks Steam to show its controller settings. Returns false when Windows knows no Steam.</summary>
    public static bool ShowControllerSettings() {
        try {
            using var opened = Process.Start(
                new ProcessStartInfo("steam://open/settings/controller") { UseShellExecute = true }
            );
            return true;
        } catch (Win32Exception) {
            return false;
        }
    }
}
