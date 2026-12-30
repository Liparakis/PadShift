using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Arrangement;
using PadShift.Lab.Dialogs;
using PadShift.Lab.Introduction;
using PadShift.Lab.Overlay;
using PadShift.Lab.Profiles;
using PadShift.Lab.Shell;
using PadShift.Lab.Storage;
using PadShift.Lab.Tools;
using PadShift.Lab.Tray;
using PadShift.Lab.Updates;
using PadShift.Platform.Windows.Actions;

namespace PadShift.Lab.App;

/// <summary>
///     Connects the running parts to the overlay, the app window, and the lab tools. The app window hides in the
///     tray, where PadShift is ended.
/// </summary>
/// <param name="file">A shared front page that Windows started PadShift with, or null.</param>
/// <param name="isBackFromCrash">Whether it was started again after a crash.</param>
/// <param name="isNew">Whether nobody used PadShift here before.</param>
internal sealed class LabApplication(
    string dataFolder,
    SingleInstance instance,
    bool startsHidden,
    string? file,
    bool isBackFromCrash,
    bool isNew
) : Application {
    public override void Initialize() {
        Styles.Add(new FluentTheme());
        SlimScrollBar.Use(this);
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted() {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return;
        var folder = new LabFolder(dataFolder);
        // First, since everything after it can already say something.
        var languages = new LanguageShelf(folder);
        var host = new LabHost(folder, languages.Words);
        host.Problems.AddRange(languages.Problems);
        var library = new ProfileLibrary(host.Folder, host.Session, ControllerType.DualSense, host.Problems);
        var state = new OverlayState(
            host.Session, () => host.Discovery.Current, () => host.PointerPosition, () => library.Connected,
            host.Actions.NameOf
        );
        var overlay = new OverlayController(state);
        state.Faces.Changed += overlay.RequestRefresh;
        var tools = new LabPanel(host, library, state, overlay.RequestRefresh);
        var app = new AppWindow(
            host.Session, library, host.Folder, host.Problems, host.Input.Monitor, host.Actions, host.Runner.Try,
            host.Runner.Read, tools.Show
        ) {
            Updates = Edition.IsSteam ? null : new UpdateChoice(host.Updates, host.Folder, host.Problems),
            Languages = languages, Rest = host.Rest, Runner = host.Runner };

        state.Size = () => app.Room.View.OnDesktop;
        app.Voice = host.Voice;
        app.Studio.Sounds.Player = ShortSound.Play;
        host.Voice.Models.Changed += () => Dispatcher.UIThread.Post(app.Draw);
        host.Voice.Microphones.Changed += () => Dispatcher.UIThread.Post(app.Draw);
        host.Voice.Control.Changed += () => Dispatcher.UIThread.Post(() => {
                state.Standing = host.Voice.Control.Standing;
                overlay.RequestRefresh();
            }
        );
        host.Updates.Changed += () => Dispatcher.UIThread.Post(app.Draw);
        host.Updates.Restarting += () => Dispatcher.UIThread.Post(() => desktop.Shutdown());
        host.Input.DeviceChanged += () => Dispatcher.UIThread.Post(Connect);
        Connect();
        var pages = new AppPages(app);
        host.AppInFrontChanged += name => Dispatcher.UIThread.Post(() => {
                library.Follow(name);
                pages.Follow(name);
            }
        );
        host.Session.ViewChanged += overlay.RequestRefresh;
        host.Session.AppCommandRequested += app.RequestCommand;
        host.Session.CommandRequested +=
            command => Dispatcher.UIThread.Post(() => Execute(command, host, library, app, tools));
        host.Discovery.SceneChanged += () => {
            if (state.IsDeveloperViewOn) overlay.RequestRefresh();
        };
        host.Input.Failed += e => Dispatcher.UIThread.Post(() => {
                host.Problems.Add(Texts.Of("lab_application.the_controller_stopped_working", e.Message));
                app.Draw();
            }
        );

        overlay.Rebuild(app.Screens.All);
        app.PutAwayInTray += overlay.RestSoon;
        app.Screens.Changed += (_, _) => overlay.Rebuild(app.Screens.All);
        desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
        desktop.MainWindow = app;
        // It goes to the tray once there is an icon. Until then it must not flash up.
        if (startsHidden) app.WindowState = WindowState.Minimized;
        TrayPresence? tray = null;
        app.Icon = new WindowIcon(new MemoryStream(TrayPicture.Draw(64, true)));
        // Opened comes again each time the window returns from the tray.
        app.Opened += (_, _) => {
            if (tray is not null) return;
            tray = new TrayPresence(app, () => desktop.Shutdown());
            if (startsHidden) app.PutAway();
            if (file is not null) AddLookDialog.Show(app, file);
        };
        instance.Listen(
            () => Dispatcher.UIThread.Post(app.Reveal), () => Dispatcher.UIThread.Post(() => desktop.Shutdown()),
            opened => Dispatcher.UIThread.Post(() => AddLookDialog.Show(app, opened))
        );
        desktop.Exit += (_, _) => {
            tray?.Dispose();
            host.Dispose();
        };
        if (isBackFromCrash) SayThatItIsBack(host);
        if (isNew) StepsPlayer.Start(app, state, overlay.RequestRefresh);
        base.OnFrameworkInitializationCompleted();

        // Reads the device again, since several changes can arrive before the first one is handled.
        void Connect() {
            if (host.Input.Monitor.Device is { } device) library.Connect(library.Controllers.Of(device));
        }
    }

    private static void SayThatItIsBack(LabHost host) {
        host.Problems.Add(Texts.Of("lab_application.padshift_crashed", CrashRecord.FileName));
        // After the message that the controller works again, which goes first.
        DispatcherTimer.RunOnce(
            () => host.Session.Announce(Texts.Of("lab_application.padshift_is_back")), TimeSpan.FromSeconds(4)
        );
    }

    private static void Execute(
        LabCommand command,
        LabHost host,
        ProfileLibrary library,
        AppWindow app,
        LabPanel tools
    ) {
        switch (command) {
            case LabCommand.NextConfiguration:
                library.Step(1);
                break;
            case LabCommand.PreviousConfiguration:
                library.Step(-1);
                break;
            case LabCommand.ResetControls:
                library.ResetActive();
                host.Session.Announce(Texts.Of("lab_application.the_original_controls_are_back"));
                break;
            case LabCommand.ToggleDeveloperView:
                tools.ToggleDeveloperView();
                break;
            case LabCommand.ToggleApp:
                app.ToggleShown();
                break;
            case LabCommand.Calibrate:
                app.OpenTuning();
                break;
            case LabCommand.ExplainClash:
                host.Session.Announce(Texts.Of("clash.notice"));
                if (app.IsVisible) app.Open(new ClashDialog(app));
                break;
            case LabCommand.MarkMoment:
                try {
                    host.Folder.Mark(library.Connected, library.Active.Name, host.Session, DateTimeOffset.Now);
                    host.Session.Announce(Texts.Of("lab_application.moment_marked"));
                } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                    host.Problems.Add(Texts.Of("lab_application.could_not_write_to", host.Folder.Root, e.Message));
                    app.Draw();
                }

                break;
        }
    }
}
