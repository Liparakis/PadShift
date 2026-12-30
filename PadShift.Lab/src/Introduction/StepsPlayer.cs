using Avalonia.Threading;
using PadShift.Core.Input;
using PadShift.Core.Session;
using PadShift.Lab.Overlay;
using PadShift.Lab.Shell;
using PadShift.Platform.Windows.Native;

namespace PadShift.Lab.Introduction;

/// <summary>Runs <see cref="FirstSteps" /> on the desktop, and costs nothing after it. UI thread only.</summary>
internal static class StepsPlayer {
    private static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(100), Before = TimeSpan.FromSeconds(3);

    /// <param name="refresh">Draws the overlay again.</param>
    public static void Start(AppWindow app, OverlayState overlay, Action refresh) {
        var steps = new FirstSteps();
        // After the message that the controller works.
        DispatcherTimer.RunOnce(() => {
                var timer = new DispatcherTimer { Interval = Pace };
                timer.Tick += (_, _) => {
                    // The buttons do what they do everywhere, also on PadShift's own window, which is in front at first.
                    app.Session.IsAppInFront = false;
                    steps.Update(app.Monitor.Latest, app.Session.View, MonotonicClock.Now);
                    if (steps.IsOver) {
                        timer.Stop();
                        app.Session.IsAppInFront = app.IsActive;
                    }

                    var text = steps.Now is { } step ? Texts.Of(step.Text, step.Controls.Select(NameOf).ToArray()) : null;
                    if (text == overlay.Lesson) return;
                    overlay.Lesson = text;
                    refresh();
                };
                timer.Start();
            }, Before
        );

        object NameOf(PadControl role) {
            return ButtonNames.Of(app.Library.Current.Settings.Controls.ControlFor(role), app.Library.Connected);
        }
    }
}
