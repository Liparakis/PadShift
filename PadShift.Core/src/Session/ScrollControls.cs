using System.Numerics;
using PadShift.Core.Discovery;
using PadShift.Core.Motion;
using PadShift.Core.Settings;

namespace PadShift.Core.Session;

/// <summary>Scrolls what is below the pointer, and tells the others that its items moved. Input thread only.</summary>
internal sealed class ScrollControls(IDesktop desktop, IDiscovery discovery, HighlightChooser highlight) {
    private readonly ScrollMotion _motion = new();

    /// <returns>Whether anything scrolled.</returns>
    public bool Update(Vector2 stick, Vector2 pointer, double seconds, double now, LabSettings settings) {
        var (horizontal, vertical) = _motion.Update(stick, seconds, settings);
        if (horizontal == 0 && vertical == 0) return false;
        desktop.Scroll(vertical, horizontal);
        highlight.Scrolled(now);
        if (discovery.Current.WindowAt(pointer) is { } window) discovery.ReportChange(window.Id);
        return true;
    }
}
