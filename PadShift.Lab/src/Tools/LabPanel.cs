using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PadShift.Core.Session;
using PadShift.Lab.App;
using PadShift.Lab.Measurement;
using PadShift.Lab.Overlay;
using PadShift.Lab.Profiles;
using PadShift.Platform.Windows.Desktop;

namespace PadShift.Lab.Tools;

/// <summary>
///     The lab's controls. Never takes focus, so the app being tested stays active while values change.
///     Everything here can be used with the controller's pointer.
/// </summary>
internal sealed class LabPanel : Window {
    private const int ShownProblems = 5;
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(500);
    private readonly ImpactComparison _comparison;
    private readonly TextBlock _comparisonText = CreateNumbers();
    private readonly CheckBox _developerView = new() { Content = "Developer view (hold View)" };

    private readonly LabHost _host;
    private readonly ProfileLibrary _library;
    private readonly TextBlock _numbers = CreateNumbers();
    private readonly ParameterList _parameters;
    private readonly TextBlock _problems = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Orange };
    private readonly Action _redrawOverlay;
    private readonly OverlayState _state;
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold };
    private readonly DispatcherTimer _timer;
    private CancellationTokenSource? _comparing;
    private TimeSpan _lastCpu;
    private long _lastCpuTime;

    public LabPanel(LabHost host, ProfileLibrary library, OverlayState state, Action redrawOverlay) {
        _host = host;
        _library = library;
        _state = state;
        _redrawOverlay = redrawOverlay;
        _parameters = new ParameterList(host.Session, library.Tune);
        _comparison = new ImpactComparison(host.Session);
        Title = "PadShift lab tools";
        Width = 460;
        Height = 860;
        ShowActivated = false;
        Topmost = true;
        library.Changed += ShowProfile;
        Content = BuildContent();
        PlaceAtEdge();
        Opened += (_, _) => PassiveWindow.MakeNonActivating(TryGetPlatformHandle()?.Handle ?? 0);
        Closing += OnClosing;
        _timer = new DispatcherTimer(RefreshInterval, DispatcherPriority.Background, (_, _) => RefreshNumbers());
        _timer.Stop();
        PropertyChanged += (_, e) => {
            if (e.Property != IsVisibleProperty) return;
            _timer.IsEnabled = IsVisible;
            if (IsVisible) ShowProfile();
        };
    }

    private LabSession Session => _host.Session;

    public void ToggleDeveloperView() {
        _developerView.IsChecked = _developerView.IsChecked != true;
    }

    // The window is kept, since measurements and the developer view belong to it.
    private void OnClosing(object? sender, WindowClosingEventArgs e) {
        _comparing?.Cancel();
        if (e.CloseReason != WindowCloseReason.WindowClosing) return;
        e.Cancel = true;
        Hide();
    }

    // Out of the way of the app being tested, on the right of the main display.
    private void PlaceAtEdge() {
        const int titleBar = 40;
        if (Screens.Primary is not { } screen) return;
        var area = screen.WorkingArea;
        Height = Math.Min(Height, area.Height / screen.Scaling - titleBar);
        WindowStartupLocation = WindowStartupLocation.Manual;
        Position = new PixelPoint(area.Right - (int) ((Width + 16) * screen.Scaling), area.Y);
    }

    private ScrollViewer BuildContent() {
        _developerView.IsCheckedChanged += (_, _) => {
            _state.IsDeveloperViewOn = _developerView.IsChecked == true;
            _redrawOverlay();
        };

        return new ScrollViewer {
            Content = new StackPanel {
                Margin = new Thickness(14),
                Spacing = 12,
                Children = {
                    _status,
                    _problems,
                    _developerView,
                    _parameters,
                    CreateSection(
                        "Timings: median / 95% / longest", true,
                        _numbers,
                        CreateRow(
                            CreateButton("Clear timings", Session.Timings.Clear),
                            CreateButton("Forget slow apps", _host.Ledger.Clear)
                        )
                    ),
                    CreateSection(
                        "Effect on the app being used", false,
                        new TextBlock {
                            TextWrapping = TextWrapping.Wrap,
                            Text =
                                "Jump to something in the app, choose Start, then keep navigating in it for about 70 seconds. " +
                                "Discovery turns on and off by itself. D-pad jumps only work while it is on."
                        },
                        CreateRow(CreateButton("Start", Compare), CreateButton("Stop", () => _comparing?.Cancel())),
                        _comparisonText
                    )
                }
            }
        };
    }

    private async void Compare() {
        if (_comparing is not null) return;
        if (_host.Discovery.Current.Windows.FirstOrDefault(w => w.IsActive) is not { } window) {
            _comparisonText.Text = "Jump to something in the app first, so the lab knows which app to measure.";
            return;
        }

        _comparing = new CancellationTokenSource();
        try {
            _comparisonText.Text = await _comparison.Run(
                window.Id, text => _comparisonText.Text = text, _comparing.Token
            );
        } catch (Exception e) {
            // Nothing awaits an event handler, so an error here would otherwise end the program.
            _comparisonText.Text = $"The comparison failed: {e.Message}";
        } finally {
            _comparing.Dispose();
            _comparing = null;
            _library.Apply();
            ShowProfile();
        }
    }

    // A changed profile replaced the setting that a comparison is switching, so the comparison ends.
    private void ShowProfile() {
        _comparing?.Cancel();
        if (!IsVisible) return;
        _parameters.Refresh();
        ShowProblems();
    }

    private void ShowProblems() {
        _problems.Text = string.Join('\n', _host.Problems.TakeLast(ShownProblems));
        _problems.IsVisible = _host.Problems.Count > 0;
    }

    private void RefreshNumbers() {
        if (!IsVisible) return;
        _status.Text = Session.View.State switch {
            SessionState.NoController => "No controller connected",
            SessionState.Stopped => "Stopped. Press Ctrl+Alt+F12 to resume",
            SessionState.Silent => "Silent: a full-screen app has the controller",
            _ => $"{_library.Connected.Name}: {_library.Active.Name}, {Session.Abilities}"
        };
        var timings = Session.Timings;
        var activity = _host.Discovery.Activity;
        var usage = Session.Usage;
        _numbers.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"""
             Input to output  {timings.Processing.Summarize()}
             Target decision  {timings.Decision.Summarize()}
             Click check      {timings.Verification.Summarize()}
             Highlight drawn  {timings.Highlight.Summarize()}
             Scene age        {timings.SnapshotAge.Summarize()}
             One app call     {timings.DiscoveryCall.Summarize()}
             Whole app read   {timings.DiscoveryPass.Summarize()}

             Reading          {activity.App} {activity.Level}
                              {activity.Reads} reads, {activity.Calls} calls, {activity.Events} events
                              {activity.Note}
             PadShift         {OwnCpuPercent():F1}% of one core, {Environment.WorkingSet / 1048576} MB
             Clicks           RT {usage.TriggerClicks}, A {usage.ButtonClicks}, refused {usage.RefusedClicks}
             Moves            {usage.Jumps} jumps
             """
        );
    }

    private double OwnCpuPercent() {
        using var self = Process.GetCurrentProcess();
        var (cpu, time) = (self.TotalProcessorTime, Stopwatch.GetTimestamp());
        var share = (cpu - _lastCpu) / Stopwatch.GetElapsedTime(_lastCpuTime, time) * 100;
        (_lastCpu, _lastCpuTime) = (cpu, time);
        return share;
    }

    private static TextBlock CreateNumbers() {
        return new TextBlock
            { FontFamily = new FontFamily("Consolas"), FontSize = 12, TextWrapping = TextWrapping.Wrap };
    }

    private static Button CreateButton(string text, Action action) {
        var button = new Button { Content = text };
        button.Click += (_, _) => action();
        return button;
    }

    private static StackPanel CreateRow(params Control[] controls) {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.AddRange(controls);
        return row;
    }

    private static Expander CreateSection(string title, bool isOpen, params Control[] controls) {
        var rows = new StackPanel { Spacing = 8 };
        rows.Children.AddRange(controls);
        return new Expander
            { Header = title, Content = rows, IsExpanded = isOpen, HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}
