using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Interop.UIAutomationClient;
using PadShift.Core.Discovery;
using PadShift.Platform.Windows.Native;

namespace PadShift.Platform.Windows.Discovery;

/// <summary>
///     Turns an app's change events into marks. Runs on UI Automation's own threads, so it only records
///     what changed. The worker looks at the marks on its own schedule, so a flood of events cannot drive it.
/// </summary>
internal sealed class ChangeListener(DirtyRegions dirty, EventRateGuard rate)
    : IUIAutomationStructureChangedEventHandler, IUIAutomationEventHandler, IUIAutomationPropertyChangedEventHandler {
    private const int MostSenders = 64;

    private readonly ConcurrentDictionary<string, IUIAutomationElement> _senders = [];
    private IUIAutomationEventHandlerGroup? _group;

    public void HandleAutomationEvent(IUIAutomationElement sender, int eventId) {
        Mark(sender);
    }

    // Scrolling moves everything inside, but the sender's subtree covers exactly that.
    public void HandlePropertyChangedEvent(IUIAutomationElement sender, int propertyId, object newValue) {
        Mark(sender);
    }

    public void HandleStructureChangedEvent(
        IUIAutomationElement sender,
        StructureChangeType changeType,
        int[] runtimeId
    ) {
        Mark(sender);
    }

    /// <summary>The element behind a mark. Null when too many changed at once.</summary>
    public IUIAutomationElement? TakeSender(string id) {
        return _senders.TryRemove(id, out var sender) ? sender : null;
    }

    public static ChangeListener? Attach(
        IUIAutomation automation,
        IUIAutomationElement root,
        DirtyRegions dirty,
        EventRateGuard rate
    ) {
        if (automation is not IUIAutomation6 modern) return null;
        var listener = new ChangeListener(dirty, rate);
        var request = automation.CreateCacheRequest();
        request.AddProperty(UiaElements.RuntimeId);
        modern.CoalesceEvents = CoalesceEventsOptions.CoalesceEventsOptions_Enabled;
        modern.CreateEventHandlerGroup(out var group);
        group.AddStructureChangedEventHandler(TreeScope.TreeScope_Subtree, request, listener);
        group.AddAutomationEventHandler(
            UiaElements.LayoutInvalidatedEvent, TreeScope.TreeScope_Subtree, request, listener
        );
        var scroll = UiaElements.VerticalScrollPercent;
        group.AddPropertyChangedEventHandler(TreeScope.TreeScope_Subtree, request, listener, ref scroll, 1);
        modern.AddEventHandlerGroup(root, group);
        listener._group = group;
        return listener;
    }

    public void Detach(IUIAutomation automation, IUIAutomationElement root) {
        try {
            if (_group is not null) ((IUIAutomation6) automation).RemoveEventHandlerGroup(root, _group);
        } catch (COMException) {
            // The window is gone, and its subscription went with it.
        }

        _group = null;
    }

    private void Mark(IUIAutomationElement sender) {
        var now = MonotonicClock.Now;
        rate.Count(now);
        try {
            var id = UiaElements.IdOf(sender);
            if (id.Length == 0) {
                dirty.MarkAll(now);
                return;
            }

            if (_senders.Count < MostSenders) _senders[id] = sender;
            dirty.Mark(id, now);
        } catch (COMException) {
            dirty.MarkAll(now);
        }
    }
}
