using System.Runtime.InteropServices;
using Interop.UIAutomationClient;
using PadShift.Core.Discovery;
using PadShift.Core.Scene;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Discovery;

/// <summary>
///     Asks an app whether a target is still where it was. Has its own thread, so a click never queues
///     behind a read. The input thread only starts a check and polls for its result.
/// </summary>
internal sealed class TargetVerifier : IDisposable {
    private const int Tolerance = 4;
    private const int AncestorsToCheck = 5;
    private const int Retries = 2;
    private const int RetryDelayMs = 4;

    private readonly AutoResetEvent _signal = new(false);
    private readonly Thread _thread;
    private volatile Request? _latest;
    private volatile bool _stopping;

    public TargetVerifier() {
        _thread = new Thread(Run) { IsBackground = true, Name = "PadShift target check" };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
    }

    public void Dispose() {
        _stopping = true;
        _signal.Set();
        _thread.Join(500);
    }

    public void Begin(Target target, TargetHandle? handle) {
        _latest = new Request(target, handle);
        _signal.Set();
    }

    public CheckResult Poll() {
        return _latest?.Result ?? CheckResult.Changed;
    }

    private void Run() {
        var (automation, request) = UiaClient.Create();
        while (true) {
            _signal.WaitOne();
            if (_stopping) return;
            if (_latest is not { } check) continue;
            var unchanged = IsUnchanged(automation, request, check.Target, check.Handle);
            for (var retry = 0; !unchanged && retry < Retries; retry++) {
                // Chrome can answer from an older, rougher lookup first and correct it moments later.
                Thread.Sleep(RetryDelayMs);
                unchanged = IsUnchanged(automation, request, check.Target, check.Handle);
            }

            check.Result = unchanged ? CheckResult.Confirmed : CheckResult.Changed;
        }
    }

    private static bool IsUnchanged(
        IUIAutomation automation,
        IUIAutomationCacheRequest request,
        Target target,
        TargetHandle? handle
    ) {
        var middle = target.Visible.Center;
        var (x, y) = ((int) middle.X, (int) middle.Y);
        var top = Win32.GetAncestor(Win32.WindowFromPoint(new Win32.Point { X = x, Y = y }), Win32.GaRoot);
        if (top != (nint) target.WindowId) return false;
        try {
            // The point usually hits text or an icon inside the target, so its parents count too.
            var hit = automation.ElementFromPointBuildCache(new tagPOINT { x = x, y = y }, request);
            UiaNode? below = null;
            for (var i = 0; hit is not null && i < AncestorsToCheck; i++) {
                var node = UiaElements.Copy(hit);
                if (node.Id == target.Id) return Matches(node, target);

                // Title bar buttons cannot always be found by position. Windows then reports the bare
                // surface. Web pages often draw a label over the real control, right beside it.
                // In both cases the target itself has the answer. Anything else is covering it.
                if ((i == 0 && UiaElements.IsPlainSurface(node.Type)) ||
                    (node.Id == handle?.ParentId && IsLabel(below, target))) {
                    return handle is not null && Matches(
                        UiaElements.Copy(handle.Element.BuildUpdatedCache(request)), target
                    );
                }

                below = node;
                hit = automation.ControlViewWalker.GetParentElementBuildCache(hit, request);
            }

            return false;
        } catch (Exception e) when (e is COMException or UnauthorizedAccessException or InvalidCastException) {
            return false;
        }
    }

    private static bool IsLabel(UiaNode? covering, Target target) {
        return covering is not null && covering.Bounds.Height <= target.Bounds.Height * 2 + 8;
    }

    private static bool Matches(UiaNode node, Target target) {
        return !node.IsOffscreen && UiaElements.TypeName(node.Type) == target.Kind &&
               node.Bounds.IsNear(target.Bounds, Tolerance);
    }

    // The result lives in the request, so a late answer can never be taken for a newer check.
    private sealed class Request(Target target, TargetHandle? handle) {
        public volatile CheckResult Result = CheckResult.Pending;
        public Target Target { get; } = target;
        public TargetHandle? Handle { get; } = handle;
    }
}
