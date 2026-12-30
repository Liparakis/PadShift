using System.Numerics;
using PadShift.Core.Actions;
using PadShift.Core.Diagnostics;
using PadShift.Core.Discovery;
using PadShift.Core.Session;
using PadShift.Core.Settings;
using PadShift.Core.Typing;
using PadShift.Lab.Actions;
using PadShift.Lab.Speech;
using PadShift.Lab.Storage;
using PadShift.Platform.Windows.Actions;
using PadShift.Platform.Windows.Controllers;
using PadShift.Platform.Windows.Desktop;
using PadShift.Platform.Windows.Discovery;
using PadShift.Platform.Windows.Speech;
using PadShift.Platform.Windows.Updates;

namespace PadShift.Lab.App;

/// <summary>Creates and owns everything that runs without a window. Disposing it releases all input.</summary>
internal sealed class LabHost : IDisposable {
    private const float AppVolumeStep = 0.05f;
    private readonly WindowsDesktop _desktop = new();
    private readonly StopShortcut _shortcut;

    public LabHost(LabFolder folder, WordList words) {
        Folder = folder;
        folder.LoadCosts(Ledger, Problems);
        Rest = new RestShelf(folder, Problems, choices => _desktop.RestChoices = choices);
        var timings = new LabTimings();
        LabSession? session = null;
        Discovery = new UiaDiscovery(Ledger, timings, () => session?.Settings ?? LabSettings.Default);
        Session = session =
            new LabSession(_desktop, Discovery, timings, words) { Abilities = StarterProfile.Abilities };
        session.KeyboardChoice = folder.LoadKeyboard(Problems);
        folder.LoadHabits(Session.Habits, Problems);
        Actions = new UserActions(folder, Problems);
        Runner = new ActionRunner(_desktop, folder.Scripts, Session.Announce);
        Voice = new VoiceFeature(
            Session, _desktop, Actions, new OwnPhrases(folder.Root, Problems),
            new VoiceModels(VoiceModels.UsualFolder, Path.Combine(AppContext.BaseDirectory, "voice"))
        );
        Session.ActionRequested += Run;
        _shortcut = new StopShortcut(Session.ToggleStopped);
        if (!_shortcut.IsRegistered) Problems.Add(Texts.Of("lab_host.ctrl_alt_f12_is_used"));
        _desktop.ProtectedAppInFront += () => Session.Announce(Texts.Of("lab_host.this_app_runs_as_administrator"));
        Input = new ControllerInput(Session, _desktop);
        Updates = new AppUpdates(() => _desktop.WasGameInFront);
    }

    public LabFolder Folder { get; }
    public RestShelf Rest { get; }
    public CostLedger Ledger { get; } = new(TimeProvider.System);
    public UiaDiscovery Discovery { get; }
    public LabSession Session { get; }
    public ControllerInput Input { get; }
    public UserActions Actions { get; }
    public ActionRunner Runner { get; }
    public AppUpdates Updates { get; }
    public VoiceFeature Voice { get; }

    /// <summary>Safe from any thread.</summary>
    public Vector2 PointerPosition => _desktop.PointerPosition;

    /// <summary>Things that did not work, for the panel to show.</summary>
    public List<string> Problems { get; } = [];

    public void Dispose() {
        // Input first, since stopping it releases whatever is held.
        Input.Dispose();
        Voice.Dispose();
        _shortcut.Dispose();
        Discovery.Dispose();
        _desktop.Dispose();
        Folder.SaveCosts(Ledger);
        // Last, since it puts a new version in place once this program has ended.
        Updates.Dispose();
    }

    /// <summary>See <see cref="WindowsDesktop.AppInFrontChanged" />.</summary>
    public event Action<string?>? AppInFrontChanged {
        add => _desktop.AppInFrontChanged += value;
        remove => _desktop.AppInFrontChanged -= value;
    }

    // On the input thread.
    private void Run(string id) {
        if (id == BuiltInActions.MuteMicrophone) Runner.ToggleMicrophone();
        else if (id is BuiltInActions.AppVolumeUp or BuiltInActions.AppVolumeDown)
            Runner.ChangeAppVolume(id == BuiltInActions.AppVolumeUp ? AppVolumeStep : -AppVolumeStep);
        else if (id is BuiltInActions.Dictate or BuiltInActions.VoiceCommand) Voice.Start(id == BuiltInActions.Dictate);
        else if (id == BuiltInActions.NextSoundOutput) Runner.ChangeSoundOutput();
        else if (id == BuiltInActions.AppMute) Runner.ChangeAppVolume(0);
        else if (Actions.Find(id) is not { } action) {
            Session.StopSequence();
            Session.Announce(Texts.Of("lab_host.this_action_is_not_on"));
        } else if (action.Kind == ActionKind.Wheel) {
            if (QuickMenuLayout.Parse(action.Target) is { } wheel) Session.Wheels.Open(wheel);
        } else if (action.Kind != ActionKind.Sequence) Runner.Run(action);
        else if (ActionSequence.Parse(action.Target) is { } sequence && !Session.Play(id, sequence))
            Session.Announce(Texts.Of("lab_host.a_sequence_cannot_run_another"));
    }
}
