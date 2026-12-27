using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PadShift.Core.Navigation;
using PadShift.Platform.Windows.Native;
using PixelRect = PadShift.Core.Geometry.PixelRect;

namespace PadShift.Lab.Overlay;

/// <summary>
///     The developer view: visible regions, every target with its type, and why the last target was
///     chosen. Names appear on screen only. They are never saved.
/// </summary>
internal static class DeveloperLayer {
    private static readonly Color Region = Color.FromArgb(120, 120, 160, 255);
    private static readonly Color Element = Color.FromArgb(200, 90, 230, 120);
    private static readonly Color Clipped = Color.FromArgb(200, 255, 140, 220);
    private static readonly Color Candidate = Color.FromRgb(0, 214, 255);
    private static readonly IBrush KindBrush = new SolidColorBrush(Color.FromRgb(170, 255, 190));

    public static void Draw(DrawingContext context, OverlayState state, PixelRect display) {
        var scene = state.Scene;
        foreach (var window in scene.Windows) {
            foreach (var region in window.VisibleRegions) {
                context.DrawRectangle(null, OverlayPalette.Line(Region, 1, true), ToRect(region));
            }

            foreach (var target in window.Targets) {
                if (target.Visible.Intersect(display).IsEmpty) continue;

                // Both rectangles are drawn when something covers part of the target.
                if (target.Visible != target.Bounds) {
                    context.DrawRectangle(null, OverlayPalette.Line(Clipped, 1, true), ToRect(target.Bounds));
                }

                context.DrawRectangle(null, OverlayPalette.Line(Element, 1), ToRect(target.Visible));
                context.DrawText(
                    OverlayPalette.Label(target.Kind, 9, KindBrush),
                    new Point(target.Visible.Left + 2, target.Visible.Top)
                );
            }
        }

        DrawFacts(context, state, display);
        DrawDecision(context, state.View.LastSelection, display);
    }

    private static void DrawFacts(DrawingContext context, OverlayState state, PixelRect display) {
        var scene = state.Scene;
        var used = state.View.Highlight is { } highlight
            ? scene.Find(highlight.WindowId)
            : scene.Windows.FirstOrDefault(w => w.IsActive);
        var window = used is null
            ? "No window"
            : $"{used.AppKey}: {used.Targets.Length} targets, level {used.Level}, {(used.IsSuspect ? "changed since read" : "current")}";
        var facts = string.Create(
            CultureInfo.InvariantCulture,
            $"Scene {scene.Generation}, {(MonotonicClock.Now - scene.CapturedAt) * 1000:F0} ms old, {scene.Windows.Length} windows\n{window}\n" +
            $"Decision {state.Timings.Decision.Summarize()}\nClick check {state.Timings.Verification.Summarize()}\nOne app call {state.Timings.DiscoveryCall.Summarize()}"
        );
        OverlayPalette.Plate(context, facts, 13, new Point(display.Left + 16, display.Top + 60));
    }

    private static void DrawDecision(DrawingContext context, Selection? selection, PixelRect display) {
        if (selection is null) return;
        var lines = new List<string> { selection.Reason };
        for (var i = 0; i < selection.Candidates.Length; i++) {
            var candidate = selection.Candidates[i];
            var box = ToRect(candidate.Target.Visible);
            context.DrawRectangle(null, OverlayPalette.Line(Candidate, i == 0 ? 3 : 1), box);
            OverlayPalette.Plate(context, $"{i + 1}", 13, new Point(box.Right - 8, box.Top - 12));
            lines.Add(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{i + 1}. {Shorten(candidate.Target.Name)} [{candidate.Target.Kind}] score {candidate.Score:F1}: distance {candidate.Distance:F1}, alignment {candidate.Alignment:F1}, bonus {candidate.Bonus:F1}"
                )
            );
        }

        OverlayPalette.Plate(context, string.Join('\n', lines), 13, new Point(display.Left + 16, display.Top + 175));
    }

    private static string Shorten(string name) {
        return name.Length switch {
            0 => "(no name)",
            > 28 => name[..27] + "…",
            _ => name
        };
    }

    private static Rect ToRect(PixelRect r) {
        return new Rect(r.Left, r.Top, r.Width, r.Height);
    }
}
