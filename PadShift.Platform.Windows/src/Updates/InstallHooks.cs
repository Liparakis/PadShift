using System.Security;
using PadShift.Platform.Windows.Desktop;
using PadShift.Platform.Windows.Speech;
using Velopack;

namespace PadShift.Platform.Windows.Updates;

/// <summary>Handles the starts that come from the installer instead of the user.</summary>
public static class InstallHooks {
    /// <summary>Call it before anything else is set up. It ends the program if the installer started it.</summary>
    public static void Run() {
        VelopackApp.Build()
                   // Only what the user still wants when PadShift closes is installed. See
                   // AppUpdates.
                   .SetAutoApplyOnStartup(false)
                   .OnAfterInstallFastCallback(_ => Try(FileType.Register))
                   // Also for copies from before there was a file type, and those whose program had another name.
                   .OnAfterUpdateFastCallback(_ => {
                           Try(FileType.Register);
                           Try(StartupEntry.Renew);
                       }
                   )
                   .OnBeforeUninstallFastCallback(_ => {
                           Try(FileType.Remove);
                           Try(() => {
                                   if (StartupEntry.IsOn) StartupEntry.IsOn = false;
                               }
                           );
                           try {
                               // More than a gigabyte that nothing else uses. Profiles stay.
                               if (Directory.Exists(VoiceModels.UsualFolder))
                                   Directory.Delete(VoiceModels.UsualFolder, true);
                           } catch (Exception e) when (e is IOException
                                                           or UnauthorizedAccessException) {
                               // Uninstalling goes on without it.
                           }
                       }
                   )
                   .Run();
    }

    // Without it a file can still be added from inside PadShift, so installing goes on.
    private static void Try(Action change) {
        try {
            change();
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException) {
            // The installer has nobody to tell.
        }
    }
}
