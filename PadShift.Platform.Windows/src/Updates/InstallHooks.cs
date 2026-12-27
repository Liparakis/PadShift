using PadShift.Platform.Windows.Desktop;
using PadShift.Platform.Windows.Speech;
using Velopack;

namespace PadShift.Platform.Windows.Updates;

/// <summary>Handles the starts that come from the installer instead of the user.</summary>
public static class InstallHooks {
    /// <summary>Call it before anything else is set up. It ends the program if the installer started it.</summary>
    public static void Run() => VelopackApp.Build()
                                           // Only what the user still wants when PadShift closes is installed. See
                                           // AppUpdates.
                                           .SetAutoApplyOnStartup(false)
                                           .OnBeforeUninstallFastCallback(_ => {
                                                   if (StartupEntry.IsOn) StartupEntry.IsOn = false;
                                                   try {
                                                       // More than a gigabyte that nothing else uses. Profiles stay.
                                                       if (Directory.Exists(VoiceModels.UsualFolder))
                                                           Directory.Delete(VoiceModels.UsualFolder, recursive: true);
                                                   } catch (Exception e) when (e is IOException
                                                                                   or UnauthorizedAccessException) {
                                                       // Uninstalling goes on without it.
                                                   }
                                               }
                                           )
                                           .Run();
}
